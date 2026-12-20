// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernRenderer.Surfaces.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Numerics;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own: what a material asks of the surface shaders beyond glTF's model — its relief
/// (parallax occlusion from a height map), foliage's sway and light through the leaf, the large-scale
/// variation against tiling, the mark the prepass leaves for screen-space reflections, and hex
/// tiling.
/// </summary>
internal sealed unsafe partial class ModernRenderer
{
    Matrix4x4 surfaceViewProj;

    /// <summary>
    /// The vertex constants' sway for a material (ModernFoliage.hlsli): its extras' wind times
    /// <see cref="ModernSettings.FoliageWind"/> and the wind's speed (6 m/s, the clouds' default, is 1; capped
    /// at 2), the game's clock (the clouds', so a time gives one picture), and the direction the wind blows
    /// towards. Zero for anything that is not foliage.
    /// </summary>
    Vector4 SwayFor(GltfMaterial m)
    {
        if (!m.Foliage || m.Wind <= 0f || Settings.FoliageWind <= 0f) return Vector4.Zero;
        var c = Settings.Clouds;
        float strength = m.Wind * Settings.FoliageWind * Math.Clamp(c.WindSpeed / 6f, 0f, 2f);
        float yaw = (Settings.NorthYaw - (c.WindFrom + 180f)) * MathF.PI / 180f;
        float clock = (float)(((double)c.Seconds + c.ClockOffset) % 3600.0);
        return new Vector4(strength, clock, MathF.Cos(yaw), MathF.Sin(yaw));
    }

    /// <summary>The material constants' relief: the height map's span in engine units, the steps, the fade distance and self-shadowing.</summary>
    Vector4 ReliefFor(GltfMaterial m)
    {
        if (!m.HeightTexture.Present || m.HeightScale <= 0f || Settings.ParallaxSteps <= 0) return Vector4.Zero;
        return new Vector4(m.HeightScale * ModernMath.UnitsPerMetre, Settings.ParallaxSteps,
                           MathF.Max(Settings.ParallaxMetres, 1f) * ModernMath.UnitsPerMetre, Settings.ParallaxShadow ? 1 : 0);
    }

    /// <summary>Returns whether the large-scale variation goes over a material: the world's opaque surfaces, not water, glow or glass.</summary>
    bool MacroFor(GltfMaterial m) =>
        Settings.MacroVariation && !ModernWater.IsWater(m) && !Glows(m) && !m.SeenThrough;

    /// <summary>
    /// Hex tiling's constants for a material (ModernHex.hlsli; Vitomir's own): the cells per texture unit (0: a plain
    /// repeat), whether they turn (+2 when the occlusion map is the metal-roughness map, read once), the coordinate set
    /// they lie on, and what weights their blend — the height map on that set (the material's own, or for a decal its
    /// surface's), else the base color's brightness when it is on that set, else the cells' places alone. Only an
    /// opaque or blended material that asks (<c>extras.tiling</c> <c>hex</c>) gets it, when <see cref="ModernSettings.HexTiling"/>
    /// is on: not a cut-out (its alpha's shape must stay whole and the same in every pass), not foliage, not water.
    /// </summary>
    Vector4 TilingFor(GltfMaterial m)
    {
        if (m.Foliage || m.AlphaMode == GltfAlphaMode.Mask || ModernWater.IsWater(m)) return Vector4.Zero;
        // Course-keeping tiling (ours): x the courses to the tile, negative; y where the first joint lies; z the set; w 1 = the
        // courses' own joints (JointsFor). In every preset (its cost is a hash and reads with given gradients).
        if (m.Tiling is { Coursed: true } c) return new Vector4(-c.Courses, c.Phase, c.TexCoord, c.Joints is null ? 0f : 1f);
        if (!Settings.HexTiling || m.Tiling is not { Hex: true } t) return Vector4.Zero;
        int set = t.TexCoord;
        float weights = m.HeightTexture.Present ? (m.HeightTexture.TexCoord == set ? 1 : 0)
                      : t.Weights.Present ? 1
                      : 0;
        if (weights == 0 && m.BaseColorTexture.Present && m.BaseColorTexture.TexCoord == set) weights = 2;
        bool occlusionIsMr = m.OcclusionTexture.Present && m.OcclusionTexture == m.MetallicRoughnessTexture;
        return new Vector4(1f / t.Scale, (t.Rotate ? 1 : 0) + (occlusionIsMr ? 2 : 0), set, weights);
    }

    /// <summary>A coursed material's own joints (ModernCourses.hlsli; ours), four to a float4, the rest 2 (past every tile's v): none for any other.</summary>
    static (Vector4, Vector4, Vector4, Vector4) JointsFor(GltfMaterial m)
    {
        Span<float> j = stackalloc float[16];
        j.Fill(2f);
        if (m.Tiling is { Coursed: true, Joints: { } joints }) for (int i = 0; i < Math.Min(joints.Length, 16); i++) j[i] = joints[i];
        return (new(j[0], j[1], j[2], j[3]), new(j[4], j[5], j[6], j[7]), new(j[8], j[9], j[10], j[11]), new(j[12], j[13], j[14], j[15]));
    }

    /// <summary>Returns what the surface shader's height slot holds: the material's height map, else a decal's surface's, which weights its hex tiling's blend.</summary>
    static GltfTextureSlot ReliefOrWeights(GltfMaterial m) =>
        m.HeightTexture.Present ? m.HeightTexture : m.Tiling?.Weights ?? GltfTextureSlot.None;

    /// <summary>
    /// The prepass's mark for screen-space reflections (ModernPrepass.hlsl's Rough): the roughness factor, its
    /// map's coordinate set, whether open water, and the roughness above which nothing is traced (0: off).
    /// </summary>
    Vector4 ReflectionMark(GltfMaterial m)
    {
        if (!SsrOn || m.Foliage || Glows(m)) return Vector4.Zero;
        return new Vector4(m.RoughnessFactor, m.MetallicRoughnessTexture.TexCoord, ModernWater.IsWater(m) ? 1 : 0, Settings.SsrMaxRoughness);
    }
}
