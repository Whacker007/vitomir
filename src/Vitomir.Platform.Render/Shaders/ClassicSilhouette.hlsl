// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A character's full-shadow picture drawn by the GPU (ours, 2.0): the caster's own triangles, as the world's vertex buffer
// holds them this frame, taken by ClassicSilhouette.ToCell into its cell of the shadow atlas and filled white. The engine's
// MeshSilhouette draws the same picture on the CPU; the matrix reads a texel as its filler does.
cbuffer Cell : register(b0, space1)
{
    float4x4 ToCell;
};

struct VSIn
{
    float3 Pos : TEXCOORD0;
};

struct VSOut
{
    float4 Pos : SV_Position;
};

VSOut VSMain(VSIn i)
{
    VSOut o;
    o.Pos = mul(ToCell, float4(i.Pos, 1.0));
    return o;
}

float4 PSMain(VSOut i) : SV_Target
{
    return float4(1.0, 1.0, 1.0, 1.0);
}
