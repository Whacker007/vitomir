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
    float3 world = i.Pos + SwayOffset(i.Pos, i.Color.a, VertexSway);
    return mul(LightViewProj, float4(world, 1.0));
}

void PSMain()
{
}
