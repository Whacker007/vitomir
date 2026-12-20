// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json.Nodes;
using Vitomir.Formats.L2;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>The lights a player can put out and light</b> (Vitomir's own; a request of the levels', stage 1): the layout's <c>fixtures</c> read
/// with their defaults and what is wrong said; each mesh a fixture names cooked into draws of its own, marked with its part in
/// <c>MESH</c> version 3, a level with none keeping version 2's bytes; and the manifest's <c>fixtures</c> and <c>fixtureParts</c>.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class CellFixtureTests
{
    const float M = L2Manifest.EngineUnitsPerMetre;

    const string Layout = """
        { "fixtures": [
            { "name": "nave_wheel", "kind": "candle", "lights": ["nave_wheel_light"], "parts": { "lit": ["nave_wheel_flame*"] },
              "start": { "night": "lit", "day": "out" } },
            { "name": "forge_hearth", "kind": "fire", "putOut": ["water"], "kept": true, "at": [1, 2, 0.5],
              "lights": ["forge_light"],
              "states": { "lit": 1.0, "low": 0.45, "smoulder": { "share": 0.12, "colour": [1.0, 0.35, 0.12] }, "out": 0 },
              "parts": { "lit": ["forge_flame", "forge_embers"], "low": ["forge_flame_low", "forge_embers"], "smoulder": ["forge_embers"] },
              "start": "low" },
            { "name": "bad_kind", "kind": "lamppost", "lights": ["x"] },
            { "name": "torch_a", "kind": "torch", "lights": ["torch_a_light"], "start": "blazing", "parts": { "burning": ["torch_a_flame"] } },
            { "name": "nave_wheel", "kind": "candle" } ] }
        """;

    [Fact]
    public void The_layouts_fixtures_are_read_with_their_defaults_and_whats_wrong_said()
    {
        var problems = new List<string>();
        var read = L2LayoutFixtures.FromLayout(JsonNode.Parse(Layout), problems);
        Assert.Equal(["nave_wheel", "forge_hearth", "torch_a"], read.Select(r => r.Fixture.Name));
        var wheel = read[0].Fixture;
        Assert.Equal(["lit", "out"], wheel.States.Select(s => s.Name));                  // left out: lit 1, out 0
        Assert.Equal([1f, 0f], wheel.States.Select(s => s.Share));
        Assert.Equal(("out", "lit"), (wheel.Start.Day, wheel.Start.Night));
        Assert.Null(wheel.PutOut);                                                        // by hand, the kind's own
        Assert.Equal(["hand"], wheel.PutOutBy);
        var forge = read[1].Fixture;
        Assert.Equal(["lit", "low", "smoulder", "out"], forge.States.Select(s => s.Name));
        Assert.Equal([1.0f, 0.35f, 0.12f], forge.States[2].Colour!);
        Assert.Equal(("low", "low"), (forge.Start.Day, forge.Start.Night));
        Assert.Equal(["water"], forge.PutOut);
        Assert.True(forge.Kept);
        Assert.Equal([1f, 2f, 0.5f], forge.At!);
        var torch = read[2].Fixture;
        Assert.Equal(("lit", "lit"), (torch.Start.Day, torch.Start.Night));               // an unknown start: lit, and said
        Assert.Empty(read[2].Parts);                                                     // parts for an unknown state: left out
        Assert.Equal(4, problems.Count);
        Assert.Contains(problems, p => p.Contains("bad_kind") && p.Contains("lamppost"));
        Assert.Contains(problems, p => p.Contains("blazing"));
        Assert.Contains(problems, p => p.Contains("burning"));
        Assert.Contains(problems, p => p.Contains("a second fixture of that name"));

        // A mesh's part: its fixture and every state that names it; the same pair, the same part.
        var wheelPart = L2LayoutFixtures.PartOf(read, "nave_wheel_flame_03")!.Value;
        Assert.Equal(0, wheelPart.Fixture);
        Assert.Equal(["lit"], wheelPart.States);
        var embers = L2LayoutFixtures.PartOf(read, "FORGE_EMBERS")!.Value;
        Assert.Equal(1, embers.Fixture);
        Assert.Equal(["lit", "low", "smoulder"], embers.States);
        Assert.Null(L2LayoutFixtures.PartOf(read, "nave_wheel_ring"));
        var (parts, of) = L2LayoutFixtures.Parts(read, ["wall", "nave_wheel_flame_01", "forge_flame", "nave_wheel_flame_02", "forge_embers"]);
        Assert.Equal([0, 1, 2, 1, 3], of);
        Assert.Equal(3, parts.Count);
        Assert.Equal(1, parts[1].Fixture);
        Assert.Equal(["lit"], parts[1].States);
    }

    [Fact]
    public void A_draws_part_is_written_in_version_3_and_a_mesh_with_none_keeps_version_2s_bytes()
    {
        var verts = new[] { new L2Vertex { Position = Vector3.Zero }, new L2Vertex { Position = Vector3.UnitX }, new L2Vertex { Position = Vector3.UnitY } };
        L2MeshBuffers With(int part) => new()
        {
            Lods = [new L2MeshLod { Vertices = verts, Indices = [0, 1, 2, 0, 1, 2],
                                    Draws = [new(0, 0, 3, Vector3.Zero, Vector3.One, 1f), new(0, 3, 3, Vector3.Zero, Vector3.One, 1f, part)] }],
        };
        var plain = With(0).Encode();
        Assert.Equal(L2MeshBuffers.Version2, plain.Version);
        var marked = With(7).Encode();
        Assert.Equal(L2MeshBuffers.Version3, marked.Version);
        Assert.Equal(plain.Payload.Length, marked.Payload.Length);                       // the same bytes but the part's word
        Assert.Equal([0, 7], L2MeshBuffers.Decode(marked).Lods[0].Draws.Select(d => d.Part));
        Assert.Equal([0, 0], L2MeshBuffers.Decode(plain).Lods[0].Draws.Select(d => d.Part));
        Assert.True(L2MeshBuffers.IsBuffers(3));
        Assert.False(L2MeshBuffers.IsBuffers(1));
    }

    /// <summary>A 4 m square of floor (material 0) and two small flames of one material (1) over it, the first a fixture's part; all inside one cell.</summary>
    static List<CookMesh> Meshes(int flamePart)
    {
        static L2Vertex V(float x, float y, float z) => new() { Position = new(x + 10, y + 10, z), Normal = Vector3.UnitZ, Tangent = new(1, 0, 0, 1) };
        var floor = new CookMesh("floor", 0, [V(-2, -2, 0), V(2, -2, 0), V(2, 2, 0), V(-2, 2, 0)], [0, 1, 2, 0, 2, 3]);
        var flame = new CookMesh("wheel_flame", 1, [V(0, 0, 1), V(0.05f, 0, 1), V(0, 0, 1.1f)], [0, 1, 2], flamePart);
        var other = new CookMesh("lamp_flame", 1, [V(1, 1, 1), V(1.05f, 1, 1), V(1, 1, 1.1f)], [0, 1, 2]);
        return [floor, flame, other];
    }

    [Fact]
    public void A_fixtures_part_is_cooked_into_a_draw_of_its_own_and_the_manifest_lists_the_fixtures()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-fixturetest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var meshes = Meshes(flamePart: 1);
            var floor = meshes[0];
            var package = L2Package.PathFor(root, "fixturetest");
            var fixture = new L2Fixture { Name = "wheel", Kind = "candle", Lights = ["wheel_light"],
                                          States = [new() { Name = "lit", Share = 1 }, new() { Name = "out", Share = 0 }] };
            CellCook.Cook(new CellCookInput
            {
                Name = "fixturetest", Vertices = [.. floor.Vertices.Select(v => v.Position * M)], Indices = [.. floor.Indices.Select(i => (int)i)],
                TriangleMaterials = new int[2], Materials = ["ground", "flame"], Ground = m => m == "ground", Passable = _ => false,
                Meshes = meshes, CellSize = 48, BlockCells = 2,
                Fixtures = [fixture], FixtureParts = [new L2FixturePart { Fixture = 0, States = ["lit"] }],
            }, package);
            var manifest = L2Package.Open(package).Manifest;
            Assert.Equal("wheel", Assert.Single(manifest.Fixtures!).Name);
            Assert.Equal(["lit"], Assert.Single(manifest.FixtureParts!).States);
            var cell = L2Cell.ReadFile(Path.Combine(package, Assert.Single(manifest.Cells).File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!;
            Assert.Equal(L2MeshBuffers.Version3, cell.Version);
            var draws = L2MeshBuffers.Decode(cell).Lods[0].Draws;
            // The two flames share a material but not a draw: the fixture's is apart, with its part.
            var flames = draws.Where(d => d.Material == 1).OrderBy(d => d.Part).ToList();
            Assert.Equal([0, 1], flames.Select(d => d.Part));
            Assert.All(flames, d => Assert.Equal(3, d.IndexCount));
            Assert.Equal(0, Assert.Single(draws, d => d.Material == 0).Part);
            // Without a fixture the flames are one draw and the cell's mesh is version 2.
            var plain = L2Package.PathFor(root, "plaintest");
            CellCook.Cook(new CellCookInput
            {
                Name = "plaintest", Vertices = [.. floor.Vertices.Select(v => v.Position * M)], Indices = [.. floor.Indices.Select(i => (int)i)],
                TriangleMaterials = new int[2], Materials = ["ground", "flame"], Ground = m => m == "ground", Passable = _ => false,
                Meshes = Meshes(flamePart: 0), CellSize = 48, BlockCells = 2,
            }, plain);
            var plainManifest = L2Package.Open(plain).Manifest;
            Assert.Null(plainManifest.Fixtures);
            var plainCell = L2Cell.ReadFile(Path.Combine(plain, Assert.Single(plainManifest.Cells).File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!;
            Assert.Equal(L2MeshBuffers.Version2, plainCell.Version);
            Assert.Equal(6, Assert.Single(L2MeshBuffers.Decode(plainCell).Lods[0].Draws, d => d.Material == 1).IndexCount);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
