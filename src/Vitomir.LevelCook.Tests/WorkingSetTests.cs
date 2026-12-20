// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>The texture memory a place in a cooked level asks for</b> (Vitomir's own; a request of the levels'): the streamer's mip
/// rule at the game camera's view, a surface's maps counted from the finest mip any place in reach wants, the neighbours
/// seen and a cell two away not, the resident cell seen from everywhere, the small mips always in; and a cooked floor read
/// back from its package, its map wanted whole from eye height.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class WorkingSetTests
{
    static WorkingSet.Map MapOf(string file, int size)
    {
        var levels = new List<long>();
        for (int s = size; s >= 1; s >>= 1) levels.Add(Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16L);   // BC7: 16 bytes a 4 × 4 block
        return new WorkingSet.Map(file, size, size, [.. levels]);
    }

    static (Vector3, Vector3) Box(float x, float y, float z, float half) => (new(x - half, y - half, z), new(x + half, y + half, z));

    [Fact]
    public void The_reference_view_is_the_game_camera_s_and_the_mip_rule_is_the_streamer_s()
    {
        Assert.Equal(64.37f, WorkingSet.ReferenceFovDegrees, 2);
        Assert.Equal(1144.1f, WorkingSet.PixelsPerMetre(1f), 0);                 // 720 pixels over tan 32.2°
        Assert.Equal(WorkingSet.PixelsPerMetre(WorkingSet.Nearest), WorkingSet.PixelsPerMetre(0.01f));   // nothing nearer counts
        Assert.Equal(0, WorkingSet.MipFor(1024, 1024, 1144f, 1f, 11));            // a 1 m tile at a metre: the whole map
        Assert.Equal(3, WorkingSet.MipFor(1024, 1024, 128f, 1f, 11));            // eight texels a pixel: three mips down
        Assert.Equal(2, WorkingSet.MipFor(1024, 1024, 1144f / 8, 1f, 11));       // just under eight: two (never fewer texels than pixels)
        Assert.Equal(10, WorkingSet.MipFor(1024, 1024, 1144f, 0f, 11));          // no density known: the smallest
        Assert.Equal(1.0f, WorkingSet.Distance(new(0, 0, 0), new(1, 1, 1), new(2, 0, 0), new(3, 1, 1)));
        Assert.Equal(0f, WorkingSet.Distance(new(0, 0, 0), new(2, 2, 2), new(1, 1, 1), new(3, 3, 3)));
    }

    [Fact]
    public void A_place_holds_its_own_and_its_neighbours_maps_by_the_nearest_it_comes_the_resident_cell_s_from_everywhere_and_the_small_mips_always()
    {
        var maps = new[] { MapOf("near.ktx2", 1024), MapOf("far.ktx2", 1024), MapOf("resident.ktx2", 512) };
        // The grid is 64 m cells; the eye stands at the middle of c0_0 (1.6 m up), c1_0 and c3_0 stand alone.
        var eye00 = Box(32, 32, 1.6f, 1);
        var cells = new List<WorkingSet.Cell>
        {
            new("c0_0", (0, 0), [eye00], []),
            new("c1_0", (1, 0), [Box(66, 32, 1.6f, 1)], [new WorkingSet.Draw(new(64, 30, 0), new(65, 34, 3), [0], 1f)]),   // a wall 31 m from c0_0's eye, at c1_0's
            new("c3_0", (3, 0), [Box(224, 32, 1.6f, 1)], [new WorkingSet.Draw(new(200, 30, 0), new(201, 34, 3), [1], 1f)]),  // two cells off c0_0 and c1_0
            new("resident", null, [], [new WorkingSet.Draw(new(-500, -500, 0), new(500, 500, 0), [2], 1f)]),                 // the ground under all
        };
        var r = WorkingSet.Compute(cells, maps);

        long always = maps.Sum(m => m.From(m.Small));
        Assert.Equal(always, r.Always);
        Assert.Equal(["c0_0", "c1_0", "c3_0"], r.Cells.Select(c => c.Id).ToArray());   // the resident cell is no place of its own
        var need = r.Cells.ToDictionary(c => c.Id, c => c.Bytes);

        // c0_0: the wall 31 m off wants mip 4 of 1024 (1024 texels a metre over 37 pixels a metre); the ground right under
        // the eye wants the resident map whole; the far wall nothing beyond its small mips.
        int wallMip = WorkingSet.MipFor(1024, 1024, WorkingSet.PixelsPerMetre(31f), 1f, maps[0].LevelBytes.Length);
        Assert.Equal(4, wallMip);
        Assert.Equal(always + maps[0].From(wallMip) - maps[0].From(maps[0].Small) + maps[2].From(0) - maps[2].From(maps[2].Small), need["c0_0"]);
        // c1_0 stands by its own wall, so wants it whole, and sees the far one not; c3_0 sees its own wall from 22 m, the near one not.
        Assert.Equal(always + maps[0].From(0) - maps[0].From(maps[0].Small) + maps[2].From(0) - maps[2].From(maps[2].Small), need["c1_0"]);
        int farMip = WorkingSet.MipFor(1024, 1024, WorkingSet.PixelsPerMetre(22f), 1f, maps[1].LevelBytes.Length);
        Assert.Equal(always + maps[1].From(farMip) - maps[1].From(maps[1].Small) + maps[2].From(0) - maps[2].From(maps[2].Small), need["c3_0"]);
        Assert.Equal(("c1_0", need["c1_0"]), r.Largest);
        // The largest cell's heaviest maps, heaviest first: its own wall's map whole, then the resident ground's (the far wall's,
        // not needed there, is not named).
        Assert.Equal([("near.ktx2", maps[0].From(0)), ("resident.ktx2", maps[2].From(0))], r.LargestMaps);
        Assert.Equal(need["c3_0"], r.Median);
        Assert.Equal(maps.Sum(m => m.From(0)), r.OnDisk);
        Assert.Contains("the largest", WorkingSet.Line(r));
    }

    [Fact]
    public void A_cooked_floor_read_back_from_its_package_wants_its_map_whole_from_eye_height()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-workingset-" + Guid.NewGuid().ToString("N"));
        var package = L2Package.PathFor(root, "settest");
        try
        {
            // A 20 m floor of one material, UVs a tile a metre, cooked as one cell; its colour map 256 texels square.
            const float M = L2Manifest.EngineUnitsPerMetre;
            var v = new[] { new Vector3(0, 0, 0), new Vector3(20, 0, 0), new Vector3(20, 20, 0), new Vector3(0, 20, 0) }
                .Select(p => new L2Vertex { Position = p, Normal = Vector3.UnitZ, Tangent = new(1, 0, 0, 1), Uv0 = new(p.X, p.Y), Color = 0xffffffff }).ToArray();
            CellCook.Cook(new CellCookInput
            {
                Name = "settest", Vertices = [.. v.Select(x => x.Position * M)], Indices = [0, 1, 2, 0, 2, 3], TriangleMaterials = [0, 0],
                Materials = ["ground"], Ground = m => m == "ground", Passable = _ => false, Meshes = [new CookMesh("floor", 0, v, [0, 1, 2, 0, 2, 3])], CellSize = 0,
            }, package);
            var rgba = new byte[256 * 256 * 4];
            for (int i = 0; i < rgba.Length; i++) rgba[i] = (byte)(i * 7);
            Directory.CreateDirectory(Path.Combine(package, "textures"));
            Directory.CreateDirectory(Path.Combine(package, "materials"));
            File.WriteAllBytes(Path.Combine(package, "textures", "floor.ktx2"), TextureCook.Cook(rgba, 256, 256, TextureKind.Colour).Write());
            File.WriteAllText(Path.Combine(package, "materials", "ground.json"),
                new L2Material { BaseColorTexture = new L2MaterialMap { File = "textures/floor.ktx2" } }.Write());
            var opened = L2Package.Open(package);
            opened.Manifest.MaterialFiles = ["materials/ground.json"];
            File.WriteAllText(Path.Combine(package, L2Package.ManifestFile), opened.Manifest.Write());

            var r = WorkingSet.Of(package);
            var place = Assert.Single(r.Cells);
            // The floor is 1.6 m under the eye: 256 texels a metre against 715 pixels a metre, so the whole map.
            Assert.Equal(r.OnDisk, place.Bytes);
            Assert.True(r.Always > 0 && r.Always < r.OnDisk);
            Assert.InRange(new FileInfo(Path.Combine(package, "textures", "floor.ktx2")).Length - r.OnDisk, 0, 1024);   // the map's levels, less its header
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
