// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Taken from the earlier build's modern renderer (its ModernPrepass.hlsl at b4185ef), reworked for the platform; the one copy since 2.0 (the tools draw with it).
// The modern path's depth-and-normal prepass (ours): every opaque and cut-out
// surface writes its depth and its world normal (encoded 0..1) before anything is shaded. Ambient
// occlusion and the volumetric sun read them; the shading pass then runs once per pixel, testing for
// equal depth. The pipeline uses ModernPbr's vertex shader (the VSMain here is the same code, unused).
// The normal's alpha (ours) marks the surfaces screen-space reflections trace from
// (ModernSsr.hlsl): 0 none (and for foliage), else 1 less the roughness over the cut-off, water 1. A hex-tiled material's roughness is
// read through its cells (ours; ModernHex.hlsli), weighted by the cells' places alone.

#include "ModernSurface.hlsli"
#include "ModernHex.hlsli"
#include "ModernCourses.hlsli"

cbuffer Cut : register(b0, space3)
{
    float4 Cut;     // x: alpha cutoff (< 0: none); y: base colour alpha factor; z: base colour coordinate set; w: 1 = foliage (the vertex alpha sways, not cuts)
    float4 Rough;   // x: roughness factor; y: metal-roughness coordinate set; z: 1 = open water; w: the roughness above which nothing reflects on screen (0: off)
    float4 Tiling;  // ours: as ModernPbr.hlsl's (x cells per texture unit, 0: plain, negative: courses to the tile; y 1 = they turn (+2), or
                    // where a course's first joint lies; z their coordinate set)
    float4 Wet;     // ours: x how wet the surface may be (the weather or its dampness; 0: dry or not taking the weather); y 1 = water may
                    // stand on it (the shading pass works out where): what faces up is marked for the screen's reflections
    float4 Joints[4];   // ours: as ModernPbr.hlsl's (a coursed stuff's own joints, Tiling.w 1)
    float4 Impostor;    // ours: as ModernPbr.hlsl's (x a far tree's frames per side; 0: not one); y the distance (engine units)
                        // small deco is gone at (GltfMaterial.DrawWithin; 0: never), dithered out over its last tenth
    float4 Eye;         // ours: xyz the eye that distance is from
};

// Ours: interleaved gradient noise (Jimenez), held still, for the deco's fade.
float DecoNoise(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> BaseTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState BaseSmp : register(s0, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] Texture2D<float4> MrTex : register(t1, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] SamplerState MrSmp : register(s1, space2);

float4 PSMain(VSOut i, bool front : SV_IsFrontFace) : SV_Target0
{
    // Small deco past its distance (ours): what the prepass cuts the surfaces' equal depth test cuts too.
    if (Impostor.y > 0.0)
        clip(saturate((Impostor.y - distance(i.World, Eye.xyz)) / (Impostor.y * 0.1)) - DecoNoise(i.Pos.xy) - 1e-4);
    // A far tree's picture (ours; ModernImpostor.hlsli): cut where the four frames round the eye's direction cover less than
    // half; its normal the square's, and nothing for the screen's reflections.
    if (Impostor.x > 0.5)
    {
        clip(ImpostorCover(BaseTex, BaseSmp, i.World, i.Color.xyz, normalize(i.Normal), i.Tangent.x, i.Tangent.y, i.Tangent.z, Impostor.x) - 0.5);
        return float4(normalize(i.Normal) * 0.5 + 0.5, 0.0);
    }
    if (Cut.x >= 0.0)
        clip(BaseTex.Sample(BaseSmp, Set(i.Uv, Cut.z)).a * Cut.y * (Cut.w > 0.5 ? 1.0 : i.Color.a) - Cut.x);
    float3 n = normalize(i.Normal) * (front ? 1.0 : -1.0);
    float reflective = 0.0;
    if (Rough.w > 0.0 && Cut.w < 0.5)   // never foliage: a leaf's sheen is broad, not a mirror's
    {
        float r;
        if (Tiling.x > 0.0 && abs(Rough.y - Tiling.z) < 0.5)
        {
            float2 st = Set(i.Uv, Tiling.z);
            HexFrame f = HexFrameAt(st, Tiling.x, frac(Tiling.y * 0.5) * 2.0);
            r = Rough.x * HexSample(MrTex, MrSmp, f, HexWeights(HexBary(f, st), 1.0, 0.0), st).g;
        }
        else if (Tiling.x < 0.0 && abs(Rough.y - Tiling.z) < 0.5)   // course-keeping tiling (ours; ModernCourses.hlsli)
        {
            float2 st = Set(i.Uv, Tiling.z);
            float2 shift = Tiling.w > 0.5 ? CourseShiftJoints(st, -Tiling.x, Joints[0], Joints[1], Joints[2], Joints[3]) : CourseShift(st, -Tiling.x, Tiling.y);
            r = Rough.x * MrTex.SampleGrad(MrSmp, st + shift, ddx(st), ddy(st)).g;
        }
        else r = Rough.x * MrTex.Sample(MrSmp, Set(i.Uv, Rough.y)).g;
        // The weather (ours): wet, the stuff is smoother; water may stand on what faces up (the shading pass says where and
        // weighs the reflections by its own roughness, so marking more than will shine only costs the trace).
        if (Wet.x > 0.0) r = lerp(r, 0.06, Wet.x * (n.z < -0.3 ? 0.0 : lerp(0.55, 1.0, saturate(n.z))));
        if (Wet.y > 0.5 && n.z > 0.85) r = min(r, 0.02);
        reflective = Rough.z > 0.5 ? 1.0 : saturate(1.0 - r / Rough.w) * 0.99;
    }
    return float4(n * 0.5 + 0.5, reflective);
}
