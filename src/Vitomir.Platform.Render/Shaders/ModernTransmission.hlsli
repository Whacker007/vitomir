// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Glass (ours, after KHR_materials_transmission, thin and without refraction). A transmissive surface is drawn
// twice, among the blended surfaces and in their order (ModernRenderer): first ModernGlassFilter.hlsl multiplies
// what the picture already holds behind it by what it lets through; then ModernPbr.hlsl adds the surface's own
// light. Both halves read the surface through GlassAt, so they agree to the bit.
//
// With t the transmission (the factor times its map's red), what passes is the base colour times t, none of it
// where the surface is metal, less what its face reflects (Schlick's Fresnel at the view's angle, from a
// dielectric's 4 % times KHR_materials_specular's factor). The surface's diffuse reflection is the share not
// transmitted, (1 − t) of it; its specular reflection is kept whole. A window shows its colours lit by the sky
// behind it by day and goes dark with it at night. Alpha stays coverage, as glTF says: where a BLEND material's
// alpha is a, the surface covers a of the pixel and the rest shows what is behind untouched; a MASK material is
// there or not by its cut-off. Not drawn: refraction, a rough glass's blur, the colour of the light it lets
// fall on the floor, and the volume's absorption (KHR_materials_ior and _volume are not read).
//
// Needs BaseTex and BaseSmp, MrTex and MrSmp, TransTex and TransSmp declared, ModernSurface.hlsli's Set and
// the material constants (ModernMaterial.hlsli).

#ifndef MODERN_TRANSMISSION_HLSLI
#define MODERN_TRANSMISSION_HLSLI

struct GlassCover
{
    float share;      // t: the share of the light the surface transmits rather than reflects diffusely
    float3 passes;    // what it multiplies the light behind it by, where it covers the pixel
    float coverage;   // how much of the pixel it covers: its alpha for BLEND, else 1
};

// `ng` the surface's normal towards the eye's side, `v` towards the eye; the coordinates as the vertices give them.
GlassCover GlassAt(float4 uv, float4 vertexColour, float3 ng, float3 v)
{
    float4 base = BaseTex.Sample(BaseSmp, Set(uv, TexSets.x)) * BaseColorFactor * vertexColour;
    if (Transmit.w >= 0.0) clip(base.a - Transmit.w);
    GlassCover g;
    g.share = saturate(Transmit.x * TransTex.Sample(TransSmp, Set(uv, Transmit.y)).r);
    float metallic = saturate(MrFactors.x * MrTex.Sample(MrSmp, Set(uv, TexSets.y)).b);
    float c = 1.0 - saturate(abs(dot(ng, v)));
    float fresnel = lerp(0.04 * Flags.w, Flags.w, c * c * c * c * c);
    g.passes = saturate(base.rgb * g.share * (1.0 - metallic) * (1.0 - fresnel));
    g.coverage = Transmit.z > 0.5 ? saturate(base.a) : 1.0;
    return g;
}

#endif
