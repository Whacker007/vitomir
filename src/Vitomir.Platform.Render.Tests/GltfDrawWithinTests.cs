// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// <b>A distance past which small deco isn't drawn</b> (Vitomir's own; the levels' weeds, prints and twigs): <c>extras.vitomir.drawWithin</c>
/// (or <c>extras.drawWithin</c>), metres, on a node (its children too) or a material. A node's takes a twin of the material, the same in
/// every other way; the cooked material writes it only when given; a draw past it, from the eye to the nearest point of its box, is
/// neither drawn nor among the sun's casters.
/// </summary>
[Collection(GpuCollection.Name)]
public sealed class GltfDrawWithinTests
{
    const int W = 320, H = 180;
    const float M = ModernMath.UnitsPerMetre;

    /// <summary>One quad drawn by a weeds tile of 30 m (its child of 50 m its own), a wall with nothing, and a twig of a 20 m material.</summary>
    static byte[] Scene()
    {
        float[] pos = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0];
        ushort[] idx = [0, 1, 2, 0, 2, 3];
        var bin = new MemoryStream();
        foreach (var f in pos) bin.Write(BitConverter.GetBytes(f));
        foreach (var i in idx) bin.Write(BitConverter.GetBytes(i));
        JsonObject Node(string name, int mesh, float? within = null, bool top = false, JsonArray? children = null)
        {
            var n = new JsonObject { ["name"] = name, ["mesh"] = mesh };
            if (within is { } w) n["extras"] = top ? new JsonObject { ["drawWithin"] = w } : new JsonObject { ["vitomir"] = new JsonObject { ["drawWithin"] = w } };
            if (children is not null) n["children"] = children;
            return n;
        }
        JsonObject Mesh(string name, int material) => new()
        {
            ["name"] = name,
            ["primitives"] = new JsonArray(new JsonObject { ["attributes"] = new JsonObject { ["POSITION"] = 0 }, ["indices"] = 1, ["material"] = material }),
        };
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length, ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bin.ToArray()) }),
            ["bufferViews"] = new JsonArray(
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = 48 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 48, ["byteLength"] = 12 }),
            ["accessors"] = new JsonArray(
                new JsonObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = 4, ["type"] = "VEC3", ["min"] = new JsonArray(0, 0, 0), ["max"] = new JsonArray(1, 1, 0) },
                new JsonObject { ["bufferView"] = 1, ["componentType"] = 5123, ["count"] = 6, ["type"] = "SCALAR" }),
            ["materials"] = new JsonArray(new JsonObject { ["name"] = "weeds" },
                new JsonObject { ["name"] = "twig", ["extras"] = new JsonObject { ["vitomir"] = new JsonObject { ["drawWithin"] = 20 } } }),
            ["meshes"] = new JsonArray(Mesh("quad", 0), Mesh("twig", 1)),
            ["nodes"] = new JsonArray(
                Node("greebles_0_0", 0, 30, children: new JsonArray(1)), Node("tall_weeds", 0, 50, top: true),
                Node("wall", 0), Node("twigs_0_0", 1)),
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 2, 3) }), ["scene"] = 0,
        };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    [Fact]
    public void A_nodes_or_a_materials_draw_distance_marks_what_it_draws_and_a_node_takes_a_twin_of_the_material()
    {
        var scene = GltfReader.Read(Scene(), Path.GetTempPath());
        var byNode = scene.Primitives.Select(p => scene.Materials[p.Material]).ToList();
        // In the walk's order: the tile (30), its child (its own 50), the wall (any distance), the twig (its material's 20).
        Assert.Equal([30f, 50f, 0f, 20f], byNode.Select(m => m.DrawWithin));
        Assert.Equal(["weeds", "weeds", "weeds", "twig"], byNode.Select(m => m.Name));      // the twins keep the material's name
        // The cooked material writes it only when given.
        Assert.DoesNotContain("drawWithin", JsonSerializer.Serialize(new L2Material { Name = "stone" }));
        Assert.Equal(30f, JsonSerializer.Deserialize<L2Material>(JsonSerializer.Serialize(new L2Material { Name = "weeds", DrawWithin = 30f }))!.DrawWithin);
    }

    [Fact]
    public void A_draw_past_its_distance_from_the_eye_to_its_nearest_point_is_neither_seen_nor_a_caster()
    {
        var materials = new GltfScene();
        materials.Materials.Add(new GltfMaterial { Name = "weeds", DrawWithin = 30f });
        materials.Materials.Add(new GltfMaterial { Name = "wall" });
        float u = ModernMath.UnitsPerMetre;
        // Two 16 m tiles of weeds: one whose near edge is 20 m off, one whose near edge is 40 m off; and a wall 40 m off.
        ModernScene.Draw At(float metres, int material) =>
            new(0, 6, material, new Vector3(metres * u, 0, 0), new Vector3((metres + 16) * u, u, 16 * u));
        var draws = new[] { At(20, 0), At(40, 0), At(40, 1) };
        Span<Vector4> everywhere = stackalloc Vector4[6];
        for (int i = 0; i < 6; i++) everywhere[i] = new Vector4(0, 0, 0, 1);       // planes every point is in front of
        var order = new ModernDrawOrder();
        order.See(draws, materials, everywhere, Vector3.Zero);
        Assert.Equal([draws[0], draws[2]], order.Seen);
        Assert.Equal([draws[0], draws[2]], order.Cast(draws, materials));
        // Walk 20 m nearer and the far tile is within 30 m of its near edge.
        order.See(draws, materials, everywhere, new Vector3(20 * u, 0, 0));
        Assert.Equal(3, order.Seen.Count);
    }

    // ----- on the GPU -----

    /// <summary>A vertical quad in the x–z plane at <paramref name="y"/> meters, facing −y (the eye).</summary>
    static void Pane(GltfScene s, float x0, float x1, float y, float z0, float z1, int material)
    {
        var o = new Vector3(x0 * M, y * M, z0 * M);
        var u = new Vector3((x1 - x0) * M, 0, 0);
        var v = new Vector3(0, 0, (z1 - z0) * M);
        var n = -Vector3.UnitY;
        var t = new Vector4(1, 0, 0, 1);
        ModernVertex At(Vector3 p, Vector2 uv) => new() { Position = p, Normal = n, Tangent = t, Uv0 = uv, Color = 0xffffffff };
        var vs = new[] { At(o, new(0, 1)), At(o + u, new(1, 1)), At(o + u + v, new(1, 0)), At(o + v, new(0, 0)) };
        var min = Vector3.Min(o, o + u + v);
        var max = Vector3.Max(o, o + u + v);
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = min, Max = max });
        s.Min = Vector3.Min(s.Min, min); s.Max = Vector3.Max(s.Max, max);
    }

    [Fact]
    public void A_deco_card_is_whole_well_within_its_distance_thinned_by_a_dither_in_its_last_tenth_and_gone_past_it()
    {
        float azimuth = new[] { 0f, 90f, 180f, 270f }.MinBy(a => new ModernSettings { SunAzimuth = a, SunElevation = 35 }.ToSun.Y);
        var settings = new ModernSettings
        {
            SunAzimuth = azimuth, SunElevation = 35, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false,
            AmbientOcclusion = false, SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false,
        };
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "deco", BaseColorFactor = new Vector4(0.9f, 0.1f, 0.1f, 1), MetallicFactor = 0, RoughnessFactor = 0.8f, DrawWithin = 30f });
        s.Materials.Add(new GltfMaterial { Name = "wall", BaseColorFactor = new Vector4(0.1f, 0.1f, 0.9f, 1), MetallicFactor = 0, RoughnessFactor = 0.8f });
        // The eye at y −6 m: cards 20 m off, 28.5 m off (the fade's middle) and 40 m off, before a wall 60 m off.
        Pane(s, -5.5f, -3.5f, 14f, 0f, 4f, 0);
        Pane(s, -1f, 1f, 22.5f, 0f, 4f, 0);
        Pane(s, 4f, 8f, 34f, 0f, 6f, 0);
        Pane(s, -40f, 40f, 54f, -10f, 30f, 1);
        var eye = new FreeCamera { Position = new Vector3(0, -6 * M, 2 * M), Yaw = 90, Pitch = 0 };
        var gpu = Stills.Device();
        byte[] pixels;
        using (var scene = new ModernScene(gpu, s))
        using (var renderer = new ModernRenderer(gpu, settings, gpu.ColorFormat))
            pixels = renderer.RenderToImage(scene, eye, W, H);
        bool bgra = gpu.ColourIsBgra;
        var vp = ModernRenderer.ViewProjection(eye, (float)W / H);
        // How many of the 5 × 5 pixels round where a point (meters) is seen are the card's red rather than the wall's blue.
        int Red(Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int red = 0;
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int o = (Math.Clamp(y + dy, 0, H - 1) * W + Math.Clamp(x + dx, 0, W - 1)) * 4;
                    int r = bgra ? pixels[o + 2] : pixels[o], b = bgra ? pixels[o] : pixels[o + 2];
                    if (r > b) red++;
                }
            return red;
        }
        int near = Red(new Vector3(-4.5f, 14f, 2f)), fading = Red(new Vector3(0f, 22.5f, 2f)), past = Red(new Vector3(6f, 34f, 3f));
        Assert.True(near == 25, $"the near card {near}/25 red");
        Assert.True(fading is > 3 and < 22, $"the card in its last tenth {fading}/25 red");
        Assert.True(past == 0, $"the card past it {past}/25 red");
    }
}
