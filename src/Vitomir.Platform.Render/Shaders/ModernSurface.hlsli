// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Taken from the earlier build's modern renderer (its ModernSurface.hlsli at b4185ef), reworked for the platform; the one copy since 2.0 (the tools draw with it).
// The modern path's surface vertex stage (ours), shared by the depth-and-normal prepass and the shading
// pass. Both pipelines are built from ModernPbr's compiled vertex shader, so the two passes compute
// bit-identical depths and the shading pass can test for equality (ModernRenderer).

#ifndef MODERN_SURFACE_HLSLI
#define MODERN_SURFACE_HLSLI

#include "ModernFoliage.hlsli"
#include "ModernImpostor.hlsli"

cbuffer Vertex : register(b0, space1)
{
    float4x4 VertexViewProj;
    float4 VertexSway;      // foliage (ModernFoliage.hlsli): x its sway (0: none), y the clock (s), zw the wind's direction
    float4 VertexEye;       // ours: the eye, a far tree's square turned to it (ModernImpostor.hlsli)
    float4x4 VertexMove;        // ours: a level's moving part's pose now, on where it rests (the identity for all else; ModernRenderer.Mover)
    float4x4 VertexMoveNormal;  // ours: the same for its normals (the pose's inverse, transposed)
    float4 VertexMoveUv;        // ours: xy what its first texture coordinates are multiplied by (a stretched rope's tiled along it; 1, 1 else)
};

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
    float3 World : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float4 Tangent : TEXCOORD2;
    float4 Uv : TEXCOORD3;      // xy set 0, zw set 1
    float4 Color : TEXCOORD4;
};

VSOut VSMain(VSIn i)
{
    VSOut o;
    // A far tree's square (ours; ModernImpostor.hlsli): its corner spread across the view from the tree's middle. The pixel
    // stages read the middle from the colour, the turn and the radius from the tangent, the corner from the first set.
    if (i.Tangent.w > 1.5)
    {
        float3 world, toEye;
        ImpostorCorner(i.Pos, i.Tangent.x, i.Uv0, VertexEye.xyz, world, toEye);
        o.Pos = mul(VertexViewProj, float4(world, 1.0));
        o.World = world;
        o.Normal = toEye;
        o.Tangent = float4(i.Normal.xy, i.Tangent.x, 2.0);
        o.Uv = float4(i.Uv0, 0.0, 0.0);
        o.Color = float4(i.Pos, 1.0);
        return o;
    }
    // A moving part where it is now (ours): its pose on its rest position, its normal and tangent turned with it. The identity
    // for everything else, which leaves every number as it was. A prop on a skin's corner bound to a joint that doesn't move (its
    // tangent's side 1.25 long, not 1; ModernVertex) stays where it rests: a loom's thread from its beam to the heddle stretches.
    float stays = abs(i.Tangent.w) > 1.1 && abs(i.Tangent.w) < 1.5 ? 1.0 : 0.0;
    float3 p = lerp(mul(VertexMove, float4(i.Pos, 1.0)).xyz, i.Pos, stays) + SwayOffset(i.Pos, i.Color.a, VertexSway);
    o.Pos = mul(VertexViewProj, float4(p, 1.0));
    o.World = p;
    o.Normal = lerp(mul((float3x3)VertexMoveNormal, i.Normal), i.Normal, stays);
    o.Tangent = float4(lerp(mul((float3x3)VertexMove, i.Tangent.xyz), i.Tangent.xyz, stays), i.Tangent.w);
    o.Uv = float4(i.Uv0 * VertexMoveUv.xy, i.Uv1);
    o.Color = i.Color;
    return o;
}

float2 Set(float4 uv, float which) { return which > 0.5 ? uv.zw : uv.xy; }

#endif
