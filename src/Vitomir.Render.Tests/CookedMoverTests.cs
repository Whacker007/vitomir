// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Space;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>A cooked level's moving part is solid where the world has it, not where it rests</b> (Vitomir's own; a request of the levels'):
/// a glTF with a street, a door's leaf (a node whose extras name a motion, its clip turning it a quarter) and a post of the same oak,
/// cooked by <c>--cook-l2</c>. The level's own collision has the post and not the leaf; the leaf's part keeps its triangles at rest and
/// its stuff; the level's space with its parts in it (<see cref="MovingSpace"/>) is stopped by the leaf shut and where it stands open.
/// </summary>
public sealed class CookedMoverTests
{
    /// <summary>The street from −5 to 15 m along X and −5 to 5 across; the leaf a 1 × 2 m board at 5 m along, its hinge at its near edge; the post at 8.</summary>
    static string Gltf(bool hitNode = false)
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0);                                      // 0..48: the board's corners (glTF's +Y up)
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.AddRange(BitConverter.GetBytes(i));   // 48..60
        F(0, 1);                                                                   // 60..68: the clip's times
        float h = MathF.Sqrt(0.5f);
        F(0, 0, 0, 1, 0, h, 0, h);                                                 // 68..100: at rest, then a quarter about +Y
        F(-5, 0, 5, 15, 0, 5, 15, 0, -5, -5, 0, -5);                              // 100..148: the street, facing up
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0, 2, 3{{(hitNode ? ", 4" : "")}}] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 12 },
                               { "buffer": 0, "byteOffset": 60, "byteLength": 8 }, { "buffer": 0, "byteOffset": 68, "byteLength": 32 },
                               { "buffer": 0, "byteOffset": 100, "byteLength": 48 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                             { "bufferView": 1, "componentType": 5123, "count": 6, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5126, "count": 2, "type": "SCALAR", "min": [0], "max": [1] },
                             { "bufferView": 3, "componentType": 5126, "count": 2, "type": "VEC4" },
                             { "bufferView": 4, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-5, 0, -5], "max": [15, 0, 5] } ],
              "materials": [ { "name": "oak" }, { "name": "street" } ],
              "meshes": [ { "name": "board", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] },
                          { "name": "street", "primitives": [ { "attributes": { "POSITION": 4 }, "indices": 1, "material": 1 } ] },
                          { "name": "leaf_hit", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] } ],
              "nodes": [ { "name": "gate_leaf", "translation": [5, 0, 0], "children": [1],
                           "extras": { "motion": "turn", "axis": [0, 1, 0], "open_deg": 90 } },
                         { "name": "leaf_board", "mesh": 0 },
                         { "name": "post", "mesh": 0, "translation": [8, 0, 0] },
                         { "name": "street", "mesh": 1 },
                         { "name": "leaf_hit", "mesh": 2, "translation": [5, 0, 0] } ],
              "animations": [ { "name": "gate_leaf.open", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
                                "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] } ] }
            """;
    }

    [Fact]
    public void A_cooked_leaf_is_left_out_of_the_levels_collision_and_is_solid_where_the_world_has_it()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-cookedmover-").FullName;
        try
        {
            var gltf = Path.Combine(folder, "door.gltf");
            File.WriteAllText(gltf, Gltf());
            var package = Path.Combine(folder, "door.l2");
            var args = new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1", "--no-probes" };
            Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
            var level = LevelSpace.Open(package);
            ISpace own = level;
            // The board's mesh, seen across the street a meter up: the post is the level's own, the leaf is not.
            Assert.Null(own.Ray(new Vector3(5.5f, 3, 1), -Vector3.UnitY, 6f));
            Assert.NotNull(own.Ray(new Vector3(8.5f, 3, 1), -Vector3.UnitY, 6f));
            var part = Assert.Single(level.MoverParts);
            Assert.Equal(18, part.Collision.Length);                                          // its two triangles at rest
            Assert.Equal(0, part.Material);                                                    // oak, the post's stuff
            Assert.Equal("oak", L2Package.Open(package).Manifest.Materials[part.Material]);
            var movers = new LevelMovers(level.Movers, level.MoverParts);
            movers.Start(night: false);
            ISpace space = new MovingSpace(level, movers);
            var shut = space.Ray(new Vector3(5.5f, 3, 1), -Vector3.UnitY, 6f);
            Assert.NotNull(shut);
            Assert.Equal(0, space.Material(shut.Value.Triangle));
            Assert.Equal(3f, shut.Value.Distance, 3);
            // Opened, the way through is clear and the leaf stands along the hinge's side of it.
            movers.Set(0, "open", 0);
            Assert.Null(space.Ray(new Vector3(5.5f, 3, 1), -Vector3.UnitY, 6f));
            var side = space.Ray(new Vector3(3, 0.5f, 1), Vector3.UnitX, 4f);
            Assert.NotNull(side);
            Assert.Equal(2f, side.Value.Distance, 3);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void A_parts_collision_node_beside_its_drawn_one_moves_with_it_and_the_layout_names_it()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-cookedmoverhit-").FullName;
        try
        {
            var gltf = Path.Combine(folder, "door.gltf");
            File.WriteAllText(gltf, Gltf(hitNode: true));
            var layout = Path.Combine(folder, "door.layout.json");
            File.WriteAllText(layout, """
                { "ground": { "collisionOnlyMeshes": ["leaf_hit"] },
                  "parts": [ { "name": "gate", "meshes": { "drawn": "gate_leaf", "collision": "leaf_hit" }, "opensOnTouch": true } ] }
                """);
            var package = Path.Combine(folder, "door.l2");
            var args = new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1", "--no-probes", "--layout", layout };
            Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
            var level = LevelSpace.Open(package);
            var mover = Assert.Single(level.Movers);
            Assert.Equal(("gate_leaf", "gate", true), (mover.Name, mover.Label, mover.WalkOpen));
            Assert.Equal(18, Assert.Single(level.MoverParts).Collision.Length);              // the collision node's two triangles alone
            ISpace own = level;
            Assert.Null(own.Ray(new Vector3(5.5f, 3, 1), -Vector3.UnitY, 6f));                // neither node is the level's own
            var movers = new LevelMovers(level.Movers, level.MoverParts);
            movers.Start(night: false);
            ISpace space = new MovingSpace(level, movers);
            Assert.NotNull(space.Ray(new Vector3(5.5f, 3, 1), -Vector3.UnitY, 6f));
            movers.Set(movers.IndexOf("gate"), "open", 0);
            Assert.Null(space.Ray(new Vector3(5.5f, 3, 1), -Vector3.UnitY, 6f));             // the collision went with the leaf
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    /// <summary>
    /// A level assets' file of a gate's leaf (<c>leaf</c>, its hinge at its origin, turned a quarter about +Y by its clip <c>open</c> over
    /// a second, its motion in <c>extras.vitomir</c>), or the level placing that leaf (<c>deco_gate_leaf</c>, at 5 m along and turned half
    /// round, its extras copied from the asset's) with a street, and no clips of its own.
    /// </summary>
    static string Placed(bool asset, string? levelExtras = null)
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0);                                      // 0..48: the board's corners
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.AddRange(BitConverter.GetBytes(i));   // 48..60
        F(0, 1);                                                                   // 60..68: the clip's times
        float h = MathF.Sqrt(0.5f);
        F(0, 0, 0, 1, 0, h, 0, h);                                                 // 68..100: at rest, then a quarter about +Y
        F(-5, 0, 5, 15, 0, 5, 15, 0, -5, -5, 0, -5);                              // 100..148: the street
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        string extras = """{ "vitomir": { "motion": "turn", "axis": [0, 1, 0], "range_deg": [0, 90] } }""";
        string nodes = asset
            ? $$"""[ { "name": "gate_x01_a", "children": [1] }, { "name": "leaf", "mesh": 0, "extras": {{extras}} } ]"""
            : $$"""[ { "name": "deco_gate_leaf", "mesh": 0, "translation": [5, 0, 0], "rotation": [0, 1, 0, 0], "extras": {{levelExtras ?? extras}} }, { "name": "street", "mesh": 1 } ]""";
        string anims = asset ? """, "animations": [ { "name": "open", "channels": [ { "sampler": 0, "target": { "node": 1, "path": "rotation" } } ], "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] } ]""" : "";
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0{{(asset ? "" : ", 1")}}] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 12 },
                               { "buffer": 0, "byteOffset": 60, "byteLength": 8 }, { "buffer": 0, "byteOffset": 68, "byteLength": 32 },
                               { "buffer": 0, "byteOffset": 100, "byteLength": 48 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                             { "bufferView": 1, "componentType": 5123, "count": 6, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5126, "count": 2, "type": "SCALAR", "min": [0], "max": [1] },
                             { "bufferView": 3, "componentType": 5126, "count": 2, "type": "VEC4" },
                             { "bufferView": 4, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-5, 0, -5], "max": [15, 0, 5] } ],
              "materials": [ { "name": "oak" }, { "name": "street" } ],
              "meshes": [ { "name": "board", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] },
                          { "name": "street", "primitives": [ { "attributes": { "POSITION": 4 }, "indices": 1, "material": 1 } ] } ],
              "nodes": {{nodes}}{{anims}} }
            """;
    }

    [Fact]
    public void A_placed_assets_own_clip_is_played_where_the_level_places_it_and_from_the_state_it_is_placed_in()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-placedclips-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "lib", "assets", "doors", "gate_x01"));
            File.WriteAllText(Path.Combine(folder, "lib", "assets", "doors", "gate_x01", "gate_x01_a.gltf"), Placed(asset: true));
            var gltf = Path.Combine(folder, "level.gltf");
            File.WriteAllText(gltf, Placed(asset: false));
            (L2Mover Mover, Vector3 Edge) Cook(string name, string state, bool library, string to = "open")
            {
                var layout = Path.Combine(folder, name + ".layout.json");
                File.WriteAllText(layout, $$"""
                    { "parts": [ { "name": "gate", "asset": "doors/gate_x01/gate_x01_a", "node": "leaf", "state": "{{state}}",
                                   "meshes": { "drawn": "deco_gate_leaf" } } ] }
                    """);
                var package = Path.Combine(folder, name + ".l2");
                var args = library
                    ? new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1", "--no-probes", "--layout", layout, "--assets", Path.Combine(folder, "lib") }
                    : new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1", "--no-probes", "--layout", layout };
                Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
                var manifest = L2Package.Open(package).Manifest;
                var part = Assert.Single(manifest.MoverParts!);
                var mover = Assert.Single(manifest.Movers!);
                var pose = part.PoseIn(mover, to);
                // The board's far edge, as drawn at 4 m along (placed turned half round), where that state's pose puts it.
                return (mover, Vector3.Transform(new Vector3(4, 0, 1), pose));
            }
            // The asset's own clip: a second, not one made from the extras; turned a quarter in the level as in the asset.
            var (fromAsset, edge) = Cook("asset", "shut", library: true);
            Assert.Equal(1f, Assert.Single(fromAsset.Clips).Seconds, 3);
            Assert.Equal(("shut", "open"), (fromAsset.Rest, fromAsset.Away));
            Assert.Equal(5f, edge.X, 3); Assert.Equal(-1f, edge.Y, 3); Assert.Equal(1f, edge.Z, 3);
            // Without the library, the clip is made from the node's extras: the same quarter, in 1.2 s.
            var (made, madeEdge) = Cook("made", "shut", library: false);
            Assert.Equal(1.2f, Assert.Single(made.Clips).Seconds, 3);
            Assert.Equal(madeEdge.X, edge.X, 3); Assert.Equal(madeEdge.Y, edge.Y, 3);
            // Placed open: at rest it is open, and shut is the quarter back.
            var (placedOpen, shutEdge) = Cook("open", "open", library: true, to: "shut");
            Assert.Equal("open", placedOpen.Rest);
            Assert.Equal(5f, shutEdge.X, 3); Assert.Equal(1f, shutEdge.Y, 3); Assert.Equal(1f, shutEdge.Z, 3);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void A_part_moved_only_by_its_clips_takes_its_assets_own_whatever_the_layout_says_and_a_turning_part_keeps_its_extras()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-clipparts-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "lib", "assets", "doors", "gate_x01"));
            File.WriteAllText(Path.Combine(folder, "lib", "assets", "doors", "gate_x01", "gate_x01_a.gltf"), Placed(asset: true));
            L2Mover Cook(string name, string? levelExtras)
            {
                var gltf = Path.Combine(folder, name + ".gltf");
                File.WriteAllText(gltf, Placed(asset: false, levelExtras));
                // The levels' own form: the list under `items` beside a note, and no `assetClips`.
                var layout = Path.Combine(folder, name + ".layout.json");
                File.WriteAllText(layout, """
                    { "parts": { "note": "the levels' writer", "items": [ { "name": "gate", "asset": "doors/gate_x01/gate_x01_a", "node": "leaf",
                                   "state": "shut", "meshes": { "drawn": "deco_gate_leaf" } } ] } }
                    """);
                var package = Path.Combine(folder, name + ".l2");
                var args = new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1", "--no-probes", "--layout", layout, "--assets", Path.Combine(folder, "lib") };
                Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
                return Assert.Single(L2Package.Open(package).Manifest.Movers!);
            }
            // Its node says `clip` and carries nothing else: the asset's clip, a second.
            var clip = Cook("clip", """{ "motion": "clip" }""");
            Assert.Equal("clip", clip.Motion);
            Assert.Equal(1f, Assert.Single(clip.Clips).Seconds, 3);
            // Its node turns by its extras: the clip made from them (1.2 s), the layout's parts not asking for the assets' own.
            var turned = Cook("turned", null);
            Assert.Equal(1.2f, Assert.Single(turned.Clips).Seconds, 3);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    /// <summary>
    /// A board on a node turned by a clip of its own whose name is no pair's: <paramref name="back"/> a quarter about +Y and back over
    /// two seconds (a nudge), else a quarter over one second and staying (a lean).
    /// </summary>
    static string Nudged(bool back)
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0);                                      // 0..48: the board
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.AddRange(BitConverter.GetBytes(i));   // 48..60
        float h = MathF.Sqrt(0.5f);
        F(0, 1, 2);                                                                // 60..72: the times
        F(0, 0, 0, 1, 0, h, 0, h, back ? 0 : 0, back ? 0 : h, 0, back ? 1 : h);   // 72..120: rest, a quarter, then rest again or the quarter still
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        string name = back ? "nudge" : "lean";
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 12 },
                               { "buffer": 0, "byteOffset": 60, "byteLength": 12 }, { "buffer": 0, "byteOffset": 72, "byteLength": 48 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                             { "bufferView": 1, "componentType": 5123, "count": 6, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5126, "count": 3, "type": "SCALAR", "min": [0], "max": [2] },
                             { "bufferView": 3, "componentType": 5126, "count": 3, "type": "VEC4" } ],
              "materials": [ { "name": "oak" } ],
              "meshes": [ { "name": "board", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] } ],
              "nodes": [ { "name": "board", "mesh": 0, "extras": { "motion": "clip" } } ],
              "animations": [ { "name": "{{name}}", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ], "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] } ] }
            """;
    }

    [Fact]
    public void A_clip_whose_name_is_no_pairs_is_round_when_it_ends_where_it_began_and_a_state_of_its_own_when_it_does_not()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-roundclips-").FullName;
        try
        {
            L2MoverClip Clip(bool back)
            {
                var path = Path.Combine(folder, (back ? "nudge" : "lean") + ".gltf");
                File.WriteAllText(path, Nudged(back));
                var scene = Vitomir.Platform.Render.Modern.GltfReader.Load(path);
                return Assert.Single(Assert.Single(scene.Movers).Clips);
            }
            var nudge = Clip(back: true);
            Assert.Equal(("rest", "rest"), (nudge.From, nudge.To));                     // worked from rest, back to it
            var lean = Clip(back: false);
            Assert.Equal(("rest", "lean"), (lean.From, lean.To));                       // a state of its own, as before
            // The rule itself: from rest and back within a millimetre; a whole turn ends where it began; off rest at its start, never.
            var whole = Matrix4x4.CreateRotationY(MathF.Tau);
            float[] P(params Matrix4x4[] ms) { var f = new List<float>(); foreach (var m in ms) L2MoverPart.Write(m, f); return [.. f]; }
            Assert.True(Vitomir.Platform.Render.Modern.GltfMovers.EndsWhereItBegan([P(Matrix4x4.Identity, Matrix4x4.CreateRotationY(1f), whole)]));
            Assert.False(Vitomir.Platform.Render.Modern.GltfMovers.EndsWhereItBegan([P(Matrix4x4.Identity, Matrix4x4.CreateRotationY(MathF.PI))]));
            Assert.False(Vitomir.Platform.Render.Modern.GltfMovers.EndsWhereItBegan([P(Matrix4x4.CreateTranslation(0, 0.01f, 0), Matrix4x4.CreateTranslation(0, 0.01f, 0))]));
            Assert.False(Vitomir.Platform.Render.Modern.GltfMovers.EndsWhereItBegan([P(Matrix4x4.Identity, Matrix4x4.Identity), P(Matrix4x4.Identity, Matrix4x4.CreateRotationY(1f))]));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    /// <summary>
    /// A board turned half round about +Y by a clip of no pair's name (<c>spin</c>, a second) and brought home by another
    /// (<c>home</c>, from the half turn back to rest), as an eagle lectern's desk is by its <c>turn</c> and <c>back</c>.
    /// </summary>
    static string SpunAndBack()
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0);                                      // 0..48: the board
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.AddRange(BitConverter.GetBytes(i));   // 48..60
        F(0, 1);                                                                   // 60..68: the times
        F(0, 0, 0, 1, 0, 1, 0, 0);                                                 // 68..100: rest to half round
        F(0, 1, 0, 0, 0, 0, 0, 1);                                                 // 100..132: half round to rest
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        static string Anim(string name, int output) =>
            $$"""{ "name": "{{name}}", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ], "samplers": [ { "input": 2, "output": {{output}}, "interpolation": "LINEAR" } ] }""";
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 12 },
                               { "buffer": 0, "byteOffset": 60, "byteLength": 8 }, { "buffer": 0, "byteOffset": 68, "byteLength": 32 },
                               { "buffer": 0, "byteOffset": 100, "byteLength": 32 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                             { "bufferView": 1, "componentType": 5123, "count": 6, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5126, "count": 2, "type": "SCALAR", "min": [0], "max": [1] },
                             { "bufferView": 3, "componentType": 5126, "count": 2, "type": "VEC4" },
                             { "bufferView": 4, "componentType": 5126, "count": 2, "type": "VEC4" } ],
              "materials": [ { "name": "oak" } ],
              "meshes": [ { "name": "board", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] } ],
              "nodes": [ { "name": "desk", "mesh": 0, "extras": { "motion": "clip" } } ],
              "animations": [ {{Anim("spin", 3)}}, {{Anim("home", 4)}} ] }
            """;
    }

    [Fact]
    public void A_clip_that_begins_where_another_of_its_own_ends_and_ends_at_rest_is_that_ones_way_back()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-wayback-").FullName;
        try
        {
            var path = Path.Combine(folder, "desk.gltf");
            File.WriteAllText(path, SpunAndBack());
            var mover = Assert.Single(Vitomir.Platform.Render.Modern.GltfReader.Load(path).Movers);
            Assert.Equal([("spin", "rest", "spin"), ("home", "spin", "rest")], mover.Clips.Select(c => (c.Name, c.From, c.To)));
            Assert.Equal(["rest", "spin"], mover.States);                               // no state of its own for the way back
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    /// <summary>
    /// A loom (as the glTF movers' test's): a base quad and a raised heddle quad with two threads between them. <paramref name="asset"/>:
    /// the level assets' file, on a skin of two joints, the heddle drawn 0.1 m along glTF's +Z by its clip <c>shed</c>; else the
    /// level's node of it (<c>deco_loom</c>, at 5 m along, turned half round, the same triangles with no skin, its extras saying it
    /// is on one) with a street.
    /// </summary>
    static string Loom(bool asset)
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 1, 0.5f, 1, 1, 0.5f, 1, 2, 0.5f, 0, 2, 0.5f);   // 0..96
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 3, 4, 5, 3, 5, 2 }) bin.AddRange(BitConverter.GetBytes(i));   // 96..132
        for (int v = 0; v < 8; v++) bin.AddRange(new byte[] { (byte)(v < 4 ? 0 : 1), (byte)(v < 4 ? 1 : 0), 0, 0 });       // 132..164
        for (int v = 0; v < 8; v++) F(1, 0, 0, 0);                                                                             // 164..292
        F(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);                                    // 292..356
        F(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, -1, 0, 1);                                   // 356..420
        F(0, 0.8f);                                                                           // 420..428
        F(0, 1, 0, 0, 1, 0.1f);                                                               // 428..452
        F(-5, 0, 5, 15, 0, 5, 15, 0, -5, -5, 0, -5);                                          // 452..500: the street
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        string attributes = asset ? """{ "POSITION": 0, "JOINTS_0": 2, "WEIGHTS_0": 3 }""" : """{ "POSITION": 0 }""";
        string nodes = asset
            ? """[ { "name": "loom_x01_a", "mesh": 0, "skin": 0 }, { "name": "skeleton_loom", "children": [2, 3] }, { "name": "loom_base" }, { "name": "loom_heddle", "translation": [0, 1, 0] } ]"""
            : """[ { "name": "deco_loom", "mesh": 0, "translation": [5, 0, 0], "rotation": [0, 1, 0, 0], "extras": { "motion": "skin" } }, { "name": "street", "mesh": 1 } ]""";
        string rest = asset ? """, "skins": [ { "name": "skin_loom", "joints": [2, 3], "inverseBindMatrices": 4 } ], "animations": [ { "name": "shed", "channels": [ { "sampler": 0, "target": { "node": 3, "path": "translation" } } ], "samplers": [ { "input": 5, "output": 6, "interpolation": "LINEAR" } ] } ]""" : "";
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0, 1] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 96 }, { "buffer": 0, "byteOffset": 96, "byteLength": 36 },
                               { "buffer": 0, "byteOffset": 132, "byteLength": 32 }, { "buffer": 0, "byteOffset": 164, "byteLength": 128 },
                               { "buffer": 0, "byteOffset": 292, "byteLength": 128 }, { "buffer": 0, "byteOffset": 420, "byteLength": 8 },
                               { "buffer": 0, "byteOffset": 428, "byteLength": 24 }, { "buffer": 0, "byteOffset": 452, "byteLength": 48 },
                               { "buffer": 0, "byteOffset": 96, "byteLength": 12 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 8, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0.5] },
                             { "bufferView": 1, "componentType": 5123, "count": 18, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5121, "count": 8, "type": "VEC4" },
                             { "bufferView": 3, "componentType": 5126, "count": 8, "type": "VEC4" },
                             { "bufferView": 4, "componentType": 5126, "count": 2, "type": "MAT4" },
                             { "bufferView": 5, "componentType": 5126, "count": 2, "type": "SCALAR", "min": [0], "max": [0.8] },
                             { "bufferView": 6, "componentType": 5126, "count": 2, "type": "VEC3" },
                             { "bufferView": 7, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-5, 0, -5], "max": [15, 0, 5] },
                             { "bufferView": 8, "componentType": 5123, "count": 6, "type": "SCALAR" } ],
              "materials": [ { "name": "oak" }, { "name": "street" } ],
              "meshes": [ { "name": "loom", "primitives": [ { "attributes": {{attributes}}, "indices": 1, "material": 0 } ] },
                          { "name": "street", "primitives": [ { "attributes": { "POSITION": 7 }, "indices": 8, "material": 1 } ] } ],
              "nodes": {{nodes}}{{rest}} }
            """;
    }

    [Fact]
    public void A_placed_prop_on_a_skin_is_split_in_the_level_as_its_asset_splits_it_and_plays_its_clip_where_it_is_placed()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-placedskin-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "lib", "assets", "household", "loom_x01"));
            File.WriteAllText(Path.Combine(folder, "lib", "assets", "household", "loom_x01", "loom_x01_a.gltf"), Loom(asset: true));
            var gltf = Path.Combine(folder, "level.gltf");
            File.WriteAllText(gltf, Loom(asset: false));
            var layout = Path.Combine(folder, "layout.json");
            File.WriteAllText(layout, """
                { "parts": [ { "name": "loom", "asset": "household/loom_x01/loom_x01_a", "node": "skin_loom", "meshes": { "drawn": "deco_loom" } } ] }
                """);
            var package = Path.Combine(folder, "level.l2");
            var args = new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1", "--no-probes", "--layout", layout, "--assets", Path.Combine(folder, "lib") };
            Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
            var l2 = L2Package.Open(package);
            var mover = Assert.Single(l2.Manifest.Movers!);
            Assert.Equal(("skin", "rest", "loom"), (mover.Motion, mover.Rest, mover.Label));
            Assert.Equal(("shed", "rest", "shed"), (Assert.Single(mover.Clips).Name, mover.Clips[0].From, mover.Clips[0].To));
            var part = Assert.Single(l2.Manifest.MoverParts!);
            Assert.Equal("loom_heddle", part.Node);
            Assert.Empty(part.Collision);   // what a prop on a skin draws stands no one off
            // The asset's 0.1 m along glTF's +Z, with the loom placed turned half round: 0.1 m along glTF's −Z, the engine's +Y.
            var end = Vector3.Transform(Vector3.Zero, part.PoseIn(mover, "shed"));
            Assert.Equal(0f, end.X, 3); Assert.Equal(0.1f, end.Y, 3); Assert.Equal(0f, end.Z, 3);
            // The heddle and its threads are the part's draws; the base is the level's still ground.
            var lods = l2.Manifest.Cells.Select(c => L2MeshBuffers.Decode(L2Cell.ReadFile(Path.Combine(package, c.File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!).Lods[0]).ToList();
            var draws = lods.SelectMany(l => l.Draws).ToList();
            Assert.Equal(4, draws.Where(d => d.Mover == 1).Sum(d => d.IndexCount / 3));
            // The threads' ends on the base keep their mark through the cook (the tangent's side 1.25 long), the heddle's own corners not.
            var corners = lods.SelectMany(l => l.Draws.Where(d => d.Mover == 1)
                .SelectMany(d => Enumerable.Range(d.FirstIndex, d.IndexCount).Select(k => l.Vertices[(int)l.Indices[k]].Tangent.W))).ToList();
            Assert.Contains(corners, w => MathF.Abs(MathF.Abs(w) - 1.25f) < 1e-4f);
            Assert.Contains(corners, w => MathF.Abs(MathF.Abs(w) - 1.25f) > 0.1f);
            Assert.Equal(2 + 2, draws.Where(d => d.Mover == 0).Sum(d => d.IndexCount / 3));   // the base's two and the street's
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
