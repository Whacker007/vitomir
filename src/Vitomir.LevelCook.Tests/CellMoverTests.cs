// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json.Nodes;
using Vitomir.Formats.L2;
using Vitomir.Platform.Space;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>The parts of a level that move</b> (Vitomir's own; a request of the levels', the first stage): a mover's draws kept apart and marked with its part
/// in <c>MESH</c> version 4, a level with none keeping its bytes; the manifest's <c>movers</c> and <c>moverParts</c>, their poses read back as
/// matrices; and the layout's <c>movers</c> read with what is wrong said.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class CellMoverTests
{
    const float M = L2Manifest.EngineUnitsPerMetre;

    [Fact]
    public void A_draws_mover_is_written_in_version_4_beside_its_fixture_part_and_a_mesh_with_none_keeps_its_bytes()
    {
        var verts = new[] { new L2Vertex { Position = Vector3.Zero }, new L2Vertex { Position = Vector3.UnitX }, new L2Vertex { Position = Vector3.UnitY } };
        L2MeshBuffers With(int part, int mover) => new()
        {
            Lods = [new L2MeshLod { Vertices = verts, Indices = [0, 1, 2, 0, 1, 2],
                                    Draws = [new(0, 0, 3, Vector3.Zero, Vector3.One, 1f), new(0, 3, 3, Vector3.Zero, Vector3.One, 1f, part, mover)] }],
        };
        var fixtureOnly = With(5, 0).Encode();
        Assert.Equal(L2MeshBuffers.Version3, fixtureOnly.Version);
        var moving = With(5, 9).Encode();
        Assert.Equal(L2MeshBuffers.Version4, moving.Version);
        Assert.Equal(fixtureOnly.Payload.Length + 2 * 4, moving.Payload.Length);        // four bytes more a draw
        var back = L2MeshBuffers.Decode(moving).Lods[0].Draws;
        Assert.Equal([(0, 0), (5, 9)], back.Select(d => (d.Part, d.Mover)));
        Assert.Equal([0, 0], L2MeshBuffers.Decode(fixtureOnly).Lods[0].Draws.Select(d => d.Mover));
        Assert.True(L2MeshBuffers.IsBuffers(4));
    }

    [Fact]
    public void A_movers_poses_are_read_back_as_matrices_and_its_clips_found_either_way_round()
    {
        var turn = Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(1, 2, 3);
        var poses = new List<float>();
        L2MoverPart.Write(Matrix4x4.Identity, poses);
        L2MoverPart.Write(turn, poses);
        var part = new L2MoverPart { Node = "leaf", Poses = [[.. poses]] };
        Assert.Equal(2, part.PoseCount(0));
        Assert.Equal(Matrix4x4.Identity, part.Pose(0, 0));
        var p = Vector3.Transform(Vector3.UnitX, part.Pose(0, 1));
        Assert.Equal(1f, p.X, 4); Assert.Equal(3f, p.Y, 4); Assert.Equal(3f, p.Z, 4);
        Assert.Equal(Matrix4x4.Identity, part.Pose(1, 0));                                 // no such clip: at rest
        var door = new L2Mover { Name = "leaf", States = ["shut", "open"], Clips = [new() { Name = "open", From = "shut", To = "open", Seconds = 1 }] };
        Assert.Equal((0, false), door.Clip("shut", "open"));
        Assert.Equal((0, true), door.Clip("OPEN", "shut"));                               // played backward: there is no close
        Assert.Equal((-1, false), door.Clip("shut", "ajar"));
        Assert.Equal(("shut", "open"), L2Mover.Known("open"));
        Assert.Equal(("down", "up"), L2Mover.Known("draw"));
        Assert.Null(L2Mover.Known("blow"));
    }

    [Fact]
    public void The_layouts_parts_are_read_by_their_drawn_node_with_whats_wrong_said()
    {
        var problems = new List<string>();
        var map = L2LayoutMovers.FromLayout(JsonNode.Parse("""
            { "parts": [
                { "name": "twingate_portcullis", "kind": "portcullis", "node": "grid", "at": [9, 9, 0], "state": "down",
                  "meshes": { "drawn": "deco_twingate_grid", "collision": "twingate_grid_collision" },
                  "start": { "day": "up", "night": "down" }, "linked": "twingate_windlass", "opensOnTouch": false, "closesAfter": 8 },
                { "name": "twingate_windlass", "meshes": { "drawn": "deco_twingate_windlass" }, "start": "down", "workedFrom": [1, 2, 3],
                  "linked": "twingate_portcullis" },
                { "name": "hatch", "meshes": { "drawn": "deco_hatch" }, "opensOnTouch": true, "linked": "nothing_of_the_sort" },
                { "name": "no_mesh" },
                { "name": "again", "meshes": { "drawn": "DECO_HATCH" } },
                { "name": "wicket", "meshes": { "drawn": "deco_wicket" }, "closesAfter": -2 } ] }
            """), problems);
        Assert.Equal(4, map.Count);
        var grid = map["DECO_TWINGATE_GRID"];
        Assert.Equal(("up", "down", "deco_twingate_windlass", false, 8f), (grid.Day, grid.Night, grid.Linked, grid.WalkOpen, grid.ClosesAfter));
        Assert.Equal(("twingate_portcullis", "twingate_grid_collision"), (grid.Label, grid.Collision));
        Assert.Null(grid.At);                                                                // "at" is where it is placed, not worked from
        var windlass = map["deco_twingate_windlass"];
        Assert.Equal(("down", "down", "deco_twingate_grid"), (windlass.Day, windlass.Night, windlass.Linked));
        Assert.Equal([1f, 2f, 3f], windlass.At!);
        Assert.Equal((true, (string?)null), (map["deco_hatch"].WalkOpen, map["deco_hatch"].Linked));
        Assert.Null(map["deco_wicket"].ClosesAfter);
        Assert.Equal(4, problems.Count);
        Assert.Contains(problems, p => p.Contains("no meshes.drawn"));
        Assert.Contains(problems, p => p.Contains("second entry"));
        Assert.Contains(problems, p => p.Contains("closesAfter below 0"));
        Assert.Contains(problems, p => p.Contains("not a part's name"));
        Assert.Empty(L2LayoutMovers.FromLayout(JsonNode.Parse("""{ "movers": [ { "node": "x" } ] }"""), problems));
    }

    /// <summary>A 4 m square of floor and a door leaf of one material over it, the leaf a mover's part; all inside one cell.</summary>
    static List<CookMesh> Meshes(int mover)
    {
        static L2Vertex V(float x, float y, float z) => new() { Position = new(x + 10, y + 10, z), Normal = Vector3.UnitZ, Tangent = new(1, 0, 0, 1) };
        var floor = new CookMesh("floor", 0, [V(-2, -2, 0), V(2, -2, 0), V(2, 2, 0), V(-2, 2, 0)], [0, 1, 2, 0, 2, 3]);
        var leaf = new CookMesh("leaf_board", 1, [V(0, 0, 0), V(1, 0, 0), V(1, 0, 2), V(0, 0, 2)], [0, 1, 2, 0, 2, 3], Mover: mover);
        var post = new CookMesh("post", 1, [V(-0.1f, 0, 0), V(0, 0, 0), V(0, 0, 2)], [0, 1, 2]);
        return [floor, leaf, post];
    }

    [Fact]
    public void A_movers_part_is_cooked_into_a_draw_of_its_own_and_the_manifest_lists_the_movers()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-movertest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var meshes = Meshes(mover: 1);
            var floor = meshes[0];
            var package = L2Package.PathFor(root, "movertest");
            var poses = new List<float>();
            for (int i = 0; i <= 30; i++) L2MoverPart.Write(Matrix4x4.CreateRotationZ(i / 30f * MathF.PI / 2), poses);
            var door = new L2Mover
            {
                Name = "leaf", Motion = "turn", Axis = [0, 0, 1], Pivot = [10, 10, 0], Range = 90, States = ["shut", "open"],
                Clips = [new() { Name = "open", From = "shut", To = "open", Seconds = 1 }], Rest = "shut",
                Start = new() { Day = "shut", Night = "shut" },
            };
            CellCook.Cook(new CellCookInput
            {
                Name = "movertest", Vertices = [.. floor.Vertices.Select(v => v.Position * M)], Indices = [.. floor.Indices.Select(i => (int)i)],
                TriangleMaterials = new int[2], Materials = ["ground", "oak"], Ground = m => m == "ground", Passable = _ => false,
                Meshes = meshes, CellSize = 48, BlockCells = 2,
                Movers = [door], MoverParts = [new L2MoverPart { Mover = 0, Node = "leaf", Poses = [[.. poses]], Collision = [10, 10, 0, 11, 10, 0, 11, 10, 2] }],
            }, package);
            var manifest = L2Package.Open(package).Manifest;
            var read = Assert.Single(manifest.Movers!);
            Assert.Equal(("leaf", "turn", 90f, "shut"), (read.Name, read.Motion, read.Range, read.Rest));
            var part = Assert.Single(manifest.MoverParts!);
            Assert.Equal(31, part.PoseCount(0));
            var end = Vector3.Transform(Vector3.UnitX, part.Pose(0, 30));
            Assert.Equal(0f, end.X, 4); Assert.Equal(1f, end.Y, 4);
            Assert.Equal(9, part.Collision.Length);
            // The level opened as the game's space: its mover with its part, which the world's service plays.
            var space = LevelSpace.Open(package);
            var mover = Assert.Single(space.Movers);
            Assert.Equal(("leaf", "turn", new Vector3(10, 10, 0)), (mover.Name, mover.Motion, mover.Pivot));
            Assert.Equal([0], mover.Parts);
            Assert.Equal("open", Assert.Single(mover.Clips).Name);
            Assert.Equal("leaf", Assert.Single(space.MoverParts).Node);
            var world = new LevelMovers(space.Movers, space.MoverParts);
            world.Start(night: false);
            world.Work(0, "open", 0);
            world.Step(1f, 30);
            Assert.Equal(1f, Vector3.Transform(Vector3.UnitX, world.PoseOf(0)).Y, 4);
            var cell = L2Cell.ReadFile(Path.Combine(package, Assert.Single(manifest.Cells).File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!;
            Assert.Equal(L2MeshBuffers.Version4, cell.Version);
            // The leaf and the post share a material but not a draw: the leaf's is apart, with its mover part, at both levels of detail.
            foreach (var lod in L2MeshBuffers.Decode(cell).Lods)
            {
                var oak = lod.Draws.Where(d => d.Material == 1).OrderBy(d => d.Mover).ToList();
                Assert.Equal([0, 1], oak.Select(d => d.Mover));
            }
            // Without a mover the two are one draw, the mesh version 2, and the manifest lists none.
            var plain = L2Package.PathFor(root, "plaintest");
            CellCook.Cook(new CellCookInput
            {
                Name = "plaintest", Vertices = [.. floor.Vertices.Select(v => v.Position * M)], Indices = [.. floor.Indices.Select(i => (int)i)],
                TriangleMaterials = new int[2], Materials = ["ground", "oak"], Ground = m => m == "ground", Passable = _ => false,
                Meshes = Meshes(mover: 0), CellSize = 48, BlockCells = 2,
            }, plain);
            var plainManifest = L2Package.Open(plain).Manifest;
            Assert.Null(plainManifest.Movers);
            Assert.Null(plainManifest.MoverParts);
            var plainCell = L2Cell.ReadFile(Path.Combine(plain, Assert.Single(plainManifest.Cells).File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!;
            Assert.Equal(L2MeshBuffers.Version2, plainCell.Version);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
