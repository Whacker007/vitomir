// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The picture's sharpening (ours; 2.0's advanced graphics rows): contrast-adaptive sharpening, of the kind of AMD's CAS, written
// here from its idea: each pixel pulled away from its four neighbours by a weight that is smaller where the neighbourhood is
// already near black or white (so edges sharpen without ringing), at its strongest, then mixed with the picture by the amount
// asked (100 %: all of it). Then the brightness curve, as Present.hlsl.

cbuffer Params : register(b0, space3)
{
    float4 Params;      // x: 1 / gamma; y: the sharpening, 0 to 1; zw: 1 / frame size
};

[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] Texture2D<float4> SceneTex : register(t0, space2);
[[vk::combinedImageSampler]] [[vk::binding(0, 2)]] SamplerState SceneSmp : register(s0, space2);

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

float3 At(float2 uv) { return saturate(SceneTex.SampleLevel(SceneSmp, uv, 0).rgb); }

float4 PSMain(VSOut i) : SV_Target0
{
    float2 d = Params.zw;
    float3 e = At(i.Uv);
    float3 b = At(i.Uv + float2(0, -d.y)), h = At(i.Uv + float2(0, d.y));
    float3 dd = At(i.Uv + float2(-d.x, 0)), f = At(i.Uv + float2(d.x, 0));
    float3 mn = min(e, min(min(b, h), min(dd, f)));
    float3 mx = max(e, max(max(b, h), max(dd, f)));
    float3 amp = sqrt(saturate(min(mn, 1.0 - mx) / max(mx, 1e-4)));
    float3 w = -amp * 0.2;                                             // CAS's peak at its strongest (1/5)
    float3 c = saturate((e + (b + h + dd + f) * w) / (1.0 + 4.0 * w));
    float3 outc = lerp(e, c, saturate(Params.y));                     // the amount asked: 0 the picture as drawn
    return float4(pow(outc, Params.x), 1.0);
}
