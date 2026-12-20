// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Soft shadows from the lights</b> (Vitomir's own; a request of the levels' about a fitting's facets in a small light's
/// shadow): the presets keep the hard filter at <c>low</c> and <c>medium</c> and soften from <c>high</c> up; on the GPU, a
/// light a metre over a floor with a small square plate 20 cm under it throws the plate's shadow with a penumbra about the
/// width the light's size makes (some 12 cm), where the hard filter's is a couple of centimetres; the shadow's middle is as
/// dark and the open floor as lit either way.
/// </summary>
[Collection("headless")]
public class ModernSoftLightShadowTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    [Fact]
    public void The_presets_keep_the_hard_filter_at_low_and_medium_and_soften_from_high_up()
    {
        var all = Enum.GetValues<ModernQuality>().Select(ModernQualityPreset.For).ToArray();
        Assert.Equal([0, 0, 12, 16], all.Select(p => p.LightShadowTaps).ToArray());
        Assert.Equal(0, new ModernSettings().LightShadowTaps);   // the renderer's defaults are medium's
    }

    static void Quad(GltfScene s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int material)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var t = new Vector4(Vector3.Normalize(b - a), 1);
        var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M, });
        s.Min = Vector3.Min(s.Min, Vector3.Min(a, c) * M); s.Max = Vector3.Max(s.Max, Vector3.Max(a, c) * M);
    }

    [Fact]
    public void A_small_lights_shadow_has_a_penumbra_its_size_makes_where_the_hard_filters_is_sharp()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        GltfScene Room(bool plate)
        {
            var s = new GltfScene();
            s.Materials.Add(new GltfMaterial { Name = "floor", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
            Quad(s, new(-3, -3, 0), new(3, -3, 0), new(3, 3, 0), new(-3, 3, 0), 0);
            // The plate: 20 cm square, 20 cm under the light (so its shadow on the floor is a metre square).
            if (plate) Quad(s, new(-0.1f, -0.1f, 0.8f), new(0.1f, -0.1f, 0.8f), new(0.1f, 0.1f, 0.8f), new(-0.1f, 0.1f, 0.8f), 0);
            return s;
        }
        var eye = new FreeCamera { Position = new Vector3(0, -1.2f, 2.6f) * M, Yaw = 90, Pitch = -62 };
        // Along the floor from the shadow's middle out across its edge at x = 0.5 m, every centimetre from 0.2 m to 0.8 m.
        // A dim light, so the picture stays in the tone curve's straight part and a pixel's value is the light reaching it.
        float[] Across(GltfScene room, int taps, float size = 0f)
        {
            var settings = new ModernSettings
            {
                SunElevation = 40, SunIntensity = 0.0001f, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false,
                SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = false,
                LightShadows = 1, LightShadowResolution = 512, LightShadowTaps = taps, LightRadiusMetres = 0.03f,
            };
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            scene.Lights.Add(new ModernPointLight(new Vector3(0, 0, 1.0f) * M, Vector3.One * 0.8f, 6 * M, Size: size * M));
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            const int W = 400, H = 300;
            var pixels = renderer.RenderToImage(scene, eye, W, H);
            var vp = ModernRenderer.ViewProjection(eye, (float)W / H);
            return [.. Enumerable.Range(0, 61).Select(k =>
            {
                var c = Vector4.Transform(new Vector4(new Vector3(0.2f + k * 0.01f, 0, 0) * M, 1), vp);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
            })];
        }
        var open = Across(Room(false), 0);
        // The share of the light reaching each point: the plate's picture over the open floor's.
        float[] Lit(int taps, float size = 0f) => [.. Across(Room(true), taps, size).Select((g, k) => g / MathF.Max(open[k], 1f))];
        // How wide the edge's blend is: the centimetres where between 20% and 80% of the light gets through.
        static int Penumbra(float[] lit) => lit.Count(f => f > 0.2f && f < 0.8f);
        static string Row(float[] lit) => string.Join(" ", lit.Select(f => f.ToString("0.00")));
        Assert.True(open.Min() > 20f, $"the open floor too dark to measure: {open.Min():0.0}");
        var hard = Lit(0);
        var soft = Lit(16);
        Assert.True(hard.Take(10).Max() < 0.05f && hard.TakeLast(10).Min() > 0.9f, $"hard: {Row(hard)}");
        Assert.True(Penumbra(hard) <= 4, $"hard penumbra {Penumbra(hard)} cm: {Row(hard)}");
        Assert.True(Penumbra(soft) is >= 7 and <= 20, $"soft penumbra {Penumbra(soft)} cm: {Row(soft)}");
        // The blend straddles the hard edge, and the shadow's middle and the open floor are as they were.
        int half = Array.FindIndex(soft, f => f >= 0.5f);
        Assert.InRange(half, 25, 35);
        Assert.True(soft.Take(10).Max() < 0.05f && soft.TakeLast(10).Min() > 0.9f, $"soft: {Row(soft)}");
        // A light's own size (a level's "size": a candle's flame smaller than the preset's 3 cm, a torch's larger) makes its own
        // penumbra, the preset's radius standing for a light that gives none; the hard filter has none either way.
        var candle = Lit(16, 0.015f);
        var torch = Lit(16, 0.05f);
        Assert.True(Penumbra(candle) < Penumbra(soft) && Penumbra(soft) < Penumbra(torch),
                    $"penumbrae {Penumbra(candle)}, {Penumbra(soft)}, {Penumbra(torch)} cm: {Row(candle)} | {Row(torch)}");
        Assert.True(Penumbra(Lit(0, 0.05f)) <= 4, "the hard filter took the light's size");
    }
}
