// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.LevelCook;
using Vitomir.Engine.World;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;
using TextureKind = Vitomir.Platform.Render.Level.TextureKind;

namespace Vitomir.Render.Tests;

/// <summary>
/// Glass that transmits (<c>KHR_materials_transmission</c>; ModernTransmission.hlsli), drawn on the GPU: at night,
/// in front of a white glowing wall, a red pane of glass shows the wall red, where a red pane blended by its
/// alpha (the old way) only dims it; a pane whose transmission map is clear on one half and shut on the other
/// shows the wall through the one half and its own dark face on the other; and a green pane behind the red one
/// darkens what both are in front of, each multiplying in turn. A transmissive pane counts its first draw's
/// samplers on top of a blended pane's. And, without a GPU, glass is drawn with the blended surfaces and cast
/// with none, and the cook carries it into a level's material and back.
/// </summary>
[Collection("headless")]
public class ModernGlassFrameTests(Headless h)
{
    const int W = 320, H = 180;
    const float M = ModernMath.UnitsPerMetre;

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

    static readonly Vector4 Red = new(0.9f, 0.12f, 0.08f, 1f);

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

    /// <summary>The picture's mean color over 3 × 3 pixels round where the point (meters) is seen.</summary>
    Func<Vector3, Vector3> Render(GltfScene gltf, ModernSettings settings, out int samplers)
    {
        using var scene = new ModernScene(h.Gpu!, gltf);
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat) { CountSamplers = true };
        var pixels = renderer.RenderToImage(scene, Eye, W, H);
        samplers = renderer.LastSamplerDescriptors;
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        return p =>
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            var sum = Vector3.Zero;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int o = (Math.Clamp(y + dy, 0, H - 1) * W + Math.Clamp(x + dx, 0, W - 1)) * 4;
                    sum += new Vector3(pixels[o], pixels[o + 1], pixels[o + 2]);
                }
            return sum / 9f;
        };
    }

    static float Grey(Vector3 c) => (c.X + c.Y + c.Z) / 3f;

    [Fact]
    public void Red_glass_shows_the_wall_behind_it_red_where_a_blended_pane_only_dims_it()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var look = Render(Wall(), Night(), out _);
        var wall = look(new Vector3(0, 8, 5));
        var glass = look(new Vector3(-4.7f, 3, 2));
        var blended = look(new Vector3(0, 3, 2));
        Assert.True(wall.X > 80 && MathF.Abs(wall.X - wall.Y) < 15, $"the wall is white: {wall}");
        Assert.True(glass.X > 3 * glass.Y && glass.X > 3 * glass.Z, $"through the glass the wall is red: {glass}");
        Assert.True(glass.X > wall.X * 0.5f, $"and most of its light comes through: {glass}, the wall {wall}");
        Assert.True(blended.Y > blended.X * 0.7f, $"through the blended pane the wall is a dimmer white: {blended}");
    }

    [Fact]
    public void A_transmission_maps_red_lets_the_wall_through_where_it_is_bright_and_shuts_it_where_it_is_dark()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var look = Render(Wall(), Night(), out _);
        var open = look(new Vector3(3.5f, 3, 2));
        var shut = look(new Vector3(4.5f, 3, 2));
        Assert.True(open.X > 3 * open.Y, $"the clear half shows the wall red: {open}");
        Assert.True(Grey(shut) < Grey(open) * 0.3f, $"the shut half is its own face, dark at night: {shut}, the clear half {open}");
    }

    [Fact]
    public void Glass_behind_glass_multiplies_in_turn()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var look = Render(Wall(), Night(), out _);
        var red = look(new Vector3(-4.7f, 3, 2));            // through the red pane alone
        var both = look(new Vector3(-3.5f, 3, 2));           // through the red pane and the green one behind it
        Assert.True(Grey(both) < Grey(red) * 0.5f, $"red over green lets little through: {both}, red alone {red}");
    }

    [Fact]
    public void A_glass_pane_counts_its_first_draws_samplers_on_top_of_a_blended_panes()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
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
        Assert.True(materials.Materials[1].SeenThrough);
        Assert.False(materials.Materials[0].SeenThrough);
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
            Assert.DoesNotContain("transmission", plainText);   // a material that is not glass is written as before
            File.WriteAllText(Path.Combine(folder, "materials/lancet.json"), glassText);
            File.WriteAllText(Path.Combine(folder, "materials/stone.json"), plainText);
            var def = L2Material.Read(glassText);
            Assert.Equal((0.8f, 1), (def.TransmissionFactor, def.TransmissionTexture!.TexCoord));
            Assert.Contains(def.Maps(), m => m.Map == def.TransmissionTexture && !m.Srgb);
            var (loaded, files) = CellMaterials.Load(folder, ["materials/lancet.json", "materials/stone.json"]);
            Assert.Equal(0.8f, loaded.Materials[0].Transmission);
            Assert.True(loaded.Materials[0].TransmissionTexture.Present);
            Assert.Equal(1, loaded.Materials[0].TransmissionTexture.TexCoord);
            Assert.Contains("textures/t0_Data.ktx2", files);
            Assert.Equal((0f, false), (loaded.Materials[1].Transmission, loaded.Materials[1].TransmissionTexture.Present));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
