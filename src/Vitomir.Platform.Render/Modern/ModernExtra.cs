// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernExtra.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own. Geometry the modern renderer draws beside its <see cref="ModernScene"/> that changes from
/// frame to frame: the people (<c>CharacterPass</c> fills it).
/// It is drawn into the sun's shadow cascades (so it casts), into the depth-and-normal prepass (so
/// ambient occlusion and the shading pass's depth test see it) and into the surfaces with the same
/// physically based shader, lights and haze as the world; the renderer's tone mapping and grade then
/// treat it as the world. Blended surfaces are not drawn here: whoever fills it keeps those.
/// <para>One vertex buffer and one index buffer in <see cref="ModernVertex"/>'s layout, in world
/// space, written again each frame with <see cref="Upload"/>; a draw per batch with its own base-color
/// texture (sRGB, with mips) and its own constant roughness, metalness and reflectance. Textures a
/// material lacks are the white and flat-normal stand-ins.</para>
/// </summary>
internal sealed unsafe class ModernExtra : IDisposable
{
    /// <summary>
    /// One draw: its indices in <see cref="Indices"/>, its world box (for culling against the view and
    /// each cascade), its base-color texture (an index from <see cref="AddTexture"/>), the alpha
    /// below which a cut-out drops a pixel (negative for none), whether both faces are drawn, and the
    /// surface's constant roughness, metalness and dielectric reflectance (KHR_materials_specular's factor),
    /// and which passes draw it (the first-person body's hidden head and neck cast a shadow and are not seen).
    /// </summary>
    public readonly record struct Draw(uint FirstIndex, uint IndexCount, Vector3 Min, Vector3 Max, int Texture,
                                       float AlphaCutoff, bool DoubleSided, float Roughness, float Metallic, float Specular,
                                       DrawPasses Passes = DrawPasses.Both)
    {
        public bool InShadows => (Passes & DrawPasses.Shadow) != 0;
        public bool InView => (Passes & DrawPasses.View) != 0;

        /// <summary>
        /// The tangent-space normal map (an index from <see cref="AddTexture"/>, linear; glTF's +Y green), or −1
        /// for none (the flat stand-in, and the shader's normal map off: 1.1's parts).
        /// </summary>
        public int Normal { get; init; } = -1;
        /// <summary>
        /// The occlusion-roughness-metal map (linear: occlusion red, roughness green, metal blue), bound as both
        /// the shader's metal-roughness and its occlusion slot, or −1 for none (white: <see cref="Roughness"/> and
        /// <see cref="Metallic"/> alone, no occlusion; 1.1's parts).
        /// </summary>
        public int Orm { get; init; } = -1;
        /// <summary>The base color's factor (linear; its alpha scales the cut-out's), white for 1.1's parts.</summary>
        public Vector4 BaseColorFactor { get; init; } = Vector4.One;
        /// <summary>The normal map's scale (glTF's <c>normalTexture.scale</c>), 1 by default.</summary>
        public float NormalScale { get; init; } = 1f;

        /// <summary>
        /// Vitomir's own (the people the GPU skins): what the draw's indices are read from when not the frame's (<see cref="Indices"/>):
        /// its model, whose indices the GPU keeps once (<see cref="IndexBuffer"/>, filled in by whoever keeps them), counted from
        /// <see cref="BaseVertex"/>; null for the frame's own.
        /// </summary>
        public object? IndexSource { get; init; }
        /// <summary>The index buffer of <see cref="IndexSource"/> on the GPU (0 for the frame's own).</summary>
        public nint IndexBuffer { get; init; }
        /// <summary>The vertex the draw's indices count from (0 for the frame's own, which are counted from the start).</summary>
        public int BaseVertex { get; init; }
    }

    /// <summary>Which of the frame's passes draw a piece of the extra geometry.</summary>
    [Flags]
    public enum DrawPasses : byte
    {
        /// <summary>The sun's shadow cascades.</summary>
        Shadow = 1,
        /// <summary>What the camera sees: the prepass and the surfaces.</summary>
        View = 2,
        Both = Shadow | View,
    }

    readonly Gpu gpu;
    readonly List<nint> textures = [];
    readonly SDL_GPUTexture* white, clear, flatNormal, neutralDetail;

    /// <summary>
    /// A base color's index for a cut-out whose texture is still being read (Vitomir's own): drawn with a texel that is wholly see-through,
    /// so the cut-out shows nothing until its texture is up, where −1's white would show its cards whole.
    /// </summary>
    public const int Clear = -2;
    readonly SDL_GPUSampler* sampler;
    SDL_GPUTransferBuffer* transfer;
    uint transferBytes, vertexBytes, indexBytes;

    /// <summary>This frame's vertices, or null before anything was uploaded.</summary>
    public SDL_GPUBuffer* Vertices { get; private set; }
    /// <summary>This frame's indices (32-bit), or null.</summary>
    public SDL_GPUBuffer* Indices { get; private set; }
    /// <summary>This frame's draws, into <see cref="Vertices"/> and <see cref="Indices"/>.</summary>
    public List<Draw> Draws { get; } = [];

    public ModernExtra(Gpu gpu, float anisotropy = 16f)
    {
        this.gpu = gpu;
        var up = new ModernDevice.Uploader(gpu);
        white = up.Texture(1, 1, [255, 255, 255, 255], srgb: false, mips: false);
        clear = up.Texture(1, 1, [0, 0, 0, 0], srgb: false, mips: false);
        flatNormal = up.Texture(1, 1, [128, 128, 255, 255], srgb: false, mips: false);
        neutralDetail = up.TextureArray(1, bc7: false, [[[.. Vitomir.Formats.L2.L2DetailPack.Neutral]]]);   // the surfaces' detail slot: characters have none
        up.Submit();
        sampler = ModernDevice.CreateSampler(gpu, true, true, false, false, anisotropy);
    }

    /// <summary>
    /// A texture (RGBA8, rows as the texture coordinates expect them), with its mips; returns its index. A base color is sRGB;
    /// A data map (a normal or an occlusion-roughness-metal map) is linear (<paramref name="srgb"/> false).
    /// </summary>
    public int AddTexture(int width, int height, byte[] rgba, bool srgb = true)
    {
        var up = new ModernDevice.Uploader(gpu);
        textures.Add((nint)up.Texture(width, height, rgba, srgb, mips: true));
        up.Submit();
        return textures.Count - 1;
    }

    /// <summary>A texture with its mip levels given (a cut-out's coverage-keeping mips); returns its index.</summary>
    public int AddTextureLevels(int width, int height, byte[][] levels, bool srgb)
    {
        var up = new ModernDevice.Uploader(gpu);
        textures.Add((nint)up.TextureLevels(width, height, levels, srgb));
        up.Submit();
        return textures.Count - 1;
    }

    /// <summary>A block-compressed texture (Vitomir's own: the people's, <c>PeopleTextureStore</c>); returns its index.</summary>
    public int AddCompressed(Vitomir.Formats.L2.Ktx2 texture)
    {
        var up = new ModernDevice.Uploader(gpu);
        textures.Add((nint)up.TextureCompressed(FormatOf(texture.Format), texture.Width, texture.Height, texture.Levels));
        up.Submit();
        return textures.Count - 1;
    }

    /// <summary>
    /// The texture at <paramref name="index"/> drawn from now on as <paramref name="texture"/> (block-compressed): the one it replaces is let go
    /// of once the GPU is done with it. Called between frames (a draw names a texture by its index, so no draw changes).
    /// </summary>
    public void Replace(int index, Vitomir.Formats.L2.Ktx2 texture)
    {
        if (index < 0 || index >= textures.Count) return;
        var up = new ModernDevice.Uploader(gpu);
        var made = up.TextureCompressed(FormatOf(texture.Format), texture.Width, texture.Height, texture.Levels);
        up.Submit();
        SDL_ReleaseGPUTexture(gpu.Device, (SDL_GPUTexture*)textures[index]);
        textures[index] = (nint)made;
    }

    static SDL_GPUTextureFormat FormatOf(Vitomir.Formats.L2.Ktx2Format f) => f switch
    {
        Vitomir.Formats.L2.Ktx2Format.Bc7Srgb => SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_BC7_RGBA_UNORM_SRGB,
        Vitomir.Formats.L2.Ktx2Format.Bc7Unorm => SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_BC7_RGBA_UNORM,
        Vitomir.Formats.L2.Ktx2Format.Bc5Unorm => SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_BC5_RG_UNORM,
        _ => throw new ArgumentException($"a character texture in {f}"),
    };

    /// <summary>A draw's base color: its texture through the repeating, anisotropic sampler.</summary>
    public SDL_GPUTextureSamplerBinding BaseColour(int texture) => new()
    {
        texture = texture >= 0 && texture < textures.Count ? (SDL_GPUTexture*)textures[texture] : texture == Clear ? clear : white, sampler = sampler,
    };

    /// <summary>A draw's data map (<see cref="Draw.Normal"/>, <see cref="Draw.Orm"/>), or its stand-in (the flat normal, or white) for −1.</summary>
    public SDL_GPUTextureSamplerBinding Map(int texture, bool normal) =>
        texture >= 0 && texture < textures.Count ? new() { texture = (SDL_GPUTexture*)textures[texture], sampler = sampler } : StandIn(normal);

    /// <summary>The stand-in for an absent data texture: white, or the flat normal.</summary>
    public SDL_GPUTextureSamplerBinding StandIn(bool normal) => new() { texture = normal ? flatNormal : white, sampler = sampler };
    /// <summary>The surfaces' detail slot's stand-in (ours): a one-texel array that changes nothing.</summary>
    public SDL_GPUTextureSamplerBinding DetailStandIn() => new() { texture = neutralDetail, sampler = sampler };

    /// <summary>
    /// Whether the vertex buffer is also written by a compute pass (Vitomir's own: the people skinned by the GPU,
    /// <c>PeopleGpuSkinning</c>); set before the first upload.
    /// </summary>
    public bool ComputeWritten
    {
        get;
        set
        {
            // A vertex buffer made without the compute pass's use is made again at the next upload (let go of once the GPU is done with it).
            if (value && !field && Vertices != null) { SDL_ReleaseGPUBuffer(gpu.Device, Vertices); Vertices = null; vertexBytes = 0; }
            field = value;
        }
    }

    /// <summary>
    /// Writes this frame's geometry on <paramref name="cmd"/>, outside any render pass: the buffers grow
    /// when they must and are cycled otherwise, so a frame still in flight keeps what it drew. With <paramref name="runs"/>
    /// (Vitomir's own), only those runs of <paramref name="vertices"/> are sent (the rest a compute pass writes after it);
    /// returns whether any vertex was sent, so that pass knows whether the buffer was cycled already. <paramref name="extent"/>, with
    /// runs: how many vertices the buffer holds for the frame's draws, those runs' and the compute pass's after them (at least
    /// <paramref name="vertices"/>' length).
    /// </summary>
    public bool Upload(SDL_GPUCommandBuffer* cmd, ReadOnlySpan<ModernVertex> vertices, ReadOnlySpan<uint> indices,
                       IReadOnlyList<(int First, int Count)>? runs = null, int extent = 0)
    {
        uint vb = (uint)((runs is null ? vertices.Length : Math.Max(vertices.Length, extent)) * sizeof(ModernVertex)), ib = (uint)(indices.Length * sizeof(uint));
        bool ownIndices = false;   // draws whose indices are their model's, kept on the GPU (the people it skins)
        foreach (var d in Draws) if (d.IndexSource is not null) { ownIndices = true; break; }
        if (vb == 0 || (ib == 0 && !ownIndices)) { Draws.Clear(); return false; }
        uint sent = vb;
        if (runs is not null)
        {
            sent = 0;
            foreach (var (_, n) in runs) sent += (uint)(n * sizeof(ModernVertex));
        }
        Vertices = Grow(Vertices, ref vertexBytes, vb, ComputeWritten
            ? SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX | SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_WRITE
            : SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX);
        if (ib > 0) Indices = Grow(Indices, ref indexBytes, ib, SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX);
        if (sent + ib == 0) return false;   // nothing of the CPU's this frame: the compute pass writes it all
        if (sent + ib > transferBytes)
        {
            if (transfer != null) SDL_ReleaseGPUTransferBuffer(gpu.Device, transfer);
            transferBytes = (sent + ib) * 3 / 2;
            var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size = transferBytes };
            transfer = SDL_CreateGPUTransferBuffer(gpu.Device, &info);
            if (transfer == null) throw new SdlException("SDL_CreateGPUTransferBuffer (modern extra)");
        }
        var map = (byte*)SDL_MapGPUTransferBuffer(gpu.Device, transfer, true);
        if (runs is null) fixed (ModernVertex* v = vertices) Buffer.MemoryCopy(v, map, vb, vb);
        else
        {
            uint at = 0;
            fixed (ModernVertex* v = vertices)
                foreach (var (first, n) in runs)
                {
                    uint bytes = (uint)(n * sizeof(ModernVertex));
                    Buffer.MemoryCopy(v + first, map + at, bytes, bytes);
                    at += bytes;
                }
        }
        fixed (uint* i = indices) Buffer.MemoryCopy(i, map + sent, ib, ib);
        SDL_UnmapGPUTransferBuffer(gpu.Device, transfer);
        var copy = SDL_BeginGPUCopyPass(cmd);
        var from = new SDL_GPUTransferBufferLocation { transfer_buffer = transfer, offset = 0 };
        if (runs is null)
        {
            var to = new SDL_GPUBufferRegion { buffer = Vertices, offset = 0, size = vb };
            SDL_UploadToGPUBuffer(copy, &from, &to, true);
        }
        else
        {
            // The runs in turn, the first cycling the buffer (a frame in flight keeps its own), the rest into the same.
            bool firstRun = true;
            foreach (var (first, n) in runs)
            {
                uint bytes = (uint)(n * sizeof(ModernVertex));
                if (bytes == 0) continue;
                var to = new SDL_GPUBufferRegion { buffer = Vertices, offset = (uint)(first * sizeof(ModernVertex)), size = bytes };
                SDL_UploadToGPUBuffer(copy, &from, &to, firstRun);
                firstRun = false;
                from.offset += bytes;
            }
        }
        from.offset = sent;
        if (ib > 0)
        {
            var toIndices = new SDL_GPUBufferRegion { buffer = Indices, offset = 0, size = ib };
            SDL_UploadToGPUBuffer(copy, &from, &toIndices, true);
        }
        SDL_EndGPUCopyPass(copy);
        return sent > 0;
    }

    /// <summary>A buffer at least <paramref name="need"/> bytes: <paramref name="old"/> when it is big enough, else a new one half as big again.</summary>
    SDL_GPUBuffer* Grow(SDL_GPUBuffer* old, ref uint have, uint need, SDL_GPUBufferUsageFlags usage)
    {
        if (old != null && need <= have) return old;
        if (old != null) SDL_ReleaseGPUBuffer(gpu.Device, old);
        have = need * 3 / 2;
        var info = new SDL_GPUBufferCreateInfo { usage = usage, size = have };
        var made = SDL_CreateGPUBuffer(gpu.Device, &info);
        if (made == null) throw new SdlException("SDL_CreateGPUBuffer (modern extra)");
        return made;
    }

    public void Dispose()
    {
        if (Vertices != null) SDL_ReleaseGPUBuffer(gpu.Device, Vertices);
        if (Indices != null) SDL_ReleaseGPUBuffer(gpu.Device, Indices);
        if (transfer != null) SDL_ReleaseGPUTransferBuffer(gpu.Device, transfer);
        foreach (var t in textures) SDL_ReleaseGPUTexture(gpu.Device, (SDL_GPUTexture*)t);
        SDL_ReleaseGPUTexture(gpu.Device, white);
        SDL_ReleaseGPUTexture(gpu.Device, clear);
        SDL_ReleaseGPUTexture(gpu.Device, flatNormal);
        SDL_ReleaseGPUTexture(gpu.Device, neutralDetail);
        SDL_ReleaseGPUSampler(gpu.Device, sampler);
        Vertices = Indices = null;
    }
}
