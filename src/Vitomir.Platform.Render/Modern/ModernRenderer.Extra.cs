// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernRenderer.Extra.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
// The geometry drawn beside the scene (Vitomir's own): the people (ModernExtra, filled by CharacterPass).
using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Modern;

internal sealed unsafe partial class ModernRenderer
{
    /// <summary>
    /// Geometry drawn with the scene this frame (Vitomir's own): into the sun's cascades, the prepass and the
    /// surfaces, by the same pipelines and shaders, so it casts and receives the sun's shadows, takes
    /// ambient occlusion, the clustered lights, the ambient light and the haze, and goes through the
    /// same tone mapping. Null for none (every <c>--view-gltf</c> still). Not drawn into the point
    /// lights' shadow cubes, which are kept from frame to frame for a static scene, nor into the sky
    /// occlusion's height map.
    /// </summary>
    public ModernExtra? Extra { get; set; }

    bool HasExtra => Extra is { Vertices: not null, Draws.Count: > 0 };

    // The index buffer bound for the extra geometry in the pass being recorded (the frame's, or a model's own: ExtraIndices).
    SDL_GPUBuffer* extraIndices;

    void BindExtra(SDL_GPURenderPass* pass)
    {
        var vb = new SDL_GPUBufferBinding { buffer = Extra!.Vertices };
        SDL_BindGPUVertexBuffers(pass, 0, &vb, 1);
        extraIndices = null;
    }

    /// <summary>
    /// Binds the indices <paramref name="d"/> reads (the frame's, or its model's own kept on the GPU: the people the GPU skins, Vitomir's
    /// own) when they aren't bound already; false when it has none to read.
    /// </summary>
    bool ExtraIndices(SDL_GPURenderPass* pass, in ModernExtra.Draw d)
    {
        var buffer = d.IndexBuffer != 0 ? (SDL_GPUBuffer*)d.IndexBuffer : d.IndexSource is null ? Extra!.Indices : null;
        if (buffer == null) return false;
        if (buffer == extraIndices) return true;
        var ib = new SDL_GPUBufferBinding { buffer = buffer };
        SDL_BindGPUIndexBuffer(pass, &ib, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
        extraIndices = buffer;
        return true;
    }

    /// <summary>The extra geometry into each of the <paramref name="count"/> cascades of the shadow atlas (inside the shadow pass).</summary>
    void ExtraShadows(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, Matrix4x4[] cascades, int count)
    {
        if (!HasExtra) return;
        var extra = Extra!;
        BindExtra(pass);
        int res = Settings.ShadowResolution;
        for (int c = 0; c < count; c++)
        {
            if (!cascadeDraw[c]) continue;   // a cascade kept as drawn a frame before keeps its people's shadows too
            var port = new SDL_GPUViewport { x = (c & 1) * res, y = (c >> 1) * res, w = res, h = res, min_depth = 0, max_depth = 1 };
            SDL_SetGPUViewport(pass, &port);
            var box = new SDL_Rect { x = (c & 1) * res, y = (c >> 1) * res, w = res, h = res };
            SDL_SetGPUScissor(pass, &box);
            var lvp = cascades[c];
            var planes = ModernMath.FrustumPlanes(lvp);
            int bound = -1;   // the pipeline bound: cut-out * 2 + double-sided
            foreach (var d in extra.Draws)
            {
                if (!d.InShadows || !ModernMath.BoxVisible(planes, d.Min, d.Max) || !ExtraIndices(pass, d)) continue;
                bool masked = d.AlphaCutoff >= 0;   // a part that cuts nothing out casts with no fragment work (ModernShadowOpaque.hlsl)
                int kind = (masked ? 2 : 0) + (d.DoubleSided ? 1 : 0);
                if (bound != kind)
                {
                    SDL_BindGPUGraphicsPipeline(pass, masked ? (d.DoubleSided ? shadowPipeline : shadowPipelineCulled)
                                                             : (d.DoubleSided ? shadowSolid : shadowSolidCulled));
                    PushVertex(cmd, lvp, Vector4.Zero);
                    bound = kind;
                }
                if (masked)
                {
                    var b = extra.BaseColour(d.Texture);
                    Gpu.BindFragmentSampler(pass, b);
                    var p = new Vector4(d.AlphaCutoff, d.BaseColorFactor.W, 0, 0);   // the factor's alpha (1 for 1.1's parts)
                    PushShadowFragment(cmd, p, NoClearPlane);
                }
                SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
                CountCaster(c, d.IndexCount, masked);
            }
        }
    }

    /// <summary>The extra geometry's depth and normals (inside the prepass).</summary>
    void ExtraPrepass(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, Matrix4x4 viewProj, Vector4[] planes)
    {
        if (!HasExtra) return;
        var extra = Extra!;
        BindExtra(pass);
        var bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
        bool? bound = null;
        foreach (var d in extra.Draws)
        {
            if (!d.InView || !ModernMath.BoxVisible(planes, d.Min, d.Max) || !ExtraIndices(pass, d)) continue;
            if (bound != d.DoubleSided)
            {
                SDL_BindGPUGraphicsPipeline(pass, prepass[d.DoubleSided ? 1 : 0]);
                PushSurfaceVertex(cmd, viewProj, Vector4.Zero);
                bound = d.DoubleSided;
            }
            bindings[0] = bindings[1] = extra.BaseColour(d.Texture);
            SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
            var p = new CutUniforms { Cut = new Vector4(d.AlphaCutoff, d.BaseColorFactor.W, 0, 0) };   // the factor's alpha (1 for 1.1's parts)
            SDL_PushGPUFragmentUniformData(cmd, 0, (nint)(&p), (uint)sizeof(CutUniforms));
            SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
        }
    }

    /// <summary>The extra geometry's surfaces, shaded as the scene's opaque ones are (inside the main pass, before the sky).</summary>
    void ExtraSurfaces(SDL_GPUCommandBuffer* cmd, SDL_GPURenderPass* pass, Matrix4x4 viewProj, FrameUniforms frame,
                       SDL_GPUBuffer** storage, SDL_GPUTextureSamplerBinding* shared, Vector4[] planes)
    {
        if (!HasExtra) return;
        var extra = Extra!;
        BindExtra(pass);
        var bindings = stackalloc SDL_GPUTextureSamplerBinding[SurfaceSamplers];
        bool? bound = null;
        foreach (var d in extra.Draws)
        {
            if (!d.InView || !ModernMath.BoxVisible(planes, d.Min, d.Max) || !ExtraIndices(pass, d)) continue;
            if (bound != d.DoubleSided)
            {
                BindSurface(cmd, pass, surface[d.DoubleSided ? 1 : 0], viewProj, frame, storage);
                bound = d.DoubleSided;
            }
            bindings[0] = extra.BaseColour(d.Texture);
            // The models repository's parts carry a normal map and one occlusion-roughness-metal map, read by both
            // the metal-roughness slot (roughness green, metal blue) and the occlusion slot (red); 1.1's parts have neither, and
            // their stand-ins are what they always were (white, the flat normal).
            bindings[1] = bindings[3] = extra.Map(d.Orm, normal: false);
            bindings[4] = extra.StandIn(normal: false);
            bindings[2] = extra.Map(d.Normal, normal: true);
            bindings[5] = shared[0]; bindings[6] = shared[1]; bindings[7] = shared[2]; bindings[8] = shared[3];
            bindings[9] = bindings[10] = extra.StandIn(normal: false);   // no glass, no height map
            bindings[11] = shared[4]; bindings[12] = shared[5]; bindings[13] = extra.DetailStandIn();   // no detail map
            bindings[14] = shared[7]; bindings[15] = SsrBinding(shared[1]);   // the light probes: characters are lit by them too; the screen's reflections
            SDL_BindGPUFragmentSamplers(pass, 0, bindings, SurfaceSamplers);
            var u = new MaterialUniforms
            {
                BaseColorFactor = d.BaseColorFactor,
                MrFactors = new Vector4(d.Metallic, d.Roughness, d.NormalScale, d.Orm >= 0 ? 1f : 0f),
                Emissive = Vector4.Zero,
                TexSets = Vector4.Zero,
                Flags = new Vector4(0, d.Normal >= 0 ? 1f : 0f, 0, d.Specular),
                Detail = new Vector4(-1f, 0f, 0f, 0f),   // no detail map
                Tint = new Vector4(1f, 0f, 0f, 0f),      // the vertex colour as glTF has it
            };
            SDL_PushGPUFragmentUniformData(cmd, 1, (nint)(&u), (uint)sizeof(MaterialUniforms));
            SDL_DrawGPUIndexedPrimitives(pass, d.IndexCount, 1, d.FirstIndex, d.BaseVertex, 0);
        }
    }
}
