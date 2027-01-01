// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The reading of a package's cells is adapted from the Classic engine's CellStream.cs (its cell world, removed in 2.0), reworked for the
// platform: in meters, with every cell read at once.
using System.Numerics;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using Vitomir.Formats.L2;
using Vitomir.Platform.Core;
using Vitomir.Platform.Navigation;

namespace Vitomir.Platform.Space;

/// <summary>
/// A level's space for the simulation: its collision as one <see cref="CollisionWorld"/>, its navigation mesh (<see cref="LevelNavigation"/>,
/// when the package has one), its anchors, its exits (<see cref="LevelExits"/>) and its bounds. A world holds one as a service
/// (<see cref="Bodies.MovementServices.Register"/>), and it is read-only while the world steps. A game asks for it as the API's
/// <see cref="ISpace"/>: its collision queries, its marks, ladders, places, exits, anchors and navigation.
/// </summary>
public sealed class LevelSpace : ISpace
{
    // ---------------------------------------------------------------- the space a game asks about (the API's ISpace)

    ISpace Solid => Collision;
    CollisionHit? ISpace.Ray(Vector3 origin, Vector3 direction, float length, SpaceSurface mask) => Solid.Ray(origin, direction, length, mask);
    CollisionHit? ISpace.SphereSweep(Vector3 origin, Vector3 direction, float length, float radius, SpaceSurface mask) =>
        Solid.SphereSweep(origin, direction, length, radius, mask);
    CollisionHit? ISpace.CapsuleSweep(in Capsule capsule, Vector3 direction, float length, SpaceSurface mask) =>
        Solid.CapsuleSweep(capsule, direction, length, mask);
    float ISpace.Penetration(in Capsule capsule, SpaceSurface mask, out int triangle) => Solid.Penetration(capsule, mask, out triangle);
    Vector3 ISpace.Depenetrate(ref Capsule capsule, float skin, SpaceSurface mask, int passes) => Solid.Depenetrate(ref capsule, skin, mask, passes);
    float? ISpace.Floor(float x, float y, float z, float window, SpaceSurface mask) => Solid.Floor(x, y, z, window, mask);
    int ISpace.Triangles => Collision.Triangles;
    (Vector3 A, Vector3 B, Vector3 C) ISpace.Corners(int triangle) => Collision.Corners(triangle);
    Vector3 ISpace.Normal(int triangle) => Collision.Normal(triangle);
    SpaceSurface ISpace.Surface(int triangle) => Solid.Surface(triangle);
    ushort ISpace.Material(int triangle) => Solid.Material(triangle);
    bool ISpace.NoStand(int triangle) => Collision.NoStand(triangle);
    bool ISpace.NoClimb(int triangle, Vector3 point) => Collision.NoClimb(triangle, point);
    HoldsArea? ISpace.HoldsAt(Vector3 point) => Solid.HoldsAt(point);
    bool ISpace.HoldNear(Vector3 point, float reach, out Vector3 hold) => Solid.HoldNear(point, reach, out hold);
    IReadOnlyList<Ladder> ISpace.Ladders => Solid.Ladders;
    PlaceKind ISpace.PlaceAt(Vector3 point) => Places.At(point);
    IReadOnlyList<LevelExit> ISpace.Exits => Exits.List;
    INavigation? ISpace.Navigation => Navigation;

    public string Name { get; }
    public CollisionWorld Collision { get; }
    public LevelNavigation? Navigation { get; }
    public IReadOnlyList<LevelAnchor> Anchors { get; }
    /// <summary>Where the space came from (a package folder), or empty.</summary>
    public string Source { get; init; } = "";
    /// <summary>The level's exits (Vitomir's own): the manifest's, or else none.</summary>
    public LevelExits Exits { get; init; } = LevelExits.None;
    /// <summary>
    /// The box around the level, in meters: the manifest's <c>bounds</c> for a package, or else the collision's. A body that falls far below
    /// its floor has fallen out of the world (<see cref="Bodies.FallRecoverySystem"/>).
    /// </summary>
    public (Vector3 Min, Vector3 Max) Bounds { get; init; }
    /// <summary>
    /// What its places are to the Masquerade (Vitomir's own, <see cref="LevelPlaces"/>): the areas marked <c>public</c> or <c>free</c>, in the
    /// level's own word; public where nothing says otherwise.
    /// </summary>
    public LevelPlaces Places { get; init; } = LevelPlaces.None;

    /// <summary>
    /// The lights a player can put out and light (Vitomir's own, the manifest's <c>fixtures</c>): read-only here; a game makes its world's
    /// own state of them with <see cref="LevelFixtures"/>'s constructor.
    /// </summary>
    public IReadOnlyList<SpaceFixture> Fixtures { get; init; } = [];
    /// <summary>The level's parts that move (Vitomir's own; the manifest's <c>movers</c>).</summary>
    public IReadOnlyList<SpaceMover> Movers { get; init; } = [];
    /// <summary>The movers' parts (the manifest's <c>moverParts</c>).</summary>
    public IReadOnlyList<SpaceMoverPart> MoverParts { get; init; } = [];

    /// <summary>The open sky about the level from its baked light probes (<see cref="SpaceSky"/>); null for a level with none.</summary>
    public SpaceSky? Sky { get => skyLater is { } later ? later.Value : sky; init => sky = value; }

    /// <summary>
    /// The sky worked out from the package's probes the first time it is asked (Vitomir's own; <see cref="Open"/>'s): the probes'
    /// decoding (a tenth of a second at a large level) is spent only by a game that asks for the level's own sky.
    /// </summary>
    public Func<SpaceSky?> SkyLater { init => skyLater = new Lazy<SpaceSky?>(value, LazyThreadSafetyMode.ExecutionAndPublication); }

    SpaceSky? sky;
    Lazy<SpaceSky?>? skyLater;

    /// <summary>
    /// A manifest's fixture as a game sees it, its own lights found by name among <paramref name="lights"/> (the level's placed
    /// lights, every cell's). Lengths are meters, as the space's (a reach point was once scaled to the engine's units,
    /// when nothing read it).
    /// </summary>
    public static SpaceFixture FixtureOf(L2Fixture f, IReadOnlyList<L2Light>? lights = null) =>
        new(f.Name, f.Kind, [.. f.States.Select(s => s.Name)], f.Start.Day, f.Start.Night, f.PutOutBy, f.Kept == true,
            f.At is { Length: 3 } at ? new Vector3(at[0], at[1], at[2]) : null)
        {
            Shares = [.. f.States.Select(s => s.Share)],
            Lights = lights is null ? [] : [.. f.Lights.SelectMany(name => lights.Where(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
                                                .Select(l => new SpaceLight(l.Position, l.Intensity * MathF.Max(l.Colour.X, MathF.Max(l.Colour.Y, l.Colour.Z)), l.Range))],
        };

    /// <summary>The game's sky from a level's probes (<see cref="SpaceSky"/>): each probe's open sky above and sideways, and its sun bounce.</summary>
    public static SpaceSky SkyOf(L2ProbeGrid g)
    {
        int n = g.Count;
        var open = new float[n];
        var side = new float[n];
        var bounce = new float[n];
        for (int p = 0; p < n; p++)
        {
            var visibility = g.Visibility.AsSpan(p * 9, 9);
            open[p] = SpaceSky.OpenOf(visibility);
            side[p] = SpaceSky.SideOf(visibility);
            bounce[p] = SpaceSky.BounceOf(g.SunBounce[p * 12], g.SunBounce[p * 12 + 1], g.SunBounce[p * 12 + 2]);
        }
        return new SpaceSky(g.Origin, g.Spacing, g.Nx, g.Ny, g.Nz, open, bounce, g.ToSun, side);
    }

    public LevelSpace(string name, CollisionWorld collision, LevelNavigation? navigation = null, IReadOnlyList<LevelAnchor>? anchors = null)
    {
        Name = name; Collision = collision; Navigation = navigation; Anchors = anchors ?? [];
        Bounds = collision.Bounds;
    }

    /// <summary>The level's starts (<see cref="LevelStarts.Of"/>).</summary>
    public IEnumerable<LevelAnchor> Starts => LevelStarts.Of(this);

    /// <summary>Finds the start a player asks for (the program's <c>--start</c>; <see cref="LevelStarts.TryFind"/>).</summary>
    public bool TryFindStart(string? text, out int index, out string error) => LevelStarts.TryFind(this, text, out index, out error);

    /// <summary>The region kind a cooked cell's manifest entry names (the cook's <c>CellCook.Region</c>).</summary>
    public const string CellRegion = "cell";

    /// <summary>
    /// Opens an L2 package (manifest version 1 or 2) and reads <b>every cell at once</b>: each cell's <c>COLL</c> is merged into one tree
    /// (<see cref="CollisionWorld.Merge"/>), and each <c>NAVM</c> tile is added to one Detour mesh laid out on the package's grid (or, for a
    /// one-cell package without a grid, one tile as big as the level), with the agent the tiles were baked for
    /// (<see cref="LevelNavigation.Agent"/>), and the anchors (the manifest's, or else the cells' own <c>ANCH</c> chunks).
    /// </summary>
    public static LevelSpace Open(string packageFolder)
    {
        var package = L2Package.Open(packageFolder);
        var manifest = package.Manifest;
        var cells = manifest.Cells.Where(c => c.Region == CellRegion).ToList();
        if (cells.Count == 0) cells = [.. manifest.Cells];
        var parts = new List<CollisionWorld>(cells.Count);
        var lights = new List<L2Light>();
        var tiles = new List<DtMeshData>(cells.Count);
        var anchors = new List<LevelAnchor>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in manifest.Anchors)
            if (seen.Add(a.Id)) anchors.Add(Anchor(a));
        bool cellAnchors = anchors.Count == 0;
        NavAgent? agent = null;
        bool mixedAgents = false;
        foreach (var entry in cells)
        {
            var path = Path.Combine(package.Folder, entry.File);
            if (!File.Exists(path)) continue;
            bool fixtures = manifest.Fixtures is { Count: > 0 };   // a fixture's lights are found among the cells' by name
            var cell = L2Cell.ReadFile(path, t => t is L2Collision.Tag or L2NavMesh.Tag or L2AnchorChunk.Tag || fixtures && t == L2LightChunk.Tag);
            if (cell.Find(L2Collision.Tag) is { } coll) parts.Add(new CollisionWorld(L2Collision.Decode(coll)));
            if (fixtures && cell.Find(L2LightChunk.Tag) is { } lite) lights.AddRange(L2LightChunk.Decode(lite));
            if (cell.Find(L2NavMesh.Tag) is { } navChunk && L2NavMesh.Decode(navChunk) is { Tile.Length: > 0 } nav)
            {
                tiles.Add(LevelNavigation.ReadTile(nav.Tile));
                var baked = NavAgents.Of(nav);
                if (agent is null) agent = baked; else if (agent != baked) mixedAgents = true;
            }
            if (cellAnchors && cell.Find(L2AnchorChunk.Tag) is { } anch)
                foreach (var a in L2AnchorChunk.Decode(anch, entry.Id))
                    if (seen.Add(a.Id)) anchors.Add(Anchor(a));
        }
        LevelNavigation? navigation = null;
        if (tiles.Count > 0)
        {
            var parameters = new DtNavMeshParams
            {
                maxTiles = NextPowerOfTwo(Math.Max(1, tiles.Count)),
                maxPolys = NextPowerOfTwo(tiles.Max(t => t.header.polyCount) + 1),
            };
            if (manifest.Grid is { } grid)
            {
                parameters.orig = new RcVec3f(grid.NavOrigin[0], grid.NavOrigin[1], grid.NavOrigin[2]);
                parameters.tileWidth = parameters.tileHeight = grid.CellSize;
            }
            else
            {
                var b = manifest.Bounds;
                parameters.orig = LevelNavigation.ToRecast(new Vector3(b.Min[0], b.Max[1], b.Min[2]));
                parameters.tileWidth = parameters.tileHeight = MathF.Max(b.Max[0] - b.Min[0], b.Max[1] - b.Min[1]) + 1f;
            }
            navigation = new LevelNavigation(parameters, tiles) { Agent = agent, MixedAgents = mixedAgents, Ledges = manifest.Navigation?.Ledges };
        }
        var collision = CollisionWorld.Merge(parts);
        // The areas that must not be climbed in (Vitomir's own, LevelClimb), carried by the space the probe reads ledges from.
        if (LevelClimb.From(manifest) is { } climb && climb != LevelClimb.None) collision = collision.WithClimb(climb);
        // The level's ladders (Vitomir's own, LevelLadders), carried by the space the motor is given.
        if (LevelLadders.From(manifest) is { Count: > 0 } ladders) collision = collision.WithLadders(ladders);
        var bounds = manifest.Bounds is { Min.Length: >= 3, Max.Length: >= 3 } mb && mb.Max[2] > mb.Min[2]
            ? (new Vector3(mb.Min[0], mb.Min[1], mb.Min[2]), new Vector3(mb.Max[0], mb.Max[1], mb.Max[2]))
            : collision.Bounds;
        return new LevelSpace(manifest.Name, collision, navigation, anchors)
        {
            Source = packageFolder, Exits = LevelExits.From(manifest.Exits), Bounds = bounds,
            Places = LevelPlacesReading.From(manifest), Fixtures = [.. (manifest.Fixtures ?? []).Select(f => FixtureOf(f, lights))],
            Movers = MoversOf(manifest),
            MoverParts = [.. (manifest.MoverParts ?? []).Select(p => new SpaceMoverPart(p.Mover, p.Node, p.Poses, p.Collision) { Material = p.Material ?? -1 })],
            SkyLater = () => ProbesOf(packageFolder, manifest) is { } probes ? SkyOf(probes) : null,
        };
    }

    /// <summary>The manifest's movers as the game sees them, each with the indices of its parts.</summary>
    static List<SpaceMover> MoversOf(L2Manifest manifest)
    {
        var parts = manifest.MoverParts ?? [];
        static Vector3 V(float[]? a, Vector3 or) => a is { Length: 3 } ? new Vector3(a[0], a[1], a[2]) : or;
        return [.. (manifest.Movers ?? []).Select((m, i) => new SpaceMover(m.Name, m.Motion, m.States, m.Start.Day, m.Start.Night, m.Rest)
        {
            Axis = V(m.Axis, Vector3.UnitZ), Pivot = V(m.Pivot, Vector3.Zero), Range = m.Range,
            Clips = [.. m.Clips.Select(c => new SpaceMoverClip(c.Name, c.From, c.To, c.Seconds) { OneWay = c.OneWay == true })],
            Parts = [.. Enumerable.Range(0, parts.Count).Where(k => parts[k].Mover == i)],
            WalkOpen = m.WalkOpen == true, ClosesAfter = m.ClosesAfter, At = m.At is { Length: 3 } at ? new Vector3(at[0], at[1], at[2]) : null,
            Linked = m.Linked, Label = m.Label, CarriedBy = m.CarriedBy, Length = m.Length, Period = m.Period,
            Hold = m.Hold is { Length: 3 } hold ? new Vector3(hold[0], hold[1], hold[2]) : null,
            HoldFacing = m.HoldFacing is { Length: 3 } facing ? new Vector3(facing[0], facing[1], facing[2]) : null,
        })];
    }

    static int NextPowerOfTwo(int n) { int p = 1; while (p < n) p <<= 1; return p; }

    /// <summary>The package's probes, or null when it has none or they can't be read (the space is the same without them).</summary>
    static L2ProbeGrid? ProbesOf(string packageFolder, L2Manifest manifest)
    {
        try { return L2ProbeGrid.ReadPackage(packageFolder, manifest); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    static LevelAnchor Anchor(L2Anchor a)
    {
        var p = a.Position.Length >= 3 ? new Vector3(a.Position[0], a.Position[1], a.Position[2]) : Vector3.Zero;
        float yaw = a.Rotation.Length >= 3 ? DetMath.WrapAngle(a.Rotation[2] * DetMath.DegToRad) : 0f;
        return new LevelAnchor(a.Id, a.Kind, a.Name, p, yaw, (int)(a.Group ?? 0));
    }
}
