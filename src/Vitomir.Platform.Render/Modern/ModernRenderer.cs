// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernRenderer.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// The modern path's world renderer (Vitomir's own). It draws
/// a <see cref="ModernScene"/> from a <see cref="FreeCamera"/>:
/// <list type="number">
/// <item>the scene's lights sorted into clusters on the CPU and uploaded (<see cref="ModernLights"/>);</item>
/// <item>the sun's shadow maps: up to four cascades, each a quarter of one depth atlas;</item>
/// <item>a prepass of depth and normals for every opaque and cut-out surface;</item>
/// <item>at half resolution, ambient occlusion (ModernAo.hlsl) and the sun's shafts through the haze
/// (ModernVolume.hlsl), each smoothed by a depth-aware blur;</item>
/// <item>the surfaces into a linear HDR target with reversed, infinite depth (there is no far clip),
/// physically based (ModernPbr.hlsl), each pixel shaded once (the depth must equal the prepass's), then
/// the sky where nothing was drawn, then blended surfaces back to front — glass that transmits in two
/// draws, what is behind it multiplied by what it lets through and then its own light added
/// (ModernTransmission.hlsli) — all through the same height fog and the shafts' in-scatter;</item>
/// <item>bloom (a chain of halvings and back) and the sun's visibility for the lens flare;</item>
/// <item>tone mapping: bloom and flare, exposure, ACES or AgX, sRGB encoding, a grade;</item>
/// <item>FXAA into the target.</item>
/// </list>
/// Each draw is culled by its bounding box against the camera's frustum, and each shadow cascade's
/// casters against the cascade's. Nothing of 1.1's is involved: 1.1's levels keep drawing through <see cref="WorldRenderer"/>.
/// </summary>
internal sealed unsafe partial class ModernRenderer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct FrameUniforms
    {
        public Vector4 CameraPos, CameraForward, CameraRight, CameraUp, SunDir, SunColor, SkyZenith, SkyHorizon, Ground, SkyGlow, SkyGlowDir,
                       Fog, FogColour, FogSun, Splits, ShadowParams, CascadeTexel, ShadowSoft, Screen, Options, Cluster, ClusterDepth;
        public fixed float ShSky[36];
        public fixed float ShBounce[36];
        public Matrix4x4 ViewProj, InvViewProj, Cascade0, Cascade1, Cascade2, Cascade3;
        public Vector4 CloudShape, CloudMotion, CloudLight;   // the cumulus (ModernClouds)
        public Vector4 Atmo;   // the physically based sky (ModernAtmosphere; ours)
        public Vector4 ProbeOrigin, ProbeGrid, ProbeDims;   // the light probes (ModernProbes; ours)
        public fixed float ProbeRooms[12 * ModernProbeRoom.Most];  // the rooms in them (ModernProbeRoom; ours): origin and cosine each, then size and sine each, then the roof each
        public Vector4 Weather;        // ours: x how wet the town is, y how full the hollows stand (ModernSettings.Wetness, Puddles)
        public Vector4 LightSoft;      // ours: x the lights' soft shadows' comparisons (0: hard), y a light's radius (units)
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MaterialUniforms
    {
        public Vector4 BaseColorFactor, MrFactors, Emissive, TexSets, Flags;
        public Vector4 Relief, Leaf;   // ours: parallax, foliage, the large-scale variation (ModernPbr.hlsl)
        public Vector4 Tiling;         // ours: hex tiling (ModernHex.hlsli)
        public Vector4 Transmit;       // glass (ModernMaterial.hlsli, ModernTransmission.hlsli)
        public Vector4 Through;        // wax and thin cloth (KHR_materials_diffuse_transmission; ModernPbr.hlsl): rgb its colour, w its factor
        public Vector4 Detail;         // ours: the detail map's layer (−1: none), tiles per tile, strength, coordinate set
        public Vector4 DetailFade;     // ours: where it fades, engine units from the eye: x whole nearer, y gone past
        public Vector4 Tint;           // ours: x what the vertex colour is multiplied by before it tints (1 as glTF; 0 read as 1); y z w a blended stuff's (GltfLayers)
        public Vector4 Wet;            // ours: x the porosity (−1: from the roughness and metal), y how damp always, z 1 = holds water, w 1 = takes the weather
        public Vector4 Joints0, Joints1, Joints2, Joints3;   // ours: a coursed stuff's own joints (ModernCourses.hlsli; 2 past the last)
        public Vector4 Impostor;       // ours: x a far tree's frames per side (ModernImpostor.hlsli; 0: not one)
    }

    /// <summary>The surfaces' and shadows' vertex constants: the view-projection and, Vitomir's own, the foliage's sway (ModernFoliage.hlsli).</summary>
    [StructLayout(LayoutKind.Sequential)]
    struct VertexUniforms
    {
        public Matrix4x4 ViewProj;
        public Vector4 Sway;
        public Vector4 Clear;          // ours: the shadow cube's light (xyz) and the room round it nothing casts in (w, units; 0 none);
                                       // for the surfaces' stage, the eye a far tree's square turns to (ModernImpostor.hlsli)
        public Matrix4x4 Move;         // ours: a level's moving part's pose now (the identity for all else; Mover)
        public Matrix4x4 MoveNormal;   // ours: its normals' matrix
        public Vector4 MoveUv;         // ours: xy what its first texture coordinates are multiplied by (1, 1 but for a stretched part's)
    }

    /// <summary>
    /// The shadows' fragment constants (ModernShadow.hlsl's Material): the cut-out, and, ours, a light's cube's clearance's plane
    /// (<see cref="NoClearPlane"/> for all else), the plane the fragment's own constant beside the cut-out it is tested with.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    struct ShadowFragmentUniforms
    {
        public Vector4 Params;
        public Vector4 ClearPlane;
    }

    /// <summary>Pushes a shadow caster's fragment constants (<see cref="ShadowFragmentUniforms"/>).</summary>
    static void PushShadowFragment(SDL_GPUCommandBuffer* cmd, Vector4 parameters, Vector4 clearPlane)
    {
        var u = new ShadowFragmentUniforms { Params = parameters, ClearPlane = clearPlane };
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&u), (uint)sizeof(ShadowFragmentUniforms));
    }

    /// <summary>The prepass's constants: the cut-out and, Vitomir's own, the roughness that marks surfaces for screen-space reflections.</summary>
    [StructLayout(LayoutKind.Sequential)]
    struct CutUniforms
    {
        public Vector4 Cut, Rough;
        public Vector4 Tiling;   // ours: the roughness read through hex tiling's cells
        public Vector4 Wet;      // ours: how wet the surface may be, and whether water may stand on it (the screen's reflections' mark)
        public Vector4 Joints0, Joints1, Joints2, Joints3;   // ours: as the surfaces'
        public Vector4 Impostor;   // ours: x as the surfaces'; y the distance (engine units) a deco card is gone at (0: never)
        public Vector4 Eye;        // ours: xyz the eye, for that distance (the vertex stage's constants are not the pixels')
    }

    /// <summary>The surface shader's sampler slots (ModernPbr.hlsl): the material's five maps, the shadows, occlusion, shafts, the lights' cubes, glass's transmission map, the height map, the atmosphere's three tables, the light probes and the screen's reflections.</summary>
    const int SurfaceSamplers = 16;
    /// <summary>Glass's first draw's sampler slots (ModernGlassFilter.hlsl): the base color, the metal-roughness map, the transmission map and a spare.</summary>
    const int GlassFilterSamplers = 4;

    /// <summary>How a surface pipeline blends into the picture.</summary>
    enum SurfaceBlend
    {
        /// <summary>Not at all: opaque and cut-out surfaces, shaded where the prepass left their depth.</summary>
        None,
        /// <summary>By the surface's alpha, over what is behind.</summary>
        Alpha,
        /// <summary>Glass's first draw: the picture multiplied by the shader's color.</summary>
        Filter,
        /// <summary>Glass's second draw: the shader's color added.</summary>
        Add,
    }

    /// <summary>The surface shader's mode (ModernMaterial.hlsli's <c>Flags.z</c>): opaque, blended by its alpha, or glass's own light.</summary>
    enum SurfaceMode { Opaque = 0, Blended = 1, GlassLight = 2 }

    /// <summary>The eye this frame's surfaces are drawn from (ours): a far tree's square turns to it (ModernImpostor.hlsli).</summary>
    Vector4 surfaceEye;

    /// <summary>The surfaces' vertex constants: the eye where the shadows' stage has its cube's light.</summary>
    void PushSurfaceVertex(SDL_GPUCommandBuffer* cmd, Matrix4x4 viewProj, Vector4 sway) => PushVertex(cmd, viewProj, sway, surfaceEye);

    void PushVertex(SDL_GPUCommandBuffer* cmd, Matrix4x4 viewProj, Vector4 sway, Vector4 clear = default)
    {
        var u = new VertexUniforms { ViewProj = viewProj, Sway = sway, Clear = clear, Move = Matrix4x4.Identity, MoveNormal = Matrix4x4.Identity, MoveUv = NoUvScale };
        vertexNow = u;
        moverNow = 0;
        SDL_PushGPUVertexUniformData(cmd, 0, (nint)(&u), (uint)sizeof(VertexUniforms));
    }

    static readonly Vector4 NoUvScale = new(1f, 1f, 0f, 0f);

    /// <summary>The vertex constants last pushed, and the moving part whose pose they carry with how its texture is tiled (0: none; ours).</summary>
    VertexUniforms vertexNow;
    int moverNow;

    /// <summary>
    /// Before a scene's draw (Vitomir's own): the pose of the level's moving part it is (<see cref="ModernScene.Draw.Mover"/>), pushed
    /// with the constants last pushed when it is not the one they carry; a part at rest, and every other draw, the identity. A stretched
    /// part's first texture coordinates along its length (<paramref name="uvAlong"/>: 1 its U, 2 its V; 0 neither) are multiplied by
    /// how far it is stretched, so a rope's texture is tiled along it rather than drawn out.
    /// </summary>
    void Mover(SDL_GPUCommandBuffer* cmd, ModernScene scene, int mover, int uvAlong)
    {
        if (mover != 0 && !scene.MoverAway(mover)) mover = 0;
        float stretch = mover != 0 && uvAlong != 0 ? scene.MoverStretch(mover) : 1f;
        if (stretch == 1f) uvAlong = 0;
        int key = mover * 4 + uvAlong;
        if (key == moverNow) return;
        moverNow = key;
        var u = vertexNow with
        {
            Move = scene.MoverPose(mover), MoveNormal = scene.MoverNormal(mover),
            MoveUv = new Vector4(uvAlong == 1 ? stretch : 1f, uvAlong == 2 ? stretch : 1f, 0f, 0f),
        };
        vertexNow = u;
        SDL_PushGPUVertexUniformData(cmd, 0, (nint)(&u), (uint)sizeof(VertexUniforms));
    }

    readonly Gpu gpu;
    readonly SDL_GPUTextureFormat outputFormat, shadowFormat;
    readonly SDL_GPUGraphicsPipeline*[] surface = new SDL_GPUGraphicsPipeline*[4];   // [blend * 2 + doubleSided]
    readonly SDL_GPUGraphicsPipeline*[] glassFilter = new SDL_GPUGraphicsPipeline*[2], glassLight = new SDL_GPUGraphicsPipeline*[2];   // [doubleSided]
    readonly SDL_GPUGraphicsPipeline*[] prepass = new SDL_GPUGraphicsPipeline*[2];   // [doubleSided]
    readonly SDL_GPUGraphicsPipeline* shadowPipeline, shadowPipelineCulled, skyPipeline, tonemapPipeline, fxaaPipeline;
    // The lights' cubes' casters (ours): ModernShadow.hlsl clipped at the cube's near plane, as a perspective view must be (the
    // sun's and the height map's views are square on and clamp what lies before them instead).
    readonly SDL_GPUGraphicsPipeline* pointShadowPipeline;
    // The sun's solid casters (ModernShadowOpaque.hlsl): depth with no fragment work, so the GPU writes it at its depth-only rate.
    readonly SDL_GPUGraphicsPipeline* shadowSolid, shadowSolidCulled;
    readonly SDL_GPUGraphicsPipeline* depthRestore;   // a viewport of a depth target copied from another's (ours; ModernDepthRestore.hlsl)
    readonly SDL_GPUSampler* shadowSampler, postSampler, pointSampler;
    readonly bool depthSampled;
    SDL_GPUTexture* hdr, depth, ldr, normals, shadowAtlas;
    SDL_GPUTexture* shadowAtlasBefore;   // the frame before's sun atlas, while far cascades are kept (FarCascadeEvery over 1)
    int width, height, atlasSize, atlasMade;
    float groundZ;   // the haze's base, which the clouds stand over (the flare's look through them)

    public ModernSettings Settings { get; }

    /// <summary>How many of the scene's draws the last frame's view found inside its frustum (the rest were culled).</summary>
    public int LastDrawn { get; private set; }
    /// <summary>How many point and spot lights the last frame shaded.</summary>
    public int LastLights { get; private set; }
    /// <summary>
    /// The last frame's depth (reversed: nearer is larger; the size it was drawn at), kept after the frame, for what
    /// is drawn into the finished picture in the world (Vitomir's own, the reach highlight). Null before the first frame.
    /// </summary>
    internal SDL_GPUTexture* SceneDepth => depth;
    const SDL_GPUTextureFormat HdrFormat = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT;
    const SDL_GPUTextureFormat LdrFormat = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM;
    const SDL_GPUTextureFormat NormalFormat = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM;
    /// <summary>Where the shadow cascades start (units): the renderer's own near plane, kept whatever a view's, so the shadows do not change with it.</summary>
    const float CascadeNear = FreeCamera.DefaultNear;

    /// <param name="outputFormat">The format of the targets <see cref="Render"/> draws into: the swapchain's, or RGBA8 headless.</param>
    public ModernRenderer(Gpu gpu, ModernSettings settings, SDL_GPUTextureFormat outputFormat)
    {
        this.gpu = gpu;
        this.outputFormat = outputFormat;
        Settings = settings;
        ModernCloudNoise.Prepare();   // the clouds' noise, built while the level loads (ours)
        shadowFormat = ModernDevice.ShadowDepthFormat(gpu);
        shadowSampler = ModernDevice.CreateShadowSampler(gpu);
        postSampler = gpu.CreateSampler(repeat: false, mipmaps: false);
        pointSampler = ModernDevice.CreatePointSampler(gpu);
        depthSampled = ModernDevice.CanSampleDepth(gpu, gpu.DepthFormat);

        var vs = ModernDevice.LoadShader(gpu, "ModernPbr", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 1);
        var fs = ModernDevice.LoadShader(gpu, "ModernPbr", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, SurfaceSamplers, 2, 3);
        for (int blend = 0; blend < 2; blend++)
            for (int two = 0; two < 2; two++)
                surface[blend * 2 + two] = SurfacePipeline(vs, fs, blend == 1 ? SurfaceBlend.Alpha : SurfaceBlend.None, two == 1);
        // Glass's two draws (ModernTransmission.hlsli): the filter's own fragment shader, then the surfaces' adding.
        var gfs = ModernDevice.LoadShader(gpu, "ModernGlassFilter", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, GlassFilterSamplers, 2);
        for (int two = 0; two < 2; two++)
        {
            glassFilter[two] = SurfacePipeline(vs, gfs, SurfaceBlend.Filter, two == 1);
            glassLight[two] = SurfacePipeline(vs, fs, SurfaceBlend.Add, two == 1);
        }
        SDL_ReleaseGPUShader(gpu.Device, gfs);
        // The prepass shares the shading pass's vertex shader, so their depths are bit for bit the same.
        var pfs = ModernDevice.LoadShader(gpu, "ModernPrepass", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 2, 1);
        for (int two = 0; two < 2; two++) prepass[two] = PrepassPipeline(vs, pfs, two == 1);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs); SDL_ReleaseGPUShader(gpu.Device, pfs);

        vs = ModernDevice.LoadShader(gpu, "ModernShadow", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 1);
        fs = ModernDevice.LoadShader(gpu, "ModernShadow", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 2, 1);
        shadowPipeline = ShadowPipeline(vs, fs, cull: false);
        shadowPipelineCulled = ShadowPipeline(vs, fs, cull: true);
        pointShadowPipeline = ShadowPipeline(vs, fs, cull: false, depthClip: true);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs);
        vs = ModernDevice.LoadShader(gpu, "ModernShadowOpaque", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 1);
        fs = ModernDevice.LoadShader(gpu, "ModernShadowOpaque", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 0, 0);
        shadowSolid = ShadowPipeline(vs, fs, cull: false);
        shadowSolidCulled = ShadowPipeline(vs, fs, cull: true);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs);
        vs = ModernDevice.LoadShader(gpu, "ModernDepthRestore", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 0);
        fs = ModernDevice.LoadShader(gpu, "ModernDepthRestore", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, Gpu.FragmentSamplers, 0);
        depthRestore = DepthRestorePipeline(vs, fs);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs);

        vs = ModernDevice.LoadShader(gpu, "ModernSky", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 1);
        fs = ModernDevice.LoadShader(gpu, "ModernSky", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 8, 1);
        skyPipeline = FullScreen(vs, fs, HdrFormat, depthTest: true);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs);

        vs = ModernDevice.LoadShader(gpu, "ModernTonemap", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 0);
        fs = ModernDevice.LoadShader(gpu, "ModernTonemap", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 4, 1);
        tonemapPipeline = FullScreen(vs, fs, LdrFormat, depthTest: false);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs);

        vs = ModernDevice.LoadShader(gpu, "ModernFxaa", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 0);
        fs = ModernDevice.LoadShader(gpu, "ModernFxaa", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 2, 1);
        fxaaPipeline = FullScreen(vs, fs, outputFormat, depthTest: false);
        SDL_ReleaseGPUShader(gpu.Device, vs); SDL_ReleaseGPUShader(gpu.Device, fs);

        CreatePostPipelines();
    }

    // ----- pipelines -----

    static SDL_GPUVertexInputState VertexInput(SDL_GPUVertexBufferDescription* desc, SDL_GPUVertexAttribute* attrs)
    {
        *desc = new SDL_GPUVertexBufferDescription { slot = 0, pitch = (uint)sizeof(ModernVertex), input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX };
        attrs[0] = new SDL_GPUVertexAttribute { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, offset = 0 };
        attrs[1] = new SDL_GPUVertexAttribute { location = 1, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, offset = 12 };
        attrs[2] = new SDL_GPUVertexAttribute { location = 2, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4, offset = 24 };
        attrs[3] = new SDL_GPUVertexAttribute { location = 3, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = 40 };
        attrs[4] = new SDL_GPUVertexAttribute { location = 4, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = 48 };
        attrs[5] = new SDL_GPUVertexAttribute { location = 5, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM, offset = 56 };
        return new SDL_GPUVertexInputState { vertex_buffer_descriptions = desc, num_vertex_buffers = 1, vertex_attributes = attrs, num_vertex_attributes = 6 };
    }

    static SDL_GPURasterizerState Rasterizer(bool doubleSided) => new()
    {
        fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL,
        cull_mode = doubleSided ? SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE : SDL_GPUCullMode.SDL_GPU_CULLMODE_BACK,
        front_face = SDL_GPUFrontFace.SDL_GPU_FRONTFACE_COUNTER_CLOCKWISE,
    };

    SDL_GPUGraphicsPipeline* SurfacePipeline(SDL_GPUShader* vs, SDL_GPUShader* fs, SurfaceBlend blendMode, bool doubleSided)
    {
        var desc = stackalloc SDL_GPUVertexBufferDescription[1];
        var attrs = stackalloc SDL_GPUVertexAttribute[6];
        var b = new SDL_GPUColorTargetBlendState();
        bool blend = blendMode != SurfaceBlend.None;
        if (blend)
        {
            b.enable_blend = true;
            b.color_blend_op = b.alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
            b.src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_SRC_ALPHA;
            b.dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA;
            b.src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
            b.dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA;
        }
        if (blendMode is SurfaceBlend.Filter or SurfaceBlend.Add)
        {
            // Glass (ModernTransmission.hlsli): the target times the color, then plus the color; its alpha kept.
            b.src_color_blendfactor = blendMode == SurfaceBlend.Filter ? SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ZERO : SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
            b.dst_color_blendfactor = blendMode == SurfaceBlend.Filter ? SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_SRC_COLOR : SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
            b.src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ZERO;
            b.dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
        }
        var color = new SDL_GPUColorTargetDescription { format = HdrFormat, blend_state = b };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            vertex_input_state = VertexInput(desc, attrs),
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = Rasterizer(doubleSided),
            // Opaque surfaces shade only where the prepass left their own depth; blended ones test against
            // it (reversed depth: nearer is larger) and write none.
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                compare_op = blend ? SDL_GPUCompareOp.SDL_GPU_COMPAREOP_GREATER_OR_EQUAL : SDL_GPUCompareOp.SDL_GPU_COMPAREOP_EQUAL,
                enable_depth_test = true, enable_depth_write = false,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = &color, num_color_targets = 1, depth_stencil_format = gpu.DepthFormat, has_depth_stencil_target = true,
            },
        };
        var p = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        if (p == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(ModernPbr)");
        return p;
    }

    SDL_GPUGraphicsPipeline* PrepassPipeline(SDL_GPUShader* vs, SDL_GPUShader* fs, bool doubleSided)
    {
        var desc = stackalloc SDL_GPUVertexBufferDescription[1];
        var attrs = stackalloc SDL_GPUVertexAttribute[6];
        var color = new SDL_GPUColorTargetDescription { format = NormalFormat };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            vertex_input_state = VertexInput(desc, attrs),
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = Rasterizer(doubleSided),
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_GREATER_OR_EQUAL, enable_depth_test = true, enable_depth_write = true,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = &color, num_color_targets = 1, depth_stencil_format = gpu.DepthFormat, has_depth_stencil_target = true,
            },
        };
        var p = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        if (p == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(ModernPrepass)");
        return p;
    }

    /// <summary>A viewport of the shadow atlas written with the depths of another atlas at the same pixels, whatever was there (ours; ModernDepthRestore.hlsl).</summary>
    SDL_GPUGraphicsPipeline* DepthRestorePipeline(SDL_GPUShader* vs, SDL_GPUShader* fs)
    {
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState
            {
                fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL, cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE,
                front_face = SDL_GPUFrontFace.SDL_GPU_FRONTFACE_COUNTER_CLOCKWISE,
            },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_ALWAYS, enable_depth_test = true, enable_depth_write = true,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo { num_color_targets = 0, depth_stencil_format = shadowFormat, has_depth_stencil_target = true },
        };
        var p = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        if (p == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(ModernDepthRestore)");
        return p;
    }

    /// <summary>
    /// A shadow map's casters' pipeline. Depth clipped only for a light's cube (<paramref name="depthClip"/>, ours): the sun's views
    /// clamp a caster before their near plane to it, so a tower behind the camera still casts; in a cube's perspective view a caster
    /// reaching behind the light (a wall the light hangs on, its far side above and behind the face) must be clipped there: clamped,
    /// Direct3D 12 on an NVIDIA card drew no such wall into the face at all, and the light went through it.
    /// </summary>
    SDL_GPUGraphicsPipeline* ShadowPipeline(SDL_GPUShader* vs, SDL_GPUShader* fs, bool cull, bool depthClip = false)
    {
        var desc = stackalloc SDL_GPUVertexBufferDescription[1];
        var attrs = stackalloc SDL_GPUVertexAttribute[6];
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            vertex_input_state = VertexInput(desc, attrs),
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState
            {
                fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL,
                cull_mode = cull ? SDL_GPUCullMode.SDL_GPU_CULLMODE_BACK : SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE,
                front_face = SDL_GPUFrontFace.SDL_GPU_FRONTFACE_COUNTER_CLOCKWISE,
                // A slope-scaled bias for the surfaces the sun grazes; the receiver's normal offset does the rest.
                // No clamp: a clamp needs Vulkan's depthBiasClamp feature, which SDL does not turn on (the
                // validation layer's VUID-…-00754), and 0.01 of a cascade's depth was meters, never reached.
                enable_depth_bias = true, depth_bias_constant_factor = 1f, depth_bias_slope_factor = 1.5f, depth_bias_clamp = 0f,
                enable_depth_clip = depthClip,
            },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_LESS_OR_EQUAL, enable_depth_test = true, enable_depth_write = true,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo { num_color_targets = 0, depth_stencil_format = shadowFormat, has_depth_stencil_target = true },
        };
        var p = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        if (p == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(ModernShadow)");
        return p;
    }

    SDL_GPUGraphicsPipeline* FullScreen(SDL_GPUShader* vs, SDL_GPUShader* fs, SDL_GPUTextureFormat format, bool depthTest, bool additive = false)
    {
        var b = new SDL_GPUColorTargetBlendState();
        if (additive)
        {
            b.enable_blend = true;
            b.color_blend_op = b.alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
            b.src_color_blendfactor = b.dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
            b.src_alpha_blendfactor = b.dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
        }
        var color = new SDL_GPUColorTargetDescription { format = format, blend_state = b };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vs, fragment_shader = fs,
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState { fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL, cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                // The sky is at depth 0, the far end of reversed depth: it shows only where the clear value still stands.
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_GREATER_OR_EQUAL, enable_depth_test = depthTest, enable_depth_write = false,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = &color, num_color_targets = 1,
                depth_stencil_format = gpu.DepthFormat, has_depth_stencil_target = depthTest,
            },
        };
        var p = SDL_CreateGPUGraphicsPipeline(gpu.Device, &info);
        if (p == null) throw new SdlException("SDL_CreateGPUGraphicsPipeline(modern full screen)");
        return p;
    }

    // ----- targets -----

    void Targets(int w, int h)
    {
        if (hdr == null || w != width || h != height || Settings.AoFullResolution != aoFull)
        {
            Release(ref hdr); Release(ref depth); Release(ref ldr); Release(ref normals);
            var colourUse = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER;
            hdr = gpu.CreateTarget(w, h, HdrFormat, colourUse);
            ldr = gpu.CreateTarget(w, h, LdrFormat, colourUse);
            normals = gpu.CreateTarget(w, h, NormalFormat, colourUse);
            depth = gpu.CreateTarget(w, h, gpu.DepthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET
                                                          | (depthSampled ? SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER : 0));
            width = w; height = h;
            PostTargets(w, h);
        }
        int atlas = Settings.ShadowResolution * 2;   // four cascades' quarters, whether or not all are used
        var atlasUse = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER;
        if (shadowAtlas == null || atlas != atlasSize)
        {
            Release(ref shadowAtlas); Release(ref shadowAtlasBefore);
            shadowAtlas = gpu.CreateTarget(atlas, atlas, shadowFormat, atlasUse);
            atlasSize = atlas;
            atlasMade++;
        }
        // A second atlas only while far cascades are kept: the frame before's maps are copied from it (ours; FarCascadeEvery).
        bool keeping = Settings.FarCascadeEvery > 1 && Settings.Cascades > 2;
        if (keeping && shadowAtlasBefore == null) { shadowAtlasBefore = gpu.CreateTarget(atlas, atlas, shadowFormat, atlasUse); atlasMade++; }
        else if (!keeping && shadowAtlasBefore != null) { Release(ref shadowAtlasBefore); atlasMade++; }
    }

    void Release(ref SDL_GPUTexture* t)
    {
        if (t != null) SDL_ReleaseGPUTexture(gpu.Device, t);
        t = null;
    }

    // ----- the frame -----

    /// <summary>The camera's view-projection with reversed, infinite depth.</summary>
    public static Matrix4x4 ViewProjection(FreeCamera camera, float aspect) =>
        camera.View * ModernMath.ReversedInfinitePerspective(camera.VerticalFov, aspect, camera.Near);

    /// <summary>
    /// The view-projection shifted by (<paramref name="jx"/>, <paramref name="jy"/>) in normalized device
    /// units, for temporal anti-aliasing: every point moves by the same fraction of a pixel.
    /// </summary>
    public static Matrix4x4 Jittered(FreeCamera camera, float aspect, float jx, float jy)
    {
        var proj = ModernMath.ReversedInfinitePerspective(camera.VerticalFov, aspect, camera.Near);
        // clip.x += jx · clip.w, and clip.w is −z in view space (the projection's M34 is −1).
        proj.M31 = -jx; proj.M32 = -jy;
        return camera.View * proj;
    }

    /// <summary>The frame's draws in the passes' orders, in lists kept from frame to frame (Vitomir's own).</summary>
    readonly ModernDrawOrder order = new();

    /// <summary>Draws <paramref name="scene"/> from <paramref name="camera"/> into <paramref name="target"/>
    /// (<paramref name="w"/> × <paramref name="h"/>, in the output format) on <paramref name="cmd"/>.</summary>
    public void Render(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target, int w, int h, ModernScene scene, FreeCamera camera)
    {
        if (measureNext is { } report)
        {
            measureNext = null;
            MeasureStages(w, h, scene, camera, report);
        }
        RenderFrame(cmd, target, w, h, scene, camera, null);
    }

    /// <summary>
    /// The frame, its stages in order; with <paramref name="clock"/> each stage submitted alone and waited for (<see cref="MeasureStages"/>),
    /// so the command buffer the frame ends on is answered.
    /// </summary>
    SDL_GPUCommandBuffer* RenderFrame(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target, int w, int h, ModernScene scene, FreeCamera camera,
                                      StageClock? clock)
    {
        Targets(w, h);
        float aspect = (float)w / h;
        var light = ModernLight.From(Settings);
        var unjittered = ViewProjection(camera, aspect);
        var viewProj = unjittered;
        if (Settings.Taa)
        {
            taaFrame++;
            var j = (ModernMath.Halton(taaFrame % 8 + 1) - new Vector2(0.5f)) * 0.8f;
            viewProj = Jittered(camera, aspect, j.X * 2f / w, j.Y * 2f / h);
        }
        var planes = ModernMath.FrustumPlanes(unjittered);
        cameraPlanes = CameraClusters ? planes : null;
        (cameraKept, cameraAll) = (0, 0);
        LastCameraClusters = (0, 0);
        surfaceEye = new Vector4(camera.Position, 1f);
        // What the camera sees, sorted for the passes, in lists that are kept from frame to frame (Vitomir's own; ModernDrawOrder).
        order.See(scene.Draws, scene.Source, planes, camera.Position);
        var seen = order.Seen;
        LastDrawn = seen.Count;

        // 1. The lights, sorted into clusters and uploaded.
        LastLights = Settings.Lights ? UploadLights(cmd, scene, camera, aspect, w, h) : 0;
        var frame = FrameFor(scene, camera, aspect, light, viewProj, w, h, out var cascades, out int count);
        cmd = StageClock.Next(clock, "lights", cmd);

        // SDL's Direct3D 12 driver has one heap of 2,048 sampler descriptors for the frame and writes past its
        // end: a frame that would is not drawn, and the run stops with the reason (Vitomir's own;
        // ModernRenderer.Budget.cs). Never so on Vulkan.
        bool sun = Settings.Shadows && count > 0 && light.ToSun.Z > 0.01f && light.SunIntensity > 0f;
        if (!SamplersFit(scene, camera, seen, planes, cascades, sun ? count : 0))
        {
            // The picture is cleared, not left as it was: the overlay drawn over the frames before smeared there (Whacker007's
            // Direct3D 12 run of the East Gate, its status line written over itself frame after frame).
            var clear = new SDL_GPUColorTargetInfo
            {
                texture = target, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
                clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 1 },
            };
            SDL_EndGPURenderPass(SDL_BeginGPURenderPass(cmd, &clear, 1, null));
            return cmd;
        }

        // 2. The sun's shadow maps.
        if (!sun) CountCasters(0);
        if (sun)
            ShadowPass(cmd, scene, cascades, count);
        else frame.ShadowParams.W = 0;
        cmd = StageClock.Next(clock, "sun shadows", cmd);

        // The shadowed lights' cubes, drawn again only when the lights that cast shadows change (the scene is static).
        if (shadowed.Count > 0 && !PointShadowsCurrent(scene)) PointShadowPass(cmd, scene);
        cmd = StageClock.Next(clock, "light shadows", cmd);

        // The scene's detail maps, the first frame they are drawn (Vitomir's own; ModernScene.PrepareDetail).
        scene.PrepareDetail(Settings.DetailMaps);
        // The atmosphere's tables, when the sun or the eye's height has changed (Vitomir's own; ModernRenderer.Atmosphere.cs).
        UpdateAtmosphere(cmd, light, camera, frame.Fog.Z);
        // The light probes' light, when the sky has changed (Vitomir's own; ModernRenderer.Probes.cs).
        UpdateProbes(cmd, scene, light, ref frame);
        cmd = StageClock.Next(clock, "detail, air and probes", cmd);

        // 3. Depth and normals.
        Prepass(cmd, scene, seen, viewProj, planes);
        cmd = StageClock.Next(clock, "depth and normals", cmd);
        CloudPass(cmd, ref frame);   // the clouds at half resolution (ours, ModernRenderer.Clouds.cs)
        cmd = StageClock.Next(clock, "clouds", cmd);

        // 4. Ambient occlusion and the sun's shafts, at half resolution.
        bool ao = Settings.AmbientOcclusion && depthSampled;
        bool shafts = Settings.Volumetric && depthSampled && frame.Fog.X > 0f && light.ToSun.Z > 0f && light.SunIntensity > 0f;
        frame.Options.X = ao ? 1 : 0;
        frame.CameraPos.W = shafts ? 1 : 0;
        if (ao) AmbientOcclusionPass(cmd, frame, scene, camera);
        cmd = StageClock.Next(clock, "ambient occlusion", cmd);
        if (shafts) VolumePass(cmd, frame);
        cmd = StageClock.Next(clock, "sun shafts", cmd);

        // 5. The screen's reflections on smooth surfaces, traced into the previous frame's picture (Vitomir's own;
        // ModernRenderer.Ssr.cs); then the surfaces, which read them, the sky, the blended surfaces.
        if (SsrOn) SsrPass(cmd, ref frame); else ssrDrawn = false;
        cmd = StageClock.Next(clock, "reflections", cmd);
        MainPass(cmd, scene, camera, aspect, seen, viewProj, frame, planes);
        cmd = StageClock.Next(clock, "surfaces, sky and the seen-through", cmd);

        // The heat haze over what burns in view (Vitomir's own; ModernHaze.hlsl), bent into its own picture before the blend.
        var picture = HazePass(cmd, frame, scene, camera.Position, planes, hdr);
        cmd = StageClock.Next(clock, "heat haze", cmd);

        // 6. Temporal anti-aliasing: the frame blended into its history.
        if (Settings.Taa) picture = TemporalPass(cmd, frame, unjittered, picture);
        else taaHistoryValid = false;
        SsrKeep(picture, unjittered);
        cmd = StageClock.Next(clock, "temporal anti-aliasing", cmd);

        // 7–9. Bloom and the sun's visibility, tone mapping, FXAA.
        PostPasses(cmd, target, w, h, camera, aspect, light, picture);
        return cmd;
    }

    void BindScene(SDL_GPURenderPass* pass, ModernScene scene)
    {
        var vb = new SDL_GPUBufferBinding { buffer = scene.Vertices };
        var ib = new SDL_GPUBufferBinding { buffer = scene.Indices };
        SDL_BindGPUVertexBuffers(pass, 0, &vb, 1);
        SDL_BindGPUIndexBuffer(pass, &ib, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
    }

    void Prepass(SDL_GPUCommandBuffer* cmd, ModernScene scene, List<ModernScene.Draw> seen, Matrix4x4 viewProj, Vector4[] planes)
    {
        var colour = new SDL_GPUColorTargetInfo
        {
            texture = normals, clear_color = new SDL_FColor { r = 0.5f, g = 0.5f, b = 1, a = 1 },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var ds = new SDL_GPUDepthStencilTargetInfo
        {
            texture = depth, clear_depth = 0, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, stencil_store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, &colour, 1, &ds);
        if (scene.Vertices != null)
        {
            BindScene(pass, scene);
            var bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
            for (int side = 0; side < 2; side++)
            {
                var group = order.Opaque[side];
                if (group.Count == 0) continue;
                SDL_BindGPUGraphicsPipeline(pass, prepass[side]);
                int had = -1;   // the material the draw before set up (ours): the next of the same draws at once
                foreach (var d in group)
                {
                    if (d.Material == had)
                    {
                        Mover(cmd, scene, d.Mover, d.UvAlong);
                        DrawSeen(pass, scene, d, count: true);
                        continue;
                    }
                    had = d.Material;
                    var m = scene.Material(d.Material);
                    PushSurfaceVertex(cmd, viewProj, SwayFor(m));
                    bindings[0] = scene.Binding(m.BaseColorTexture, srgb: true);
                    bindings[1] = scene.Binding(m.MetallicRoughnessTexture, srgb: false);
                    SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
                    var (j0, j1, j2, j3) = JointsFor(m);
                    var p = new CutUniforms
                    {
                        Cut = new Vector4(m.AlphaMode == GltfAlphaMode.Mask ? m.AlphaCutoff : -1f, m.BaseColorFactor.W, m.BaseColorTexture.TexCoord, m.Foliage ? 1 : 0),
                        Rough = ReflectionMark(m),
                        Tiling = TilingFor(m),
                        Wet = WetMark(m, Settings),
                        Joints0 = j0, Joints1 = j1, Joints2 = j2, Joints3 = j3,
                        Impostor = new Vector4(m.ImpostorFrames, m.DrawWithin * ModernMath.UnitsPerMetre, 0f, 0f),   // y: small deco's distance (ours)
                        Eye = surfaceEye,
                    };
                    SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&p), (uint)sizeof(CutUniforms));
                    Mover(cmd, scene, d.Mover, d.UvAlong);
                    DrawSeen(pass, scene, d, count: true);
                }
            }
        }
        ExtraPrepass(cmd, pass, viewProj, planes);   // a cell level's characters (ours; ModernRenderer.Extra.cs)
        SDL_EndGPURenderPass(pass);
    }

    void MainPass(SDL_GPUCommandBuffer* cmd, ModernScene scene, FreeCamera camera, float aspect, List<ModernScene.Draw> seen,
                  Matrix4x4 viewProj, FrameUniforms frame, Vector4[] planes)
    {
        var cloudNoise = stackalloc SDL_GPUTextureSamplerBinding[2];
        CloudNoiseBindings(cmd, cloudNoise);   // before the pass begins: the first frame copies the noise up
        var colour = new SDL_GPUColorTargetInfo
        {
            texture = hdr, clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 1 },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var ds = new SDL_GPUDepthStencilTargetInfo
        {
            texture = depth, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, stencil_store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, &colour, 1, &ds);
        surfaceHad = -1;
        var shared = stackalloc SDL_GPUTextureSamplerBinding[8];
        shared[0] = new SDL_GPUTextureSamplerBinding { texture = shadowAtlas, sampler = shadowSampler };
        shared[1] = new SDL_GPUTextureSamplerBinding { texture = aoA, sampler = postSampler };
        shared[2] = new SDL_GPUTextureSamplerBinding { texture = volA, sampler = postSampler };
        shared[3] = new SDL_GPUTextureSamplerBinding { texture = pointShadowAtlas, sampler = shadowSampler };
        AtmosphereBindings(shared + 4);   // the sky's view, the aerial perspective's light and transmittance (ours)
        shared[7] = ProbeBinding(scene);  // the light probes (ours)
        var storage = stackalloc SDL_GPUBuffer*[3];
        storage[0] = lightBuffer; storage[1] = clusterBuffer; storage[2] = shadowMatrixBuffer;
        if (scene.Vertices != null)
        {
            BindScene(pass, scene);
            // Opaque and cut-out, grouped by pipeline and material.
            for (int side = 0; side < 2; side++)
            {
                var group = order.Opaque[side];
                if (group.Count == 0) continue;
                BindSurface(cmd, pass, surface[side], viewProj, frame, storage);
                foreach (var d in group) DrawSurface(cmd, pass, scene, d, shared, SurfaceMode.Opaque);
            }
        }
        surfaceHad = -1;   // the characters set their own
        ExtraSurfaces(cmd, pass, viewProj, frame, storage, shared, planes);   // a cell level's characters (ours)
        // The sky, where nothing was drawn.
        SDL_BindGPUGraphicsPipeline(pass, skyPipeline);
        var rotation = camera.RotationView * ModernMath.ReversedInfinitePerspective(camera.VerticalFov, aspect, camera.Near);
        Matrix4x4.Invert(rotation, out var inverse);
        SDL_PushGPUVertexUniformData(cmd, 0, (nint)(&inverse), (uint)sizeof(Matrix4x4));
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&frame), (uint)sizeof(FrameUniforms));
        var skyBindings = stackalloc SDL_GPUTextureSamplerBinding[8];
        skyBindings[0] = shared[2];
        skyBindings[1] = SkyClouds(shared[2]);
        skyBindings[2] = shared[4]; skyBindings[3] = shared[5]; skyBindings[4] = skyBindings[5] = shared[6];
        skyBindings[6] = cloudNoise[0]; skyBindings[7] = cloudNoise[1];   // the clouds' noise (ours)
        SDL_BindGPUFragmentSamplers(pass, 0, skyBindings, 8);
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        // Blended surfaces and glass, farthest first.
        if (scene.Vertices != null)
        {
            var blended = order.Blended;
            if (blended.Count > 0)
            {
                BindScene(pass, scene);
                bool? bound = null;   // the sidedness of the blending pipeline bound; none after glass's
                foreach (var d in blended)
                {
                    var m = scene.Material(d.Material);
                    bool two = m.DoubleSided;
                    if (m.Transmission > 0f)
                    {
                        // Glass (ModernTransmission.hlsli): what is behind it multiplied by what it lets through, then its own light added.
                        DrawGlassFilter(cmd, pass, scene, d, glassFilter[two ? 1 : 0], viewProj, frame);
                        BindSurface(cmd, pass, glassLight[two ? 1 : 0], viewProj, frame, storage);
                        DrawSurface(cmd, pass, scene, d, shared, SurfaceMode.GlassLight);
                        bound = null;
                        continue;
                    }
                    if (bound != two) { BindSurface(cmd, pass, surface[2 + (two ? 1 : 0)], viewProj, frame, storage); bound = two; }
                    DrawSurface(cmd, pass, scene, d, shared, SurfaceMode.Blended);
                }
            }
        }
        SDL_EndGPURenderPass(pass);
    }

    /// <summary>
    /// The material (and its mode, by <see cref="SurfaceHadKey"/>) whose samplers and constants the surfaces' last draw set up, or −1
    /// (ours): the draws come sorted by material, so a draw of the same material as the one before draws at once. Forgotten
    /// whenever a pipeline is bound or anything else sets the pass's state.
    /// </summary>
    int surfaceHad = -1;

    static int SurfaceHadKey(int material, SurfaceMode mode) => material * 8 + (int)mode;

    void BindSurface(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, SDL_GPUGraphicsPipeline* pipeline, Matrix4x4 viewProj,
                     FrameUniforms frame, SDL_GPUBuffer** storage)
    {
        surfaceHad = -1;
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        surfaceViewProj = viewProj;
        PushSurfaceVertex(cmd, viewProj, Vector4.Zero);
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&frame), (uint)sizeof(FrameUniforms));
        SDL_BindGPUFragmentStorageBuffers(pass, 0, storage, 3);
    }

    void DrawSurface(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, ModernScene scene, ModernScene.Draw d,
                     SDL_GPUTextureSamplerBinding* shared, SurfaceMode mode)
    {
        int key = SurfaceHadKey(d.Material, mode);
        if (key == surfaceHad)
        {
            Mover(cmd, scene, d.Mover, d.UvAlong);
            if (mode == SurfaceMode.Opaque) DrawSeen(pass, scene, d, count: false);
            else SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
            return;
        }
        surfaceHad = key;
        var m = scene.Material(d.Material);
        PushSurfaceVertex(cmd, surfaceViewProj, SwayFor(m));
        var bindings = stackalloc SDL_GPUTextureSamplerBinding[SurfaceSamplers];
        bindings[0] = scene.Binding(m.BaseColorTexture, srgb: true);
        bindings[1] = scene.Binding(m.MetallicRoughnessTexture, srgb: false);
        bindings[2] = scene.Binding(m.NormalTexture, srgb: false, normal: true);
        bindings[3] = scene.Binding(m.OcclusionTexture, srgb: false);
        bindings[4] = scene.Binding(m.EmissiveTexture, srgb: true);
        bindings[5] = shared[0]; bindings[6] = shared[1]; bindings[7] = shared[2]; bindings[8] = shared[3];
        bindings[9] = scene.Binding(TransmissionMapOf(m), srgb: false);   // glass's, or the diffuse transmission's (white for anything else)
        bindings[10] = scene.Binding(ReliefOrWeights(m), srgb: false);
        bindings[11] = shared[4]; bindings[12] = shared[5];
        bindings[13] = scene.DetailBinding(Settings.DetailMaps);   // the detail maps (ours; the slot the air's second table had)
        bindings[14] = shared[7]; bindings[15] = SsrBinding(shared[1]);   // the screen's reflections (ours)
        SDL_BindGPUFragmentSamplers(pass, 0, bindings, SurfaceSamplers);
        var u = MaterialFor(m, mode);
        SDL_PushGPUFragmentUniformData(cmd, 1, (nint)(&u), (uint)sizeof(MaterialUniforms));
        Mover(cmd, scene, d.Mover, d.UvAlong);
        if (mode == SurfaceMode.Opaque) DrawSeen(pass, scene, d, count: false);
        else SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
    }

    /// <summary>
    /// Whether the camera's passes draw a streamed cell's clustered draw only by its clusters in view (Vitomir's own; <see cref="CellClusters"/>,
    /// the sun's clusters): a cell's draw of one material spans much of its 48 m, and the view takes only part of it. Off by default until
    /// measured on a real machine (more, smaller draw calls against fewer triangles): <c>VITOMIR_CAMERA_CLUSTERS=1</c>.
    /// </summary>
    public bool CameraClusters { get; set; } = CameraClustersFromEnvironment();

    /// <summary>Whether <see cref="CameraClusters"/> starts on: <c>VITOMIR_CAMERA_CLUSTERS=1</c>.</summary>
    public static bool CameraClustersFromEnvironment() => Environment.GetEnvironmentVariable("VITOMIR_CAMERA_CLUSTERS") is "1" or "on" or "true";

    Vector4[]? cameraPlanes;
    readonly List<(int Offset, int Count)> cameraRuns = [];
    long cameraKept, cameraAll;

    /// <summary>The last frame's camera's clustered draws: the triangles drawn of theirs in all (<see cref="CameraClusters"/>; 0 of 0 when off).</summary>
    public (long Drawn, long Of) LastCameraClusters { get; private set; }

    /// <summary>
    /// One of the camera's opaque draws: by its clusters in view when <see cref="CameraClusters"/> is on and it has them (not swayed by the
    /// wind, whose clusters' boxes don't hold the sway), each run a draw call; else whole. <paramref name="count"/>: counted in
    /// <see cref="LastCameraClusters"/> (once a frame, in the prepass).
    /// </summary>
    void DrawSeen(SDL_GPURenderPass* pass, ModernScene scene, in ModernScene.Draw d, bool count)
    {
        if (cameraPlanes is { } planes && d.Clusters is { } cl && !scene.Material(d.Material).Foliage)
        {
            var runs = cl.Runs(null, planes, d.Min, d.Max, cameraRuns, out int kept);
            if (count) { cameraKept += kept / 3; cameraAll += d.IndexCount / 3; LastCameraClusters = (cameraKept, cameraAll); }
            for (int r = 0; r < runs.Count; r++)
                SDL_DrawGPUIndexedPrimitives(pass, (uint)runs[r].Count, 1, d.FirstIndex + (uint)runs[r].Offset, d.BaseVertex, 0);
            return;
        }
        SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
    }

    MaterialUniforms MaterialFor(GltfMaterial m, SurfaceMode mode)
    {
        var (j0, j1, j2, j3) = JointsFor(m);
        return MaterialOf(m, mode) with { Joints0 = j0, Joints1 = j1, Joints2 = j2, Joints3 = j3 };
    }

    MaterialUniforms MaterialOf(GltfMaterial m, SurfaceMode mode) => new()
    {
        BaseColorFactor = m.BaseColorFactor,
        MrFactors = new Vector4(m.MetallicFactor, m.RoughnessFactor, m.NormalScale, m.OcclusionTexture.Present ? m.OcclusionStrength : 0f),
        Emissive = new Vector4(m.EmissiveFactor * m.EmissiveStrength, ModernWater.Flag(m)),   // w: open water (ours)
        TexSets = new Vector4(m.BaseColorTexture.TexCoord, m.MetallicRoughnessTexture.TexCoord, m.NormalTexture.TexCoord, m.OcclusionTexture.TexCoord),
        Flags = new Vector4(m.EmissiveTexture.TexCoord, m.NormalTexture.Present ? 1 : 0, (int)mode, m.SpecularFactor),
        Relief = ReliefFor(m),
        Leaf = new Vector4(m.Foliage ? 1 : 0, m.Translucency, MacroFor(m) ? 1 : 0, m.HeightTexture.TexCoord),
        Tiling = TilingFor(m),
        Transmit = TransmitFor(m),
        Through = ThroughFor(m),
        Detail = DetailFor(m, Settings),
        DetailFade = DetailFadeFor(m, Settings),
        Tint = new Vector4(m.TintRange, m.LayerSource, m.LayerSharpness, m.TransmissionTexture.TexCoord),   // y, z, w: a blended stuff's (ours)
        Wet = WetFor(m),
        Impostor = new Vector4(m.ImpostorFrames, 0f, 0f, 0f),   // ours: a far tree's pictures
    };

    /// <summary>
    /// How a material takes the weather (ModernMaterial.hlsli's <c>Wet</c>; ours): its porosity (−1: the shader's from the
    /// roughness and metal), its dampness, whether water stands in its height map's hollows, and whether it takes the weather
    /// at all (not foliage, open water, glass or a glow).
    /// </summary>
    /// <summary>The prepass's weather (ModernPrepass.hlsl's <c>Wet</c>; ours): how wet the surface may be, and whether water may stand on it.</summary>
    internal static Vector4 WetMark(GltfMaterial m, ModernSettings s)
    {
        var w = WetFor(m);
        if (w.W < 0.5f) return Vector4.Zero;
        return new Vector4(MathF.Max(Math.Clamp(s.Wetness, 0f, 1f), w.Y), w.Z > 0.5f && s.Puddles > 0f ? 1f : 0f, 0f, 0f);
    }

    internal static Vector4 WetFor(GltfMaterial m) =>
        new(m.Porosity, m.Damp, m.Puddles && m.HeightTexture.Present ? 1f : 0f,
            m.Foliage || ModernWater.IsWater(m) || m.Transmission > 0f || m.EmissiveStrength * m.EmissiveFactor.Length() > 0f ? 0f : 1f);

    /// <summary>
    /// The detail map's constants (ModernMaterial.hlsli's <c>Detail</c>; ours): its layer, tiles per tile, strength and
    /// coordinate set; layer −1 for a material without one, foliage, or with detail maps off.
    /// </summary>
    internal static Vector4 DetailFor(GltfMaterial m, ModernSettings s) =>
        !s.DetailMaps || m.Detail is not { Layer: >= 0 } d || m.Foliage ? new Vector4(-1f, 0f, 0f, 0f) : new Vector4(d.Layer, d.Scale, d.Strength, d.TexCoord);

    /// <summary>Where the detail map fades (<c>DetailFade</c>): its distances times the settings' reach, in engine units.</summary>
    internal static Vector4 DetailFadeFor(GltfMaterial m, ModernSettings s) =>
        m.Detail is { } d
            ? new Vector4(d.FadeStart * s.DetailReach * ModernMath.UnitsPerMetre, d.FadeEnd * s.DetailReach * ModernMath.UnitsPerMetre, 0f, 0f)
            : Vector4.Zero;

    /// <summary>
    /// Glass's constants (ModernMaterial.hlsli's <c>Transmit</c>): the factor, its map's set, whether alpha is coverage, the cut-off.
    /// For a material that is not glass, the set is the diffuse transmission's map's (the two share the slot: glass's overrides).
    /// </summary>
    internal static Vector4 TransmitFor(GltfMaterial m) => new(
        m.Transmission, TransmissionMapOf(m).TexCoord, m.AlphaMode == GltfAlphaMode.Blend ? 1 : 0, m.AlphaMode == GltfAlphaMode.Mask ? m.AlphaCutoff : -1f);

    /// <summary>
    /// The diffuse transmission's constants (ModernMaterial.hlsli's <c>Through</c>): its color, and its factor
    /// (0 for glass, whose transmission overrides it, and for anything without it).
    /// </summary>
    internal static Vector4 ThroughFor(GltfMaterial m) => new(m.DiffuseTransmissionColor, m.Transmission > 0f ? 0f : m.DiffuseTransmission);

    /// <summary>The map the surfaces' transmission slot holds: glass's (red), else the diffuse transmission's (alpha).</summary>
    internal static GltfTextureSlot TransmissionMapOf(GltfMaterial m) =>
        m.Transmission > 0f || m.DiffuseTransmission <= 0f ? m.TransmissionTexture : m.DiffuseTransmissionTexture;

    /// <summary>
    /// Glass's first draw (ModernGlassFilter.hlsl): the picture behind the surface multiplied by what it lets through.
    /// Its own pipeline and four samplers; the second draw, the surface's own light, is <see cref="DrawSurface"/>'s.
    /// </summary>
    void DrawGlassFilter(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, ModernScene scene, ModernScene.Draw d,
                         SDL_GPUGraphicsPipeline* pipeline, Matrix4x4 viewProj, FrameUniforms frame)
    {
        var m = scene.Material(d.Material);
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        surfaceViewProj = viewProj;
        PushSurfaceVertex(cmd, viewProj, SwayFor(m));
        SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&frame), (uint)sizeof(FrameUniforms));
        var bindings = stackalloc SDL_GPUTextureSamplerBinding[GlassFilterSamplers];
        bindings[0] = scene.Binding(m.BaseColorTexture, srgb: true);
        bindings[1] = scene.Binding(m.MetallicRoughnessTexture, srgb: false);
        bindings[2] = bindings[3] = scene.Binding(m.TransmissionTexture, srgb: false);
        SDL_BindGPUFragmentSamplers(pass, 0, bindings, GlassFilterSamplers);
        var u = MaterialFor(m, SurfaceMode.GlassLight);
        SDL_PushGPUFragmentUniformData(cmd, 1, (nint)(&u), (uint)sizeof(MaterialUniforms));
        Mover(cmd, scene, d.Mover, d.UvAlong);
        SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
    }

    /// <summary>The clusters' runs a cascade draws, kept from frame to frame (ours).</summary>
    readonly List<(int Offset, int Count)> clusterRuns = [];

    /// <summary>How near the sun the sun's occlusion marks were found for must be to the frame's (a quarter of a degree).</summary>
    static readonly float SunMarksCos = MathF.Cos(0.25f * MathF.PI / 180f);

    /// <summary>A draw's clusters' marks of where the sun can't reach, or null when they are not for <paramref name="version"/> (or there is none).</summary>
    static byte[]? SunMarks(CellClusters cl, int version) => version >= 0 && cl.SunMarks is { } m && m.Version == version ? m.Hidden : null;

    void ShadowPass(SDL_GPUCommandBuffer* cmd, ModernScene scene, Matrix4x4[] cascades, int count)
    {
        // While far cascades are kept (FarCascadeEvery, ours) the maps go to the two atlases in turn: this frame's is cleared as a
        // whole, the cascades drawn again are drawn into it, and each kept one is copied in from the frame before's.
        if (shadowAtlasBefore != null) { var drawnBefore = shadowAtlas; shadowAtlas = shadowAtlasBefore; shadowAtlasBefore = drawnBefore; }
        LastCascadesKept = 0;
        for (int c = 0; c < count; c++) if (!cascadeDraw[c]) LastCascadesKept++;
        var ds = new SDL_GPUDepthStencilTargetInfo
        {
            texture = shadowAtlas, clear_depth = 1, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, stencil_store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
        };
        var pass = SDL_BeginGPURenderPass(cmd, null, 0, &ds);
        cascadeAtlasFrame = cascadeFrame;
        cascadeFor = (cascadeSun, Settings.ShadowResolution, count, scene.Min, scene.Max, atlasMade);
        if (LastCascadesKept > 0)
        {
            int size = Settings.ShadowResolution;
            SDL_BindGPUGraphicsPipeline(pass, depthRestore);
            Gpu.BindFragmentSampler(pass, new SDL_GPUTextureSamplerBinding { texture = shadowAtlasBefore, sampler = pointSampler });
            for (int c = 0; c < count; c++)
            {
                if (cascadeDraw[c]) continue;
                var port = new SDL_GPUViewport { x = (c & 1) * size, y = (c >> 1) * size, w = size, h = size, min_depth = 0, max_depth = 1 };
                SDL_SetGPUViewport(pass, &port);
                var box = new SDL_Rect { x = (c & 1) * size, y = (c >> 1) * size, w = size, h = size };
                SDL_SetGPUScissor(pass, &box);
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
            }
        }
        CountCasters(count);
        // The clusters' marks of where the sun can't reach, when they were found for this sun (ours; SunOcclusion).
        int occlusionVersion = scene.SunOcclusion is { Version: >= 0 and var ver } occ
            && Vector3.Dot(occ.ToSun, Vector3.Normalize(Settings.ToSun)) > SunMarksCos ? ver : -1;
        if (scene.Vertices != null)
        {
            BindScene(pass, scene);
            int res = Settings.ShadowResolution;
            for (int c = 0; c < count; c++)
            {
                if (!cascadeDraw[c]) continue;   // kept as drawn a frame before
                var port = new SDL_GPUViewport { x = (c & 1) * res, y = (c >> 1) * res, w = res, h = res, min_depth = 0, max_depth = 1 };
                SDL_SetGPUViewport(pass, &port);
                var box = new SDL_Rect { x = (c & 1) * res, y = (c >> 1) * res, w = res, h = res };
                SDL_SetGPUScissor(pass, &box);
                var lvp = cascades[c];
                var planes = ModernMath.FrustumPlanes(lvp);
                // The cascade's casters by sidedness (ModernDrawOrder.Within). The solid ones first, all of them, then the cut-out ones,
                // which test their alpha and are drawn against the solids' depth (ours): a depth map is the nearest of what was drawn
                // into it, whatever the order, so the map is the same as when they were drawn in the scene's order.
                int firstSide = order.Within(scene.Casters ?? scene.Draws, scene.Source, planes);
                for (int cut = 0; cut < 2 && firstSide >= 0; cut++)
                    for (int side = 0; side < 2; side++)
                    {
                        bool bound = false;
                        // The sway pushed last and the cut-out material bound last (ours): the casters come sorted by material, so the
                        // next of the same pushes nothing again. Forgotten with each pipeline bound.
                        var swayHad = new Vector4(float.NaN);
                        int maskHad = -1;
                        foreach (var d in order.Cascade[side])
                        {
                            var m = scene.Material(d.Material);
                            bool masked = m.AlphaMode == GltfAlphaMode.Mask;
                            if (masked != (cut == 1)) continue;
                            if (!bound)
                            {
                                // Single-sided surfaces cast from their front faces only, so a closed mesh's back does not shadow its own front.
                                SDL_BindGPUGraphicsPipeline(pass, masked ? (side == 1 ? shadowPipeline : shadowPipelineCulled)
                                                                         : (side == 1 ? shadowSolid : shadowSolidCulled));
                                bound = true;
                            }
                            var sway = SwayFor(m);
                            // A streamed cell's solid draw in clusters (ours): only those the cascade meets and the sun reaches, as runs.
                            if (!masked && d.Clusters is { } cl)
                            {
                                var runs = cl.Runs(SunMarks(cl, occlusionVersion), planes, d.Min, d.Max, clusterRuns, out int kept);
                                if (kept == 0) continue;
                                if (!sway.Equals(swayHad)) { PushVertex(cmd, lvp, sway); swayHad = sway; }
                                Mover(cmd, scene, d.Mover, d.UvAlong);
                                for (int r = 0; r < runs.Count; r++)
                                    SDL_DrawGPUIndexedPrimitives(pass, (uint)runs[r].Count, 1, d.FirstIndex + (uint)runs[r].Offset, d.BaseVertex, 0);
                                CountCaster(c, (uint)kept, false);
                                continue;
                            }
                            if (!sway.Equals(swayHad)) { PushVertex(cmd, lvp, sway); swayHad = sway; }
                            if (masked && d.Material != maskHad)
                            {
                                Gpu.BindFragmentSampler(pass, scene.Binding(m.BaseColorTexture, srgb: true));
                                var p = new Vector4(m.AlphaCutoff, m.BaseColorFactor.W, m.BaseColorTexture.TexCoord, m.Foliage ? 1 : 0);
                                PushShadowFragment(cmd, p, NoClearPlane);
                                maskHad = d.Material;
                            }
                            Mover(cmd, scene, d.Mover, d.UvAlong);
                            SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
                            CountCaster(c, d.IndexCount, masked);
                        }
                    }
            }
        }
        ExtraShadows(cmd, pass, cascades, count);   // a cell level's characters cast too (ours)
        SDL_EndGPURenderPass(pass);
    }

    /// <summary>
    /// The sun's cascades kept from frame to frame (ours; <see cref="ModernSettings.FarCascadeEvery"/>): each one's matrix as last
    /// drawn, whether this frame draws it, the frame's number, the last frame the atlas was drawn, and what the kept ones were drawn
    /// for (the sun, the map's size, the cascades' count, the scene's box and its atlas).
    /// </summary>
    readonly Matrix4x4[] cascadeKept = new Matrix4x4[4];
    readonly bool[] cascadeDraw = [true, true, true, true];

    /// <summary>How many of the last frame's sun cascades were kept as drawn a frame before, not drawn again (<see cref="ModernSettings.FarCascadeEvery"/>).</summary>
    public int LastCascadesKept { get; private set; }
    long cascadeFrame, cascadeAtlasFrame = -10;
    Vector3 cascadeSun;
    (Vector3 ToSun, int Resolution, int Count, Vector3 Min, Vector3 Max, int Atlases) cascadeFor;

    /// <summary>
    /// Whether cascade <paramref name="c"/> is kept as drawn a frame before, not drawn again: only with
    /// <see cref="ModernSettings.FarCascadeEvery"/> over 1, only the cascades past the second, each drawn on its turn (one frame in
    /// that many, the far ones' turns apart), and only while everything it was drawn for holds and the view's slice
    /// (<paramref name="from"/> to <paramref name="to"/>) lies wholly inside it, a twentieth of its width in from its edges.
    /// </summary>
    bool KeepCascade(int c, int count, FreeCamera camera, float aspect, float from, float to, Vector3 toSun, ModernScene scene)
    {
        int every = Settings.FarCascadeEvery;
        if (every <= 1 || c < 2 || (cascadeFrame + c) % every == 0 || cascadeAtlasFrame != cascadeFrame - 1) return false;
        if (shadowAtlasBefore == null || cascadeFor != (toSun, Settings.ShadowResolution, count, scene.Min, scene.Max, atlasMade)) return false;
        var m = cascadeKept[c];
        var forward = Vector3.Normalize(camera.Forward);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
        var up = Vector3.Cross(right, forward);
        float ty = MathF.Tan(camera.VerticalFov / 2f), tx = ty * aspect;
        const float Inside = 0.95f;
        foreach (float d in (ReadOnlySpan<float>)[from, to])
            for (int sy = -1; sy <= 1; sy += 2)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var corner = camera.Position + forward * d + right * (sx * tx * d) + up * (sy * ty * d);
                    var q = Vector4.Transform(new Vector4(corner, 1f), m);
                    if (MathF.Abs(q.X) > Inside || MathF.Abs(q.Y) > Inside || q.Z < 0f || q.Z > 1f) return false;
                }
        return true;
    }

    FrameUniforms FrameFor(ModernScene scene, FreeCamera camera, float aspect, ModernLight light, Matrix4x4 viewProj, int w, int h,
                           out Matrix4x4[] cascades, out int count)
    {
        var s = Settings;
        var forward = camera.Forward;
        // Shadows reach the scene's farthest corner from the camera, capped.
        float far = 0;
        for (int i = 0; i < 8; i++)
        {
            var p = new Vector3((i & 1) == 0 ? scene.Min.X : scene.Max.X, (i & 2) == 0 ? scene.Min.Y : scene.Max.Y, (i & 4) == 0 ? scene.Min.Z : scene.Max.Z);
            far = MathF.Max(far, Vector3.Distance(p, camera.Position));
        }
        float cap = s.ShadowDistance > 0 ? s.ShadowDistance : 250f * ModernMath.UnitsPerMetre;
        far = Math.Clamp(far, CascadeNear * 20, cap);
        count = scene.Empty ? 0 : Math.Clamp(s.Cascades, 1, 4);
        var splits = ModernMath.CascadeSplits(CascadeNear, far, Math.Max(count, 1));
        cascades = new Matrix4x4[4];
        var texel = new float[4];
        cascadeFrame++;
        cascadeSun = light.ToSun;
        for (int c = 0; c < count; c++)
        {
            cascades[c] = ModernMath.FitCascade(camera.Position, forward, camera.Up, camera.VerticalFov, aspect, splits[c], splits[c + 1],
                                                light.ToSun, s.ShadowResolution, scene.Min, scene.Max);
            // A far cascade drawn a frame before, kept while the view's slice still lies inside it (ours; FarCascadeEvery).
            cascadeDraw[c] = !KeepCascade(c, count, camera, aspect, splits[c], splits[c + 1], light.ToSun, scene);
            if (cascadeDraw[c]) cascadeKept[c] = cascades[c];
            else cascades[c] = cascadeKept[c];
            // One texel's world size: the projection's x scale is 2 / width.
            texel[c] = 2f / new Vector3(cascades[c].M11, cascades[c].M21, cascades[c].M31).Length() / s.ShadowResolution;
        }
        float visibility = s.HazeVisibilityMetres;
        float extinction = visibility > 0 ? 3.912f / (visibility * ModernMath.UnitsPerMetre) : 0f;
        float falloff = 1f / (MathF.Max(s.HazeHeightMetres, 1f) * ModernMath.UnitsPerMetre);
        float sunCos = MathF.Cos(MathF.Max(s.SunAngle, 0.1f) * 0.5f * MathF.PI / 180f);
        float ys = 1f / MathF.Tan(camera.VerticalFov / 2f), xs = ys / aspect;
        var (gx, gy, gz) = ModernLights.Grid(w, h);
        Matrix4x4.Invert(viewProj, out var inverse);
        var glow = ModernAmbient.GlowDirection(s);
        var f = new FrameUniforms
        {
            CameraPos = new Vector4(camera.Position, 0),
            CameraForward = new Vector4(forward, far),
            CameraRight = new Vector4(camera.Right, xs),
            // The eye's own up, square to the view (FreeCamera.Up is the world's +Z unless rolled): the
            // shaders' view rays (ViewRay: the shafts, TAA's sky, the half-resolution clouds) and ambient
            // occlusion's view-space normals need it; with +Z they leaned whenever the camera pitched.
            CameraUp = new Vector4(Vector3.Normalize(Vector3.Cross(camera.Right, forward)), ys),
            SunDir = new Vector4(light.ToSun, light.SunIntensity),
            SunColor = new Vector4(light.SunColor, sunCos),
            SkyZenith = new Vector4(light.Zenith, Math.Clamp(s.CloudCover, 0f, 1f)),
            SkyHorizon = new Vector4(light.Horizon, light.Gradient ? 1 : 0),
            Ground = new Vector4(light.Ground, s.SunDisc),
            SkyGlow = new Vector4(s.SkyGlow, 0),
            SkyGlowDir = new Vector4(glow, 0),
            Fog = new Vector4(extinction, falloff, s.HazeBase ?? scene.Min.Z, 1f),
            FogColour = new Vector4(s.HazeColour ?? light.Horizon, Math.Clamp(s.HazeAnisotropy, -0.95f, 0.95f)),
            FogSun = new Vector4(s.HazeSunScale, camera.Near, s.Taa ? taaFrame % 64 : 0, s.SpecularAntiAliasing ? 1 : 0),
            Splits = new Vector4(splits.Length > 1 ? splits[1] : far, splits.Length > 2 ? splits[2] : far, splits.Length > 3 ? splits[3] : far, splits.Length > 4 ? splits[4] : far),
            ShadowParams = new Vector4(1f / (s.ShadowResolution * 2), 1.5f, count, count > 0 ? 1 : 0),
            CascadeTexel = new Vector4(texel[0], texel[1], texel[2], texel[3]),
            ShadowSoft = new Vector4(MathF.Tan(s.SunAngle * 0.5f * MathF.PI / 180f) * 3f * ModernMath.UnitsPerMetre, 0, 0, 0),
            Screen = new Vector4(w, h, 1f / w, 1f / h),
            Options = new Vector4(0, LastLights, 1, LastLights > 0 ? 1 : 0),
            Cluster = new Vector4(gx, gy, gz, ModernLights.SliceScale),
            ClusterDepth = new Vector4(ModernLights.ClusterNear, ModernLights.TileSize, 1f / (6 * pointShadowRes), pointShadowSlots),
            ViewProj = viewProj, InvViewProj = inverse,
            Cascade0 = cascades[0], Cascade1 = cascades[1], Cascade2 = cascades[2], Cascade3 = cascades[3],
        };
        (f.CloudShape, f.CloudMotion, f.CloudLight) = ModernClouds.Uniforms(s.Clouds, s.NorthYaw);
        f.Atmo = AtmosphereUniforms(light, camera, f.Fog.Z);   // the physically based sky (ours)
        f.Weather = new Vector4(Math.Clamp(Settings.Wetness, 0f, 1f), Math.Clamp(Settings.Puddles, 0f, 1f), 0f, 0f);   // the weather on the surfaces (ours)
        f.LightSoft = new Vector4(Math.Clamp(Settings.LightShadowTaps, 0, 32), MathF.Max(Settings.LightRadiusMetres, 0.005f) * ModernMath.UnitsPerMetre, 0f, 0f);   // ours
        groundZ = f.Fog.Z;
        var sky = ModernAmbient.Sky(light, s);
        var bounce = ModernAmbient.Bounce(light, s, sky);
        (frameSky, frameBounce) = (sky, bounce);
        for (int k = 0; k < 9; k++)
        {
            f.ShSky[k * 4] = sky[k].X; f.ShSky[k * 4 + 1] = sky[k].Y; f.ShSky[k * 4 + 2] = sky[k].Z;
            f.ShBounce[k * 4] = bounce[k].X; f.ShBounce[k * 4 + 1] = bounce[k].Y; f.ShBounce[k * 4 + 2] = bounce[k].Z;
        }
        return f;
    }

    /// <summary>Renders one frame to an RGBA8 image, top row first (headless stills and tests).</summary>
    public byte[] RenderToImage(ModernScene scene, FreeCamera camera, int w, int h)
    {
        var target = gpu.CreateTarget(w, h, outputFormat,
            SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
        // With temporal anti-aliasing a still is several frames of its one view, the history converging.
        // Without it, two when the screen's reflections are on: they read the frame before.
        int frames = Settings.Taa ? Math.Clamp(Settings.TaaStillFrames, 1, 64) : SsrOn ? 2 : 1;
        for (int i = 0; i < frames; i++)
        {
            var cmd = SDL_AcquireGPUCommandBuffer(gpu.Device);
            Render(cmd, target, w, h, scene, camera);
            // One frame at a time: a big scene's frames queued together can exhaust a software GPU.
            var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
            SDL_WaitForGPUFences(gpu.Device, true, &fence, 1);
            SDL_ReleaseGPUFence(gpu.Device, fence);
        }
        var pixels = gpu.Download(target, w, h);
        SDL_ReleaseGPUTexture(gpu.Device, target);
        return pixels;
    }

    /// <summary>
    /// Renders <paramref name="frames"/> frames of one view, waiting for each: the median time a frame
    /// takes on this GPU, in milliseconds (the median, so a busy moment on a shared machine does not
    /// count; the cost of each option is the difference it makes). A first frame warms the pipelines up
    /// and is not counted.
    /// </summary>
    public double TimeFrames(ModernScene scene, FreeCamera camera, int w, int h, int frames)
    {
        var target = gpu.CreateTarget(w, h, outputFormat,
            SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
        var times = new List<double>();
        for (int i = -1; i < Math.Max(frames, 1); i++)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var cmd = SDL_AcquireGPUCommandBuffer(gpu.Device);
            Render(cmd, target, w, h, scene, camera);
            var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
            SDL_WaitForGPUFences(gpu.Device, true, &fence, 1);
            SDL_ReleaseGPUFence(gpu.Device, fence);
            if (i >= 0) times.Add(clock.Elapsed.TotalMilliseconds);
        }
        SDL_ReleaseGPUTexture(gpu.Device, target);
        times.Sort();
        return times[times.Count / 2];
    }

    public void Dispose()
    {
        Release(ref hdr); Release(ref depth); Release(ref ldr); Release(ref normals); Release(ref shadowAtlas); Release(ref shadowAtlasBefore);
        DisposePost();
        foreach (var p in surface) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, p);
        foreach (var p in glassFilter) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, p);
        foreach (var p in glassLight) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, p);
        foreach (var p in prepass) SDL_ReleaseGPUGraphicsPipeline(gpu.Device, p);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, shadowPipeline);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, shadowPipelineCulled);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, pointShadowPipeline);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, shadowSolid);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, shadowSolidCulled);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, depthRestore);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, skyPipeline);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, tonemapPipeline);
        SDL_ReleaseGPUGraphicsPipeline(gpu.Device, fxaaPipeline);
        SDL_ReleaseGPUSampler(gpu.Device, shadowSampler);
        SDL_ReleaseGPUSampler(gpu.Device, postSampler);
        SDL_ReleaseGPUSampler(gpu.Device, pointSampler);
        DisposeProbes();
    }
}
