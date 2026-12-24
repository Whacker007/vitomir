// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Things that cast no sun shadow</b> (Vitomir's own; a request of the levels' for the furniture in rooms the sun can't reach):
/// <c>extras.sunShadow: false</c> on a material, or on a node (its children too, a node's own winning over what is above it and
/// over the material's), leaves what it draws out of every sun cascade. A node's takes a twin of the material, the same in every
/// other way, its name too. The cooked material keeps the key (written only when false; an older package's casts); on the GPU, a
/// plate so marked throws no sun shadow and still throws a light's.
/// </summary>
[Collection("headless")]
public class ModernSunShadowKeyTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    /// <summary>
    /// One quad mesh drawn by five nodes: a room marked false with a chest under it and a lamp under it marked true, a wall with
    /// nothing, and a rag of the material marked false.
    /// </summary>
    static byte[] Rooms()
    {
        float[] pos = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0];
        float[] nrm = [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1];
        ushort[] idx = [0, 1, 2, 0, 2, 3];
        var bin = new MemoryStream();
        foreach (var f in pos.Concat(nrm)) bin.Write(BitConverter.GetBytes(f));
        foreach (var i in idx) bin.Write(BitConverter.GetBytes(i));
        JsonObject Material(string name, bool? sunShadow)
        {
            var m = new JsonObject { ["name"] = name, ["pbrMetallicRoughness"] = new JsonObject { ["metallicFactor"] = 0, ["roughnessFactor"] = 1 } };
            if (sunShadow is { } s) m["extras"] = new JsonObject { ["sunShadow"] = s };
            return m;
        }
        JsonObject Node(string name, int? mesh = null, bool? sunShadow = null, JsonArray? children = null)
        {
            var n = new JsonObject { ["name"] = name };
            if (mesh is { } k) n["mesh"] = k;
            if (sunShadow is { } s) n["extras"] = new JsonObject { ["sunShadow"] = s };
            if (children is not null) n["children"] = children;
            return n;
        }
        JsonObject Mesh(string name, int material) => new()
        {
            ["name"] = name,
            ["primitives"] = new JsonArray(new JsonObject { ["attributes"] = new JsonObject { ["POSITION"] = 0, ["NORMAL"] = 1 }, ["indices"] = 2, ["material"] = material }),
        };
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length, ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bin.ToArray()) }),
            ["bufferViews"] = new JsonArray(
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = 48 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 48, ["byteLength"] = 48 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 96, ["byteLength"] = 12 }),
            ["accessors"] = new JsonArray(
                new JsonObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = 4, ["type"] = "VEC3", ["min"] = new JsonArray(0, 0, 0), ["max"] = new JsonArray(1, 1, 0) },
                new JsonObject { ["bufferView"] = 1, ["componentType"] = 5126, ["count"] = 4, ["type"] = "VEC3" },
                new JsonObject { ["bufferView"] = 2, ["componentType"] = 5123, ["count"] = 6, ["type"] = "SCALAR" }),
            ["materials"] = new JsonArray(Material("stone", null), Material("cloth", false)),
            ["meshes"] = new JsonArray(Mesh("quad", 0), Mesh("rag", 1)),
            ["nodes"] = new JsonArray(
                Node("room", sunShadow: false, children: new JsonArray(1, 2)), Node("chest", mesh: 0), Node("lamp", mesh: 0, sunShadow: true),
                Node("wall", mesh: 0), Node("rag", mesh: 1)),
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 3, 4) }), ["scene"] = 0,
        };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    [Fact]
    public void A_nodes_or_a_materials_sunShadow_false_marks_what_it_draws_and_a_node_takes_a_twin_of_the_material()
    {
        var scene = GltfReader.Read(Rooms(), Path.GetTempPath());
        Assert.Equal(4, scene.Primitives.Count);   // the chest, the lamp, the wall and the rag, in the walk's order
        var chest = scene.Materials[scene.Primitives[0].Material];
        Assert.False(chest.SunShadow);
        Assert.Equal("stone", chest.Name);          // the twin goes by the material's name
        Assert.NotEqual(0, scene.Primitives[0].Material);
        Assert.Equal(0, scene.Primitives[1].Material);   // the lamp: its own true over the room's false
        Assert.Equal(0, scene.Primitives[2].Material);   // the wall: nothing said
        Assert.True(scene.Materials[0].SunShadow);
        Assert.Equal(1, scene.Primitives[3].Material);   // the rag: its material's own false
        Assert.False(scene.Materials[1].SunShadow);
        Assert.Equal(3, scene.Materials.Count);          // one twin, made once
    }

    [Fact]
    public void The_cooked_material_keeps_the_key_written_only_when_false_and_an_older_ones_casts()
    {
        var none = GltfMaterial.Default(); none.Name = "chest"; none.SunShadow = false;
        string json = CellMaterials.Define(none, "chest", (_, _) => null, false, false).Write();
        Assert.Contains("\"sunShadow\": false", json.Replace("\"sunShadow\":false", "\"sunShadow\": false"));
        Assert.False(L2Material.Read(json).SunShadow);
        var plain = GltfMaterial.Default(); plain.Name = "wall";
        Assert.DoesNotContain("sunShadow", CellMaterials.Define(plain, "wall", (_, _) => null, false, false).Write());
        Assert.Null(L2Material.Read("""{"name": "old"}""").SunShadow);
        // And read back into the renderer's material, from a package's files.
        string package = Directory.CreateTempSubdirectory("sunshadow").FullName;
        Directory.CreateDirectory(Path.Combine(package, "materials"));
        File.WriteAllText(Path.Combine(package, "materials", "chest.json"), json);
        File.WriteAllText(Path.Combine(package, "materials", "old.json"), """{"name": "old"}""");
        var (loaded, _) = CellMaterials.Load(package, ["materials/chest.json", "materials/old.json"]);
        Assert.False(loaded.Materials[0].SunShadow);
        Assert.True(loaded.Materials[1].SunShadow);
    }

    [Fact]
    public void A_cascade_takes_every_caster_its_frustum_meets_but_those_marked_to_cast_no_sun_shadow()
    {
        var materials = new GltfScene();
        materials.Materials.Add(GltfMaterial.Default());
        var none = GltfMaterial.Default(); none.SunShadow = false;
        materials.Materials.Add(none);
        ModernScene.Draw At(int material, float x) => new(0, 6, material, new Vector3(x, 0, 0), new Vector3(x + 1, 1, 1));
        var draws = new List<ModernScene.Draw> { At(0, 0), At(1, 2), At(0, 4) };
        var order = new ModernDrawOrder();
        var planes = ModernMath.FrustumPlanes(Matrix4x4.CreateOrthographicOffCenter(-50, 50, -50, 50, -50, 50));
        Assert.Equal(0, order.Within(draws, materials, planes));
        Assert.Equal([draws[0], draws[2]], order.Cascade[0]);
        Assert.Equal(3, order.Cast(draws, materials).Count);   // the frame's casters (the sky's height map) keep it
    }

    static void Quad(GltfScene s, int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var t = new Vector4(Vector3.Normalize(b - a), 1);
        var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M, });
        s.Min = Vector3.Min(s.Min, Vector3.Min(a, c) * M); s.Max = Vector3.Max(s.Max, Vector3.Max(a, c) * M);
    }

    [Fact]
    public void On_the_GPU_a_plate_marked_so_throws_no_sun_shadow_and_still_throws_a_lights()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        const int W = 320, H = 240;
        var eye = new FreeCamera { Position = new Vector3(0, -2.2f, 2.4f) * M, Yaw = 90, Pitch = -45 };
        (float Under, float Open) Look(bool sunShadow, bool sun)
        {
            var room = new GltfScene();
            room.Materials.Add(new GltfMaterial { Name = "floor", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
            room.Materials.Add(new GltfMaterial { Name = "plate", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true, SunShadow = sunShadow });
            Quad(room, 0, new(-3, -3, 0), new(3, -3, 0), new(3, 3, 0), new(-3, 3, 0));
            Quad(room, 1, new(-0.3f, -0.3f, 0.5f), new(0.3f, -0.3f, 0.5f), new(0.3f, 0.3f, 0.5f), new(-0.3f, 0.3f, 0.5f));
            var settings = new ModernSettings
            {
                SunElevation = sun ? 89 : 40, SunIntensity = sun ? new ModernSettings().SunIntensity : 0.0001f, HazeVisibilityMetres = 0, Bloom = false,
                LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false,
                MacroVariation = false, Shadows = sun, LightShadows = sun ? 0 : 1, LightShadowResolution = 512,
            };
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            if (!sun) scene.Lights.Add(new ModernPointLight(new Vector3(0, 0, 1.0f) * M, Vector3.One * 0.8f, 6 * M));
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            var pixels = renderer.RenderToImage(scene, eye, W, H);
            var vp = ModernRenderer.ViewProjection(eye, (float)W / H);
            float At(Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), vp);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
            }
            // Under the plate's middle, and the floor as far from the light out of any shadow of it.
            return (At(new(0, 0.05f, 0)), At(new(1.4f, 0.05f, 0)));
        }
        var cast = Look(true, sun: true);
        var none = Look(false, sun: true);
        Assert.True(cast.Under < 0.6f * cast.Open, $"a plate that casts shades the floor under it in the sun: {cast.Under:0.0} against {cast.Open:0.0}");
        Assert.True(none.Under > 0.9f * none.Open, $"one marked casts no sun shadow: {none.Under:0.0} against {none.Open:0.0}");
        var lit = Look(false, sun: false);
        Assert.True(lit.Under < 0.2f * lit.Open, $"and still throws a light's: {lit.Under:0.0} against {lit.Open:0.0}");
    }
}
