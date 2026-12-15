// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Classic;

/// <summary>
/// The 1.1 look's ambient occlusion (Vitomir's own; 2.0's advanced graphics page's row, Q326): the world's depth, kept after its pass,
/// read for how much each point's surroundings shade it (<c>ClassicOcclusion.hlsl</c>, at half the frame's size or its whole), and
/// that multiplied into the frame within the world's rectangle before it is shown. 1.1 has no normals to read, so they are rebuilt
/// from the depth; the sky (the far plane) is never darkened. Not drawn with multisampling (its depth is not one to read).
/// </summary>
public sealed unsafe class OcclusionPass : IDisposable
{
    /// <summary>The ring's radius in the world's units and the occlusion's strength.</summary>
    public const float Radius = 40f, Strength = 1f;

    [StructLayout(LayoutKind.Sequential)]
    struct Params
    {
        public Matrix4x4 InverseProjection;
        public Vector4 P0, P1, P2;
    }

    readonly Gpu gpu;
    SDL_GPUGraphicsPipeline* occlusionPipeline, multiplyPipeline;
    readonly SDL_GPUSampler* nearest, linear;
    SDL_GPUTexture* occlusion;
    int occWidth, occHeight;

    public OcclusionPass(Gpu gpu)
    {
        this.gpu = gpu;
        var info = new SDL_GPUSamplerCreateInfo
        {
            min_filter = SDL_GPUFilter.SDL_GPU_FILTER_NEAREST, mag_filter = SDL_GPUFilter.SDL_GPU_FILTER_NEAREST,
            mipmap_mode = SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
            address_mode_u = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
            address_mode_v = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
            address_mode_w = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
        };
        nearest = SDL_CreateGPUSampler(gpu.Device, &info);
        if (nearest == null) throw new SdlException("SDL_CreateGPUSampler (occlusion)");
        linear = gpu.CreateSampler(repeat: false, mipmaps: false);
    }

    /// <summary>Returns whether the device can read the depth format back (a depth made for this pass is one it can sample).</summary>
    public static bool Readable(Gpu gpu) => SDL_GPUTextureSupportsFormat(gpu.Device, gpu.DepthFormat, SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
        SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);

    SDL_GPUGraphicsPipeline* Pipeline(bool multiply)
    {
        var vs = gpu.LoadShader("ClassicOcclusion", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 0);
        var fs = gpu.LoadShader("ClassicOcclusion", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: Gpu.FragmentSamplers, uniformBuffers: 1);
        var color = new SDL_GPUColorTargetDescription { format = gpu.ColorFormat };
        if (multiply)
            color.blend_state = new SDL_GPUColorTargetBlendState
            {
                enable_blend = true, color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD, alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
                src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_DST_COLOR, dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ZERO,
                src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ZERO, dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState { fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL, cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo { color_target_descriptions = &color, num_color_targets = 1 },
        };
        var made = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        SDL_ReleaseGPUShader(gpu.Device, vs);
        SDL_ReleaseGPUShader(gpu.Device, fs);
        if (made == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(ClassicOcclusion)");
        return made;
    }

    /// <summary>
    /// The occlusion worked out from <paramref name="depth"/> (<paramref name="width"/> × <paramref name="height"/>, the world drawn
    /// into its columns <paramref name="x0"/> to <paramref name="x0"/> + <paramref name="cols"/> and rows 0 to <paramref name="drawn"/>
    /// with <paramref name="projection"/>), at half the size or the whole, and multiplied into <paramref name="frame"/>.
    /// </summary>
    public void Draw(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* frame, SDL_GPUTexture* depth, int width, int height, int x0, int cols, int drawn,
                     Matrix4x4 projection, bool half)
    {
        if (!Matrix4x4.Invert(projection, out var inverse)) return;
        occlusionPipeline = occlusionPipeline != null ? occlusionPipeline : Pipeline(multiply: false);
        multiplyPipeline = multiplyPipeline != null ? multiplyPipeline : Pipeline(multiply: true);
        int ow = half ? Math.Max(1, width / 2) : width, oh = half ? Math.Max(1, height / 2) : height;
        if (occlusion == null || occWidth != ow || occHeight != oh)
        {
            if (occlusion != null) SDL_ReleaseGPUTexture(gpu.Device, occlusion);
            occlusion = gpu.CreateTarget(ow, oh, gpu.ColorFormat,
                SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
            (occWidth, occHeight) = (ow, oh);
        }
        var prm = new Params
        {
            InverseProjection = inverse,
            P0 = new Vector4(1f / width, 1f / height, Radius, Strength),
            P1 = new Vector4((float)x0 / width, 0f, (float)cols / width, (float)drawn / height),
            P2 = new Vector4(0f, 1f / ow, 1f / oh, projection.M11),
        };
        // The occlusion.
        var color = new SDL_GPUColorTargetInfo
        {
            texture = occlusion, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, &color, 1, null);
        SDL_BindGPUGraphicsPipeline(pass, occlusionPipeline);
        Bind(pass, depth, depth, nearest);
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&prm), (uint)sizeof(Params));
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL_EndGPURenderPass(pass);
        // Into the frame, within the world's rectangle.
        prm.P2.X = 1f;
        color = new SDL_GPUColorTargetInfo
        {
            texture = frame, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        pass = SDL_BeginGPURenderPass(cmd, &color, 1, null);
        var box = new SDL_Rect { x = x0, y = 0, w = cols, h = drawn };
        SDL_SetGPUScissor(pass, &box);
        SDL_BindGPUGraphicsPipeline(pass, multiplyPipeline);
        Bind(pass, depth, occlusion, linear);
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&prm), (uint)sizeof(Params));
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL_EndGPURenderPass(pass);
    }

    void Bind(SDL_GPURenderPass* pass, SDL_GPUTexture* depth, SDL_GPUTexture* second, SDL_GPUSampler* secondSampler)
    {
        var both = stackalloc SDL_GPUTextureSamplerBinding[Gpu.FragmentSamplers];
        both[0] = new SDL_GPUTextureSamplerBinding { texture = depth, sampler = nearest };
        both[1] = new SDL_GPUTextureSamplerBinding { texture = second, sampler = secondSampler };
        SDL_BindGPUFragmentSamplers(pass, 0, both, Gpu.FragmentSamplers);
    }

    public void Dispose()
    {
        if (occlusionPipeline != null) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, occlusionPipeline);
        if (multiplyPipeline != null) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, multiplyPipeline);
        if (occlusion != null) SDL_ReleaseGPUTexture(gpu.Device, occlusion);
        SDL_ReleaseGPUSampler(gpu.Device, nearest);
        SDL_ReleaseGPUSampler(gpu.Device, linear);
    }
}
