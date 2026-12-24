// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Stuffs blended on one surface</b> (Vitomir's own; a request of the levels'; <see cref="GltfLayers"/>): a wall whose
/// material names layers in <c>extras.layers</c> gets, for each sound layer, a blended material of its own and a copy of its
/// triangles where the layer has weight (the weight in the copy's vertex alpha, from <c>COLOR_1</c>), what can't be read said;
/// and on the GPU, the layer shows where it is painted and the wall where it is not.
/// </summary>
[Collection("headless")]
public class ModernLayerTests(Headless h)
{
    const float M = 39.37f;
    const int W = 256, H = 160;

    /// <summary>
    /// A 4 m wall in two halves (glTF's x from −2 to 0 and 0 to 2, y up to 4, facing +z), <c>COLOR_1.r</c> 0 on the left and 1
    /// on the right, of material <c>stone</c> (white) with <paramref name="layers"/>; <c>moss</c> (green) and <c>plaster</c> beside it.
    /// </summary>
    static byte[] Wall(JsonArray layers)
    {
        float[] pos = [-2, 0, 0, 0, 0, 0, 0, 4, 0, -2, 4, 0, 0, 0, 0, 2, 0, 0, 2, 4, 0, 0, 4, 0];
        float[] nrm = [.. Enumerable.Range(0, 8).SelectMany(_ => new float[] { 0, 0, 1 })];
        float[] col1 = [.. Enumerable.Range(0, 8).SelectMany(i => new float[] { i < 4 ? 0 : 1, 0, 0, 0 })];
        ushort[] idx = [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7];
        var bin = new MemoryStream();
        foreach (var f in pos.Concat(nrm).Concat(col1)) bin.Write(BitConverter.GetBytes(f));
        foreach (var i in idx) bin.Write(BitConverter.GetBytes(i));
        int Off(int floats) => floats * 4;
        var views = new JsonArray(
            new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = Off(pos.Length) },
            new JsonObject { ["buffer"] = 0, ["byteOffset"] = Off(pos.Length), ["byteLength"] = Off(nrm.Length) },
            new JsonObject { ["buffer"] = 0, ["byteOffset"] = Off(pos.Length + nrm.Length), ["byteLength"] = Off(col1.Length) },
            new JsonObject { ["buffer"] = 0, ["byteOffset"] = Off(pos.Length + nrm.Length + col1.Length), ["byteLength"] = idx.Length * 2 });
        var accessors = new JsonArray(
            new JsonObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = 8, ["type"] = "VEC3", ["min"] = new JsonArray(-2, 0, 0), ["max"] = new JsonArray(2, 4, 0) },
            new JsonObject { ["bufferView"] = 1, ["componentType"] = 5126, ["count"] = 8, ["type"] = "VEC3" },
            new JsonObject { ["bufferView"] = 2, ["componentType"] = 5126, ["count"] = 8, ["type"] = "VEC4" },
            new JsonObject { ["bufferView"] = 3, ["componentType"] = 5123, ["count"] = idx.Length, ["type"] = "SCALAR" });
        JsonObject Material(string name, float r, float g, float b, JsonArray? withLayers = null)
        {
            var m = new JsonObject
            {
                ["name"] = name,
                ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(r, g, b, 1), ["metallicFactor"] = 0, ["roughnessFactor"] = 1 },
            };
            if (withLayers is not null) m["extras"] = new JsonObject { ["layers"] = withLayers };
            return m;
        }
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length, ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bin.ToArray()) }),
            ["bufferViews"] = views, ["accessors"] = accessors,
            ["materials"] = new JsonArray(Material("stone", 0.9f, 0.9f, 0.9f, layers), Material("moss", 0.05f, 0.7f, 0.05f), Material("plaster", 0.8f, 0.7f, 0.6f)),
            ["meshes"] = new JsonArray(new JsonObject
            {
                ["name"] = "wall",
                ["primitives"] = new JsonArray(new JsonObject
                {
                    ["attributes"] = new JsonObject { ["POSITION"] = 0, ["NORMAL"] = 1, ["COLOR_1"] = 2 }, ["indices"] = 3, ["material"] = 0,
                }),
            }),
            ["nodes"] = new JsonArray(new JsonObject { ["mesh"] = 0 }),
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }), ["scene"] = 0,
        };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    static JsonObject Layer(string material, JsonNode weight, string follow = "surface", float sharpness = 12) =>
        new() { ["material"] = material, ["weight"] = weight, ["follow"] = follow, ["sharpness"] = sharpness };

    [Fact]
    public void A_surfaces_layers_become_blended_materials_and_copies_of_its_painted_triangles()
    {
        var mask = new JsonObject { ["mask"] = new JsonObject { ["index"] = 0, ["texCoord"] = 1 } };
        var scene = GltfReader.Read(Wall([
            Layer("moss", "COLOR_1.r", sharpness: 20),
            Layer("missing", "COLOR_1.g"),
            Layer("plaster", "COLOR_2.r"),
            Layer("Plaster", "COLOR_1.a", "layer", 40),
            Layer("moss", "COLOR_1.b")]), Path.GetTempPath());
        // Three sound layers of five (a bad weight and a fourth are said); one names a material the file has not.
        Assert.Contains(scene.Warnings, w => w.Contains("COLOR_2.r") || w.Contains("neither"));
        Assert.Contains(scene.Warnings, w => w.Contains("more than 3"));
        Assert.Contains(scene.Warnings, w => w.Contains("missing"));
        var stone = scene.Materials[0];
        Assert.Equal(3, stone.Layers!.Count);
        Assert.Equal(5, scene.Materials.Count);                                          // stone, moss, plaster, and two of the layers
        var moss = scene.Materials[3];
        Assert.Equal("stone+moss", moss.Name);
        Assert.Equal(GltfAlphaMode.Blend, moss.AlphaMode);
        Assert.Equal(1, moss.LayerSource);
        Assert.Equal(0f, moss.LayerSharpness);                                           // no height map to follow: the weight as it is
        Assert.Equal(new Vector4(0.05f, 0.7f, 0.05f, 1f), moss.BaseColorFactor);
        Assert.Null(moss.Layers);
        Assert.Equal("stone+plaster", scene.Materials[4].Name);                          // by name, whatever its case
        // The wall's own triangles, then the moss's copy: only the right half, painted, its weight in the vertex alpha.
        var wall = Assert.Single(scene.Primitives, p => !p.Layer);
        Assert.Equal(12, wall.Indices.Length);
        var layered = scene.Primitives.Where(p => p.Layer).ToList();
        var mossCopy = Assert.Single(layered, p => p.Material == 3);
        Assert.Equal(6, mossCopy.Indices.Length);
        Assert.All(mossCopy.Indices, i => Assert.Equal(0xffu, mossCopy.Vertices[i].Color >> 24));
        Assert.Equal(wall.Vertices.Select(v => v.Position), mossCopy.Vertices.Select(v => v.Position));   // the same corners, to the bit
        Assert.Equal("wall#0+0", mossCopy.Name);
        // COLOR_1.a is 0 everywhere: the plaster's copy has no triangles and is left out.
        Assert.DoesNotContain(layered, p => p.Material == 4);
    }

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -6 * M, 2 * M), Yaw = 90, Pitch = 0 };

    [Fact]
    public void A_layer_shows_where_it_is_painted_and_the_wall_where_it_is_not()
    {
        var gltf = GltfReader.Read(Wall([Layer("moss", "COLOR_1.r")]), Path.GetTempPath());
        var settings = new ModernSettings
        {
            SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
            Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false,
        };
        using var scene = new ModernScene(h.Gpu!, gltf);
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        var pixels = renderer.RenderToImage(scene, Eye, W, H);
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        (int R, int G, int B) At(Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
            return (pixels[o], pixels[o + 1], pixels[o + 2]);
        }
        var left = At(new Vector3(-1, 0, 2));
        var right = At(new Vector3(1, 0, 2));
        Assert.True(right.G > right.R + 40, $"the painted half {right}: the moss");
        Assert.True(Math.Abs(left.G - left.R) < 20 && left.R > 60, $"the unpainted half {left}: the stone");
    }
    /// <summary><see cref="Wall"/> with the stone hex-tiled (its <c>extras.tiling</c>).</summary>
    static byte[] HexWall(JsonArray layers)
    {
        var root = JsonNode.Parse(Encoding.UTF8.GetString(Wall(layers)))!;
        root["materials"]![0]!["extras"]!["tiling"] = new JsonObject { ["mode"] = "hex", ["rotate"] = false, ["scale"] = 0.4 };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    [Fact]
    public void A_layer_that_follows_a_hex_tiled_surface_takes_its_tiling_and_one_that_follows_its_own_keeps_its_own()
    {
        // The levels' setts: their earth's edge read through the cells the player sees, not the plain tile's.
        var scene = GltfReader.Read(HexWall([Layer("moss", "COLOR_1.r"), Layer("plaster", "COLOR_1.g", "layer")]), Path.GetTempPath());
        var stone = scene.Materials[0];
        Assert.True(stone.Tiling is { Hex: true, Scale: 0.4f });
        var moss = scene.Materials.Single(m => m.Name == "stone+moss");
        Assert.Same(stone.Tiling, moss.Tiling);
        var plaster = scene.Materials.Single(m => m.Name == "stone+plaster");
        Assert.Null(plaster.Tiling);   // follows its own height map: its own (plain) tiling
        Assert.Null(scene.Materials.Single(m => m.Name == "moss").Tiling);   // the layer's own material untouched
    }

    [Fact]
    public void On_a_hex_tiled_surface_a_layer_still_shows_where_it_is_painted()
    {
        var gltf = GltfReader.Read(HexWall([Layer("moss", "COLOR_1.r")]), Path.GetTempPath());
        var settings = new ModernSettings
        {
            SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
            Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false,
        };
        using var scene = new ModernScene(h.Gpu!, gltf);
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        var pixels = renderer.RenderToImage(scene, Eye, W, H);
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        (int R, int G, int B) At(Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
            return (pixels[o], pixels[o + 1], pixels[o + 2]);
        }
        var left = At(new Vector3(-1, 0, 2));
        var right = At(new Vector3(1, 0, 2));
        Assert.True(right.G > right.R + 40, $"the painted half {right}: the moss");
        Assert.True(Math.Abs(left.G - left.R) < 20 && left.R > 60, $"the unpainted half {left}: the stone");
    }

    [Fact]
    public void A_layers_material_is_carried_through_the_cooks_definition()
    {
        var m = new GltfMaterial
        {
            Name = "stone+moss", AlphaMode = GltfAlphaMode.Blend, LayerSource = 2, LayerSharpness = 30,
            TransmissionTexture = new GltfTextureSlot(0, 1), HeightTexture = new GltfTextureSlot(1, 0),
        };
        var def = CellMaterials.Define(m, "stone+moss",
            (slot, _) => slot.Present ? new Vitomir.Formats.L2.L2MaterialMap { File = $"textures/t{slot.Texture}.ktx2", TexCoord = slot.TexCoord } : null,
            ground: false, passable: false);
        Assert.Equal(("mask", 30f), (def.Layer!.Source, def.Layer.Sharpness));
        Assert.NotNull(def.TransmissionTexture);   // the mask, kept though the layer is not glass
        Assert.NotNull(def.HeightTexture);         // the height map its edge follows, kept with no parallax
        var folder = Directory.CreateTempSubdirectory("vitomir-layer-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "m.json"), def.Write());
            var back = CellMaterials.Load(folder, ["m.json"]).Scene.Materials[0];
            Assert.Equal((2, 30f, 1), (back.LayerSource, back.LayerSharpness, back.TransmissionTexture.TexCoord));
            Assert.Equal(GltfAlphaMode.Blend, back.AlphaMode);
            Assert.Equal(0, CellMaterials.Define(new GltfMaterial { Name = "plain" }, "plain", (_, _) => null, false, false).Layer?.Sharpness ?? 0);
            Assert.Null(CellMaterials.Define(new GltfMaterial { Name = "plain" }, "plain", (_, _) => null, false, false).Layer);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
