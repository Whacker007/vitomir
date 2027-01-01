// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// <b>The parts of a glTF scene that move</b> (Vitomir's own; a request of the levels', the first stage): a node whose <c>extras.motion</c> names a motion
/// is a mover, its meshes marked with its part, its clips (the scene's animations on its nodes, named <c>node.clip</c>) sampled into poses
/// in the engine's frame; the states from the clips' names, the one it rests in found from its poses.
/// </summary>
public sealed class GltfMoversTests
{
    /// <summary>
    /// A door: a leaf node (the mover, at x 5 m, its hinge on glTF's +Y) holding a 1 × 2 m board, turned a quarter about +Y by its
    /// clip <c>gate_leaf.open</c> over a second; and a post of the same mesh standing still. <paramref name="clipName"/> names the clip.
    /// </summary>
    static string Door(string clipName = "gate_leaf.open", string extras = "")
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0);                                      // 0..48: the board's corners
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.AddRange(BitConverter.GetBytes(i));   // 48..60
        F(0, 1);                                                                   // 60..68: the clip's times
        float h = MathF.Sqrt(0.5f);
        F(0, 0, 0, 1, 0, h, 0, h);                                                 // 68..100: at rest, then a quarter about +Y
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0, 2] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 12 },
                               { "buffer": 0, "byteOffset": 60, "byteLength": 8 }, { "buffer": 0, "byteOffset": 68, "byteLength": 32 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                             { "bufferView": 1, "componentType": 5123, "count": 6, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5126, "count": 2, "type": "SCALAR", "min": [0], "max": [1] },
                             { "bufferView": 3, "componentType": 5126, "count": 2, "type": "VEC4" } ],
              "meshes": [ { "name": "board", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] } ],
              "nodes": [ { "name": "gate_leaf", "translation": [5, 0, 0], "children": [1],
                           "extras": { "motion": "turn", "axis": [0, 1, 0], "open_deg": 90{{extras}} } },
                         { "name": "leaf_board", "mesh": 0 },
                         { "name": "post", "mesh": 0, "translation": [8, 0, 0] } ],
              "animations": [ { "name": "{{clipName}}", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
                                "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] } ] }
            """;
    }

    static GltfScene Read(string gltf) => GltfReader.Read(Encoding.UTF8.GetBytes(gltf), Path.GetTempPath());

    [Fact]
    public void A_node_whose_extras_name_a_motion_is_a_mover_its_meshes_marked_and_its_clip_sampled()
    {
        var scene = Read(Door(extras: """, "closesAfter": 8"""));
        var mover = Assert.Single(scene.Movers);
        Assert.Equal(("gate_leaf", "turn", 90f), (mover.Name, mover.Motion, mover.Range));
        Assert.Equal(8f, mover.ClosesAfter);
        Assert.Null(mover.WalkOpen);
        // glTF's +Y is the engine's +Z; the pivot is the node's origin, in meters.
        Assert.Equal(1f, mover.Axis.Z, 5);
        Assert.Equal(5f, mover.Pivot.X, 5);
        var clip = Assert.Single(mover.Clips);
        Assert.Equal(("open", "shut", "open", 1f), (clip.Name, clip.From, clip.To, clip.Seconds));
        Assert.Equal(["shut", "open"], mover.States);
        Assert.Equal("shut", mover.Rest);                                                    // its pose at the clip's start is where it rests
        var part = Assert.Single(scene.MoverParts);
        Assert.Equal(("gate_leaf", 0), (part.Node, part.Mover));
        Assert.Equal(31 * 12, Assert.Single(part.Poses).Length);
        // The board belongs to the mover; the post doesn't.
        Assert.Equal([1, 0], scene.Primitives.OrderBy(p => p.Min.X).Select(p => p.Mover));
        // At the clip's end the board's far edge, at x 6 m, has turned a quarter about the hinge: counterclockwise seen from above.
        var lp = new Vitomir.Formats.L2.L2MoverPart { Poses = [.. part.Poses] };
        var end = Vector3.Transform(new Vector3(6, 0, 0), lp.Pose(0, 30));
        Assert.Equal(5f, end.X, 4); Assert.Equal(1f, end.Y, 4); Assert.Equal(0f, end.Z, 4);
        var half = Vector3.Transform(new Vector3(6, 0, 0), lp.Pose(0, 15));
        Assert.Equal(5f + MathF.Sqrt(0.5f), half.X, 3); Assert.Equal(MathF.Sqrt(0.5f), half.Y, 3);
    }

    [Fact]
    public void A_clip_named_for_another_node_is_not_the_movers_and_an_assets_own_clip_name_is_taken_as_it_is()
    {
        var other = Read(Door(clipName: "gate_leaf_s.open"));
        Assert.Equal(1.2f, Assert.Single(Assert.Single(other.Movers).Clips).Seconds, 3);   // not the file's one-second clip: made from its extras
        var none = Read(Door(clipName: "gate_leaf_s.open").Replace("\"open_deg\": 90", "\"open_deg\": 0"));
        Assert.Empty(Assert.Single(none.Movers).Clips);
        Assert.Contains(none.Warnings, w => w.Contains("no clips"));
        var asset = Read(Door(clipName: "open"));
        Assert.Equal("open", Assert.Single(Assert.Single(asset.Movers).Clips).Name);
        var own = Read(Door(clipName: "gate_leaf.swing"));
        var swing = Assert.Single(Assert.Single(own.Movers).Clips);
        Assert.Equal(("rest", "swing"), (swing.From, swing.To));                             // not one of the assets' names: a state of its own
    }

    [Fact]
    public void A_scene_without_a_motion_in_its_extras_has_no_movers_and_its_meshes_none()
    {
        var scene = Read(Door().Replace("\"motion\": \"turn\", ", ""));
        Assert.Empty(scene.Movers);
        Assert.All(scene.Primitives, p => Assert.Equal(0, p.Mover));
        var odd = Read(Door().Replace("\"motion\": \"turn\"", "\"motion\": \"wobble\""));
        Assert.Empty(odd.Movers);
        Assert.Contains(odd.Warnings, w => w.Contains("wobble"));
    }

    [Fact]
    public void A_moved_parts_normals_turn_with_it_and_a_stretched_ones_slanted_faces_still_face_their_way()
    {
        var turn = Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(5, 6, 7);
        var n = Vector3.TransformNormal(Vector3.UnitX, ModernMath.NormalMatrix(turn));
        Assert.Equal(0f, n.X, 5); Assert.Equal(1f, n.Y, 5); Assert.Equal(0f, n.Z, 5);   // turned a quarter, the move left out
        // A rope's length doubled along Z: a face slanted at 45° between X and Z is steeper, and its normal leans to X.
        var stretch = Matrix4x4.CreateScale(1, 1, 2);
        var face = Vector3.Normalize(new Vector3(1, 0, 1));
        var along = Vector3.Normalize(new Vector3(-1, 0, 1));                             // a line within the face
        var moved = Vector3.TransformNormal(along, stretch);
        var normal = Vector3.TransformNormal(face, ModernMath.NormalMatrix(stretch));
        Assert.Equal(0f, Vector3.Dot(Vector3.Normalize(moved), Vector3.Normalize(normal)), 5);   // still at right angles to the face
        Assert.True(normal.X > normal.Z);
    }

    [Fact]
    public void A_stretched_parts_texture_coordinate_along_its_length_is_found()
    {
        // A rope one meter down from its drum: V runs along it; turned the other way in the file, U does; a square with its
        // coordinates across it, neither.
        static Vitomir.Formats.L2.L2MeshLod Strip(Func<float, float, Vector2> uv) => new()
        {
            Vertices = [.. new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) }.Select(c => new Vitomir.Formats.L2.L2Vertex
            {
                Position = new Vector3(c.Item1 * 0.03f, 0, -c.Item2), Uv0 = uv(c.Item1, c.Item2),
            })],
            Indices = [0, 1, 2, 2, 1, 3],
            Draws = [new Vitomir.Formats.L2.L2MeshDraw(0, 0, 6, Vector3.Zero, Vector3.One, 1f, Mover: 1)],
        };
        var down = -Vector3.UnitZ;
        Assert.Equal(2, CellStreamScene.UvAlong(Strip((x, y) => new Vector2(x, y)), Strip((x, y) => default).Draws[0], down));
        Assert.Equal(1, CellStreamScene.UvAlong(Strip((x, y) => new Vector2(1 - y, x)), Strip((x, y) => default).Draws[0], down));
        Assert.Equal(0, CellStreamScene.UvAlong(Strip((x, y) => new Vector2(0.5f, 0.5f)), Strip((x, y) => default).Draws[0], down));
    }

    [Fact]
    public void A_rigid_part_without_clips_is_turned_or_slid_by_its_extras_and_placed_open_is_counted_from_there()
    {
        // No animations: the leaf turns a quarter about its node's +Y by its extras, at 75 degrees a second.
        static string Bare(string extras) => Door(extras: extras).Replace("\"animations\"", "\"unused\"");
        var scene = Read(Bare(""));
        var mover = Assert.Single(scene.Movers);
        var clip = Assert.Single(mover.Clips);
        Assert.Equal(("open", "shut", "open"), (clip.Name, clip.From, clip.To));
        Assert.Equal(1.2f, clip.Seconds, 3);
        Assert.Equal("shut", mover.Rest);
        Assert.DoesNotContain(scene.Warnings, w => w.Contains("no clips"));
        var lp = new Vitomir.Formats.L2.L2MoverPart { Poses = [.. Assert.Single(scene.MoverParts).Poses] };
        var end = Vector3.Transform(new Vector3(6, 0, 0), lp.Pose(0, lp.PoseCount(0) - 1));
        Assert.Equal(5f, end.X, 3); Assert.Equal(1f, end.Y, 3);                          // as the file's own clip turns it
        // Named states and seconds in the extras, and placed open: at rest it is open, and shut is a quarter back.
        var named = Read(Bare(""", "states": ["closed", "ajar"], "state": "ajar", "seconds": 2"""));
        var m2 = Assert.Single(named.Movers);
        var c2 = Assert.Single(m2.Clips);
        Assert.Equal(("ajar", "closed", "ajar", 2f), (c2.Name, c2.From, c2.To, c2.Seconds));
        Assert.Equal("ajar", m2.Rest);
        var lp2 = new Vitomir.Formats.L2.L2MoverPart { Poses = [.. Assert.Single(named.MoverParts).Poses] };
        Assert.True(lp2.Pose(0, lp2.PoseCount(0) - 1).IsIdentity);
        var shut = Vector3.Transform(new Vector3(6, 0, 0), lp2.Pose(0, 0));
        Assert.Equal(5f, shut.X, 3); Assert.Equal(-1f, shut.Y, 3);
        // The way back in a time of its own (a portcullis raised slowly drops fast): a second clip, from open back to shut, its poses
        // the first's backward; the same time as the way there is the first played backward.
        var fast = Read(Bare(""", "seconds": 2, "secondsBack": 0.5"""));
        var m3 = Assert.Single(fast.Movers);
        Assert.Equal([("open", "shut", "open", 2f), ("close", "open", "shut", 0.5f)], m3.Clips.Select(c => (c.Name, c.From, c.To, c.Seconds)));
        Assert.Equal("shut", m3.Rest);
        var lp3 = new Vitomir.Formats.L2.L2MoverPart { Poses = [.. Assert.Single(fast.MoverParts).Poses] };
        Assert.Equal(2, lp3.Poses.Count);
        Assert.Equal(16, lp3.PoseCount(1));                                                // half a second at 30 a second, both ends
        Assert.Equal(lp3.Pose(0, lp3.PoseCount(0) - 1), lp3.Pose(1, 0));                  // from where the way there ends
        Assert.True(lp3.Pose(1, lp3.PoseCount(1) - 1).IsIdentity);                        // to where it rests, shut
        Assert.Single(Assert.Single(Read(Bare(""", "seconds": 2, "secondsBack": 2""")).Movers).Clips);
        // A lid's burst goes one way.
        var burst = Read(Door(clipName: "gate_leaf.burst"));
        var b = Assert.Single(Assert.Single(burst.Movers).Clips);
        Assert.Equal(("shut", "burst", true), (b.From, b.To, b.OneWay));
    }

    [Fact]
    public void Movers_one_animation_moves_are_linked_and_one_inside_another_is_carried_by_it()
    {
        // A pair of leaves both turned by `open`, and a wicket in the right one with its own `wicket_open` (the level assets' gate).
        var gltf = Door().Replace("""
              "nodes": [ { "name": "gate_leaf", "translation": [5, 0, 0], "children": [1],
                           "extras": { "motion": "turn", "axis": [0, 1, 0], "open_deg": 90 } },
                         { "name": "leaf_board", "mesh": 0 },
                         { "name": "post", "mesh": 0, "translation": [8, 0, 0] } ],
              "animations": [ { "name": "gate_leaf.open", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
                                "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] } ] }
            """, """
              "nodes": [ { "name": "leaf_l", "children": [1], "extras": { "vitomir": { "motion": "turn", "axis": [0, 1, 0], "range_deg": [0, 90] } } },
                         { "name": "board_l", "mesh": 0 },
                         { "name": "leaf_r", "translation": [3, 0, 0], "children": [3, 4],
                           "extras": { "vitomir": { "motion": "turn", "axis": [0, 1, 0], "range_deg": [0, 90], "turn": "negative" } } },
                         { "name": "board_r", "mesh": 0 },
                         { "name": "wicket", "translation": [0.5, 0, 0], "extras": { "vitomir": { "motion": "turn", "axis": [0, 1, 0], "range_deg": [0, 90] } } } ],
              "animations": [ { "name": "open", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } },
                                                             { "sampler": 0, "target": { "node": 2, "path": "rotation" } } ],
                                "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] },
                              { "name": "wicket_open", "channels": [ { "sampler": 0, "target": { "node": 4, "path": "rotation" } } ],
                                "samplers": [ { "input": 2, "output": 3, "interpolation": "LINEAR" } ] } ] }
            """);
        var scene = Read(gltf);
        Assert.Equal(["leaf_l", "leaf_r", "wicket"], scene.Movers.Select(m => m.Name).Order());
        var l = scene.Movers.Single(m => m.Name == "leaf_l");
        var r = scene.Movers.Single(m => m.Name == "leaf_r");
        var w = scene.Movers.Single(m => m.Name == "wicket");
        Assert.Equal(("leaf_l", (string?)null), (r.Linked, l.Linked));                       // one animation turns both
        Assert.Equal("leaf_r", w.CarriedBy);
        var own = Assert.Single(w.Clips);
        Assert.Equal(("wicket_open", "shut", "open"), (own.Name, own.From, own.To));             // a part's own clip by the assets' name
        Assert.DoesNotContain(r.Clips, c => c.Name == "wicket_open");                         // the wicket's clip is its own, not its leaf's
        Assert.Equal(-90f, r.Range);                                                         // the level assets' negative turn
    }

    /// <summary>
    /// A loom on a skin: a mesh of two quads, its base (z 0) wholly bound to the joint <c>base</c> and its heddle (raised, z 0.5)
    /// to the joint <c>heddle</c> (at 1 m up glTF's +Y, its inverse bind the step back), the heddle drawn 0.1 m along glTF's +Z by
    /// the clip <c>shed</c> over 0.8 s, and two threads from the base's edge to the heddle's; <paramref name="shared"/>: one of the
    /// heddle's corners shared half and half with the base.
    /// </summary>
    static string Loom(bool shared = false)
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 1, 0.5f, 1, 1, 0.5f, 1, 2, 0.5f, 0, 2, 0.5f);   // 0..96
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 3, 4, 5, 3, 5, 2 }) bin.AddRange(BitConverter.GetBytes(i));   // 96..132
        for (int v = 0; v < 8; v++) bin.AddRange(new byte[] { (byte)(v < 4 ? 0 : 1), (byte)(v < 4 ? 1 : 0), 0, 0 });       // 132..164
        for (int v = 0; v < 8; v++) F(shared && v == 6 ? [0.5f, 0.5f, 0, 0] : [1, 0, 0, 0]);                               // 164..292
        F(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);                                    // 292..356: the base's bind
        F(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, -1, 0, 1);                                   // 356..420: the heddle's, a meter back down
        F(0, 0.8f);                                                                           // 420..428
        F(0, 1, 0, 0, 1, 0.1f);                                                               // 428..452
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0, 1] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 96 }, { "buffer": 0, "byteOffset": 96, "byteLength": 36 },
                               { "buffer": 0, "byteOffset": 132, "byteLength": 32 }, { "buffer": 0, "byteOffset": 164, "byteLength": 128 },
                               { "buffer": 0, "byteOffset": 292, "byteLength": 128 }, { "buffer": 0, "byteOffset": 420, "byteLength": 8 },
                               { "buffer": 0, "byteOffset": 428, "byteLength": 24 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 8, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0.5] },
                             { "bufferView": 1, "componentType": 5123, "count": 18, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5121, "count": 8, "type": "VEC4" },
                             { "bufferView": 3, "componentType": 5126, "count": 8, "type": "VEC4" },
                             { "bufferView": 4, "componentType": 5126, "count": 2, "type": "MAT4" },
                             { "bufferView": 5, "componentType": 5126, "count": 2, "type": "SCALAR", "min": [0], "max": [0.8] },
                             { "bufferView": 6, "componentType": 5126, "count": 2, "type": "VEC3" } ],
              "meshes": [ { "name": "loom", "primitives": [ { "attributes": { "POSITION": 0, "JOINTS_0": 2, "WEIGHTS_0": 3 }, "indices": 1 } ] } ],
              "skins": [ { "name": "skin_loom", "joints": [2, 3], "inverseBindMatrices": 4 } ],
              "nodes": [ { "name": "loom_x01_a", "mesh": 0, "skin": 0 },
                         { "name": "skeleton_loom", "children": [2, 3] },
                         { "name": "loom_base" },
                         { "name": "loom_heddle", "translation": [0, 1, 0] } ],
              "animations": [ { "name": "shed", "channels": [ { "sampler": 0, "target": { "node": 3, "path": "translation" } } ],
                                "samplers": [ { "input": 5, "output": 6, "interpolation": "LINEAR" } ] } ] }
            """;
    }

    [Fact]
    public void A_prop_on_a_rigid_skin_is_a_mover_each_moving_joint_a_part_and_its_triangles_drawn_by_their_joints()
    {
        var scene = Read(Loom());
        var mover = Assert.Single(scene.Movers);
        Assert.Equal(("loom_x01_a", "skin", "skin_loom"), (mover.Name, mover.Motion, mover.Skin));
        var clip = Assert.Single(mover.Clips);
        Assert.Equal(("shed", "rest", "shed"), (clip.Name, clip.From, clip.To));
        Assert.Equal(0.8f, clip.Seconds, 4);
        Assert.Equal("rest", mover.Rest);
        // Only the joint that moves is a part; the base's triangles stay with the level, the heddle's are drawn by its part.
        var part = Assert.Single(scene.MoverParts);
        Assert.Equal("loom_heddle", part.Node);
        Assert.Equal(2, scene.Primitives.Count);
        var heddle = scene.Primitives.Single(p => p.Mover == 1);
        var still = scene.Primitives.Single(p => p.Mover == 0);
        Assert.Equal((12, 12), (heddle.Vertices.Length, heddle.Indices.Length));   // its own corners only (made flat: no normals in the file)
        Assert.Equal((6, 6), (still.Vertices.Length, still.Indices.Length));
        // The threads go with the heddle, their ends on the base marked to stay where they rest; none of the base's own corners are.
        Assert.Equal(3, heddle.Vertices.Count(v => v.Tangent.W == GltfPrimitive.StaysSide));
        Assert.DoesNotContain(still.Vertices, v => MathF.Abs(v.Tangent.W) > 1.1f);
        Assert.True(heddle.Min.Z > still.Min.Z);   // the raised quad: glTF's +Y up is the engine's +Z
        // Drawn out by the clip from where the file binds it: at rest none, at its end 0.1 m along glTF's +Z (the engine's −Y).
        var lp = new Vitomir.Formats.L2.L2MoverPart { Poses = [.. part.Poses] };
        Assert.True(lp.Pose(0, 0).IsIdentity || Vector3.Distance(Vector3.Transform(Vector3.One, lp.Pose(0, 0)), Vector3.One) < 1e-5f);
        var end = Vector3.Transform(Vector3.Zero, lp.Pose(0, 24));
        Assert.Equal(0f, end.X, 4); Assert.Equal(-0.1f, end.Y, 4); Assert.Equal(0f, end.Z, 4);
    }

    [Fact]
    public void A_skin_whose_vertices_are_shared_between_joints_is_drawn_as_bound_and_said()
    {
        var scene = Read(Loom(shared: true));
        Assert.Empty(scene.Movers);
        Assert.All(scene.Primitives, p => Assert.Equal(0, p.Mover));
        Assert.Contains(scene.Warnings, w => w.Contains("skin loom_x01_a: 1 of 8 vertices shared between joints"));
    }
}
