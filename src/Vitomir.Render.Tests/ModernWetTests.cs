// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>The weather on the surfaces</b> (Vitomir's own; the levels' request for wetness): the reader takes <c>extras.wet</c>,
/// the cook carries it into the L2 material and back and writes nothing where the glTF said nothing; foliage, open water,
/// glass and glows take no weather, and only a material with a height map holds water; a run's <c>VITOMIR_WETNESS</c> reads
/// as the weather. On the GPU: in the rain a rough stuff darkens; a stuff damp whatever the weather darkens in dry weather;
/// with the hollows filling, a floor changes where its height map is low and not where it is high; foliage stays as it is.
/// </summary>
[Collection("headless")]
public class ModernWetTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    [Fact]
    public void The_reader_takes_extras_wet_and_the_cook_carries_it_and_writes_nothing_where_nothing_was_said()
    {
        var m = new GltfMaterial { Name = "earth", Porosity = 0.9f, Damp = 0.4f, Puddles = false };
        var def = CellMaterials.Define(m, "earth", (_, _) => null, ground: true, passable: false);
        var back = L2Material.Read(def.Write()).Wet!;
        Assert.Equal((0.9f, 0.4f, false), (back.Porosity, back.Damp, back.Puddles));
        var auto = CellMaterials.Define(new GltfMaterial { Name = "sett", Damp = 0.5f }, "sett", (_, _) => null, ground: true, passable: false);
        Assert.Null(L2Material.Read(auto.Write()).Wet!.Porosity);                   // worked out by the renderer
        Assert.Null(CellMaterials.Define(new GltfMaterial { Name = "plain" }, "plain", (_, _) => null, ground: false, passable: false).Wet);
        Assert.Null(L2Material.Read("""{"name": "old"}""").Wet);
        Assert.DoesNotContain("\"damp\"", new L2Material { Name = "x", Wet = new L2Wet { Porosity = 0.5f } }.Write());
    }

    [Fact]
    public void Foliage_water_glass_and_glows_take_no_weather_and_only_a_height_map_holds_water()
    {
        var stone = new GltfMaterial { Name = "stone", HeightTexture = new GltfTextureSlot(0, 0) };
        Assert.Equal(new Vector4(-1, 0, 1, 1), ModernRenderer.WetFor(stone));
        Assert.Equal(0f, ModernRenderer.WetFor(new GltfMaterial { Name = "render" }).Z);                       // no height map: no standing water
        Assert.Equal(0f, ModernRenderer.WetFor(new GltfMaterial { Name = "stone", HeightTexture = new GltfTextureSlot(0, 0), Puddles = false }).Z);
        Assert.Equal(0f, ModernRenderer.WetFor(new GltfMaterial { Name = "leaves", Foliage = true }).W);
        Assert.Equal(0f, ModernRenderer.WetFor(new GltfMaterial { Name = "pane", Transmission = 1 }).W);
        Assert.Equal(0f, ModernRenderer.WetFor(new GltfMaterial { Name = "flame", EmissiveFactor = Vector3.One }).W);
        Assert.Equal(0f, ModernRenderer.WetFor(new GltfMaterial { Name = "water_river" }).W);
        var rain = new ModernSettings { Wetness = 0.8f, Puddles = 0.5f };
        Assert.Equal(new Vector4(0.8f, 1, 0, 0), ModernRenderer.WetMark(stone, rain));
        Assert.Equal(Vector4.Zero, ModernRenderer.WetMark(new GltfMaterial { Name = "leaves", Foliage = true }, rain));
        Assert.Equal(new Vector4(0.6f, 0, 0, 0), ModernRenderer.WetMark(new GltfMaterial { Name = "foot", Damp = 0.6f }, new ModernSettings()));
        // A run's weather: w, or w and the puddles; nonsense is none.
        Assert.Equal((0.7f, 0.7f), Vitomir.Platform.Render.CellLooks.WeatherFrom("0.7"));
        Assert.Equal((1f, 0.25f), Vitomir.Platform.Render.CellLooks.WeatherFrom("1.5,0.25"));
        Assert.Null(Vitomir.Platform.Render.CellLooks.WeatherFrom("wet"));
        Assert.Null(Vitomir.Platform.Render.CellLooks.WeatherFrom(null));
        Assert.Equal((0f, 0f), (new ModernSettings().Wetness, new ModernSettings().Puddles));   // dry by default
    }

    // ---- On the GPU ----

    const int W = 320, H = 240;

    /// <summary>A floor square at z 0 from (x0, y0) to (x1, y1) metres, facing up, its texture coordinates one tile across.</summary>
    static void Floor(GltfScene s, float x0, float x1, float y0, float y1, int material)
    {
        var a = new Vector3(x0, y0, 0) * M; var b = new Vector3(x1, y0, 0) * M; var c = new Vector3(x1, y1, 0) * M; var d = new Vector3(x0, y1, 0) * M;
        var n = Vector3.UnitZ; var t = new Vector4(1, 0, 0, 1);
        var vs = new[]
        {
            new ModernVertex { Position = a, Normal = n, Tangent = t, Uv0 = new Vector2(0, 1), Color = 0xffffffff },
            new ModernVertex { Position = b, Normal = n, Tangent = t, Uv0 = new Vector2(1, 1), Color = 0xffffffff },
            new ModernVertex { Position = c, Normal = n, Tangent = t, Uv0 = new Vector2(1, 0), Color = 0xffffffff },
            new ModernVertex { Position = d, Normal = n, Tangent = t, Uv0 = new Vector2(0, 0), Color = 0xffffffff },
        };
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = a, Max = c });
        s.Min = Vector3.Min(s.Min, a); s.Max = Vector3.Max(s.Max, c);
    }

    /// <summary>
    /// Four floors side by side ahead of the eye, grey and rough: plain stone; stone damp whatever the weather; foliage; and
    /// paving with a height map low (0.1) on its left half and high (0.9) on its right, which holds water.
    /// </summary>
    static GltfScene Floors()
    {
        var s = new GltfScene();
        var rgba = new byte[16 * 16 * 4];
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int o = (y * 16 + x) * 4;
                rgba[o] = rgba[o + 1] = rgba[o + 2] = (byte)(x < 8 ? 25 : 230); rgba[o + 3] = 255;
            }
        s.Images.Add(new GltfImage { Name = "heights", Width = 16, Height = 16, Rgba = rgba });
        s.Textures.Add(new GltfTexture(0, true, true));
        Vector4 grey = new(0.45f, 0.45f, 0.45f, 1);
        s.Materials.Add(new GltfMaterial { Name = "stone", BaseColorFactor = grey, MetallicFactor = 0, RoughnessFactor = 0.9f });
        s.Materials.Add(new GltfMaterial { Name = "damp stone", BaseColorFactor = grey, MetallicFactor = 0, RoughnessFactor = 0.9f, Damp = 0.8f });
        s.Materials.Add(new GltfMaterial { Name = "moss", BaseColorFactor = grey, MetallicFactor = 0, RoughnessFactor = 0.9f, Foliage = true, Translucency = 0 });
        s.Materials.Add(new GltfMaterial
        {
            Name = "paving", BaseColorFactor = grey, MetallicFactor = 0, RoughnessFactor = 0.9f,
            HeightTexture = new GltfTextureSlot(0, 0), HeightScale = 0.0001f * M,   // a height map, its relief too small to move anything
        });
        Floor(s, -3.2f, -1.6f, 2, 5, 0);
        Floor(s, -1.6f, 0, 2, 5, 1);
        Floor(s, 0, 1.6f, 2, 5, 2);
        Floor(s, 1.6f, 3.2f, 2, 5, 3);
        return s;
    }

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -1, 2.5f) * M, Yaw = 90, Pitch = -35 };

    Func<Vector3, float> Render(float wetness, float puddles)
    {
        var settings = new ModernSettings
        {
            SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
            Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false, MacroVariation = false, ParallaxSteps = 0,
            Wetness = wetness, Puddles = puddles,
        };
        using var scene = new ModernScene(h.Gpu!, Floors());
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        var pixels = renderer.RenderToImage(scene, Eye, W, H);
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        return p =>
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            float sum = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int o = (Math.Clamp(y + dy, 0, H - 1) * W + Math.Clamp(x + dx, 0, W - 1)) * 4;
                    sum += (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
                }
            return sum / 9f;
        };
    }

    [Fact]
    public void Rain_darkens_rough_stone_damp_stone_is_dark_in_dry_weather_foliage_stays_and_water_stands_only_in_the_hollows()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var dry = Render(0f, 0f);
        var wet = Render(1f, 0f);
        var pooled = Render(0f, 0.5f);
        Vector3 stone = new(-2.4f, 3.5f, 0), damp = new(-0.8f, 3.5f, 0), moss = new(0.8f, 3.5f, 0), low = new(2.0f, 3.5f, 0), high = new(2.8f, 3.5f, 0);
        Assert.True(wet(stone) < 0.88f * dry(stone), $"stone: dry {dry(stone):0.0}, wet {wet(stone):0.0}");
        Assert.True(dry(damp) < 0.9f * dry(stone), $"dry weather: damp stone {dry(damp):0.0}, stone {dry(stone):0.0}");
        Assert.True(MathF.Abs(wet(moss) - dry(moss)) <= 2f, $"moss: dry {dry(moss):0.0}, wet {wet(moss):0.0}");
        // The hollows half full and the rest dry: the low half changes, the high half is as it was.
        Assert.True(MathF.Abs(pooled(low) - dry(low)) > 8f, $"low paving: dry {dry(low):0.0}, pooled {pooled(low):0.0}");
        Assert.True(MathF.Abs(pooled(high) - dry(high)) <= 2f, $"high paving: dry {dry(high):0.0}, pooled {pooled(high):0.0}");
    }
}
