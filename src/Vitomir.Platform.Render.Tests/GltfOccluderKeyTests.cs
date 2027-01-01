// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// <b>What hides what is behind it</b> (Vitomir's own; the levels' ask for the run's occlusion): <c>extras.occluder</c>, true or false, on a
/// material or on a node (its children too, a node's own winning over what is above it and over the material's), says whether what it
/// draws counts as an occluder whatever the rules would say; a node's takes a twin of the material, the same in every other way, its
/// name too. Without the key it is left to the rules (null), and the cooked material writes it only when given.
/// </summary>
public sealed class GltfOccluderKeyTests
{
    /// <summary>One quad mesh drawn by a hedge marked true, a lattice under it marked false, a wall with nothing, and a pane of a material marked false.</summary>
    static byte[] Scene()
    {
        float[] pos = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0];
        ushort[] idx = [0, 1, 2, 0, 2, 3];
        var bin = new MemoryStream();
        foreach (var f in pos) bin.Write(BitConverter.GetBytes(f));
        foreach (var i in idx) bin.Write(BitConverter.GetBytes(i));
        JsonObject Material(string name, bool? occluder)
        {
            var m = new JsonObject { ["name"] = name };
            if (occluder is { } o) m["extras"] = new JsonObject { ["occluder"] = o };
            return m;
        }
        JsonObject Node(string name, int? mesh = null, bool? occluder = null, JsonArray? children = null)
        {
            var n = new JsonObject { ["name"] = name };
            if (mesh is { } k) n["mesh"] = k;
            if (occluder is { } o) n["extras"] = new JsonObject { ["occluder"] = o };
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
            ["materials"] = new JsonArray(Material("leaves", null), Material("glass", false)),
            ["meshes"] = new JsonArray(Mesh("quad", 0), Mesh("pane", 1)),
            ["nodes"] = new JsonArray(
                Node("hedge", mesh: 0, occluder: true, children: new JsonArray(1)), Node("lattice", mesh: 0, occluder: false),
                Node("wall", mesh: 0), Node("pane", mesh: 1)),
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 2, 3) }), ["scene"] = 0,
        };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    [Fact]
    public void A_nodes_or_a_materials_occluder_key_marks_what_it_draws_and_a_node_takes_a_twin_of_the_material()
    {
        var scene = GltfReader.Read(Scene(), Path.GetTempPath());
        var byNode = scene.Primitives.Select(p => scene.Materials[p.Material]).ToList();
        Assert.Equal(4, scene.Primitives.Count);
        // In the walk's order: the hedge (true), the lattice under it (its own false winning), the wall (left to the rules), the pane (its material's false).
        Assert.Equal([true, false, null, false], byNode.Select(m => m.Occluder));
        Assert.Equal(["leaves", "leaves", "leaves", "glass"], byNode.Select(m => m.Name));    // the twins keep the material's name
        Assert.Equal(2, byNode.Take(3).Select(m => m).Distinct().Count(m => m.Occluder is not null));
        // The cooked material writes the key only when given.
        Assert.DoesNotContain("occluder", JsonSerializer.Serialize(new L2Material { Name = "stone" }));
        var back = JsonSerializer.Deserialize<L2Material>(JsonSerializer.Serialize(new L2Material { Name = "hedge", Occluder = true }))!;
        Assert.True(back.Occluder);
    }
}
