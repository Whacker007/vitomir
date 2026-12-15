// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The animating models posed and lit by the GPU (Vitomir's own, 2.0): ClassicScene.Skinned, through Shaders/Compute/ClassicSkin.hlsl.
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Platform.Render.Classic;

public sealed unsafe partial class WorldRenderer
{
    /// <summary>The mesh's skin (<see cref="ClassicMesh.Skin"/>), sent with the mesh; null when the producer poses the models itself.</summary>
    SDL_GPUBuffer* skinBuffer;
    SDL_GPUBuffer* regionBuffer, paletteBuffer, lightBuffer;
    uint regionBytes, paletteBytes, lightBytes;
    SDL_GPUTransferBuffer* skinTransfer;
    uint skinTransferBytes;
    SDL_GPUComputePipeline* skinPipeline;

    /// <summary>Threads a group in the skin pass (its numthreads).</summary>
    const int SkinThreads = 64;

    /// <summary>The usage the world's vertex buffer is made with: written by the skin pass too when the mesh carries a skin.</summary>
    static SDL_GPUBufferUsageFlags VertexUsage(ClassicMesh mesh) => mesh.Skin.Length > 0
        ? SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX | SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_WRITE
        : SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX;

    /// <summary>The mesh's skin sent up with the mesh (in <see cref="Sync"/>), or let go when it has none.</summary>
    void SyncSkin(ClassicMesh mesh)
    {
        if (skinBuffer != null) SDL_ReleaseGPUBuffer(gpu.Device, skinBuffer);
        skinBuffer = mesh.Skin.Length > 0 ? gpu.CreateBuffer<ClassicSkinVertex>(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_READ, mesh.Skin) : null;
    }

    /// <summary>
    /// This frame's models posed and lit on the GPU: their regions, bones and lights sent up (all three made again every
    /// frame, so cycled), then one pass of the skin shader over every region's vertices, writing their positions and colors
    /// into the vertex buffer before anything draws from it. Outside a render pass.
    /// </summary>
    void SkinAnimated(SDL_GPUCommandBuffer* cmd)
    {
        int regions = scene.Skinned.Count;
        if (regions == 0 || skinBuffer == null || vertexBuffer == null) return;
        var dev = gpu.Device;
        var regionSpan = CollectionsMarshal.AsSpan(scene.Skinned);
        var paletteSpan = scene.Palette.AsSpan(0, scene.PaletteCount);
        var lightSpan = scene.VertexLights.AsSpan(0, scene.VertexLightCount);
        uint rb = (uint)(regions * sizeof(ClassicSkinRegion)), pb = (uint)(paletteSpan.Length * 64), lb = (uint)(lightSpan.Length * sizeof(ClassicVertexLight));
        Storage(ref regionBuffer, ref regionBytes, rb);
        Storage(ref paletteBuffer, ref paletteBytes, pb);
        Storage(ref lightBuffer, ref lightBytes, lb);
        uint total = rb + pb + lb;
        var staging = Staging(ref skinTransfer, ref skinTransferBytes, Math.Max(total, 64));
        var map = (byte*)SDL_MapGPUTransferBuffer(dev, staging, true);
        MemoryMarshal.AsBytes(regionSpan).CopyTo(new Span<byte>(map, (int)rb));
        MemoryMarshal.AsBytes(paletteSpan).CopyTo(new Span<byte>(map + rb, (int)pb));
        MemoryMarshal.AsBytes(lightSpan).CopyTo(new Span<byte>(map + rb + pb, (int)lb));
        SDL_UnmapGPUTransferBuffer(dev, staging);
        var copy = SDL_BeginGPUCopyPass(cmd);
        Send(copy, staging, 0, regionBuffer, rb);
        Send(copy, staging, rb, paletteBuffer, pb);
        Send(copy, staging, rb + pb, lightBuffer, lb);
        SDL_EndGPUCopyPass(copy);

        skinPipeline = skinPipeline != null ? skinPipeline : gpu.LoadCompute("ClassicSkin", readOnlyBuffers: 4, readWriteBuffers: 1, uniformBuffers: 0, threadsX: SkinThreads);
        int most = 0;
        foreach (ref readonly var r in regionSpan) most = Math.Max(most, r.Count);
        // Never cycle: the pass writes some of each vertex (its position and color) into the one buffer the place is drawn from.
        var written = new SDL_GPUStorageBufferReadWriteBinding { buffer = vertexBuffer, cycle = false };
        var pass = SDL_BeginGPUComputePass(cmd, null, 0, &written, 1);
        SDL_BindGPUComputePipeline(pass, skinPipeline);
        var read = stackalloc SDL_GPUBuffer*[4] { skinBuffer, regionBuffer, paletteBuffer, lightBuffer };
        SDL_BindGPUComputeStorageBuffers(pass, 0, read, 4);
        SDL_DispatchGPUCompute(pass, (uint)((most + SkinThreads - 1) / SkinThreads), (uint)regions, 1);
        SDL_EndGPUComputePass(pass);
    }

    static void Send(SDL_GPUCopyPass* copy, SDL_GPUTransferBuffer* from, uint offset, SDL_GPUBuffer* to, uint bytes)
    {
        if (bytes == 0) return;
        var source = new SDL_GPUTransferBufferLocation { transfer_buffer = from, offset = offset };
        var region = new SDL_GPUBufferRegion { buffer = to, offset = 0, size = bytes };
        SDL_UploadToGPUBuffer(copy, &source, &region, true);
    }

    /// <summary>A storage buffer the skin pass reads, made again larger when this frame's needs more (never empty: one with nothing in it is no buffer).</summary>
    void Storage(ref SDL_GPUBuffer* buffer, ref uint have, uint bytes)
    {
        if (buffer != null && bytes <= have) return;
        if (buffer != null) SDL_ReleaseGPUBuffer(gpu.Device, buffer);
        have = Math.Max(Math.Max(bytes, 256u), have * 2);
        var info = new SDL_GPUBufferCreateInfo { usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_READ, size = have };
        buffer = SDL_CreateGPUBuffer(gpu.Device, &info);
        if (buffer == null) throw new SdlException("SDL_CreateGPUBuffer");
    }

    void DisposeSkin()
    {
        var d = gpu.Device;
        if (skinBuffer != null) SDL_ReleaseGPUBuffer(d, skinBuffer);
        if (regionBuffer != null) SDL_ReleaseGPUBuffer(d, regionBuffer);
        if (paletteBuffer != null) SDL_ReleaseGPUBuffer(d, paletteBuffer);
        if (lightBuffer != null) SDL_ReleaseGPUBuffer(d, lightBuffer);
        if (skinTransfer != null) SDL_ReleaseGPUTransferBuffer(d, skinTransfer);
        if (skinPipeline != null) SDL_ReleaseGPUComputePipeline(d, skinPipeline);
    }
}
