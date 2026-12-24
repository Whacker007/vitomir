// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>Far trees drawn as their pictures, in the cook</b> (Vitomir's own; a request of the levels'): a tree's mesh is drawn as it
/// is in its cell and left out of the far versions, where the tree is a square of four corners at its middle (its turn in the
/// normal, its radius in the tangent, w 2 marking a corner, the corner in the first set) in the far version of the block its
/// middle is in, one draw a kind; a block with nothing but trees still gets a far version.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class CellImpostorTests
{
    const float M = L2Manifest.EngineUnitsPerMetre;

    static CookMesh Box(string name, int material, Vector3 min, Vector3 max, int impostor = -1)
    {
        Vector3[] c = [new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(max.X, max.Y, min.Z), new(min.X, max.Y, min.Z),
                       new(min.X, min.Y, max.Z), new(max.X, min.Y, max.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z)];
        uint[] idx = [0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7];
        return new CookMesh(name, material, [.. c.Select(p => new L2Vertex { Position = p, Normal = Vector3.UnitZ, Tangent = new(1, 0, 0, 1), Color = 0xffffffff })], idx, 0, impostor);
    }

    [Fact]
    public void A_tree_is_its_mesh_in_its_cell_and_a_square_in_the_far_version()
    {
        var ground = Box("ground", 0, new(0, 0, -0.2f), new(40, 20, 0));
        var tree = Box("tree", 1, new(29, 9, 0), new(31, 11, 4), impostor: 0);   // two trees, in two blocks
        var tree2 = Box("tree2", 1, new(4, 4, 0), new(6, 6, 4), impostor: 0);
        var root = Path.Combine(Path.GetTempPath(), "vitomir-impostortest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var package = L2Package.PathFor(root, "impostortest");
            CellCook.Cook(new CellCookInput
            {
                Name = "impostortest", Vertices = [.. ground.Vertices.Select(v => v.Position * M)], Indices = [.. ground.Indices.Select(i => (int)i)],
                TriangleMaterials = new int[ground.Indices.Length / 3], Materials = ["ground", "bark", "tree_impostor"], Ground = m => m == "ground",
                Passable = _ => false, Meshes = [ground, tree, tree2], CellSize = 10, BlockCells = 2,
                Impostors = [new CookImpostor(2, new Vector3(30, 10, 2), 0f, 1f, 2.5f, 8), new CookImpostor(2, new Vector3(5, 5, 2), 1f, 0f, 3f, 8)],
            }, package);
            var manifest = L2Package.Open(package).Manifest;
            static L2MeshLod Read(string package, string file) =>
                L2MeshBuffers.Decode(L2Cell.ReadFile(Path.Combine(package, file), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!).Lods[0];
            // In its cell, the tree is its own triangles.
            Assert.Contains(manifest.Cells.Where(c => c.File is { Length: > 0 }), c => Read(package, c.File).Draws.Any(d => d.Material == 1));
            // In the far versions, never its triangles; each tree a square, in the block its middle is in.
            var fars = manifest.Far!.Select(f => (f, Lod: Read(package, f.File))).ToList();
            Assert.All(fars, f => Assert.DoesNotContain(f.Lod.Draws, d => d.Material == 1));
            var squares = fars.SelectMany(f => f.Lod.Draws.Where(d => d.Material == 2).Select(d => (f.f, f.Lod, d))).ToList();
            Assert.Equal(2, squares.Count);                                                      // a draw in each block's far version
            Assert.Equal(2, squares.Select(s => s.f.Id).Distinct().Count());
            foreach (var (entry, lod, d) in squares)
            {
                Assert.Equal(6, d.IndexCount);
                var corners = Enumerable.Range(d.FirstIndex, 6).Select(i => lod.Vertices[lod.Indices[i]]).Distinct().ToList();
                Assert.Equal(4, corners.Count);
                Assert.All(corners, v => Assert.Equal(2f, v.Tangent.W));
                Assert.Single(corners.Select(v => v.Position).Distinct());                       // all four at its middle
                var centre = corners[0].Position;
                bool first = MathF.Abs(centre.X - 30) < 1;                                  // metres, as the cook keeps them
                Assert.Equal(first ? new Vector3(30, 10, 2) : new Vector3(5, 5, 2), centre);
                Assert.InRange(centre.X, entry.Bounds.Min[0], entry.Bounds.Max[0]);
                Assert.Equal(first ? 2.5f : 3f, corners[0].Tangent.X);
                Assert.Equal(first ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0), corners[0].Normal);
                Assert.Equal(new[] { -1f, 1f }, corners.Select(v => v.Uv0.X).Distinct().Order().ToArray());
                Assert.True(d.UvDensity > 0f);
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
