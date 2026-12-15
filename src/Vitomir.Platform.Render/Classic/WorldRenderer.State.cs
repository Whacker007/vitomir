// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The world's draws set again only what changes from one to the next (Vitomir's own, 2.0).
using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Classic;

public sealed unsafe partial class WorldRenderer
{
    // What the draws of this pass last set: a crowd of one model draws batch after batch with the same pipeline, pictures
    // and material constants, and each set is the card's work as well as Vitomir's (a sampler set is a new descriptor set). So
    // each is set only when it differs from what is set; the picture is the same. Forgotten at the start of every pass's
    // draws (Bind), since whatever drew between them may have set its own. On the crowd of 300 in the Old Town, a frame's
    // 2,405 draws set their pipeline 154 times, their pictures 1,341, their constants 7 and their matrix 90.
    SDL_GPUGraphicsPipeline* boundPipeline;
    SDL_GPUTextureSamplerBinding boundSampler0, boundSampler1;
    bool samplersBound;
    MaterialParams pushedParams;
    bool paramsPushed;
    Matrix4x4 pushedMatrix;
    bool matrixPushed;

    void ForgetState()
    {
        boundPipeline = null;
        samplersBound = paramsPushed = matrixPushed = false;
    }

    void UsePipeline(SDL_GPURenderPass* pass, SDL_GPUGraphicsPipeline* pipeline)
    {
        if (pipeline == boundPipeline) return;
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        boundPipeline = pipeline;
    }

    void UseSamplers(SDL_GPURenderPass* pass, SDL_GPUTextureSamplerBinding* bindings)
    {
        if (samplersBound && Same(bindings[0], boundSampler0) && Same(bindings[1], boundSampler1)) return;
        SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
        (boundSampler0, boundSampler1, samplersBound) = (bindings[0], bindings[1], true);
    }

    static bool Same(SDL_GPUTextureSamplerBinding a, SDL_GPUTextureSamplerBinding b) => a.texture == b.texture && a.sampler == b.sampler;

    void UseParams(SDL_GPUCommandBuffer* cmd, in MaterialParams prm)
    {
        fixed (MaterialParams* p = &prm)
        fixed (MaterialParams* was = &pushedParams)
        {
            var size = sizeof(MaterialParams);
            if (paramsPushed && new ReadOnlySpan<byte>(p, size).SequenceEqual(new ReadOnlySpan<byte>(was, size))) return;
            SDL_PushGPUFragmentUniformData(cmd, 0, (nint)p, (uint)size);
        }
        pushedParams = prm;
        paramsPushed = true;
    }

    void UseMatrix(SDL_GPUCommandBuffer* cmd, in Matrix4x4 m)
    {
        if (matrixPushed && m == pushedMatrix) return;
        fixed (Matrix4x4* p = &m) SDL_PushGPUVertexUniformData(cmd, 0, (nint)p, (uint)sizeof(Matrix4x4));
        pushedMatrix = m;
        matrixPushed = true;
    }

    /// <summary>A draw of the world's.</summary>
    void Draw(SDL_GPURenderPass* pass, uint indices, uint first)
    {
        SDL_DrawGPUIndexedPrimitives(pass, indices, 1, first, 0, 0);
    }
}
