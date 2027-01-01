// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernScene.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// A <see cref="GltfScene"/> on the GPU (Vitomir's own): one vertex buffer and one index buffer for all of it,
/// a draw per primitive, and a texture per image and use — color images (base color, emissive) as
/// sRGB, data images (normals, metal-roughness, occlusion) as linear — each with its full mip chain,
/// sampled through trilinear, anisotropic samplers. Textures a material lacks are 1×1 stand-ins: white,
/// or the flat normal.
/// </summary>
internal sealed unsafe class ModernScene : IDisposable
{
    /// <summary>
    /// One primitive's indices in the shared buffer. <see cref="BaseVertex"/> is added to every index (a
    /// streamed cell's buffers sit anywhere in the shared ones, their indices counted from their own start). <see cref="Mover"/>,
    /// Vitomir's own: the level's moving part it is (from 1; 0 none), drawn by that part's pose (<see cref="MoverPose(int)"/>), its box
    /// where it is now; <see cref="Moved"/> counts that pose's changes, so the lights' cubes see a part that has moved;
    /// <see cref="UvAlong"/>, which of its first texture coordinates runs along a stretched part's length (1 U, 2 V, 0 neither).
    /// </summary>
    public readonly record struct Draw(uint FirstIndex, uint IndexCount, int Material, Vector3 Min, Vector3 Max, int BaseVertex = 0,
                                       CellClusters? Clusters = null, int Mover = 0, int Moved = 0, int UvAlong = 0)
    {
        public Vector3 Centre => (Min + Max) * 0.5f;
    }

    readonly Gpu gpu;
    public SDL_GPUBuffer* Vertices { get; }
    public SDL_GPUBuffer* Indices { get; }
    /// <summary>What is drawn; a streamed level's changes frame by frame (<see cref="CellStreamScene"/>, Vitomir's own).</summary>
    public IReadOnlyList<Draw> Draws { get; set; }
    /// <summary>The draws that cast the sun's shadow when not all of <see cref="Draws"/> do (Vitomir's own: a streamed level leaves its far skyline out).</summary>
    public IReadOnlyList<Draw>? Casters { get; set; }
    /// <summary>Which of the draws' clusters the sun can't reach (Vitomir's own, <see cref="Modern.SunOcclusion"/>), or null for none.</summary>
    public SunOcclusion? SunOcclusion { get; set; }
    /// <summary>The level's baked light probes, when it has them (Vitomir's own; <see cref="ModernProbes"/>); the scene does not own them.</summary>
    public ModernProbes? Probes { get; set; }
    public GltfScene Source { get; }
    /// <summary>The scene's box (engine units): its file's, or what a streamer sets (Vitomir's own).</summary>
    public Vector3 Min { get => bounds?.Min ?? Source.Min; }
    public Vector3 Max { get => bounds?.Max ?? Source.Max; }
    (Vector3 Min, Vector3 Max)? bounds;
    /// <summary>Sets the scene's box when its draws do not come from its file (Vitomir's own).</summary>
    public void SetBounds(Vector3 min, Vector3 max) => bounds = (min, max);
    /// <summary>
    /// Where a material's images come from when not from the file (Vitomir's own): a texture streamer's current
    /// texture for an image (0 for none yet, and the file's or the stand-in is used).
    /// </summary>
    public Func<int, bool, nint>? TextureSource { get; set; }

    /// <summary>
    /// How many times the streamed textures have changed (Vitomir's own: a texture streamer's loads and shrinks, each a texture made
    /// again with other mips; null: they never change), so what was drawn from them can be told stale: the height map kept.
    /// </summary>
    public Func<long>? TextureChanges { get; set; }
    /// <summary>Whether anything is drawn: the file had primitives, or a streamer set draws (Vitomir's own).</summary>
    public bool Empty => Source.Empty && Draws.Count == 0;
    /// <summary>
    /// The scene's point and spot lights: the file's <c>KHR_lights_punctual</c> ones to begin with (lights
    /// without a range reach where they fall to <see cref="ModernSettings.LightCutoff"/>'s default); a
    /// caller may add or replace them (a look's torches, the game's lights) before drawing.
    /// </summary>
    public List<ModernPointLight> Lights { get; }

    /// <summary>
    /// The plumes of hot air over the burning fires and torches this frame (Vitomir's own; the heat haze, ModernHaze.hlsl), set by
    /// the level's fixtures each frame (<see cref="ModernFixtures.Haze"/>), and the clock their shimmer runs on (seconds).
    /// </summary>
    public List<ModernHazeSource> Haze { get; } = [];

    // The level's moving parts' poses (Vitomir's own; CellStreamScene.Movers): by part, from 1 as a draw's Mover, on row vectors in
    // engine units; whether each is away from its rest; its normals' matrix.
    Matrix4x4[] moverPoses = [], moverNormals = [];
    float[] moverStretch = [];
    bool[] moverAway = [];

    /// <summary>How far moving part <paramref name="mover"/> is stretched along its length (Vitomir's own; 1 for any but a stretched one).</summary>
    public float MoverStretch(int mover) => MoverAway(mover) ? moverStretch[mover - 1] : 1f;

    /// <summary>Whether moving part <paramref name="mover"/> (from 1) is away from where it rests (Vitomir's own): drawn by its pose.</summary>
    public bool MoverAway(int mover) => mover > 0 && mover <= moverAway.Length && moverAway[mover - 1];

    /// <summary>Moving part <paramref name="mover"/>'s pose (Vitomir's own): its change from where it rests, on row vectors in engine units.</summary>
    public Matrix4x4 MoverPose(int mover) => MoverAway(mover) ? moverPoses[mover - 1] : Matrix4x4.Identity;

    /// <summary>The same for moving part <paramref name="mover"/>'s normals: the pose's inverse, transposed, without its move.</summary>
    public Matrix4x4 MoverNormal(int mover) => MoverAway(mover) ? moverNormals[mover - 1] : Matrix4x4.Identity;

    /// <summary>
    /// Sets moving part <paramref name="mover"/>'s pose (Vitomir's own), in engine units; the identity puts it back at rest.
    /// <paramref name="stretch"/>: how far it is stretched along its length (a rope's; 1 for a part that turns or slides).
    /// </summary>
    public void MoverPose(int mover, Matrix4x4 pose, float stretch = 1f)
    {
        if (mover <= 0) return;
        if (mover > moverPoses.Length)
        {
            Array.Resize(ref moverPoses, mover);
            Array.Resize(ref moverNormals, mover);
            Array.Resize(ref moverStretch, mover);
            Array.Resize(ref moverAway, mover);
        }
        moverPoses[mover - 1] = pose;
        moverStretch[mover - 1] = stretch;
        moverAway[mover - 1] = !pose.IsIdentity;
        moverNormals[mover - 1] = ModernMath.NormalMatrix(pose);
    }
    /// <inheritdoc cref="Haze"/>
    public double HazeSeconds { get; set; }

    readonly Dictionary<(int Image, bool Srgb), nint> textures = [];
    readonly Dictionary<(bool, bool, bool, bool), nint> samplers = [];
    readonly SDL_GPUTexture* white, whiteSrgb, flatNormal;
    // The detail maps (ours): the scene's layers as one array, made the first time they are drawn; and a one-texel
    // array that changes nothing, bound when there are none or they are off.
    SDL_GPUTexture* detail;
    readonly SDL_GPUTexture* neutralDetail;
    float anisotropy;

    /// <summary>
    /// The anisotropic filtering the scene's textures are sampled with (1 to 16): changed, its samplers are made again at their next
    /// asking (the advanced graphics page's row; the GPU lets the old ones go once no picture in flight uses them).
    /// </summary>
    public float Anisotropy
    {
        get => anisotropy;
        set
        {
            if (value == anisotropy) return;
            anisotropy = value;
            foreach (var s in samplers.Values) SDL_ReleaseGPUSampler(gpu.Device, (SDL_GPUSampler*)s);
            samplers.Clear();
        }
    }

    /// <summary>
    /// A scene drawn from buffers someone else fills (Vitomir's own, Phase 3): a streamed level's geometry arena
    /// (<paramref name="vertices"/>, <paramref name="indices"/>, not released here), with
    /// <paramref name="materials"/>' materials and images; the draws are set frame by frame.
    /// </summary>
    public ModernScene(Gpu gpu, GltfScene materials, SDL_GPUBuffer* vertices, SDL_GPUBuffer* indices, float anisotropy, bool uploadImages)
    {
        this.gpu = gpu;
        this.anisotropy = anisotropy;
        Source = materials;
        external = true;
        Lights = [];
        Draws = [];
        Vertices = vertices;
        Indices = indices;
        var up = new ModernDevice.Uploader(gpu);
        white = up.Texture(1, 1, [255, 255, 255, 255], srgb: false, mips: false);
        whiteSrgb = up.Texture(1, 1, [255, 255, 255, 255], srgb: true, mips: false);
        flatNormal = up.Texture(1, 1, [128, 128, 255, 255], srgb: false, mips: false);
        neutralDetail = up.TextureArray(1, bc7: false, [[[.. Vitomir.Formats.L2.L2DetailPack.Neutral]]]);
        if (uploadImages)
            foreach (var m in materials.Materials)
            {
                Want(m.BaseColorTexture, true); Want(m.EmissiveTexture, true);
                Want(m.MetallicRoughnessTexture, false); Want(m.NormalTexture, false); Want(m.OcclusionTexture, false); Want(m.HeightTexture, false);
                Want(m.TransmissionTexture, false); Want(m.DiffuseTransmissionTexture, false);
            }
        up.Submit();

        void Want(GltfTextureSlot slot, bool srgb)
        {
            if (!slot.Present) return;
            int image = materials.Textures[slot.Texture].Image;
            if (textures.ContainsKey((image, srgb))) return;
            var img = materials.Images[image];
            if (img.Rgba is null) return;
            textures[(image, srgb)] = (nint)up.Texture(img.Width, img.Height, img.Rgba, srgb, mips: true);
        }
    }

    readonly bool external;

    /// <param name="maxTexture">
    /// Vitomir's own: the largest side a texture is sent up at, in texels (0: as the file has it); a larger image is halved
    /// until it fits, for a still of a level too large for the machine's memory at full size.
    /// </param>
    public ModernScene(Gpu gpu, GltfScene scene, float anisotropy = 16f, int maxTexture = 0)
    {
        this.gpu = gpu;
        this.anisotropy = anisotropy;
        Source = scene;
        Lights = ModernLights.FromGltf(scene, new ModernSettings().LightCutoff);
        var up = new ModernDevice.Uploader(gpu);
        // The geometry in arrays of its exact size, sent before the pictures (ours: no list grown by doubling, no third copy).
        int vertexCount = 0, indexCount = 0;
        foreach (var p in scene.Primitives) { vertexCount += p.Vertices.Length; indexCount += p.Indices.Length; }
        var vertices = new ModernVertex[vertexCount];
        var indices = new uint[indexCount];
        var draws = new List<Draw>(scene.Primitives.Count);
        int vAt = 0, iAt = 0;
        foreach (var p in scene.Primitives)
        {
            uint baseVertex = (uint)vAt;
            draws.Add(new Draw((uint)iAt, (uint)p.Indices.Length, p.Material, p.Min, p.Max, Mover: p.Mover));   // its moving part, posed as the cells' are (ours)
            p.Vertices.CopyTo(vertices, vAt);
            vAt += p.Vertices.Length;
            foreach (var i in p.Indices) indices[iAt++] = i + baseVertex;
        }
        Draws = draws;
        Vertices = up.Buffer<ModernVertex>(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX, vertices);
        Indices = up.Buffer<uint>(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX, indices);
        up.Submit();
        white = up.Texture(1, 1, [255, 255, 255, 255], srgb: false, mips: false);
        whiteSrgb = up.Texture(1, 1, [255, 255, 255, 255], srgb: true, mips: false);
        flatNormal = up.Texture(1, 1, [128, 128, 255, 255], srgb: false, mips: false);
        neutralDetail = up.TextureArray(1, bc7: false, [[[.. Vitomir.Formats.L2.L2DetailPack.Neutral]]]);
        foreach (var m in scene.Materials)
        {
            Want(m.BaseColorTexture, true); Want(m.EmissiveTexture, true);
            Want(m.MetallicRoughnessTexture, false); Want(m.NormalTexture, false); Want(m.OcclusionTexture, false); Want(m.HeightTexture, false);
            Want(m.TransmissionTexture, false); Want(m.DiffuseTransmissionTexture, false);
        }
        up.Submit();

        void Want(GltfTextureSlot slot, bool srgb)
        {
            if (!slot.Present) return;
            int image = scene.Textures[slot.Texture].Image;
            if (textures.ContainsKey((image, srgb))) return;
            var img = scene.Images[image];
            // An image the reader left undecoded (GltfReadOptions.DeferImages) is decoded now, sent, and not kept (ours).
            if (img.Decode() is not { } rgba) return;
            int w = img.Width, h = img.Height;
            while (maxTexture > 0 && Math.Max(w, h) > maxTexture && w > 1 && h > 1) rgba = Halve(rgba, ref w, ref h);
            textures[(image, srgb)] = (nint)up.Texture(w, h, rgba, srgb, mips: true);
            if (up.Pending > SendEvery && img.Rgba is null)
            {
                // So no more than this many decoded bytes wait at once: sent, then let go at once rather than at the
                // runtime's leisure (the pictures are large objects, collected only in its slowest pass).
                up.Submit();
                GC.Collect(2, GCCollectionMode.Forced, blocking: true);
            }
        }
    }

    /// <summary>How many bytes of pictures a scene read from a glTF sends up at a time (Vitomir's own; a request of the levels').</summary>
    const long SendEvery = 256L << 20;

    /// <summary>An RGBA picture at half its size each way, each texel the mean of four (an odd last row or column dropped).</summary>
    internal static byte[] Halve(byte[] rgba, ref int width, ref int height)
    {
        int w = Math.Max(1, width / 2), h = Math.Max(1, height / 2);
        var half = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int a = ((2 * y) * width + 2 * x) * 4, b = a + width * 4, o = (y * w + x) * 4;
                for (int c = 0; c < 4; c++) half[o + c] = (byte)((rgba[a + c] + rgba[a + 4 + c] + rgba[b + c] + rgba[b + 4 + c] + 2) >> 2);
            }
        width = w; height = h;
        return half;
    }

    /// <summary>The texture and sampler for a material's slot, or the stand-in when the slot is empty.</summary>
    public SDL_GPUTextureSamplerBinding Binding(GltfTextureSlot slot, bool srgb, bool normal = false)
    {
        if (slot.Present)
        {
            var t = Source.Textures[slot.Texture];
            if (TextureSource?.Invoke(t.Image, srgb) is { } streamed && streamed != 0)
                return new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)streamed, sampler = Sampler(t.RepeatU, t.RepeatV, t.MirrorU, t.MirrorV) };
            if (textures.TryGetValue((t.Image, srgb), out var tex))
                return new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)tex, sampler = Sampler(t.RepeatU, t.RepeatV, t.MirrorU, t.MirrorV) };
        }
        return new SDL_GPUTextureSamplerBinding
        {
            texture = normal ? flatNormal : srgb ? whiteSrgb : white,
            sampler = Sampler(true, true, false, false),
        };
    }

    /// <summary>Whether the scene has detail maps (Vitomir's own).</summary>
    public bool HasDetail => Source.DetailLayers.Count > 0;

    /// <summary>
    /// Puts the scene's detail maps on the GPU when they are to be drawn and are not yet (Vitomir's own): called
    /// before a frame's passes, so a preset that leaves them out never holds them, and turning them on loads them then.
    /// </summary>
    public void PrepareDetail(bool on)
    {
        if (!on || detail != null || !HasDetail) return;
        var layers = Source.DetailLayers;
        var up = new ModernDevice.Uploader(gpu);
        detail = up.TextureArray(layers[0].Size, layers[0].Bc7, [.. layers.Select(l => l.Levels)]);
        up.Submit();
    }

    /// <summary>The detail maps' array and a repeating sampler, or the array that changes nothing when there are none or <paramref name="on"/> is false.</summary>
    public SDL_GPUTextureSamplerBinding DetailBinding(bool on) => new()
    {
        texture = on && detail != null ? detail : neutralDetail,
        sampler = Sampler(true, true, false, false),
    };

    SDL_GPUSampler* Sampler(bool ru, bool rv, bool mu, bool mv)
    {
        if (!samplers.TryGetValue((ru, rv, mu, mv), out var s))
            samplers[(ru, rv, mu, mv)] = s = (nint)ModernDevice.CreateSampler(gpu, ru, rv, mu, mv, anisotropy);
        return (SDL_GPUSampler*)s;
    }

    public GltfMaterial Material(int index) => index >= 0 && index < Source.Materials.Count ? Source.Materials[index] : fallback;
    /// <summary>The material of a draw that names none: made once and only read (one was made at every asking, several times a draw a frame).</summary>
    readonly GltfMaterial fallback = GltfMaterial.Default();

    public void Dispose()
    {
        if (Vertices != null && !external) SDL_ReleaseGPUBuffer(gpu.Device, Vertices);
        if (Indices != null && !external) SDL_ReleaseGPUBuffer(gpu.Device, Indices);
        foreach (var t in textures.Values) SDL_ReleaseGPUTexture(gpu.Device, (SDL_GPUTexture*)t);
        foreach (var s in samplers.Values) SDL_ReleaseGPUSampler(gpu.Device, (SDL_GPUSampler*)s);
        SDL_ReleaseGPUTexture(gpu.Device, white);
        SDL_ReleaseGPUTexture(gpu.Device, whiteSrgb);
        SDL_ReleaseGPUTexture(gpu.Device, flatNormal);
        SDL_ReleaseGPUTexture(gpu.Device, neutralDetail);
        if (detail != null) SDL_ReleaseGPUTexture(gpu.Device, detail);
    }
}
