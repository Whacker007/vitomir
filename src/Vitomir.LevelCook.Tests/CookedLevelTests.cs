// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Navigation;
using Vitomir.Platform.Space;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>A cooked level read back as the game reads it</b> (Vitomir's own; the platform's level space and navigation, since Classic's
/// engine no longer plays cooked levels, Q313): a floor and a house cook into a package whose collision, lights, starts and
/// date are all there; the floor is ground and joined, the house's closed room is not reached from outside, the roof and the
/// body's margin round the walls are no ground; a street along a flat yard is one walkable whole and the yard gets none; a
/// decoration-only mesh is drawn and stops nothing; a route round the house is Detour's and keeps off its walls.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class CookedLevelTests
{
    const float M = L2Manifest.EngineUnitsPerMetre;
    static readonly Vector2 Close = new(0.05f, 0.3f);     // a point counts as ground when the mesh lies under it, near enough

    /// <summary>
    /// A 20 m × 20 m floor of 1 m squares (material 0, "ground") with a 4 m × 4 m × 3 m house on it from x 2 to 6 m and
    /// y −2 to 2 m (material 1, "wall"), in engine units (the cook's input), faces outward.
    /// </summary>
    static (List<Vector3> V, List<int> I, List<int> Mat) Scene()
    {
        var v = new List<Vector3>(); var idx = new List<int>(); var mat = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int m)
        {
            int at = v.Count;
            v.AddRange([a * M, b * M, c * M, d * M]);
            idx.AddRange([at, at + 1, at + 2, at, at + 2, at + 3]);
            mat.AddRange([m, m]);
        }
        for (int x = -10; x < 10; x++)
            for (int y = -10; y < 10; y++)
                Quad(new(x, y, 0), new(x + 1, y, 0), new(x + 1, y + 1, 0), new(x, y + 1, 0), 0);
        const float X0 = 2, X1 = 6, Y0 = -2, Y1 = 2, H = 3;
        Quad(new(X0, Y0, 0), new(X1, Y0, 0), new(X1, Y0, H), new(X0, Y0, H), 1);
        Quad(new(X1, Y0, 0), new(X1, Y1, 0), new(X1, Y1, H), new(X1, Y0, H), 1);
        Quad(new(X1, Y1, 0), new(X0, Y1, 0), new(X0, Y1, H), new(X1, Y1, H), 1);
        Quad(new(X0, Y1, 0), new(X0, Y0, 0), new(X0, Y0, H), new(X0, Y1, H), 1);
        Quad(new(X0, Y0, H), new(X1, Y0, H), new(X1, Y1, H), new(X0, Y1, H), 1);
        return (v, idx, mat);
    }

    static string Root() => Path.Combine(Path.GetTempPath(), "vitomir-cookedlevel-" + Guid.NewGuid().ToString("N"));

    static CellCookResult Cook(string root, string name, (List<Vector3> V, List<int> I, List<int> Mat) s, string[]? materials = null,
                               bool[]? passable = null, L2Date? date = null) =>
        CellCook.Cook(new CellCookInput
        {
            Name = name, Vertices = [.. s.V], Indices = [.. s.I], TriangleMaterials = [.. s.Mat], Materials = materials ?? ["ground", "wall"],
            Ground = m => m == "ground", Passable = _ => false, TrianglePassable = passable,
            Lights = [new L2Light("torch00", L2Light.Point, new Vector3(-3, 3, 2), new Vector3(1, 0.6f, 0.3f), 2, 8)],
            Anchors = [new L2Anchor { Id = $"{name}/starts/0", Kind = "start", Scene = name, Name = "playerstart00",
                                      Position = [-5, 0, 1], Rotation = [0, 0, -90], Group = 0 }],
            Date = date,
        }, L2Package.PathFor(root, name));

    static bool Ground(LevelNavigation nav, Vector3 at) =>
        nav.Nearest(at, out var on, Close) != 0 && Vector2.Distance(new(on.X, on.Y), new(at.X, at.Y)) < 0.01f;

    static bool Joined(LevelNavigation nav, Vector3 a, Vector3 b) => nav.Route(a, b) is { Count: > 0 } r && Vector3.Distance(r[^1], b) < 0.1f;

    [Fact]
    public void A_cooked_level_reads_back_whole_with_ground_on_its_floor_and_none_in_its_house()
    {
        var root = Root();
        try
        {
            var result = Cook(root, "celltest", Scene());
            Assert.Equal(800 + 10, result.Triangles);
            Assert.Equal(800, result.Walkable);
            Assert.True(result.NavWalkPolygons > 0, "the navigation mesh has no walkable polygon");
            var space = LevelSpace.Open(L2Package.PathFor(root, "celltest"));
            Assert.Equal("celltest", space.Name);
            Assert.Equal(result.Triangles, space.Collision.Triangles);
            var start = Assert.Single(space.Starts);
            Assert.Equal(new Vector3(-5, 0, 1), start.Position);
            var package = L2Package.Open(L2Package.PathFor(root, "celltest"));
            var lights = new List<L2Light>();
            foreach (var c in package.Manifest.Cells)
                if (L2Cell.ReadFile(Path.Combine(package.Folder, c.File), t => t == L2LightChunk.Tag).Find(L2LightChunk.Tag) is { } chunk)
                    lights.AddRange(L2LightChunk.Decode(chunk));
            Assert.Equal(new Vector3(-3, 3, 2), Assert.Single(lights).Position);

            var nav = space.Navigation!;
            Assert.True(Ground(nav, new Vector3(-5, 0, 0)), "no ground at the start");
            Assert.True(Ground(nav, new Vector3(-8, -8, 0)), "no ground in the floor's corner");
            Assert.True(Joined(nav, new Vector3(-5, 0, 0), new Vector3(-8, -8, 0)), "the floor is not one piece");
            // The floor inside the house's closed walls may be ground (a room), but no walker gets in from outside.
            if (Ground(nav, new Vector3(4, 0, 0))) Assert.False(Joined(nav, new Vector3(-5, 0, 0), new Vector3(4, 0, 0)), "a route into the closed house");
            Assert.False(Ground(nav, new Vector3(4, 0, 3)), "ground on the house's roof");
            // The body's margin (0.25 m) is taken off round the house: nothing just outside its wall.
            Assert.False(Ground(nav, new Vector3(2 - 5f / M, 0, 0)), "ground within the agent's radius of the wall");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_cooked_level_s_navigation_draws_its_edges_near_a_point_and_none_far_off()
    {
        var root = Root();
        try
        {
            Cook(root, "celldraw", Scene());
            var nav = LevelSpace.Open(L2Package.PathFor(root, "celldraw")).Navigation!;
            var near = new Vitomir.Platform.Hosting.DebugDrawList();
            nav.Draw(near, new Vector3(-5, 0, 0), 40f);
            Assert.NotEmpty(near.Lines);
            // Every line on the floor (lifted a little off it) and on its edges or inside it; the mesh's own edges are among them.
            Assert.All(near.Lines, l => Assert.InRange(l.From.Z, -0.1f, 0.3f));
            Assert.All(near.Lines, l => Assert.InRange(l.From.X, -10.01f, 10.01f));
            Assert.Contains(near.Lines, l => l.Colour == LevelNavigation.MeshEdge);
            // Far off, nothing.
            var far = new Vitomir.Platform.Hosting.DebugDrawList();
            nav.Draw(far, new Vector3(500, 500, 0), 40f);
            Assert.Empty(far.Lines);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_cooked_level_keeps_its_date_and_one_cooked_without_a_date_stands_on_mid_May()
    {
        // Vitomir's own: the generator's date goes through the cook into the manifest, where the renderer's sun reads it.
        var root = Root();
        try
        {
            Cook(root, "dated", Scene(), date: new L2Date { Day = 243, Hour = 10f });
            Cook(root, "undated", Scene());
            var date = L2Date.Of(L2Package.Open(L2Package.PathFor(root, "dated")).Manifest);
            Assert.Equal((243, (float?)10f), (date.Day, date.Hour));
            var old = L2Package.Open(L2Package.PathFor(root, "undated")).Manifest;
            Assert.Null(old.Date);
            Assert.Equal((135, (float?)null), (L2Date.Of(old).Day, L2Date.Of(old).Hour));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    /// <summary>The scene with the floor's squares north of <paramref name="southOf"/> meters made a yard (material 2: solid, not ground).</summary>
    static (List<Vector3> V, List<int> I, List<int> Mat) Yard(float southOf)
    {
        var (v, idx, mat) = Scene();
        int floorOnly = idx.Count / 3 - 10;                                   // the floor's triangles come first
        for (int t = 0; t < floorOnly; t++)
        {
            var c = (v[idx[3 * t]] + v[idx[3 * t + 1]] + v[idx[3 * t + 2]]) / 3 / M;
            if (c.Y > southOf) mat[t] = 2;
        }
        return (v, idx, mat);
    }

    [Fact]
    public void A_street_beside_a_flat_yard_keeps_its_ground_and_the_yard_gets_none()
    {
        // A 3 m street (ground) along a 17 m yard of the same height (solid, not ground): Recast can join them, so a
        // polygon's middle can fall in the yard; the street must stay one walkable whole (Vitomir's own: CellCook.BuildNavMesh).
        var root = Root();
        try
        {
            Cook(root, "yard", Yard(-7), ["ground", "wall", "yard"]);
            var nav = LevelSpace.Open(L2Package.PathFor(root, "yard")).Navigation!;
            Vector3 a = new(-8, -8.5f, 0), b = new(0, -8.5f, 0), c = new(8, -8.5f, 0);
            Assert.True(Ground(nav, a) && Ground(nav, b) && Ground(nav, c), "no ground somewhere along the street");
            Assert.True(Joined(nav, a, b) && Joined(nav, a, c), "the street is not one piece");
            Assert.False(Ground(nav, new Vector3(-5, 6, 0)), "ground in the middle of the yard");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_narrow_street_along_a_wide_flat_yard_is_never_one_polygon_with_it()
    {
        // A 2 m street (ground) along the floor's south edge, the other 18 m a yard of the same height (solid, not ground),
        // the house standing in it. Unless the yard's triangles are rasterized as no area, Recast makes street and yard one
        // region and cuts polygons reaching across both (Vitomir's own: CellCook.BuildNavMesh).
        var root = Root();
        try
        {
            Cook(root, "lane", Yard(-8), ["ground", "wall", "yard"]);
            var nav = LevelSpace.Open(L2Package.PathFor(root, "lane")).Navigation!;
            var west = new Vector3(-9, -9, 0);
            Assert.True(Ground(nav, west), "no ground at the street's west end");
            for (float x = -9; x <= 9; x += 0.5f)
            {
                var at = new Vector3(x, -9, 0);
                Assert.True(Ground(nav, at), $"no ground on the street at x {x} m");
                Assert.True(Joined(nav, west, at), $"the street is cut at x {x} m");
            }
            // Nowhere in the yard, half a meter or more from the street, is there ground.
            for (float y = -7.5f; y <= 9.5f; y += 0.5f)
                for (float x = -9.5f; x <= 9.5f; x += 0.5f)
                    Assert.False(Ground(nav, new Vector3(x, y, 0)), $"ground in the yard at {x}, {y} m");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_decoration_only_mesh_is_drawn_but_stops_nothing()
    {
        // The house's ten triangles named decoration (CellCookInput.TrianglePassable, Vitomir's own): the floor under it is ground
        // joined to the rest, as if the house were not there.
        var root = Root();
        try
        {
            var s = Scene();
            int count = s.I.Count / 3;
            Cook(root, "deco", s, passable: [.. Enumerable.Range(0, count).Select(t => t >= count - 10)]);
            var space = LevelSpace.Open(L2Package.PathFor(root, "deco"));
            Assert.Equal(0f, space.Collision.Floor(4, 0, 4, 5)!.Value, 2);    // the floor, not the roof
            Assert.Null(space.Collision.Ray(new Vector3(0, 0, 1), Vector3.UnitX, 10f));   // nothing stops a body walking through
            var nav = space.Navigation!;
            Assert.True(Ground(nav, new Vector3(4, 0, 0)), "no ground where the house stood");
            Assert.True(Joined(nav, new Vector3(-8, 0, 0), new Vector3(4, 0, 0)));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_route_round_the_house_is_Detour_s_and_keeps_off_its_walls()
    {
        var root = Root();
        try
        {
            Cook(root, "route", Scene());
            var nav = LevelSpace.Open(L2Package.PathFor(root, "route")).Navigation!;
            var (from, to) = (new Vector3(-2, 0, 0), new Vector3(9, 0, 0));   // west of the house, east of it
            var route = nav.Route(from, to);
            Assert.NotNull(route);
            Assert.True(route.Count > 1, "a route round the house has corners");
            // Every corner is outside the house's footprint by the navigation mesh's margin, near enough.
            foreach (var w in route)
                Assert.False(w.X > 2 - 0.14f && w.X < 6 + 0.14f && MathF.Abs(w.Y) < 2 + 0.14f, $"a corner at {w} is in the house");
            // Across open ground the path is one straight line.
            var straight = nav.Route(new Vector3(-8, -8, 0), new Vector3(-8, 8, 0));
            Assert.Single(straight!);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
