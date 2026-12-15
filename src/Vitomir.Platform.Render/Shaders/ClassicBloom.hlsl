// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The 1.1 look's bloom (ours; 2.0's advanced graphics rows): the picture's bright parts bled into a soft glow around them. 1.1's
// picture holds no light past white, so what blooms is what is near it, past a threshold with a soft knee (the modern look's own
// bloom scatters a share of all its light instead). Made as the modern path's is, after Jimenez's halvings and tents: the bright
// parts halved (mode 0), halved again down a short chain (mode 1), then brought back up, each level adding a 3x3 tent of the
// smaller one (mode 2, drawn with additive blending), and last the picture with the glow added at the row's strength (mode 3).
// Each halving averages four bilinear taps, so sixteen pixels; the first weighs each tap by 1 / (1 + its brightness), which keeps
// one blazing pixel from turning into a blinking square.

cbuffer Params : register(b0, space3)
{
    float4 P0;      // xy: the source's texel size; z: mode (0 the first halving, 1 halving, 2 tent up, 3 the picture with the glow); w: the glow's strength (mode 3)
    float4 P1;      // x: the threshold; y: the knee (a share of the threshold)
};

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> SrcTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState SrcSmp : register(s0, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] Texture2D<float4> GlowTex : register(t1, space2);
[[vk::combinedImageSampler]] [[vk::binding(1, 2)]] SamplerState GlowSmp : register(s1, space2);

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

float3 Src(float2 uv) { return SrcTex.SampleLevel(SrcSmp, uv, 0).rgb; }

float Brightness(float3 c) { return max(c.r, max(c.g, c.b)); }

// What of a colour passes the threshold, with a soft knee below it.
float3 Bright(float3 c)
{
    float br = Brightness(c);
    float knee = max(P1.x * P1.y, 1e-4);
    float soft = clamp(br - P1.x + knee, 0.0, 2.0 * knee);
    soft = soft * soft / (4.0 * knee);
    return c * (max(soft, br - P1.x) / max(br, 1e-4));
}

float4 PSMain(VSOut i) : SV_Target0
{
    float2 t = P0.xy;
    int mode = (int)(P0.z + 0.5);
    if (mode == 3)
        return float4(saturate(Src(i.Uv) + GlowTex.SampleLevel(GlowSmp, i.Uv, 0).rgb * P0.w), 1.0);
    if (mode == 2)
    {
        float3 s = Src(i.Uv) * 4.0;
        s += (Src(i.Uv + float2(-t.x, 0)) + Src(i.Uv + float2(t.x, 0)) + Src(i.Uv + float2(0, -t.y)) + Src(i.Uv + float2(0, t.y))) * 2.0;
        s += Src(i.Uv + float2(-t.x, -t.y)) + Src(i.Uv + float2(t.x, -t.y)) + Src(i.Uv + float2(-t.x, t.y)) + Src(i.Uv + float2(t.x, t.y));
        return float4(s / 16.0, 1.0);
    }
    float3 a = Src(i.Uv + float2(-t.x, -t.y)), b = Src(i.Uv + float2(t.x, -t.y));
    float3 c = Src(i.Uv + float2(-t.x, t.y)), d = Src(i.Uv + float2(t.x, t.y));
    if (mode == 1) return float4((a + b + c + d) * 0.25, 1.0);
    a = Bright(a); b = Bright(b); c = Bright(c); d = Bright(d);
    float wa = 1.0 / (1.0 + Brightness(a)), wb = 1.0 / (1.0 + Brightness(b)), wc = 1.0 / (1.0 + Brightness(c)), wd = 1.0 / (1.0 + Brightness(d));
    return float4((a * wa + b * wb + c * wc + d * wd) / (wa + wb + wc + wd), 1.0);
}
