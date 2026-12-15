// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The 1.1 look's ambient occlusion (ours; 2.0's advanced graphics rows): how much of the sky's light a point's surroundings take,
// worked out from the world's depth alone, since 1.1's passes leave no normals. Mode 0: each pixel's place in the view rebuilt from
// its depth, its normal from its neighbours', then eight samples on a ring around it, the ring's radius a fixed size in the world
// (so smaller on the screen far away); each sample nearer the eye and in front of the surface takes a share of the light, less the
// farther it is. Mode 1: the occlusion, smoothed over its four neighbours where their depth is near, multiplied into the picture
// (drawn with a multiplying blend, cut to the world's rectangle); the far plane (the sky) is never darkened.

cbuffer Params : register(b0, space3)
{
    float4x4 InverseProjection;   // the world's projection inverted: a pixel's place in the view from its depth
    float4 P0;                    // xy: the depth's texel size; z: the ring's radius, in the world's units; w: the strength, 0 to 1
    float4 P1;                    // the world's rectangle on the target, in its shares (x0, y0, width, height)
    float4 P2;                    // x: mode (0 the occlusion, 1 into the picture); yz: the occlusion's texel size (mode 1); w: the projection's x scale
};

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> DepthTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState DepthSmp : register(s0, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] Texture2D<float4> OccTex : register(t1, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] SamplerState OccSmp : register(s1, space2);

struct VSOut
{
    float4 Pos : SV_Position;
    float2 Uv : TEXCOORD0;
};

VSOut VSMain(uint id : SV_VertexID)
{
    float2 uv = float2((id << 1) & 2, id & 2);
    VSOut o;
    o.Uv = uv;
    o.Pos = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
    return o;
}

float Depth(float2 uv) { return DepthTex.SampleLevel(DepthSmp, uv, 0).r; }

// A target point's place in the view, from its depth (the world's rectangle mapped to −1..1).
float3 ViewAt(float2 uv, float depth)
{
    float2 inWorld = (uv - P1.xy) / P1.zw;
    float4 ndc = float4(inWorld.x * 2.0 - 1.0, 1.0 - inWorld.y * 2.0, depth, 1.0);
    float4 v = mul(InverseProjection, ndc);
    return v.xyz / v.w;
}

float4 PSMain(VSOut i) : SV_Target0
{
    float2 uv = i.Uv;
    bool inside = all(uv >= P1.xy) && all(uv <= P1.xy + P1.zw);
    if (P2.x > 0.5)
    {
        float d = Depth(uv);
        if (!inside || d >= 0.99999) return float4(1, 1, 1, 1);
        float2 t = P2.yz;
        float sum = OccTex.SampleLevel(OccSmp, uv, 0).r, weight = 1.0;
        float2 offs[4] = { float2(-t.x, 0), float2(t.x, 0), float2(0, -t.y), float2(0, t.y) };
        float z = ViewAt(uv, d).z;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float2 q = uv + offs[k] * 1.5;
            float zq = ViewAt(q, Depth(q)).z;
            float w = abs(zq - z) < P0.z * 0.5 ? 1.0 : 0.0;
            sum += OccTex.SampleLevel(OccSmp, q, 0).r * w;
            weight += w;
        }
        float occ = sum / weight;
        return float4(occ, occ, occ, 1.0);
    }
    float depth = Depth(uv);
    if (!inside || depth >= 0.99999) return float4(1, 1, 1, 1);
    float3 p = ViewAt(uv, depth);
    float2 t = P0.xy;
    float3 px = ViewAt(uv + float2(t.x, 0), Depth(uv + float2(t.x, 0))) - p;
    float3 py = ViewAt(uv + float2(0, t.y), Depth(uv + float2(0, t.y))) - p;
    float3 n = normalize(cross(px, py));
    if (dot(n, p) > 0) n = -n;                                                  // facing the eye
    // The ring's radius on the screen: the world's radius at this distance through the projection's scale (as a share of the
    // target's width), at least two pixels and at most a tenth of the picture.
    float ringUv = clamp(P0.z * P2.w / max(abs(p.z), 1e-3) * 0.5 * P1.z, t.x * 2.0, 0.1);
    float aspect = t.y / t.x;
    float occlusion = 0.0;
    // Eight directions, each turned a little by the pixel's place (a fixed pattern, so a still is the same every time).
    float turn = frac(sin(dot(floor(uv / t), float2(12.9898, 78.233))) * 43758.5453) * 6.2831853;
    [unroll] for (int k = 0; k < 8; k++)
    {
        float a = turn + k * 0.78539816;
        float reach = (k % 2 == 0) ? 1.0 : 0.5;
        float2 q = uv + float2(cos(a), sin(a) * aspect) * ringUv * reach;
        float dq = Depth(q);
        float3 s = ViewAt(q, dq) - p;
        float len = length(s);
        float facing = max(dot(n, s / max(len, 1e-4)) - 0.1, 0.0);
        float falloff = saturate(1.0 - len / (P0.z * 2.0));
        occlusion += facing * falloff;
    }
    float light = saturate(1.0 - occlusion / 8.0 * 2.0 * P0.w);
    return float4(light, light, light, 1.0);
}
