// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using SDL;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Level;
using Vitomir.Platform.Render.Modern;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// Glass that transmits (<c>KHR_materials_transmission</c>; ModernTransmission.hlsli) in the platform's renderer:
/// read from a glTF, carried through a cooked level's material, drawn with the blended surfaces and cast with
/// none; and on the GPU (headless; skipped without a device), at night in front of a white glowing wall, a red pane
/// shows the wall red where a pane blended by its alpha only dims it, a pane's transmission map lets the wall
/// through where it is bright and shuts it where it is dark, glass behind glass multiplies in turn, and a glass pane
/// counts its first draw's samplers on top of a blended pane's.
/// </summary>
[Collection(GpuCollection.Name)]
public sealed class GlassTests
{
    const int W = 320, H = 180;
    const float M = ModernMath.UnitsPerMetre;
    static readonly Vector4 Red = new(0.9f, 0.12f, 0.08f, 1f);

    // ----- without a GPU -----

    [Fact]
    public void Glass_reads_KHR_materials_transmission_its_factor_and_map_and_a_file_that_requires_it_is_not_warned_of()
    {
        var png = Path.Combine(Path.GetTempPath(), $"vitomir-glass-{Guid.NewGuid():N}.png");
        Png.Write(png, 1, 1, [255, 255, 255, 255]);
        var uri = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(png));
        File.Delete(png);
        string Gltf(string extension, string required) => $$"""
            { "asset": { "version": "2.0" }, {{required}}
              "images": [ { "uri": "{{uri}}" } ], "textures": [ { "source": 0 } ],
              "materials": [ { "name": "lancet", "alphaMode": "BLEND",
                               "pbrMetallicRoughness": { "baseColorFactor": [0.9, 0.12, 0.08, 0.6] }{{extension}} } ] }
            """;
        var glass = GltfReader.Read(Encoding.UTF8.GetBytes(Gltf("""
            , "extensions": { "KHR_materials_transmission": { "transmissionFactor": 0.85, "transmissionTexture": { "index": 0, "texCoord": 1 } } }
            """, """ "extensionsRequired": ["KHR_materials_transmission"], """)), Path.GetTempPath());
        var m = Assert.Single(glass.Materials);
        Assert.Equal(0.85f, m.Transmission);
        Assert.Equal(new GltfTextureSlot(0, 1), m.TransmissionTexture);
        Assert.Equal(GltfAlphaMode.Blend, m.AlphaMode);   // the file's: its alpha is coverage
        Assert.True(m.SeenThrough);
        Assert.DoesNotContain(glass.Warnings, w => w.Contains("required extension"));
        Assert.Equal(new Vector4(0.85f, 1, 1, -1), ModernRenderer.TransmitFor(m));
        var plain = Assert.Single(GltfReader.Read(Encoding.UTF8.GetBytes(Gltf("", "")), Path.GetTempPath()).Materials);
        Assert.Equal((0f, false), (plain.Transmission, plain.TransmissionTexture.Present));
    }

    [Fact]
    public void Glass_is_drawn_with_the_blended_surfaces_and_casts_no_shadow()
    {
        var materials = new GltfScene();
        materials.Materials.Add(new GltfMaterial { Name = "stone" });
        materials.Materials.Add(new GltfMaterial { Name = "glass", Transmission = 0.9f });   // OPAQUE: its alpha is coverage, and it covers
        materials.Materials.Add(new GltfMaterial { Name = "pane", AlphaMode = GltfAlphaMode.Blend });
        var draws = new ModernScene.Draw[]
        {
            new(0, 3, 0, new Vector3(0, 0, 0), new Vector3(1, 1, 1)),
            new(3, 3, 1, new Vector3(5, 0, 0), new Vector3(6, 1, 1)),
            new(6, 3, 2, new Vector3(2, 0, 0), new Vector3(3, 1, 1)),
        };
        var planes = new Vector4[6];
        for (int i = 0; i < 6; i++) planes[i] = new Vector4(0, 0, 0, 1);
        var order = new ModernDrawOrder();
        order.See(draws, materials, planes, Vector3.Zero);
        Assert.Equal([draws[0]], order.Opaque[0]);
        Assert.Equal([draws[1], draws[2]], order.Blended);     // farthest first
        Assert.Equal([draws[0]], order.Cast(draws, materials));
    }

    [Fact]
    public void The_cook_carries_glass_into_a_levels_material_and_back()
    {
        var glass = new GltfMaterial { Name = "lancet", BaseColorFactor = Red, Transmission = 0.8f, TransmissionTexture = new GltfTextureSlot(0, 1) };
        var plain = new GltfMaterial { Name = "stone" };
        var kinds = new List<TextureKind>();
        L2MaterialMap? Map(GltfTextureSlot slot, TextureKind kind)
        {
            if (!slot.Present) return null;
            kinds.Add(kind);
            return new L2MaterialMap { File = $"textures/t{slot.Texture}_{kind}.ktx2", TexCoord = slot.TexCoord };
        }
        var folder = Path.Combine(Path.GetTempPath(), $"vitomir-glass-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "materials"));
        try
        {
            var glassText = CellMaterials.Define(glass, glass.Name, Map, ground: false, passable: false).Write();
            var plainText = CellMaterials.Define(plain, plain.Name, Map, ground: true, passable: false).Write();
            Assert.Equal([TextureKind.Data], kinds);
            Assert.DoesNotContain("transmission", plainText);
            File.WriteAllText(Path.Combine(folder, "materials/lancet.json"), glassText);
            File.WriteAllText(Path.Combine(folder, "materials/stone.json"), plainText);
            var (loaded, files) = CellMaterials.Load(folder, ["materials/lancet.json", "materials/stone.json"]);
            Assert.Equal((0.8f, true, 1), (loaded.Materials[0].Transmission, loaded.Materials[0].TransmissionTexture.Present, loaded.Materials[0].TransmissionTexture.TexCoord));
            Assert.Contains("textures/t0_Data.ktx2", files);
            Assert.Equal((0f, false), (loaded.Materials[1].Transmission, loaded.Materials[1].TransmissionTexture.Present));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    // ----- on the GPU -----

    /// <summary>A vertical quad in the x–z plane at <paramref name="y"/> meters, facing −y (the eye), u along +x, v down.</summary>
    static void Pane(GltfScene s, float x0, float x1, float y, float z0, float z1, int material)
    {
        var o = new Vector3(x0 * M, y * M, z0 * M);
        var u = new Vector3((x1 - x0) * M, 0, 0);
        var v = new Vector3(0, 0, (z1 - z0) * M);
        var n = -Vector3.UnitY;
        var t = new Vector4(1, 0, 0, 1);
        var vs = new[]
        {
            new ModernVertex { Position = o, Normal = n, Tangent = t, Uv0 = new Vector2(0, 1), Color = 0xffffffff },
            new ModernVertex { Position = o + u, Normal = n, Tangent = t, Uv0 = new Vector2(1, 1), Color = 0xffffffff },
            new ModernVertex { Position = o + u + v, Normal = n, Tangent = t, Uv0 = new Vector2(1, 0), Color = 0xffffffff },
            new ModernVertex { Position = o + v, Normal = n, Tangent = t, Uv0 = new Vector2(0, 0), Color = 0xffffffff },
        };
        var min = Vector3.Min(o, o + u + v);
        var max = Vector3.Max(o, o + u + v);
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = min, Max = max });
        s.Min = Vector3.Min(s.Min, min); s.Max = Vector3.Max(s.Max, max);
    }

    /// <summary>A 16 × 16 map: its left half (u &lt; ½) <paramref name="left"/> in every channel, its right half <paramref name="right"/>.</summary>
    static int Halves(GltfScene s, byte left, byte right)
    {
        var rgba = new byte[16 * 16 * 4];
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                byte c = x < 8 ? left : right;
                int o = (y * 16 + x) * 4;
                rgba[o] = rgba[o + 1] = rgba[o + 2] = c; rgba[o + 3] = 255;
            }
        s.Images.Add(new GltfImage { Name = $"image{s.Images.Count}", Width = 16, Height = 16, Rgba = rgba });
        s.Textures.Add(new GltfTexture(s.Images.Count - 1, false, false));
        return s.Textures.Count - 1;
    }

    /// <summary>
    /// A white glowing wall 14 m ahead of the eye; 9 m ahead, three panes 2 m square: red glass on the left (and 2 m
    /// behind its right half a green one), red blended by an alpha of 0.6 in the middle, red glass whose map lets light
    /// through its left half only on the right.
    /// </summary>
    static GltfScene Wall()
    {
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "wall", BaseColorFactor = new Vector4(0, 0, 0, 1), MetallicFactor = 0, RoughnessFactor = 1,
                                           EmissiveFactor = Vector3.One, EmissiveStrength = 0.5f, DoubleSided = true });
        s.Materials.Add(new GltfMaterial { Name = "red glass", BaseColorFactor = Red, MetallicFactor = 0, RoughnessFactor = 0.1f, Transmission = 1f, DoubleSided = true });
        s.Materials.Add(new GltfMaterial { Name = "red blended", BaseColorFactor = Red with { W = 0.6f }, MetallicFactor = 0, RoughnessFactor = 0.1f,
                                           AlphaMode = GltfAlphaMode.Blend, DoubleSided = true });
        int half = Halves(s, 255, 0);
        s.Materials.Add(new GltfMaterial { Name = "red glass, half", BaseColorFactor = Red, MetallicFactor = 0, RoughnessFactor = 0.1f, Transmission = 1f,
                                           TransmissionTexture = new GltfTextureSlot(half, 0), DoubleSided = true });
        s.Materials.Add(new GltfMaterial { Name = "green glass", BaseColorFactor = new Vector4(0.1f, 0.9f, 0.1f, 1), MetallicFactor = 0, RoughnessFactor = 0.1f,
                                           Transmission = 1f, DoubleSided = true });
        Pane(s, -10, 10, 8, 0, 8, 0);
        Pane(s, -5, -3, 3, 1, 3, 1);
        Pane(s, -5, -2.5f, 5, 0.5f, 3.5f, 4);
        Pane(s, -1, 1, 3, 1, 3, 2);
        Pane(s, 3, 5, 3, 1, 3, 3);
        return s;
    }

    static ModernSettings Night() => new()
    {
        SunElevation = 40, SunIntensity = 0.02f, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false,
        AmbientOcclusion = false, SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false,
    };

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -6 * M, 2 * M), Yaw = 90, Pitch = 0 };

    /// <summary>The picture's mean color over 3 × 3 pixels round where each point (meters) is seen; the frame's counted samplers.</summary>
    static Vector3[] Render(GltfScene gltf, ModernSettings settings, out int samplers, params Vector3[] points)
    {
        var gpu = Stills.Device();                                      // the run's one (the collection draws one test at a time)
        {
            byte[] pixels;
            using (var scene = new ModernScene(gpu, gltf))
            using (var renderer = new ModernRenderer(gpu, settings, gpu.ColorFormat) { CountSamplers = true })
            {
                pixels = renderer.RenderToImage(scene, Eye, W, H);
                samplers = renderer.LastSamplerDescriptors;
            }
            bool bgra = gpu.ColourIsBgra;
            var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
            return [.. points.Select(p =>
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), vp);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                var sum = Vector3.Zero;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int o = (Math.Clamp(y + dy, 0, H - 1) * W + Math.Clamp(x + dx, 0, W - 1)) * 4;
                        sum += bgra ? new Vector3(pixels[o + 2], pixels[o + 1], pixels[o]) : new Vector3(pixels[o], pixels[o + 1], pixels[o + 2]);
                    }
                return sum / 9f;
            })];
        }
    }

    static float Grey(Vector3 c) => (c.X + c.Y + c.Z) / 3f;

    [Fact]
    public void At_night_red_glass_shows_the_wall_red_its_map_shuts_it_and_glass_behind_glass_multiplies()
    {
        var p = Render(Wall(), Night(), out _,
                       new Vector3(0, 8, 5), new Vector3(-4.7f, 3, 2), new Vector3(0, 3, 2), new Vector3(3.5f, 3, 2), new Vector3(4.5f, 3, 2), new Vector3(-3.5f, 3, 2));
        var (wall, glass, blended, open, shut, both) = (p[0], p[1], p[2], p[3], p[4], p[5]);
        Assert.True(wall.X > 80 && MathF.Abs(wall.X - wall.Y) < 15, $"the wall is white: {wall}");
        Assert.True(glass.X > 3 * glass.Y && glass.X > 3 * glass.Z, $"through the glass the wall is red: {glass}");
        Assert.True(glass.X > wall.X * 0.5f, $"and most of its light comes through: {glass}, the wall {wall}");
        Assert.True(blended.Y > blended.X * 0.7f, $"through the blended pane the wall is a dimmer white: {blended}");
        Assert.True(open.X > 3 * open.Y, $"the map's clear half shows the wall red: {open}");
        Assert.True(Grey(shut) < Grey(open) * 0.3f, $"its shut half is its own face, dark at night: {shut}, the clear half {open}");
        Assert.True(Grey(both) < Grey(glass) * 0.5f, $"red over green lets little through: {both}, red alone {glass}");
    }

    [Fact]
    public void A_glass_pane_counts_its_first_draws_samplers_on_top_of_a_blended_panes()
    {
        GltfScene One(bool glass)
        {
            var s = new GltfScene();
            s.Materials.Add(new GltfMaterial { Name = "wall", BaseColorFactor = new Vector4(0.5f, 0.5f, 0.5f, 1), RoughnessFactor = 0.9f });
            s.Materials.Add(glass ? new GltfMaterial { Name = "glass", BaseColorFactor = Red, RoughnessFactor = 0.1f, Transmission = 1f }
                                  : new GltfMaterial { Name = "pane", BaseColorFactor = Red with { W = 0.6f }, RoughnessFactor = 0.1f, AlphaMode = GltfAlphaMode.Blend });
            Pane(s, -10, 10, 8, 0, 8, 0);
            Pane(s, -1, 1, 3, 1, 3, 1);
            return s;
        }
        var plain = new ModernSettings { SunAzimuth = 180, SunElevation = 60, Shadows = false, AmbientOcclusion = false };
        Render(One(glass: false), plain, out int blended);
        Render(One(glass: true), plain, out int glass);
        Assert.Equal(blended + 4, glass);
    }
}
