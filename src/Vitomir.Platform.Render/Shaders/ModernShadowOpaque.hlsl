// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The sun's shadow maps' solid casters (ours): ModernShadow.hlsl's depth for a caster that cuts nothing out, with a fragment stage
// that does nothing. A fragment stage that may discard keeps the GPU from writing depth before shading and from its depth-only
// rate, so every texel of every caster ran it; one that does nothing lets the depth be written as the triangle is laid down.

#include "ModernFoliage.hlsli"

cbuffer Vertex : register(b0, space1)
{
    float4x4 LightViewProj;
    float4 VertexSway;      // foliage (ModernFoliage.hlsli): x its sway (0: none), y the clock (s), zw the wind's direction
    float4 Clear;           // unused here (ModernShadow.hlsl's lights' cubes); kept so the block is the same
    float4x4 VertexMove;        // ours: a level's moving part's pose now, on where it rests (the identity for all else; ModernRenderer.Mover)
    float4x4 VertexMoveNormal;  // ours: the same for its normals (the pose's inverse, transposed)
    float4 VertexMoveUv;        // ours: xy what its first texture coordinates are multiplied by (a stretched rope's tiled along it; 1, 1 else)
};

// Every attribute declared, as ModernShadow.hlsl's: the compiler numbers the locations in the order they are declared.
struct VSIn
{
    float3 Pos : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float4 Tangent : TEXCOORD2;
    float2 Uv0 : TEXCOORD3;
    float2 Uv1 : TEXCOORD4;
    float4 Color : TEXCOORD5;
};

float4 VSMain(VSIn i) : SV_Position
{
    // A moving part where it is (ours); a prop on a skin's corner bound to a joint that doesn't move stays where it rests.
    float stays = abs(i.Tangent.w) > 1.1 && abs(i.Tangent.w) < 1.5 ? 1.0 : 0.0;
    float3 world = lerp(mul(VertexMove, float4(i.Pos, 1.0)).xyz, i.Pos, stays) + SwayOffset(i.Pos, i.Color.a, VertexSway);
    return mul(LightViewProj, float4(world, 1.0));
}

void PSMain()
{
}
