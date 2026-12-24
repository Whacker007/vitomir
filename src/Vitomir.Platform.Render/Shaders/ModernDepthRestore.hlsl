// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
//
// A viewport of a depth target written with the depths another depth texture holds at the same pixels (Vitomir's own): the
// sun's shadow maps alternate between two atlases when far cascades are kept, and a kept cascade's map is copied from the
// frame before's atlas into this frame's, which was cleared as a whole. Two triangles lying exactly on the viewport's edges,
// six vertices from SV_VertexID and no vertex buffer; each pixel's depth is the kept texture's, read texel for texel.
struct RestoreOut { float4 Pos : SV_Position; };

static const float2 Corners[6] = { float2(0, 0), float2(1, 0), float2(0, 1), float2(1, 0), float2(1, 1), float2(0, 1) };

RestoreOut VSMain(uint id : SV_VertexID)
{
    float2 uv = Corners[id];
    RestoreOut o;
    o.Pos = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.5, 1.0);
    return o;
}

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float> KeptTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState KeptSmp : register(s0, space2);

float PSMain(RestoreOut i) : SV_Depth
{
    return KeptTex.Load(int3(int2(i.Pos.xy), 0));
}
