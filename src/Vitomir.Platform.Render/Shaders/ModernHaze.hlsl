// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Heat haze (ours; Whacker007's photoreal look, 2026-12-11: "wet looks, moisture, heat haze, reflections, shadows"): the hot air
// over a burning fire or torch bends what is seen through it. Each source is a plume, a vertical cylinder standing on its flame,
// fading out to its rim and its top. For each pixel the view ray's nearest approach to each plume's axis says whether it passes
// through the plume in front of what the depth buffer holds there, and how deep in; two waves rising through the plume then
// push the picture's coordinate there by an angle that falls with the distance (a fixed bend of the air, seen smaller far
// off). What stands in front of the plume is not bent into it: a coordinate whose own depth lies nearer than the plume keeps
// the pixel's own colour. Full resolution, before the temporal anti-aliasing, which smooths it.

#include "ModernCommon.hlsli"

#define HAZE_MOST 16

cbuffer Haze : register(b1, space3)
{
    float4 HazeCount;              // x: sources; y: seconds (wrapped); z: the air's bend (units of displacement); w unused
    float4 HazeAt[HAZE_MOST];      // xyz: the flame (units); w: the plume's radius (units)
    float4 HazeShape[HAZE_MOST];   // x: its height (units); y: its strength (0..1: the kind's times the fixture's share); zw unused
};

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> SceneTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState SceneSmp : register(s0, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] Texture2D<float> DepthTex : register(t1, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] SamplerState DepthSmp : register(s1, space2);

ScreenOut VSMain(uint id : SV_VertexID) { return ScreenTriangle(id); }

// The distance along the view ray (units) to what the depth buffer holds at uv; far off for the sky.
float SceneDistance(float2 uv, float3 ray)
{
    float depth = DepthTex.SampleLevel(DepthSmp, uv, 0);
    float fwd = max(dot(ray, CameraForward.xyz), 1e-3);
    return depth > 0.0 ? LinearDepth(depth) / fwd : 2.0e6;
}

float4 PSMain(ScreenOut i) : SV_Target0
{
    float4 scene = SceneTex.SampleLevel(SceneSmp, i.Uv, 0);
    float3 ray = ViewRay(i.Uv);
    float dist = SceneDistance(i.Uv, ray);
    float2 bend = 0;
    float nearest = dist;
    float seconds = HazeCount.y;
    int count = (int)HazeCount.x;
    [loop]
    for (int k = 0; k < count; k++)
    {
        float3 flame = HazeAt[k].xyz;
        float radius = HazeAt[k].w, height = HazeShape[k].x;
        // The ray's nearest approach to the plume's axis, in plan.
        float2 off = CameraPos.xy - flame.xy;
        float plan = dot(ray.xy, ray.xy);
        float t = plan > 1e-8 ? -dot(off, ray.xy) / plan : 0.0;
        if (t <= 0.0 || t >= dist) continue;
        float3 p = CameraPos.xyz + ray * t;
        float across = length(p.xy - flame.xy) / radius;
        float up = (p.z - flame.z) / height;
        if (across >= 1.0 || up <= 0.0 || up >= 1.0) continue;
        float rim = 1.0 - across;
        float w = rim * rim * smoothstep(0.0, 0.2, up) * (1.0 - up) * HazeShape[k].y;
        // Two waves rising through the plume (a few tenths of a metre long, faster than the flame's flicker), across and up.
        float2 wave = float2(sin(p.z * 0.35 - seconds * 7.0 + (p.x + p.y) * 0.21),
                             cos(p.z * 0.27 - seconds * 5.3 + (p.x - p.y) * 0.17));
        bend += wave * w * (HazeCount.z / t);
        nearest = min(nearest, t);
    }
    if (bend.x == 0.0 && bend.y == 0.0) return scene;
    // The bend's angle onto the picture: the projection's scales, y down.
    float2 uv = i.Uv + bend * float2(CameraRight.w, -CameraUp.w) * 0.5;
    if (SceneDistance(uv, ViewRay(uv)) < nearest) return scene;
    return float4(SceneTex.SampleLevel(SceneSmp, uv, 0).rgb, scene.a);
}
