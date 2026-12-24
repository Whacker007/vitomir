// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Far trees as pictures (ours; a request of the levels'): an octahedral impostor's square and its reading. The cook bakes a kind
// of tree from frames × frames directions over the upper half of a sphere (ModernImpostorBake.cs, with the same frames and bases
// as here) and lays each tree in a far version as four corners at its sphere's middle: the normal its turn about the up axis
// (cosine, sine), the tangent (its radius, 0, 0, 2: the 2 marks a corner), the first set the corner (±1, ±1). The vertex stage
// spreads them across the view (ImpostorCorner); the pixel stages read the four frames round the eye's direction, blended.

#ifndef MODERN_IMPOSTOR_HLSLI
#define MODERN_IMPOSTOR_HLSLI

// A direction on the upper half of the sphere (below the horizon taken as on it) to the square −1..1, and back.
float2 HemiOctEncode(float3 d)
{
    d.z = max(d.z, 0.0);
    float s = abs(d.x) + abs(d.y) + d.z;
    float2 o = s > 0.0 ? d.xy / s : float2(0.0, 0.0);
    return float2(o.x + o.y, o.x - o.y);
}

float3 HemiOctDecode(float2 e)
{
    float2 t = float2(e.x + e.y, e.x - e.y) * 0.5;
    return normalize(float3(t, 1.0 - abs(t.x) - abs(t.y)));
}

// A frame's right and up, seen from d: right across the up axis, up the rest; straight down, right along +X.
void ImpostorBasis(float3 d, out float3 right, out float3 up)
{
    right = abs(d.z) > 0.99999 ? float3(1.0, 0.0, 0.0) : normalize(cross(float3(0.0, 0.0, 1.0), d));
    up = cross(d, right);
}

// The tree's own frame: its turn about the up axis undone, and done.
float3 ImpostorUnturn(float3 v, float c, float s) { return float3(c * v.x + s * v.y, -s * v.x + c * v.y, v.z); }
float3 ImpostorTurn(float3 v, float c, float s) { return float3(c * v.x - s * v.y, s * v.x + c * v.y, v.z); }

// A corner of the square, spread across the view from the tree's middle; toEye, the way to the eye, is the square's normal.
void ImpostorCorner(float3 centre, float radius, float2 corner, float3 eye, out float3 world, out float3 toEye)
{
    float3 d = eye - centre;
    float len = length(d);
    toEye = len > 1e-4 ? d / len : float3(0.0, 0.0, 1.0);
    float3 right, up;
    ImpostorBasis(toEye, right, up);
    world = centre + (right * corner.x + up * corner.y) * radius;
}

// The four frames round the eye's direction: the first's cell, the weights' fractions.
void ImpostorFrames(float3 toEyeOwn, float frames, out float2 cell0, out float2 f)
{
    float2 g = (HemiOctEncode(toEyeOwn) * 0.5 + 0.5) * (frames - 1.0);
    cell0 = clamp(floor(g), 0.0, frames - 2.0);
    f = saturate(g - cell0);
}

// The point p (the tree's own frame, over its radius) in frame `cell`: its place in the atlas, and the frame's view.
float2 ImpostorUv(float3 p, float2 cell, float frames, out float3 d, out float3 right, out float3 up)
{
    d = HemiOctDecode(cell / (frames - 1.0) * 2.0 - 1.0);
    ImpostorBasis(d, right, up);
    float2 st = clamp(float2(dot(p, right), dot(p, up)), -1.0, 1.0);
    return (cell + float2(st.x * 0.5 + 0.5, 0.5 - st.y * 0.5)) / frames;
}

float ImpostorWeight(int k, float2 f) { return ((k & 1) != 0 ? f.x : 1.0 - f.x) * ((k >> 1) != 0 ? f.y : 1.0 - f.y); }

// How much of the pixel the tree covers (the prepass's cut-out). toEye: the square's normal, the way to the eye.
float ImpostorCover(Texture2D colourTex, SamplerState colourSmp, float3 world, float3 centre, float3 toEye, float c, float s,
                    float radius, float frames)
{
    float3 p = ImpostorUnturn(world - centre, c, s) / radius;
    float2 cell0, f;
    ImpostorFrames(ImpostorUnturn(toEye, c, s), frames, cell0, f);
    float a = 0.0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float3 d, right, up;
        float2 uv = ImpostorUv(p, cell0 + float2(k & 1, k >> 1), frames, d, right, up);
        a += ImpostorWeight(k, f) * colourTex.Sample(colourSmp, uv).a;
    }
    return a;
}

struct ImpostorPixel
{
    float4 Colour;   // linear, its alpha the cover
    float3 Normal;   // world
    float4 Mr;       // as a metal-roughness map: g the roughness, b the metal
};

ImpostorPixel ImpostorRead(Texture2D colourTex, SamplerState colourSmp, Texture2D normalTex, SamplerState normalSmp,
                           Texture2D dataTex, SamplerState dataSmp, float3 world, float3 centre, float3 toEye, float c, float s,
                           float radius, float frames)
{
    float3 p = ImpostorUnturn(world - centre, c, s) / radius;
    float2 cell0, f;
    ImpostorFrames(ImpostorUnturn(toEye, c, s), frames, cell0, f);
    float4 colour = 0.0;
    float3 n = 0.0;
    float2 rm = 0.0;
    float a = 0.0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float3 d, right, up;
        float2 uv = ImpostorUv(p, cell0 + float2(k & 1, k >> 1), frames, d, right, up);
        float w = ImpostorWeight(k, f);
        float4 col = colourTex.Sample(colourSmp, uv);
        float2 nxy = normalTex.Sample(normalSmp, uv).xy * 2.0 - 1.0;
        float4 data = dataTex.Sample(dataSmp, uv);
        float wa = w * col.a + 1e-4 * w;
        colour.rgb += wa * col.rgb;
        a += w * col.a;
        n += wa * (right * nxy.x + up * nxy.y + d * sqrt(saturate(1.0 - dot(nxy, nxy))));
        rm += wa * data.gb;
        colour.a += wa;
    }
    ImpostorPixel o;
    o.Colour = float4(colour.rgb / colour.a, a);
    o.Normal = ImpostorTurn(normalize(n), c, s);
    o.Mr = float4(0.0, rm / colour.a, 1.0);
    return o;
}

#endif
