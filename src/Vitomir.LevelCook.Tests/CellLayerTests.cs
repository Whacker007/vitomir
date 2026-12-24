// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>Stuffs blended on one surface, in the cook</b> (Vitomir's own; a request of the levels'): a layer must keep its surface's
/// depth to the last bit, so at the second level of detail the layer's draw and its surface's are kept whole, and the far
/// versions leave the layer out.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class CellLayerTests
{
    const float M = L2Manifest.EngineUnitsPerMetre;

    [Fact]
    public void A_layer_and_its_surface_are_kept_whole_at_the_second_level_and_the_layer_left_out_far()
    {
        // A floor of 16 x 16 quads, flat, so a reducer would take most of its triangles.
        const int n = 16;
        var verts = new L2Vertex[(n + 1) * (n + 1)];
        for (int y = 0; y <= n; y++)
            for (int x = 0; x <= n; x++)
                verts[y * (n + 1) + x] = new() { Position = new(8 + x * 0.25f, 8 + y * 0.25f, 0), Normal = Vector3.UnitZ, Tangent = new(1, 0, 0, 1), Color = 0xffffffff };
        var tris = new List<uint>();
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                uint a = (uint)(y * (n + 1) + x), b = a + 1, c = a + n + 1, d = c + 1;
                tris.AddRange([a, b, d, a, d, c]);
            }
        var plain = new CookMesh("plain", 0, [.. verts.Select(v => v with { Position = v.Position + new Vector3(0, 0, -1) })], [.. tris]);
        var floor = new CookMesh("floor", 1, verts, [.. tris]);
        var moss = new CookMesh("floor+0", 2, [.. verts], [.. tris]);
        var root = Path.Combine(Path.GetTempPath(), "vitomir-layertest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var package = L2Package.PathFor(root, "layertest");
            CellCook.Cook(new CellCookInput
            {
                Name = "layertest", Vertices = [.. verts.Select(v => v.Position * M)], Indices = [.. tris.Select(t => (int)t)],
                TriangleMaterials = new int[tris.Count / 3], Materials = ["plain", "ground", "ground+moss"], Ground = m => m == "ground", Passable = _ => false,
                Meshes = [plain, floor, moss], CellSize = 48, BlockCells = 2, LayerMaterials = [false, false, true], LayeredMaterials = [false, true, false],
            }, package);
            var manifest = L2Package.Open(package).Manifest;
            var cell = L2Cell.ReadFile(Path.Combine(package, Assert.Single(manifest.Cells).File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!;
            var lods = L2MeshBuffers.Decode(cell).Lods;
            Assert.Equal(2, lods.Count);
            static int Count(L2MeshLod l, int m) => l.Draws.Where(d => d.Material == m).Sum(d => d.IndexCount);
            Assert.True(Count(lods[1], 0) < Count(lods[0], 0));           // a plain surface is reduced
            Assert.Equal(Count(lods[0], 1), Count(lods[1], 1));           // the layered one kept whole
            Assert.Equal(Count(lods[0], 2), Count(lods[1], 2));           // and its layer with it
            Assert.Equal(tris.Count, Count(lods[1], 2));
            var far = Assert.Single(manifest.Far ?? []);
            var farLod = Assert.Single(L2MeshBuffers.Decode(L2Cell.ReadFile(Path.Combine(package, far.File), t => t == L2Mesh.Tag).Find(L2Mesh.Tag)!).Lods);
            Assert.DoesNotContain(farLod.Draws, d => d.Material == 2);   // far off, the layer is left out
            Assert.Contains(farLod.Draws, d => d.Material == 1);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
