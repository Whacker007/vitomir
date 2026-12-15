// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render;

/// <summary>
/// The frame is drawn into an off-screen target and copied to the screen through the game's
/// brightness curve: output = input^(1/gamma). The original asks the display hardware for this as
/// a gamma ramp, with gamma 1.4 in its own settings (the brightness slider, clamped to 0.5–2.0,
/// stored in masquerade.ini); being a hardware ramp it never appeared in screenshots of the
/// original, so here it is part of the image instead.
/// Vitomir's default is <see cref="DefaultGamma"/> = 1 (the frame as drawn), judged the
/// closer match to the game as it is remembered; <see cref="OriginalGamma"/> gives the curve the
/// original asks for. 1.1 does default to 1.4, and 1 is kept anyway:
/// as a normal darkness it is fine and correct, and some people will prefer
/// it. Players turn it up the way they would in 1.1.
/// </summary>
public sealed unsafe class Presenter : IDisposable
{
    public const float DefaultGamma = 1.0f, OriginalGamma = 1.4f, MinGamma = 0.5f, MaxGamma = 2.0f;

    [StructLayout(LayoutKind.Sequential)]
    struct PresentParams
    {
        public float InverseGamma;
        public float Pad0, Pad1, Pad2;
    }

    readonly Gpu gpu;
    readonly SDL_GPUGraphicsPipeline* pipeline;
    readonly SDL_GPUSampler* sampler;
    SDL_GPUTexture* scene;
    int width, height;

    /// <summary>The picture smoothed by FXAA before the curve (the advanced graphics page's anti-aliasing row; Vitomir's own).</summary>
    public bool Fxaa { get; set; }

    /// <summary>The picture sharpened as it is shown, 0 (none) to 1 (the advanced graphics page's sharpening row; Vitomir's own).</summary>
    public float Sharpen { get; set => field = Math.Clamp(value, 0f, 1f); }

    /// <summary>The picture's bright parts bled into a glow before the curve, 0 (none) to 1 (the advanced graphics page's bloom row on the 1.1 look; Vitomir's own).</summary>
    public float Bloom { get; set => field = Math.Clamp(value, 0f, 1f); }

    /// <summary>The bloom's threshold (a color's brightest channel) and its soft knee (a share of the threshold), and its strength at 100 %.</summary>
    public const float BloomThreshold = 0.5f, BloomKnee = 0.5f, BloomAtFull = 1f;

    // The bloom's chain, made the first time it is asked: the halvings and the picture with the glow added.
    SDL_GPUGraphicsPipeline* bloomPipeline, bloomAddPipeline;
    readonly List<(nint Texture, int Width, int Height)> bloomLevels = [];
    SDL_GPUTexture* bloomed;
    int bloomedWidth, bloomedHeight;

    // The rows' passes, made the first time one is asked: a picture with none drawn as before, byte for byte.
    SDL_GPUGraphicsPipeline* fxaaPipeline, sharpenPipeline;
    SDL_GPUTexture* smoothed;
    int smoothedWidth, smoothedHeight;

    [StructLayout(LayoutKind.Sequential)]
    struct PostParams
    {
        public float A, B, C, D;
    }

    float gamma = DefaultGamma;

    /// <summary>The game's brightness setting; clamped to 0.5–2.0 as the original clamps it.</summary>
    public float Gamma
    {
        get => gamma;
        set => gamma = Math.Clamp(value, MinGamma, MaxGamma);
    }

    public Presenter(Gpu gpu)
    {
        this.gpu = gpu;
        sampler = gpu.CreateSampler(repeat: false, mipmaps: false);
        var vs = gpu.LoadShader("Present", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 0);
        var fs = gpu.LoadShader("Present", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: Gpu.FragmentSamplers, uniformBuffers: 1);
        var color = new SDL_GPUColorTargetDescription { format = gpu.ColorFormat };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState { fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL, cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo { color_target_descriptions = &color, num_color_targets = 1 },
        };
        pipeline = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        SDL_ReleaseGPUShader(gpu.Device, vs);
        SDL_ReleaseGPUShader(gpu.Device, fs);
        if (pipeline == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(Present)");
    }

    SDL_GPUGraphicsPipeline* Pipeline(string shader, bool additive = false)
    {
        var vs = gpu.LoadShader(shader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 0);
        var fs = gpu.LoadShader(shader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: Gpu.FragmentSamplers, uniformBuffers: 1);
        var color = new SDL_GPUColorTargetDescription { format = gpu.ColorFormat };
        if (additive)
            color.blend_state = new SDL_GPUColorTargetBlendState
            {
                enable_blend = true, color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD, alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
                src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE, dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
                src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE, dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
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
        if (made == null) throw new SdlException($"SDL_CreateGPUGraphicsPipeline({shader})");
        return made;
    }

    /// <summary>
    /// The frame to present: the scene as drawn, or, with bloom asked (<see cref="Bloom"/>), the scene with its glow added, then with
    /// FXAA asked (<see cref="Fxaa"/>) that smoothed into a target of its size (Vitomir's own).
    /// </summary>
    SDL_GPUTexture* Source(SDL_GPUCommandBuffer* cmd)
    {
        if (scene == null) return scene;
        var source = Bloom > 0f ? Bloomed(cmd, scene) : scene;
        return Fxaa ? Smoothed(cmd, source) : source;
    }

    /// <summary>A full-screen pass of <paramref name="pipeline"/> into <paramref name="into"/> reading <paramref name="from"/> (and <paramref name="second"/>, if any), with its parameters.</summary>
    void PostPass(SDL_GPUCommandBuffer* cmd, SDL_GPUGraphicsPipeline* pipeline, SDL_GPUTexture* into, SDL_GPUTexture* from, PostParams p0, PostParams p1,
                  bool load = false, SDL_GPUTexture* second = null)
    {
        var color = new SDL_GPUColorTargetInfo
        {
            texture = into, load_op = load ? SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD : SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, &color, 1, null);
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        var both = stackalloc SDL_GPUTextureSamplerBinding[Gpu.FragmentSamplers];
        both[0] = new SDL_GPUTextureSamplerBinding { texture = from, sampler = sampler };
        both[1] = new SDL_GPUTextureSamplerBinding { texture = second != null ? second : from, sampler = sampler };
        SDL_BindGPUFragmentSamplers(pass, 0, both, Gpu.FragmentSamplers);
        var prm = stackalloc PostParams[2];
        (prm[0], prm[1]) = (p0, p1);
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)prm, (uint)(2 * sizeof(PostParams)));
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL_EndGPURenderPass(pass);
    }

    /// <summary>
    /// <paramref name="source"/> with its bright parts' glow added (the bloom row's; Vitomir's own): halved down a short chain from the bright
    /// parts, brought back up a tent at a time, and added at <see cref="Bloom"/>'s strength into a target of its size.
    /// </summary>
    SDL_GPUTexture* Bloomed(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* source)
    {
        bloomPipeline = bloomPipeline != null ? bloomPipeline : Pipeline("ClassicBloom");
        bloomAddPipeline = bloomAddPipeline != null ? bloomAddPipeline : Pipeline("ClassicBloom", additive: true);
        // The chain: up to five halvings, none smaller than 8 pixels across.
        int levels = 0;
        for (int w = width / 2, h = height / 2; levels < 5 && w >= 8 && h >= 8; w /= 2, h /= 2) levels++;
        if (levels == 0) return source;
        if (bloomLevels.Count != levels || bloomLevels[0].Width != width / 2 || bloomLevels[0].Height != height / 2)
        {
            foreach (var (t, _, _) in bloomLevels) SDL_ReleaseGPUTexture(gpu.Device, (SDL_GPUTexture*)t);
            bloomLevels.Clear();
            for (int i = 0, w = width / 2, h = height / 2; i < levels; i++, w /= 2, h /= 2)
                bloomLevels.Add(((nint)gpu.CreateTarget(w, h, gpu.ColorFormat,
                    SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER), w, h));
        }
        if (bloomed == null || bloomedWidth != width || bloomedHeight != height)
        {
            if (bloomed != null) SDL_ReleaseGPUTexture(gpu.Device, bloomed);
            bloomed = gpu.CreateTarget(width, height, gpu.ColorFormat,
                SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
            (bloomedWidth, bloomedHeight) = (width, height);
        }
        var threshold = new PostParams { A = BloomThreshold, B = BloomKnee };
        int fromW = width, fromH = height;
        var from = source;
        for (int i = 0; i < levels; i++)
        {
            var (t, w, h) = bloomLevels[i];
            PostPass(cmd, bloomPipeline, (SDL_GPUTexture*)t, from, new PostParams { A = 1f / fromW, B = 1f / fromH, C = i == 0 ? 0 : 1 }, threshold);
            from = (SDL_GPUTexture*)t;
            (fromW, fromH) = (w, h);
        }
        for (int i = levels - 1; i > 0; i--)
        {
            var (t, w, h) = bloomLevels[i];
            PostPass(cmd, bloomAddPipeline, (SDL_GPUTexture*)bloomLevels[i - 1].Texture, (SDL_GPUTexture*)t, new PostParams { A = 1f / w, B = 1f / h, C = 2 }, threshold, load: true);
        }
        PostPass(cmd, bloomPipeline, bloomed, source, new PostParams { A = 1f / width, B = 1f / height, C = 3, D = Bloom * BloomAtFull }, threshold,
                 second: (SDL_GPUTexture*)bloomLevels[0].Texture);
        return bloomed;
    }

    /// <summary><paramref name="source"/> smoothed by FXAA into a target of its size (the anti-aliasing row's; Vitomir's own).</summary>
    SDL_GPUTexture* Smoothed(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* source)
    {
        if (smoothed == null || smoothedWidth != width || smoothedHeight != height)
        {
            if (smoothed != null) SDL_ReleaseGPUTexture(gpu.Device, smoothed);
            smoothed = gpu.CreateTarget(width, height, gpu.ColorFormat,
                SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
            (smoothedWidth, smoothedHeight) = (width, height);
        }
        fxaaPipeline = fxaaPipeline != null ? fxaaPipeline : Pipeline("ClassicFxaa");
        var color = new SDL_GPUColorTargetInfo
        {
            texture = smoothed, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, &color, 1, null);
        SDL_BindGPUGraphicsPipeline(pass, fxaaPipeline);
        Gpu.BindFragmentSampler(pass, new SDL_GPUTextureSamplerBinding { texture = source, sampler = sampler });
        var prm = new PostParams { A = 1f / width, B = 1f / height };
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&prm), (uint)sizeof(PostParams));
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL_EndGPURenderPass(pass);
        return smoothed;
    }

    /// <summary>The brightness curve's pipeline and its parameters for <paramref name="source"/>: the sharpening one when asked (<see cref="Sharpen"/>).</summary>
    void BindCurve(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, SDL_GPUTexture* source)
    {
        float sharpen = Sharpen;
        if (sharpen > 0f)
        {
            sharpenPipeline = sharpenPipeline != null ? sharpenPipeline : Pipeline("ClassicSharpen");
            SDL_BindGPUGraphicsPipeline(pass, sharpenPipeline);
            Gpu.BindFragmentSampler(pass, new SDL_GPUTextureSamplerBinding { texture = source, sampler = sampler });
            var post = new PostParams { A = 1f / gamma, B = sharpen, C = 1f / Math.Max(width, 1), D = 1f / Math.Max(height, 1) };
            SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&post), (uint)sizeof(PostParams));
            return;
        }
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        Gpu.BindFragmentSampler(pass, new SDL_GPUTextureSamplerBinding { texture = source, sampler = sampler });
        var prm = new PresentParams { InverseGamma = 1f / gamma };
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&prm), (uint)sizeof(PresentParams));
    }

    /// <summary>The off-screen target to draw the frame into, created or resized as needed.</summary>
    public SDL_GPUTexture* SceneTarget(int w, int h)
    {
        if (scene != null && width == w && height == h) return scene;
        if (scene != null) SDL_ReleaseGPUTexture(gpu.Device, scene);
        scene = gpu.CreateTarget(w, h, gpu.ColorFormat,
            SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
        width = w; height = h;
        return scene;
    }

    /// <summary>
    /// 1.1's present (the Classic look's): the off-screen frame copied onto the whole of <paramref name="target"/> through the brightness curve,
    /// stretched to it if their sizes differ, with no bars and no viewport of its own: the old renderer's draw as it was,
    /// so its pictures stay byte for byte. <see cref="Present(SDL_GPUCommandBuffer*, SDL_GPUTexture*, int, int)"/> is the
    /// platform's (fitted, with bars).
    /// </summary>
    public void Present(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target)
    {
        var source = Source(cmd);   // the scene, or with FXAA asked the scene smoothed (ours)
        var color = new SDL_GPUColorTargetInfo
        {
            texture = target, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, &color, 1, null);
        BindCurve(cmd, pass, source);
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL_EndGPURenderPass(pass);
    }

    /// <summary>
    /// Returns where a picture of <paramref name="pictureWidth"/> × <paramref name="pictureHeight"/> lands on a window of
    /// <paramref name="windowWidth"/> × <paramref name="windowHeight"/> (Vitomir's own): as large as fits, its shape
    /// kept, centered; the rest is black bars. A picture the window's own size fills it.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Fit(int pictureWidth, int pictureHeight, int windowWidth, int windowHeight)
    {
        if (pictureWidth <= 0 || pictureHeight <= 0 || windowWidth <= 0 || windowHeight <= 0) return (0, 0, Math.Max(windowWidth, 0), Math.Max(windowHeight, 0));
        if (pictureWidth == windowWidth && pictureHeight == windowHeight) return (0, 0, windowWidth, windowHeight);
        double scale = Math.Min((double)windowWidth / pictureWidth, (double)windowHeight / pictureHeight);
        int w = Math.Min(windowWidth, (int)Math.Round(pictureWidth * scale)), h = Math.Min(windowHeight, (int)Math.Round(pictureHeight * scale));
        return ((windowWidth - w) / 2, (windowHeight - h) / 2, w, h);
    }

    /// <summary>
    /// Copies the off-screen frame onto <paramref name="target"/> (<paramref name="targetWidth"/> ×
    /// <paramref name="targetHeight"/>), applying the brightness curve: scaled to fit and centered, black
    /// around it (<see cref="Fit"/>), filtered linearly when its size changes.
    /// </summary>
    public void Present(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target, int targetWidth, int targetHeight)
    {
        var place = Fit(width, height, targetWidth, targetHeight);
        bool whole = place == (0, 0, targetWidth, targetHeight);
        var color = new SDL_GPUColorTargetInfo
        {
            texture = target, load_op = whole ? SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE : SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 1 }, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var source = Source(cmd);   // the scene, or with FXAA asked the scene smoothed (ours)
        var pass = SDL_BeginGPURenderPass(cmd, &color, 1, null);
        var port = new SDL_GPUViewport { x = place.X, y = place.Y, w = place.Width, h = place.Height, min_depth = 0, max_depth = 1 };
        SDL_SetGPUViewport(pass, &port);
        BindCurve(cmd, pass, source);
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL_EndGPURenderPass(pass);
    }

    /// <summary>The off-screen frame's size (the picture's).</summary>
    public (int Width, int Height) SceneSize => (width, height);

    public void Dispose()
    {
        if (scene != null) SDL_ReleaseGPUTexture(gpu.Device, scene);
        if (smoothed != null) SDL_ReleaseGPUTexture(gpu.Device, smoothed);
        if (fxaaPipeline != null) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, fxaaPipeline);
        if (sharpenPipeline != null) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, sharpenPipeline);
        if (bloomPipeline != null) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, bloomPipeline);
        if (bloomAddPipeline != null) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, bloomAddPipeline);
        foreach (var (t, _, _) in bloomLevels) SDL_ReleaseGPUTexture(gpu.Device, (SDL_GPUTexture*)t);
        bloomLevels.Clear();
        if (bloomed != null) SDL_ReleaseGPUTexture(gpu.Device, bloomed);
        SDL_ReleaseGPUSampler(gpu.Device, sampler);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, pipeline);
    }
}
