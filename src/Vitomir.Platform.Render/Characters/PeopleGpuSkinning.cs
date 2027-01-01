// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: the models repository's people skinned by the GPU (Shaders/Compute/ModernPeopleSkin.hlsl), the CPU's skinning and the
// upload of the skinned vertices spared.
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Characters;

/// <summary>
/// The frame's people skinned by the GPU (Vitomir's own; <see cref="CharacterBatch.GpuSkinning"/>): each person's model kept on the
/// GPU once, as the skinning reads it (<see cref="PeopleMesh.Vertices"/>), and each frame only its bones' placed matrices sent up
/// (<see cref="CharacterBatch.Palette"/>: about 11 KB a person, against some 300 KB of skinned vertices); then one compute pass, a
/// dispatch a person, writes the skinned vertices into the modern renderer's extra vertex buffer at the person's place, before any
/// render pass draws from it. The same arithmetic as the CPU's (<see cref="CharacterBatch.SkinOne"/>), its last bits the GPU's own.
/// It also keeps each model's own indices on the GPU for the people's draws, skinned by the GPU or not (<see cref="IndicesOf"/>). A model
/// not drawn for <see cref="KeepFrames"/> frames is let go of. Presentation only.
/// </summary>
internal sealed unsafe class PeopleGpuSkinning : IDisposable
{
    /// <summary>A used vertex as the shader reads it (80 bytes, every field on its 16-byte column as the shader's layout wants).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct GpuVertex
    {
        public Vector4 PositionKind;
        public Vector4 NormalColour;
        public Vector4 Tangent;
        public Vector4 Weights;
        public uint Bones01, Bones23;
        public Vector2 Uv;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PersonConstants
    {
        public uint PaletteFirst, Bones, OutFirst, Count;
    }

    /// <summary>Threads a group (the shader's numthreads).</summary>
    const int Threads = 64;

    /// <summary>Frames a model may go undrawn before its copy on the GPU is let go of.</summary>
    public const int KeepFrames = 600;

    readonly Gpu gpu;
    /// <summary>A model's copies on the GPU: its vertices as the shader reads them (the GPU's skinning only), its indices as the draws read them, each made when first wanted.</summary>
    sealed class Held
    {
        public nint Vertices, Indices;
        public long Drawn;
    }

    readonly Dictionary<PeopleMesh, Held> meshes = new(ReferenceEqualityComparer.Instance);
    readonly List<PeopleMesh> stale = [];
    SDL_GPUComputePipeline* pipeline;
    SDL_GPUBuffer* palette;
    uint paletteBytes;
    SDL_GPUTransferBuffer* staging;
    uint stagingBytes;
    long frame;

    public PeopleGpuSkinning(Gpu gpu) => this.gpu = gpu;

    /// <summary>The models held on the GPU now.</summary>
    public int Models => meshes.Count;

    /// <summary>A person's used vertices as the shader reads them.</summary>
    internal static GpuVertex[] Layout(PeopleMesh mesh)
    {
        var into = new GpuVertex[mesh.Vertices.Length];
        for (int i = 0; i < into.Length; i++)
        {
            ref readonly var v = ref mesh.Vertices[i];
            uint kind = v.Kind switch { PeopleMesh.VertexKind.Blend => 0u, PeopleMesh.VertexKind.Single => 1u, _ => 2u };
            into[i] = new GpuVertex
            {
                PositionKind = new Vector4(v.Position, BitConverter.UInt32BitsToSingle(kind)),
                NormalColour = new Vector4(v.Normal, BitConverter.UInt32BitsToSingle(v.Color)),
                Tangent = v.Tangent,
                Weights = v.Weights,
                Bones01 = (uint)(v.Row0 / 4) | (uint)(v.Row1 / 4) << 16,
                Bones23 = (uint)(v.Row2 / 4) | (uint)(v.Row3 / 4) << 16,
                Uv = v.Uv,
            };
        }
        return into;
    }

    /// <summary>
    /// Skins <paramref name="people"/> by <paramref name="matrices"/> into <paramref name="vertices"/> on <paramref name="cmd"/>, outside any
    /// pass and after the frame's upload of the CPU's vertices. <paramref name="cycle"/>: whether the vertex buffer may be cycled (no part
    /// of it was written this frame before the pass), so a frame still in flight keeps what it draws.
    /// </summary>
    public void Dispatch(SDL_GPUCommandBuffer* cmd, IReadOnlyList<CharacterBatch.GpuPerson> people, ReadOnlySpan<Matrix4x4> matrices,
                         SDL_GPUBuffer* vertices, bool cycle)
    {
        if (people.Count > 0 && vertices != null && matrices.Length > 0)
        {
            var dev = gpu.Device;
            uint bytes = (uint)(matrices.Length * sizeof(Matrix4x4));
            if (palette == null || bytes > paletteBytes)
            {
                if (palette != null) SDL_ReleaseGPUBuffer(dev, palette);
                paletteBytes = Math.Max(bytes * 3 / 2, 4096u);
                var info = new SDL_GPUBufferCreateInfo { usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_READ, size = paletteBytes };
                palette = SDL_CreateGPUBuffer(dev, &info);
                if (palette == null) throw new SdlException("SDL_CreateGPUBuffer (people's palette)");
            }
            if (staging == null || bytes > stagingBytes)
            {
                if (staging != null) SDL_ReleaseGPUTransferBuffer(dev, staging);
                stagingBytes = paletteBytes;
                var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size = stagingBytes };
                staging = SDL_CreateGPUTransferBuffer(dev, &info);
                if (staging == null) throw new SdlException("SDL_CreateGPUTransferBuffer (people's palette)");
            }
            // Each person's model on the GPU, the first time it is drawn.
            var buffers = stackalloc nint[people.Count];
            for (int i = 0; i < people.Count; i++)
            {
                var held = Hold(people[i].Mesh);
                if (held.Vertices == 0) held.Vertices = (nint)gpu.CreateBuffer<GpuVertex>(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_READ, Layout(people[i].Mesh));
                buffers[i] = held.Vertices;
            }
            var map = (byte*)SDL_MapGPUTransferBuffer(dev, staging, true);
            MemoryMarshal.AsBytes(matrices).CopyTo(new Span<byte>(map, (int)bytes));
            SDL_UnmapGPUTransferBuffer(dev, staging);
            var copy = SDL_BeginGPUCopyPass(cmd);
            var from = new SDL_GPUTransferBufferLocation { transfer_buffer = staging, offset = 0 };
            var to = new SDL_GPUBufferRegion { buffer = palette, offset = 0, size = bytes };
            SDL_UploadToGPUBuffer(copy, &from, &to, true);
            SDL_EndGPUCopyPass(copy);

            pipeline = pipeline != null ? pipeline : gpu.LoadCompute("ModernPeopleSkin", readOnlyBuffers: 2, readWriteBuffers: 1, uniformBuffers: 1, threadsX: Threads);
            var written = new SDL_GPUStorageBufferReadWriteBinding { buffer = vertices, cycle = cycle };
            var pass = SDL_BeginGPUComputePass(cmd, null, 0, &written, 1);
            SDL_BindGPUComputePipeline(pass, pipeline);
            var read = stackalloc SDL_GPUBuffer*[2];
            read[1] = palette;
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[i];
                if (buffers[i] == 0 || p.Count == 0) continue;
                read[0] = (SDL_GPUBuffer*)buffers[i];
                SDL_BindGPUComputeStorageBuffers(pass, 0, read, 2);
                var constants = new PersonConstants { PaletteFirst = (uint)p.PaletteFirst, Bones = (uint)p.Bones, OutFirst = (uint)p.First, Count = (uint)p.Count };
                SDL_PushGPUComputeUniformData(cmd, 0, (nint)(&constants), (uint)sizeof(PersonConstants));
                SDL_DispatchGPUCompute(pass, (uint)((p.Count + Threads - 1) / Threads), 1, 1);
            }
            SDL_EndGPUComputePass(pass);
        }
    }

    /// <summary>The frame's end (every frame, skinned by the GPU or not): the models not drawn for <see cref="KeepFrames"/> frames let go of (looked at every 60th).</summary>
    public void EndFrame()
    {
        frame++;
        if (frame % 60 != 0) return;
        stale.Clear();
        foreach (var (mesh, held) in meshes) if (frame - held.Drawn > KeepFrames) stale.Add(mesh);
        foreach (var mesh in stale)
        {
            Release(meshes[mesh]);
            meshes.Remove(mesh);
        }
    }

    /// <summary>A model's entry, made the first time it is wanted, marked drawn this frame.</summary>
    Held Hold(PeopleMesh mesh)
    {
        if (!meshes.TryGetValue(mesh, out var held)) meshes[mesh] = held = new Held();
        held.Drawn = frame;
        return held;
    }

    /// <summary>
    /// The index buffer of <paramref name="mesh"/>'s own indices (its parts' triangles, counted from its first vertex: the people's draws
    /// read them, skinned by the GPU or not), made the first frame it is wanted; 0 for a model with none.
    /// </summary>
    public nint IndicesOf(PeopleMesh mesh)
    {
        var held = Hold(mesh);
        if (held.Indices == 0) held.Indices = (nint)gpu.CreateBuffer<uint>(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX, mesh.Indices);
        return held.Indices;
    }

    void Release(Held held)
    {
        if (held.Vertices != 0) SDL_ReleaseGPUBuffer(gpu.Device, (SDL_GPUBuffer*)held.Vertices);
        if (held.Indices != 0) SDL_ReleaseGPUBuffer(gpu.Device, (SDL_GPUBuffer*)held.Indices);
    }

    public void Dispose()
    {
        var dev = gpu.Device;
        foreach (var (_, held) in meshes) Release(held);
        meshes.Clear();
        if (palette != null) SDL_ReleaseGPUBuffer(dev, palette);
        if (staging != null) SDL_ReleaseGPUTransferBuffer(dev, staging);
        if (pipeline != null) SDL_ReleaseGPUComputePipeline(dev, pipeline);
        palette = null; staging = null; pipeline = null;
    }
}
