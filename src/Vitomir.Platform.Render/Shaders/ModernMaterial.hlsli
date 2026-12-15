// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The modern path's material constants (ours), shared by the surfaces (ModernPbr.hlsl) and glass's first draw
// (ModernGlassFilter.hlsl), so the two read one material alike. ModernRenderer's MaterialUniforms matches it.

#ifndef MODERN_MATERIAL_HLSLI
#define MODERN_MATERIAL_HLSLI

cbuffer Material : register(b1, space3)
{
    float4 BaseColorFactor;
    float4 MrFactors;       // x metallic, y roughness, z normal scale, w occlusion strength
    float4 Emissive;        // rgb emissive (strength applied); w: 0, or 1 + the waves' time for open water (ModernWater.hlsli)
    float4 TexSets;         // coordinate set of base, metal-rough, normal, occlusion
    float4 Flags;           // x: emissive set; y: 1 = has a normal map; z: 1 = blended by its alpha, 2 = glass's own light
                            // (the second of its two draws, ModernTransmission.hlsli); w: specular factor (KHR_materials_specular)
    float4 Relief;          // ours: x the height map's span (engine units; 0: none); y parallax's most steps (0: off); z the distance it is gone at (units); w 1 = it shadows itself
    float4 Leaf;            // ours: x 1 = foliage; y its translucency; z 1 = the large-scale variation; w the height map's coordinate set
    float4 Tiling;          // ours (ModernHex.hlsli): x cells per texture unit (0: a plain repeat); y 1 = the cells turn, +2 = the
                            // occlusion map is the metal-roughness map (read once); z the coordinate set the cells lie on; w what weights the
                            // blend: 0 nothing, 1 the height map (slot 10: the material's own, or a decal's surface's), 2 the base colour's brightness
    float4 Transmit;        // glass (KHR_materials_transmission; ModernTransmission.hlsli): x the factor (0: none); y its map's coordinate
                            // set (or, for a material that is not glass, the diffuse transmission's map's: the two share the slot); z 1 = the
                            // base colour's alpha is coverage (BLEND); w the cut-off (MASK; −1: none)
    float4 Through;         // wax and thin cloth (KHR_materials_diffuse_transmission; ModernPbr.hlsl): rgb the colour the light through it
                            // takes; w the factor (0: none), times its map's alpha (the transmission slot's)
};

#endif
