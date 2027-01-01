// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The mesh's assembly is adapted from the Classic engine's CellStream.cs, and the routes from its CellRoutes.cs (its cell world, removed
// in 2.0), reworked for the platform (in meters, with every tile at once).
using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Detour.Io;
using Vitomir.Platform.Core;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Navigation;

/// <summary>
/// The level's navigation mesh (<i>navigation plans, the body walks</i>): every cell's <c>NAVM</c> tile (Detour's own bytes, baked by the
/// cook from the same collision with the body's numbers) added to one Detour mesh, which links the tiles' border polygons to their
/// neighbors'. It answers routes (a list of corner points in meters, string-pulled through the polygons) and random reachable points,
/// which are drawn from the platform's own seeded streams so that they are the same on every run.
///
/// Detour's frame is Recast's: meters, <b>Y up</b>, so a point (x, y, z) of the level is (x, z, −y) to it (<see cref="ToRecast"/>). Only
/// polygons the cook marked as ground (flags ≠ 0) are walked: Detour's default filter. A query keeps its buffers, so asking for a route
/// allocates nothing in Vitomir's code (Detour's nearest-polygon search makes a small object per call).
/// </summary>
public sealed class LevelNavigation : INavigation
{
    /// <summary>How many polygons a search may pass through, and how many corners a route may have.</summary>
    public const int MaxPolygons = 4096, MaxCorners = INavigation.MaxCorners;

    /// <summary>How far around a point a polygon is looked for (in meters: horizontally, then up and down).</summary>
    public static readonly Vector2 DefaultReach = new(1.0f, 2.0f);

    readonly IDtQueryFilter filter = new DtQueryDefaultFilter();
    readonly ShutFilter shutFilter = new();

    /// <summary>
    /// The filter a route that keeps off shut ways is found with (Vitomir's own): the default's polygons and costs, a step through a
    /// shut way costing as much as a long way round (<see cref="ShutPenalty"/>), so the search takes another way where there is one.
    /// </summary>
    sealed class ShutFilter : IDtQueryFilter
    {
        readonly DtQueryDefaultFilter inner = new();
        public ShutWays? Ways;
        public bool PassFilter(long refs, DtMeshTile tile, DtPoly poly) => inner.PassFilter(refs, tile, poly);
        public float GetCost(RcVec3f pa, RcVec3f pb, long prevRef, DtMeshTile prevTile, DtPoly prevPoly, long curRef, DtMeshTile curTile, DtPoly curPoly,
                             long nextRef, DtMeshTile nextTile, DtPoly nextPoly)
        {
            float cost = inner.GetCost(pa, pb, prevRef, prevTile, prevPoly, curRef, curTile, curPoly, nextRef, nextTile, nextPoly);
            return Ways is { } w && w.Crosses(FromRecast(pa), FromRecast(pb)) ? cost + ShutPenalty : cost;
        }
    }

    /// <summary>What a step through a shut way adds to a route's cost (meters' worth): more than any way round a level.</summary>
    public const float ShutPenalty = 100_000f;
    readonly long[] polys = new long[MaxPolygons];
    readonly DtStraightPath[] straight = new DtStraightPath[MaxCorners];
    readonly RngForDetour random = new();

    public DtNavMesh Mesh { get; }
    public DtNavMeshQuery Query { get; }
    /// <summary>The number of tiles in the mesh.</summary>
    public int Tiles { get; }
    /// <summary>The number of polygons in all its tiles.</summary>
    public int Polygons { get; }
    /// <summary>
    /// The agent the mesh was baked for: the first cell's <c>NAVM</c> record, as <see cref="Space.LevelSpace.Open"/> reads it; null for a mesh
    /// made otherwise. A snag check compares it with the body it drives.
    /// </summary>
    public NavAgent? Agent { get; init; }
    /// <summary>Whether the cells' records disagree (a package put together from cooks for different agents); <see cref="Agent"/> is then the first cell's.</summary>
    public bool MixedAgents { get; init; }
    /// <summary>
    /// The ledge filter the package's navigation was baked with, where it isn't Recast's own (Vitomir's own, the manifest's
    /// <c>navigation.ledges</c>, <see cref="Formats.L2.L2Navigation"/>): <c>stairs</c> for the cook's stairs filter, or null for Recast's.
    /// </summary>
    public string? Ledges { get; init; }

    /// <summary>Makes a mesh of <paramref name="tiles"/> laid out by <paramref name="parameters"/>.</summary>
    public LevelNavigation(DtNavMeshParams parameters, IReadOnlyList<DtMeshData> tiles, int maxVertsPerPoly = 6)
    {
        Mesh = new DtNavMesh();
        var status = Mesh.Init(in parameters, maxVertsPerPoly);
        if (status.Failed()) throw new InvalidOperationException($"the navigation mesh would not start ({status})");
        foreach (var tile in tiles)
        {
            if (Mesh.AddTile(tile, 0, 0, out _).Failed()) continue;
            Tiles++;
            Polygons += tile.header.polyCount;
        }
        Query = new DtNavMeshQuery(Mesh);
    }

    /// <summary>Reads a <c>NAVM</c> tile's bytes back into Detour's model (from the earlier build's <c>CellCook.ReadTile</c>).</summary>
    public static DtMeshData ReadTile(byte[] tile, int maxVertsPerPoly = 6)
    {
        using var r = new BinaryReader(new MemoryStream(tile));
        return new DtMeshDataReader().Read(r, maxVertsPerPoly);
    }

    /// <summary>Returns a point of the level (meters, Z up) in Detour's frame (meters, Y up).</summary>
    public static RcVec3f ToRecast(Vector3 m) => new(m.X, m.Z, -m.Y);

    /// <summary>Returns a point in Detour's frame in the level's frame.</summary>
    public static Vector3 FromRecast(RcVec3f r) => new(r.X, -r.Z, r.Y);

    /// <summary>The color of a polygon's edge inside its tile (dim).</summary>
    public static readonly Vector4 InnerEdge = new(0.30f, 0.75f, 1.00f, 0.45f);
    /// <summary>The color of a polygon's edge on its tile's border (Detour's external link side), where tiles join.</summary>
    public static readonly Vector4 TileBorder = new(1.00f, 0.85f, 0.25f, 0.95f);
    /// <summary>The color of a polygon's edge with nothing beyond it: the mesh's own edge.</summary>
    public static readonly Vector4 MeshEdge = new(1.00f, 0.45f, 0.20f, 0.95f);

    /// <summary>How far above its polygon an edge is drawn (in meters), so that the ground doesn't hide it.</summary>
    const float EdgeLift = 0.03f;

    /// <inheritdoc/>
    public void Draw(Hosting.IDebugDraw draw, Vector3 near, float reach)
    {
        ArgumentNullException.ThrowIfNull(draw);
        var at = ToRecast(near);
        for (int t = 0; t < Mesh.GetMaxTiles(); t++)
        {
            var tile = Mesh.GetTile(t);
            if (tile?.data?.header is not { } header || tile.data.polys is not { } polys) continue;
            // The tile's box, as Recast holds it (Y up): skipped when it is wholly out of reach horizontally.
            float dx = MathF.Max(0f, MathF.Max(header.bmin.X - at.X, at.X - header.bmax.X));
            float dz = MathF.Max(0f, MathF.Max(header.bmin.Z - at.Z, at.Z - header.bmax.Z));
            if (dx * dx + dz * dz > reach * reach) continue;
            var verts = tile.data.verts;
            for (int p = 0; p < header.polyCount && p < polys.Length; p++)
            {
                var poly = polys[p];
                if (poly.GetPolyType() != DtPolyTypes.DT_POLYTYPE_GROUND) continue;
                for (int e = 0; e < poly.vertCount; e++)
                {
                    int a = poly.verts[e], b = poly.verts[(e + 1) % poly.vertCount];
                    int nei = poly.neis[e];
                    // An inner edge is shared by two polygons of the tile, so it is drawn once, from the lower polygon's side.
                    if (nei != 0 && (nei & DtDetour.DT_EXT_LINK) == 0 && nei - 1 < p) continue;
                    var colour = nei == 0 ? MeshEdge : (nei & DtDetour.DT_EXT_LINK) != 0 ? TileBorder : InnerEdge;
                    var from = FromRecast(new RcVec3f(verts[a * 3], verts[a * 3 + 1] + EdgeLift, verts[a * 3 + 2]));
                    var to = FromRecast(new RcVec3f(verts[b * 3], verts[b * 3 + 1] + EdgeLift, verts[b * 3 + 2]));
                    if (Vector3.DistanceSquared(from, near) > reach * reach && Vector3.DistanceSquared(to, near) > reach * reach) continue;
                    draw.Line(from, to, colour);
                }
            }
        }
    }

    /// <summary>
    /// Returns the walkable polygon nearest <paramref name="point"/> within <paramref name="reach"/> (horizontally, then up and down;
    /// <see cref="DefaultReach"/> when null), and the nearest point on it, or 0.
    /// </summary>
    public long Nearest(Vector3 point, out Vector3 onMesh, Vector2? reach = null)
    {
        var r = reach ?? DefaultReach;
        var status = Query.FindNearestPoly(ToRecast(point), new RcVec3f(r.X, r.Y, r.X), filter, out long found, out var nearest, out _);
        onMesh = found != 0 ? FromRecast(nearest) : point;
        return status.Succeeded() ? found : 0;
    }

    /// <summary>
    /// Finds a route from <paramref name="from"/> to <paramref name="to"/> (in meters): the corners to walk to in order, written into
    /// <paramref name="corners"/> (the string-pulled path's points after the start, the last being the goal's nearest point on the mesh).
    /// Returns how many there are (at most the span's length; a longer route is cut there, to be asked again from its last corner), or −1 when
    /// there is no full route (either end is off the mesh, or the goal isn't reachable: a partial path counts as none).
    /// </summary>
    public int Route(Vector3 from, Vector3 to, Span<Vector3> corners) => Route(from, to, corners, null);

    /// <summary>
    /// As <see cref="Route(Vector3, Vector3, Span{Vector3})"/>, keeping off <paramref name="shut"/>'s ways (Vitomir's own; the level's
    /// parts that move): the search pays a long way round for a step through one, so it takes another way where there is one, and a
    /// route whose path still goes through one is no route (−1).
    /// </summary>
    public int Route(Vector3 from, Vector3 to, Span<Vector3> corners, ShutWays? shut)
    {
        var filter = this.filter;
        if (shut is not null) { shutFilter.Ways = shut; filter = shutFilter; }
        long start = Nearest(from, out var a), goal = Nearest(to, out var b);
        if (start == 0 || goal == 0) return -1;
        var ra = ToRecast(a); var rb = ToRecast(b);
        int count;
        if (start == goal) { polys[0] = start; count = 1; }
        else
        {
            var status = Query.FindPath(start, goal, ra, rb, filter, polys, out count, MaxPolygons);
            if (status.Failed() || count == 0 || polys[count - 1] != goal) return -1;
        }
        var s = Query.FindStraightPath(ra, rb, polys, count, straight, out int n, MaxCorners, 0);
        if (s.Failed() || n < 1) return -1;
        if (shut is not null)
            for (int i = 1; i < n; i++)
                if (shut.Crosses(FromRecast(straight[i - 1].pos), FromRecast(straight[i].pos))) return -1;   // only through a shut way
        int written = 0;
        for (int i = 1; i < n && written < corners.Length; i++) corners[written++] = FromRecast(straight[i].pos);
        if (written == 0 && corners.Length > 0) corners[written++] = b;
        return written;
    }

    /// <summary>Returns a route as a new list (for tools and tests; the systems use the span form).</summary>
    public List<Vector3>? Route(Vector3 from, Vector3 to)
    {
        Span<Vector3> buffer = new Vector3[MaxCorners];
        int n = Route(from, to, buffer);
        return n < 0 ? null : [.. buffer[..n]];
    }

    /// <summary>Picks a random point anywhere on the walkable mesh (weighted by area), drawn from <paramref name="rng"/>.</summary>
    public bool RandomPoint(Rng rng, out Vector3 point)
    {
        random.Source = rng;
        var status = Query.FindRandomPoint(filter, random, out long found, out var at);
        point = FromRecast(at);
        return status.Succeeded() && found != 0;
    }

    /// <summary>
    /// Picks a random point reachable over the mesh from <paramref name="centre"/> (the polygons Detour reaches from the one under it within
    /// about <paramref name="radius"/>), drawn from <paramref name="rng"/>.
    /// </summary>
    public bool RandomReachable(Vector3 centre, float radius, Rng rng, out Vector3 point)
    {
        point = centre;
        long start = Nearest(centre, out var on);
        if (start == 0) return false;
        random.Source = rng;
        var status = Query.FindRandomPointAroundCircle(start, ToRecast(on), radius, filter, random, out long found, out var at);
        if (status.Failed() || found == 0) return false;
        point = FromRecast(at);
        return true;
    }

    /// <summary>
    /// The platform's <see cref="Rng"/> as Detour's random source, so that its random points are drawn from the world's seeded streams: the
    /// same on every run and machine.
    /// </summary>
    sealed class RngForDetour : IRcRand
    {
        public Rng Source = new(0);
        public float Next() => Source.NextFloat();
        public double NextDouble() => (Source.NextULong() >> 11) * (1.0 / (1UL << 53));
        public int NextInt32() => (int)(Source.NextULong() >> 33);
    }
}
