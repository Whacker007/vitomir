// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitomir.LevelCook;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Detail maps</b> (Vitomir's own; the levels' request): the glTF reader takes <c>extras.detail</c> with the
/// contract's defaults, materials naming the same pictures share a layer and the layers are packed at one size with their
/// mips; the cook's definition carries the detail into the L2 material and back, an older material has none, and a
/// package's detail maps load whole or, mismatched, not at all; the presets leave them out at <c>low</c>, give half their
/// reach at <c>medium</c> and all of it above. On the GPU, a detail map's lightness shows on a wall near the eye and is
/// gone on one past its fade, from RGBA layers (a glTF read whole) and from BC7 layers (a cooked level's) alike, and not
/// at all with detail maps off.
/// </summary>
[Collection("headless")]
public class ModernDetailTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    static byte[] Png(int w, int ht, Func<int, int, (byte, byte, byte)> at)
    {
        var rgba = new byte[w * ht * 4];
        for (int y = 0; y < ht; y++)
            for (int x = 0; x < w; x++)
            {
                var (r, g, b) = at(x, y);
                int o = (y * w + x) * 4;
                rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
            }
        var path = Path.Combine(Path.GetTempPath(), $"vitomir-detail-test-{Guid.NewGuid():N}.png");
        Vitomir.Engine.Levels.Export.PngEncoder.Write(path, w, ht, rgba);
        var bytes = File.ReadAllBytes(path);
        File.Delete(path);
        return bytes;
    }

    /// <summary>A quad's glTF with three materials: two naming the same detail pictures (one with every key, one with none but the pictures), one naming another normal map.</summary>
    static byte[] Gltf()
    {
        var images = new JsonArray(
            new JsonObject { ["uri"] = "data:image/png;base64," + Convert.ToBase64String(Png(8, 8, (x, y) => ((byte)(x * 30), (byte)(y * 30), 255))) },
            new JsonObject { ["uri"] = "data:image/png;base64," + Convert.ToBase64String(Png(32, 32, (x, y) => ((byte)(x < 16 ? 64 : 192), 0, 0))) },
            new JsonObject { ["uri"] = "data:image/png;base64," + Convert.ToBase64String(Png(16, 16, (x, y) => (128, 128, 255))) },
            new JsonObject { ["uri"] = "data:image/png;base64," + Convert.ToBase64String(Png(4, 4, (x, y) => (200, 200, 200))) });
        var textures = new JsonArray(new JsonObject { ["source"] = 0 }, new JsonObject { ["source"] = 1 }, new JsonObject { ["source"] = 2 }, new JsonObject { ["source"] = 3 });
        float[] pos = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0], uv = [0, 0, 1, 0, 1, 1, 0, 1];
        var bin = new MemoryStream();
        foreach (var f in pos.Concat(uv)) bin.Write(BitConverter.GetBytes(f));
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.Write(BitConverter.GetBytes(i));
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["images"] = images, ["textures"] = textures,
            ["materials"] = new JsonArray(
                new JsonObject
                {
                    ["name"] = "sandstone", ["normalTexture"] = new JsonObject { ["index"] = 3, ["texCoord"] = 0 },
                    ["extras"] = new JsonObject { ["detail"] = new JsonObject
                    {
                        ["normal"] = new JsonObject { ["index"] = 0 }, ["roughness"] = new JsonObject { ["index"] = 1 },
                        ["scale"] = 6, ["strength"] = 0.7, ["fadeStart"] = 2, ["fadeEnd"] = 6,
                    } },
                },
                new JsonObject
                {
                    ["name"] = "sandstone, worn",
                    ["extras"] = new JsonObject { ["detail"] = new JsonObject { ["normal"] = new JsonObject { ["index"] = 0 }, ["roughness"] = new JsonObject { ["index"] = 1 } } },
                },
                new JsonObject
                {
                    ["name"] = "oak",
                    ["extras"] = new JsonObject { ["detail"] = new JsonObject { ["normal"] = new JsonObject { ["index"] = 2 }, ["colour"] = new JsonObject { ["index"] = 3 } } },
                },
                new JsonObject { ["name"] = "plaster", ["extras"] = new JsonObject { ["detail"] = new JsonObject { ["scale"] = 4 } } }),
            ["meshes"] = new JsonArray(new JsonObject
            {
                ["primitives"] = new JsonArray(new JsonObject { ["attributes"] = new JsonObject { ["POSITION"] = 0, ["TEXCOORD_0"] = 1 }, ["indices"] = 2, ["material"] = 0 }),
            }),
            ["nodes"] = new JsonArray(new JsonObject { ["mesh"] = 0 }),
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
            ["scene"] = 0,
            ["accessors"] = new JsonArray(
                new JsonObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = 4, ["type"] = "VEC3", ["min"] = new JsonArray(0, 0, 0), ["max"] = new JsonArray(1, 1, 0) },
                new JsonObject { ["bufferView"] = 1, ["componentType"] = 5126, ["count"] = 4, ["type"] = "VEC2" },
                new JsonObject { ["bufferView"] = 2, ["componentType"] = 5123, ["count"] = 6, ["type"] = "SCALAR" }),
            ["bufferViews"] = new JsonArray(
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = 48 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 48, ["byteLength"] = 32 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 80, ["byteLength"] = 12 }),
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length, ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bin.ToArray()) }),
        };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    [Fact]
    public void The_reader_takes_extras_detail_and_materials_naming_the_same_pictures_share_a_layer_packed_at_one_size()
    {
        var scene = GltfReader.Read(Gltf(), Path.GetTempPath());
        var stone = scene.Materials[0].Detail!;
        Assert.Equal((6f, 0.7f, 2f, 6f, 0), (stone.Scale, stone.Strength, stone.FadeStart, stone.FadeEnd, stone.TexCoord));
        var worn = scene.Materials[1].Detail!;
        Assert.Equal((8f, 1f, 1f, 4f), (worn.Scale, worn.Strength, worn.FadeStart, worn.FadeEnd));   // the contract's defaults
        Assert.Equal(stone.Layer, worn.Layer);                                                       // the same pictures: one layer
        Assert.Equal(1, scene.Materials[2].Detail!.Layer);
        Assert.False(scene.Materials[2].Detail!.Roughness.Present);
        Assert.Null(scene.Materials[3].Detail);                                                      // no picture named: none
        Assert.Equal(2, scene.DetailLayers.Count);
        var layer = scene.DetailLayers[0];
        Assert.Equal((32, false, 6), (layer.Size, layer.Bc7, layer.Levels.Count));                   // the longest picture's side; mips to 1 × 1
        Assert.Equal(32 * 32 * 4, layer.Levels[0].Length);
        // The roughness relative to its own mean (128 at 64 and 192's middle): half on the left, one and a half on the right.
        Assert.InRange(layer.Levels[0][(5 * 32 + 3) * 4 + 2], 60, 68);
        Assert.InRange(layer.Levels[0][(5 * 32 + 28) * 4 + 2], 188, 196);
        Assert.Equal(128, layer.Levels[0][(5 * 32 + 3) * 4 + 3]);                                   // no colour named: no change
        Assert.Equal(128, scene.DetailLayers[1].Levels[0][2]);                                       // the oak names no roughness
    }

    [Fact]
    public void A_fade_ends_past_its_start_and_values_are_kept_in_range()
    {
        static GltfDetail? Read(string json) =>
            GltfDetails.Read(JsonDocument.Parse(json).RootElement, name => name == "normal" ? new GltfTextureSlot(0, 0) : GltfTextureSlot.None, 1);
        var d = Read("""{"scale": -3, "strength": 4, "fadeStart": 5, "fadeEnd": 2}""")!;
        Assert.Equal(0.01f, d.Scale);
        Assert.Equal(1f, d.Strength);
        Assert.True(d.FadeEnd > d.FadeStart);
        Assert.Equal(1, d.TexCoord);
        Assert.Null(GltfDetails.Read(JsonDocument.Parse("{}").RootElement, _ => GltfTextureSlot.None, 0));
    }

    [Fact]
    public void The_cook_carries_the_detail_into_the_L2_material_and_back_and_an_older_material_has_none()
    {
        var d = new GltfDetail(new GltfTextureSlot(0, 0), GltfTextureSlot.None, GltfTextureSlot.None, 6, 0.7f, 2, 6, 1) { Layer = 1 };
        var def = new L2Material { Name = "sandstone", Detail = GltfDetails.Define(d) };
        var back = L2Material.Read(def.Write());
        Assert.Equal((1, 6f, 0.7f, 2f, 6f, 1), (back.Detail!.Layer, back.Detail.Scale, back.Detail.Strength, back.Detail.FadeStart, back.Detail.FadeEnd, back.Detail.TexCoord));
        var loaded = GltfDetails.Load(back.Detail, layers: 2)!;
        Assert.Equal((1, 6f, 0.7f, 2f, 6f, 1), (loaded.Layer, loaded.Scale, loaded.Strength, loaded.FadeStart, loaded.FadeEnd, loaded.TexCoord));
        Assert.Null(GltfDetails.Load(back.Detail, layers: 1));        // a layer the package does not have: none
        Assert.Null(GltfDetails.Define(d with { Layer = -1 }));
        var older = L2Material.Read("""{"name": "plaster", "baseColorFactor": [1, 1, 1, 1]}""");
        Assert.Null(older.Detail);
        Assert.DoesNotContain("detail", new L2Material { Name = "plain" }.Write());
        Assert.Null(L2Manifest.Read(new L2Manifest().Write()).DetailMaps);
    }

    [Fact]
    public void A_packages_detail_maps_load_whole_and_mismatched_ones_not_at_all()
    {
        var folder = Path.Combine(Path.GetTempPath(), "vitomir-detail-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "textures"));
            var layer = L2DetailPack.Pack(null, null, null, 64);
            File.WriteAllBytes(Path.Combine(folder, "textures", "detail_0.ktx2"), TextureCook.Cook(layer, 64, 64, TextureKind.Data).Write());
            File.WriteAllBytes(Path.Combine(folder, "textures", "detail_1.ktx2"), TextureCook.Cook(layer, 64, 64, TextureKind.Data).Write());
            File.WriteAllBytes(Path.Combine(folder, "textures", "small.ktx2"), TextureCook.Cook(L2DetailPack.Pack(null, null, null, 32), 32, 32, TextureKind.Data).Write());
            var two = GltfDetails.LoadLayers(folder, ["textures/detail_0.ktx2", "textures/detail_1.ktx2"]);
            Assert.Equal(2, two.Count);
            Assert.All(two, l => Assert.Equal((64, true, 7), (l.Size, l.Bc7, l.Levels.Count)));
            var warnings = new List<string>();
            Assert.Empty(GltfDetails.LoadLayers(folder, ["textures/detail_0.ktx2", "textures/small.ktx2"], warnings.Add));
            Assert.Empty(GltfDetails.LoadLayers(folder, ["textures/gone.ktx2"], warnings.Add));
            Assert.Equal(2, warnings.Count);
            Assert.Empty(GltfDetails.LoadLayers(folder, null));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void Detail_maps_are_off_at_low_half_their_reach_at_medium_and_whole_above()
    {
        var all = Enum.GetValues<ModernQuality>().Select(ModernQualityPreset.For).ToArray();
        Assert.Equal([0f, 0.5f, 1f, 1f], all.Select(p => p.DetailReach).ToArray());
        var low = new ModernSettings();
        all[0].Apply(low);
        Assert.False(low.DetailMaps);
        var high = new ModernSettings();
        all[2].Apply(high);
        Assert.True(high.DetailMaps);
        Assert.Equal(1f, high.DetailReach);
        Assert.Equal((true, 0.5f), (new ModernSettings().DetailMaps, new ModernSettings().DetailReach));   // the renderer's defaults are medium's
        // The constants: none for foliage or with detail maps off; the fade in engine units times the reach.
        var m = new GltfMaterial { Detail = new GltfDetail(GltfTextureSlot.None, GltfTextureSlot.None, GltfTextureSlot.None, 8, 1, 1, 4) { Layer = 0 } };
        Assert.Equal(new Vector4(0, 8, 1, 0), ModernRenderer.DetailFor(m, high));
        Assert.Equal(new Vector4(M, 4 * M, 0, 0), ModernRenderer.DetailFadeFor(m, high));
        Assert.Equal(-1f, ModernRenderer.DetailFor(m, low).X);
        m.Foliage = true;
        Assert.Equal(-1f, ModernRenderer.DetailFor(m, high).X);
    }

    // ---- On the GPU ----

    const int W = 320, H = 180;

    /// <summary>A vertical quad in the x–z plane at <paramref name="y"/> metres, facing −y (the eye), u along +x.</summary>
    static void Wall(GltfScene s, float x0, float x1, float y, float z0, float z1, int material)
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

    /// <summary>
    /// A grey, rough wall 2 m ahead of the eye (1.2 m wide) and a second 26 m ahead (30 m wide, seen either side of the
    /// first), both with a detail map whose colour is bright on its
    /// left half and dark on its right (one tile across each wall), whole nearer than 1 m and gone past 4 m; its layers as a
    /// glTF read whole has them (RGBA) or as a cooked level's (BC7).
    /// </summary>
    static GltfScene Walls(bool bc7)
    {
        var s = new GltfScene();
        var detail = new GltfDetail(GltfTextureSlot.None, GltfTextureSlot.None, GltfTextureSlot.None, 1f, 1f, 1f, 4f) { Layer = 0 };
        s.Materials.Add(new GltfMaterial { Name = "grey", BaseColorFactor = new Vector4(0.5f, 0.5f, 0.5f, 1), MetallicFactor = 0, RoughnessFactor = 1, Detail = detail });
        Wall(s, -0.6f, 0.6f, -4, 1, 3, 0);
        Wall(s, -15, 15, 20, 0, 8, 0);
        var colour = new L2DetailPack.Picture(new byte[64 * 64 * 4], 64, 64);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int o = (y * 64 + x) * 4;
                colour.Rgba[o] = colour.Rgba[o + 1] = colour.Rgba[o + 2] = (byte)(x < 32 ? 255 : 64); colour.Rgba[o + 3] = 255;
            }
        var layer = L2DetailPack.Pack(null, null, colour, 64);
        s.DetailLayers.Add(bc7 ? new GltfDetailLayer(64, true, TextureCook.Cook(layer, 64, 64, TextureKind.Data).Levels)
                               : new GltfDetailLayer(64, false, L2DetailPack.Mips(layer, 64)));
        return s;
    }

    static ModernSettings Day(bool detail) => new()
    {
        SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
        Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false, DetailMaps = detail, DetailReach = 1f,
    };

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -6 * M, 2 * M), Yaw = 90, Pitch = 0 };

    Func<Vector3, float> Render(GltfScene gltf, ModernSettings settings)
    {
        using var scene = new ModernScene(h.Gpu!, gltf);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_detail_maps_lightness_shows_near_the_eye_and_is_gone_past_its_fade(bool bc7)
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        Assert.SkipWhen(bc7 && !TextureStreamer.Supported(h.Gpu!), "the GPU samples no BC7");
        var on = Render(Walls(bc7), Day(detail: true));
        var off = Render(Walls(bc7), Day(detail: false));
        // The near wall (2 m off, between the fade's 1 m and 4 m, so more than half whole): brighter than its own grey on its
        // left, darker on its right.
        float nearLeft = on(new Vector3(-0.3f, -4, 2)), nearRight = on(new Vector3(0.3f, -4, 2));
        float offLeft = off(new Vector3(-0.3f, -4, 2)), offRight = off(new Vector3(0.3f, -4, 2));
        Assert.True(nearLeft > offLeft + 15f && nearRight < offRight - 15f && nearLeft > 1.3f * nearRight,
                    $"near: left {nearLeft:0.0}, right {nearRight:0.0}; off: left {offLeft:0.0}, right {offRight:0.0}");
        // The far wall (26 m off): its own grey on both halves, as with detail maps off.
        float farLeft = on(new Vector3(-10, 20, 4)), farRight = on(new Vector3(10, 20, 4));
        Assert.True(MathF.Abs(farLeft - farRight) <= 0.06f * MathF.Max(farLeft, farRight) + 2f, $"far: left {farLeft:0.0}, right {farRight:0.0}");
        Assert.True(MathF.Abs(farLeft - off(new Vector3(-10, 20, 4))) <= 2f, $"far: {farLeft:0.0} against {off(new Vector3(-10, 20, 4)):0.0} off");
        // Off: the near wall plain.
        Assert.True(MathF.Abs(offLeft - offRight) <= 0.06f * MathF.Max(offLeft, offRight) + 2f, $"off: left {offLeft:0.0}, right {offRight:0.0}");
    }
}
