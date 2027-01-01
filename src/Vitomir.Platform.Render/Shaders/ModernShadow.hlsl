// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Taken from the earlier build's modern renderer (its ModernShadow.hlsl at b4185ef), reworked for the platform; the one copy since 2.0 (the tools draw with it).
// The modern path's sun shadow maps (ours): depth only, seen from the sun for one
// cascade. Cut-out (MASK) materials test their alpha so leaves and grilles cast the shape they show.

#include "ModernFoliage.hlsli"

cbuffer Vertex : register(b0, space1)
{
    float4x4 LightViewProj;
    float4 VertexSway;      // foliage (ModernFoliage.hlsli): x its sway (0: none), y the clock (s), zw the wind's direction
    float4 Clear;           // ours: a light's cube: xyz the light, w the room round it within which nothing casts (0: none)
    float4x4 VertexMove;        // ours: a level's moving part's pose now, on where it rests (the identity for all else; ModernRenderer.Mover)
    float4x4 VertexMoveNormal;  // ours: the same for its normals (the pose's inverse, transposed)
    float4 VertexMoveUv;        // ours: xy what its first texture coordinates are multiplied by (a stretched rope's tiled along it; 1, 1 else)
};

cbuffer Material : register(b0, space3)
{
    float4 Params;      // x: alpha cutoff (< 0: none); y: base colour factor's alpha; z: coordinate set; w: 1 = foliage (the vertex alpha sways, not cuts)
    float4 ClearPlane;  // ours: a light's cube: the wall its fixture is fixed to, moved toward the light by a margin; a caster within the
                        // clearance is left out only where dot(xyz, p) + w > 0 (0, 0, 0, 1 when the light gives no wall: all of it)
};

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> BaseTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState BaseSmp : register(s0, space2);

struct VSIn
{
    float3 Pos : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float4 Tangent : TEXCOORD2;
    float2 Uv0 : TEXCOORD3;
    float2 Uv1 : TEXCOORD4;
    float4 Color : TEXCOORD5;
};

struct VSOut
{
    float4 Pos : SV_Position;
    float4 Uv : TEXCOORD0;
    float Alpha : TEXCOORD1;
    float3 World : TEXCOORD2;
    nointerpolation float4 Clear : TEXCOORD3;
};

VSOut VSMain(VSIn i)
{
    VSOut o;
    // A moving part where it is (ours); a prop on a skin's corner bound to a joint that doesn't move stays where it rests.
    float stays = abs(i.Tangent.w) > 1.1 && abs(i.Tangent.w) < 1.5 ? 1.0 : 0.0;
    float3 world = lerp(mul(VertexMove, float4(i.Pos, 1.0)).xyz, i.Pos, stays) + SwayOffset(i.Pos, i.Color.a, VertexSway);
    o.Pos = mul(LightViewProj, float4(world, 1.0));
    o.World = world;
    o.Clear = Clear;
    o.Uv = float4(i.Uv0 * VertexMoveUv.xy, i.Uv1);   // a stretched part's tiled along it, as the surfaces' (ours)
    o.Alpha = i.Color.a;
    return o;
}

void PSMain(VSOut i)
{
    // A light's own fixture close round its flame casts none of that light's shadow (ours): within its clearance, and only on the
    // light's side of the wall it is fixed to when the layout gives that wall (the wall and all behind it cast as ever).
    if (i.Clear.w > 0.0 && dot(ClearPlane.xyz, i.World) + ClearPlane.w > 0.0) clip(distance(i.World, i.Clear.xyz) - i.Clear.w);
    if (Params.x >= 0.0)
    {
        float2 uv = Params.z > 0.5 ? i.Uv.zw : i.Uv.xy;
        clip(BaseTex.Sample(BaseSmp, uv).a * Params.y * (Params.w > 0.5 ? 1.0 : i.Alpha) - Params.x);
    }
}
