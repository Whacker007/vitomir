// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Glass's first draw (ours; ModernTransmission.hlsli): the light the picture already holds behind a
// transmissive surface, multiplied by what the surface lets through — its colour where it transmits, nothing
// where it does not, all of it where it does not cover the pixel. Its pipeline's blend multiplies the target by
// this colour (ModernRenderer.SurfacePipeline); ModernPbr.hlsl's second draw then adds the surface's own light.
// The haze between the eye and the glass is in what is behind already and is multiplied with it; the second draw
// puts back what of it the glass took. The pipeline uses ModernPbr's vertex shader (the VSMain here is the same
// code, unused).

#include "ModernSurface.hlsli"
#include "ModernCommon.hlsli"
#include "ModernMaterial.hlsli"

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> BaseTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState BaseSmp : register(s0, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] Texture2D<float4> MrTex : register(t1, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] SamplerState MrSmp : register(s1, space2);
[[vk::combinedImageSampler]] [[vk::binding(2, 2)]] Texture2D<float4> TransTex : register(t2, space2);
[[vk::combinedImageSampler]] [[vk::binding(2, 2)]] SamplerState TransSmp : register(s2, space2);
[[vk::combinedImageSampler]] [[vk::binding(3, 2)]] Texture2D<float4> SpareTex : register(t3, space2);   // (sampler slots stay even)
[[vk::combinedImageSampler]] [[vk::binding(3, 2)]] SamplerState SpareSmp : register(s3, space2);

#include "ModernTransmission.hlsli"

float4 PSMain(VSOut i, bool front : SV_IsFrontFace) : SV_Target0
{
    float3 ng = normalize(i.Normal) * (front ? 1.0 : -1.0);
    float3 v = normalize(CameraPos.xyz - i.World);
    GlassCover g = GlassAt(i.Uv, i.Color, ng, v);
    return float4(1.0 - g.coverage + g.coverage * g.passes, 1.0);
}
