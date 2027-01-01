// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The models repository's people skinned by the GPU (Vitomir's own; PeopleGpuSkinning, the CPU's CharacterBatch.SkinOne done here):
// each used vertex of one person, its bones' placed matrices (skin × world × the renderer's units) blended by its weights (linear blend
// skinning, the sum done once on the matrix), the blend moving its position, normal and tangent (w, the bitangent's side, kept), the two
// directions normalized; written as a ModernVertex (60 bytes: position, normal, tangent, two texture coordinates, colour) into the
// modern renderer's extra vertex buffer at the person's place, which the prepass, the surfaces and the shadows then draw. One person a
// dispatch, 64 vertices a group. The matrices are as the engine lays them (a row vector times the matrix), read column-major, so each
// is applied as mul(matrix, column).

struct SkinVertex
{
    float4 PositionKind;    // xyz the bind position; w the kind as its bits: 0 blended, 1 one bone, 2 unweighted
    float4 NormalColour;    // xyz the normal; w the colour's bits (linear RGBA8, R lowest)
    float4 Tangent;         // xyz along the texture's u, w the bitangent's side
    float4 Weights;
    uint Bones01;           // bone 0 (low 16), bone 1 (high 16)
    uint Bones23;
    float2 Uv;
};

cbuffer Person : register(b0, space2)
{
    uint PaletteFirst;      // the person's first bone in the palette; its bones, then its place (an unweighted vertex's)
    uint Bones;             // its bones: the place is at PaletteFirst + Bones
    uint OutFirst;          // its first vertex in the extra vertex buffer
    uint Count;             // its used vertices
};

StructuredBuffer<SkinVertex> Mesh : register(t0, space0);
StructuredBuffer<float4x4> Palette : register(t1, space0);
RWByteAddressBuffer Vertices : register(u0, space1);

#define MODERN_VERTEX 60

[numthreads(64, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Count) return;
    SkinVertex v = Mesh[id.x];
    uint kind = asuint(v.PositionKind.w);
    float4x4 a;
    if (kind == 1)
        a = Palette[PaletteFirst + (v.Bones01 & 0xffff)];
    else if (kind == 0)
        a = Palette[PaletteFirst + (v.Bones01 & 0xffff)] * v.Weights.x + Palette[PaletteFirst + (v.Bones01 >> 16)] * v.Weights.y
          + Palette[PaletteFirst + (v.Bones23 & 0xffff)] * v.Weights.z + Palette[PaletteFirst + (v.Bones23 >> 16)] * v.Weights.w;
    else
        a = Palette[PaletteFirst + Bones];
    float3 p = mul(a, float4(v.PositionKind.xyz, 1.0)).xyz;
    float3 n = mul(a, float4(v.NormalColour.xyz, 0.0)).xyz;
    float3 t = mul(a, float4(v.Tangent.xyz, 0.0)).xyz;
    float nn = dot(n, n), tt = dot(t, t);
    n = nn > 1e-12 ? n * rsqrt(nn) : float3(0, 0, 1);
    float4 tangent = tt > 1e-12 ? float4(t * rsqrt(tt), v.Tangent.w) : float4(1, 0, 0, 1);
    uint at = (OutFirst + id.x) * MODERN_VERTEX;
    Vertices.Store3(at, asuint(p));
    Vertices.Store3(at + 12, asuint(n));
    Vertices.Store4(at + 24, asuint(tangent));
    Vertices.Store4(at + 40, asuint(float4(v.Uv, v.Uv)));
    Vertices.Store(at + 56, asuint(v.NormalColour.w));
}
