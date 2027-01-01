// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Core;
using Vitomir.Platform.Navigation;

namespace Vitomir.Platform.Space;

/// <summary>
/// <b>A level's space with its moving parts in it</b> (Vitomir's own; the levels' parts that move): what the level's own space has, and
/// each part's collision where the world's <see cref="LevelMovers"/> has it now. The cook leaves a part's triangles out of the level's
/// own collision and keeps them at rest by part (<see cref="SpaceMoverPart.Collision"/>); this puts each part's triangles where its pose
/// puts them, made again only when a pose has changed (<see cref="LevelMovers.Version"/>), and answers every question from the level's
/// and the parts' together: the nearest hit, the deepest overlap, the floor nearest the height asked about, a push out of both. A part
/// has few triangles, so each is tested in turn behind its part's box, by the same closed-form tests the level's tree uses
/// (<see cref="SweepMath"/>). A part's triangles are numbered after the level's (the first part's from the level's count on), each solid,
/// walked on where it faces up (as a space made of triangles marks them), of its part's material, never climbed (a part may move under
/// a hand). The rest is the level's own.
///
/// <see cref="PartMeets"/> is what a game asks before a part moves on (<see cref="LevelMovers.MayMove"/>): whether a body's capsule
/// would be inside the part at the pose it would move to.
/// </summary>
public sealed class MovingSpace : ISpace
{
    /// <summary>How steeply a part's triangle must face up to be walked on (as the platform's spaces made of triangles mark theirs).</summary>
    public const float WalkNormalZ = 0.7f;

    readonly ISpace level;
    readonly LevelMovers movers;
    readonly Vector3[][] rest, at, normal;
    readonly SpaceSurface[][] surface;
    readonly Vector3[] min, max, restMin, restMax;
    readonly ushort[] material;
    readonly Matrix4x4[] posed, away;
    readonly int[] first;
    readonly bool[] still;      // a swinging mover's parts: their collision stays where they hang (the swing is the picture's)
    readonly int levelTriangles, triangles;
    readonly ShutWays shut;
    MovingNavigation? navigation;
    long version = long.MinValue;

    /// <summary>The level's own space <paramref name="level"/> with the parts that <paramref name="movers"/> keeps (its <see cref="LevelMovers.Parts"/>).</summary>
    public MovingSpace(ISpace level, LevelMovers movers)
    {
        this.level = level;
        this.movers = movers;
        int n = movers.Parts.Count;
        rest = new Vector3[n][]; at = new Vector3[n][]; normal = new Vector3[n][]; surface = new SpaceSurface[n][];
        min = new Vector3[n]; max = new Vector3[n]; restMin = new Vector3[n]; restMax = new Vector3[n];
        material = new ushort[n]; posed = new Matrix4x4[n]; away = new Matrix4x4[n]; first = new int[n]; still = new bool[n];
        levelTriangles = level.Triangles;
        shut = new ShutWays(n);
        int count = levelTriangles;
        for (int p = 0; p < n; p++)
        {
            var c = movers.Parts[p].Collision;
            var v = new Vector3[c.Length / 9 * 3];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(c[3 * i], c[3 * i + 1], c[3 * i + 2]);
            rest[p] = v;
            at[p] = new Vector3[v.Length];
            normal[p] = new Vector3[v.Length / 3];
            surface[p] = new SpaceSurface[v.Length / 3];
            (restMin[p], restMax[p]) = Box(v);
            material[p] = movers.Parts[p].Material is >= 0 and < ushort.MaxValue and var m ? (ushort)m : ushort.MaxValue;
            first[p] = count;
            count += v.Length / 3;
            int mover = movers.Parts[p].Mover;
            away[p] = mover >= 0 && mover < movers.Movers.Count ? movers.PoseIn(p, movers.Movers[mover].Away) : Matrix4x4.Identity;
            still[p] = mover >= 0 && mover < movers.Movers.Count && movers.Movers[mover].Swings;
            Make(p, Matrix4x4.Identity);
        }
        triangles = count;
    }

    /// <summary>The level's own space, without its parts.</summary>
    public ISpace Level => level;

    /// <summary>The ways the parts shut where they are now (<see cref="ShutWays"/>): what the routes of <see cref="Navigation"/> keep off.</summary>
    public ShutWays Shut { get { Current(); return shut; } }

    /// <summary>The number of part <paramref name="part"/>'s first triangle; its others run on from there, as many as it has.</summary>
    public int FirstTriangle(int part) => first[part];

    /// <summary>Which part a triangle is of (−1: the level's own, or none).</summary>
    public int PartOf(int triangle)
    {
        if (triangle < levelTriangles || triangle >= triangles) return -1;
        int lo = 0, hi = first.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (first[mid] <= triangle) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    static (Vector3 Min, Vector3 Max) Box(Vector3[] v)
    {
        var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue);
        foreach (var x in v) { lo = Vector3.Min(lo, x); hi = Vector3.Max(hi, x); }
        return (lo, hi);
    }

    /// <summary>The parts' triangles put again where their poses have changed since they were last put.</summary>
    void Current()
    {
        if (movers.Version == version) return;
        version = movers.Version;
        var poses = movers.Poses;
        for (int p = 0; p < rest.Length; p++)
        {
            if (still[p]) continue;
            var pose = p < poses.Count ? poses[p] : Matrix4x4.Identity;
            if (pose != posed[p]) Make(p, pose);
        }
    }

    void Make(int part, Matrix4x4 pose)
    {
        posed[part] = pose;
        var v = rest[part]; var a = at[part];
        bool still = pose.IsIdentity;
        for (int i = 0; i < v.Length; i++) a[i] = still ? v[i] : Vector3.Transform(v[i], pose);
        (min[part], max[part]) = v.Length > 0 ? Box(a) : (Vector3.Zero, Vector3.Zero);
        for (int t = 0; t < normal[part].Length; t++)
        {
            var n = Vector3.Cross(a[3 * t + 1] - a[3 * t], a[3 * t + 2] - a[3 * t]);
            float l = n.Length();
            normal[part][t] = l > 0 ? n / l : Vector3.UnitZ;
            surface[part][t] = SpaceSurface.Solid | (l > 0 && MathF.Abs(n.Z / l) >= WalkNormalZ ? SpaceSurface.Walk : 0);
        }
        // Out of the way the navigation already goes round it (baked so); anywhere else it shuts the way it stands across.
        if (pose == away[part]) shut.Clear(part); else shut.Set(part, a);
    }

    /// <summary>
    /// Returns whether <paramref name="capsule"/> is more than <paramref name="tolerance"/> inside part <paramref name="part"/> at
    /// <paramref name="pose"/> (its change from where it rests, as <see cref="LevelMovers.PoseIfAt"/> gives it): what holds a part that
    /// would move into a body.
    /// </summary>
    public bool PartMeets(int part, Matrix4x4 pose, in Capsule capsule, float tolerance = 0f)
    {
        var v = rest[part];
        if (v.Length == 0) return false;
        // The part's box where the pose puts it, against the capsule's.
        var (bMin, bMax) = (restMin[part], restMax[part]);
        var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var c = Vector3.Transform(new Vector3((i & 1) == 0 ? bMin.X : bMax.X, (i & 2) == 0 ? bMin.Y : bMax.Y, (i & 4) == 0 ? bMin.Z : bMax.Z), pose);
            lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c);
        }
        var r = new Vector3(capsule.Radius);
        if (!SweepMath.Overlaps(lo, hi, capsule.Lower - r, capsule.Upper + r)) return false;
        float within = capsule.Radius - tolerance;
        if (within <= 0f) return false;
        for (int i = 0; i + 2 < v.Length; i += 3)
        {
            var a = Vector3.Transform(v[i], pose); var b = Vector3.Transform(v[i + 1], pose); var c = Vector3.Transform(v[i + 2], pose);
            if (SweepMath.SegmentTriangle(capsule.Lower, capsule.Upper, a, b, c, out _, out _) < within * within) return true;
        }
        return false;
    }

    /// <summary>Tests whether a ray meets a triangle (Möller–Trumbore), on both faces, as the level's collision does.</summary>
    static bool Meets(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        t = 0;
        var e1 = b - a; var e2 = c - a;
        var p = Vector3.Cross(d, e2);
        float det = Vector3.Dot(e1, p);
        if (MathF.Abs(det) < 1e-12f) return false;
        float inv = 1f / det;
        var s = o - a;
        float u = Vector3.Dot(s, p) * inv;
        if (u < 0f || u > 1f) return false;
        var q = Vector3.Cross(s, e1);
        float w = Vector3.Dot(d, q) * inv;
        if (w < 0f || u + w > 1f) return false;
        t = Vector3.Dot(e2, q) * inv;
        return t >= 0f;
    }

    /// <summary>Part <paramref name="part"/>'s collision's box where it is now, meters in the level's frame (a swinging part's where it hangs).</summary>
    public (Vector3 Min, Vector3 Max) PartBox(int part)
    {
        Current();
        return (min[part], max[part]);
    }

    /// <summary>
    /// This space without mover <paramref name="mover"/>'s parts, nor those of the movers it carries (a cart and its body and wheels): what
    /// the one who holds a cart's handles walks in, and what the cart itself is tried against as it is pulled. The rest is this space's,
    /// where its parts are now.
    /// </summary>
    public ISpace Without(int mover)
    {
        var skip = new bool[rest.Length];
        for (int p = 0; p < movers.Parts.Count; p++)
            for (int m = movers.Parts[p].Mover, k = 0; m >= 0 && k <= movers.Count; m = movers.CarrierOf(m), k++)
                if (m == mover) { skip[p] = true; break; }
        return new Leaving(this, skip);
    }

    /// <summary>The space without some of its parts (<see cref="Without"/>).</summary>
    sealed class Leaving(MovingSpace space, bool[] skip) : ISpace
    {
        public string Name => space.Name;
        public string Source => space.Source;
        public (Vector3 Min, Vector3 Max) Bounds => space.Bounds;
        public CollisionHit? Ray(Vector3 origin, Vector3 direction, float length, SpaceSurface mask = SpaceSurface.Solid) => space.Ray(origin, direction, length, mask, skip);
        public CollisionHit? SphereSweep(Vector3 origin, Vector3 direction, float length, float radius, SpaceSurface mask = SpaceSurface.Solid) =>
            space.SphereSweep(origin, direction, length, radius, mask, skip);
        public CollisionHit? CapsuleSweep(in Capsule capsule, Vector3 direction, float length, SpaceSurface mask = SpaceSurface.Solid) =>
            space.CapsuleSweep(capsule, direction, length, mask, skip);
        public float Penetration(in Capsule capsule, SpaceSurface mask, out int triangle) => space.Penetration(capsule, mask, out triangle, skip);
        public Vector3 Depenetrate(ref Capsule capsule, float skin, SpaceSurface mask = SpaceSurface.Solid, int passes = 4) =>
            space.Depenetrate(ref capsule, skin, mask, passes, skip);
        public float? Floor(float x, float y, float z, float window, SpaceSurface mask = SpaceSurface.Walk) => space.Floor(x, y, z, window, mask, skip);
        public int Triangles => space.Triangles;
        public (Vector3 A, Vector3 B, Vector3 C) Corners(int triangle) => space.Corners(triangle);
        public Vector3 Normal(int triangle) => space.Normal(triangle);
        public SpaceSurface Surface(int triangle) => space.Surface(triangle);
        public ushort Material(int triangle) => space.Material(triangle);
        public bool NoStand(int triangle) => space.NoStand(triangle);
        public bool NoClimb(int triangle, Vector3 point) => space.NoClimb(triangle, point);
        public HoldsArea? HoldsAt(Vector3 point) => space.HoldsAt(point);
        public bool HoldNear(Vector3 point, float reach, out Vector3 hold) => space.HoldNear(point, reach, out hold);
        public IReadOnlyList<Ladder> Ladders => space.Ladders;
        public PlaceKind PlaceAt(Vector3 point) => space.PlaceAt(point);
        public LevelPlaces Places => space.Places;
        public IReadOnlyList<LevelExit> Exits => space.Exits;
        public IReadOnlyList<LevelAnchor> Anchors => space.Anchors;
        public IReadOnlyList<SpaceFixture> Fixtures => space.Fixtures;
        public IReadOnlyList<SpaceMover> Movers => space.Movers;
        public IReadOnlyList<SpaceMoverPart> MoverParts => space.MoverParts;
        public SpaceSky? Sky => space.Sky;
        public INavigation? Navigation => space.Navigation;
    }

    // ---------------------------------------------------------------- the space a game asks about

    /// <inheritdoc/>
    public string Name => level.Name;
    /// <inheritdoc/>
    public string Source => level.Source;
    /// <inheritdoc/>
    public (Vector3 Min, Vector3 Max) Bounds => level.Bounds;

    /// <inheritdoc/>
    public CollisionHit? Ray(Vector3 origin, Vector3 direction, float length, SpaceSurface mask = SpaceSurface.Solid) => Ray(origin, direction, length, mask, null);

    CollisionHit? Ray(Vector3 origin, Vector3 direction, float length, SpaceSurface mask, bool[]? skip)
    {
        Current();
        var best = level.Ray(origin, direction, length, mask);
        for (int p = 0; p < rest.Length; p++)
        {
            float reach = best?.Distance ?? length;
            if (rest[p].Length == 0 || (skip is not null && skip[p]) || !SweepMath.SlabHit(origin, direction, min[p], max[p], reach)) continue;
            int bestT = -1; float near = reach;
            var a = at[p];
            for (int t = 0; t < normal[p].Length; t++)
                if ((surface[p][t] & mask) != 0 && Meets(origin, direction, a[3 * t], a[3 * t + 1], a[3 * t + 2], out float d) && d < near) { near = d; bestT = t; }
            if (bestT < 0) continue;
            var n = normal[p][bestT];
            if (Vector3.Dot(n, direction) > 0) n = -n;
            best = new CollisionHit(near, first[p] + bestT, origin + direction * near, n, n);
        }
        return best;
    }

    /// <inheritdoc/>
    public CollisionHit? SphereSweep(Vector3 origin, Vector3 direction, float length, float radius, SpaceSurface mask = SpaceSurface.Solid) =>
        SphereSweep(origin, direction, length, radius, mask, null);

    CollisionHit? SphereSweep(Vector3 origin, Vector3 direction, float length, float radius, SpaceSurface mask, bool[]? skip)
    {
        Current();
        var best = level.SphereSweep(origin, direction, length, radius, mask);
        var grow = new Vector3(radius);
        for (int p = 0; p < rest.Length; p++)
        {
            float reach = best?.Distance ?? length;
            if (rest[p].Length == 0 || (skip is not null && skip[p]) || !SweepMath.SlabHit(origin, direction, min[p] - grow, max[p] + grow, reach)) continue;
            int bestT = -1; float near = reach;
            var a = at[p];
            for (int t = 0; t < normal[p].Length; t++)
                if ((surface[p][t] & mask) != 0 && SweepMath.SphereTriangle(origin, direction, near, radius, a[3 * t], a[3 * t + 1], a[3 * t + 2]) is { } d
                    && (d < near || bestT < 0)) { near = d; bestT = t; }
            if (bestT < 0 || (best is { } b && near >= b.Distance)) continue;
            var centre = origin + direction * near;
            var touch = SweepMath.ClosestOnTriangle(centre, a[3 * bestT], a[3 * bestT + 1], a[3 * bestT + 2]);
            var face = normal[p][bestT];
            if (Vector3.Dot(centre - touch, face) < 0f) face = -face;
            var gap = centre - touch;
            float gl = gap.Length();
            best = new CollisionHit(near, first[p] + bestT, touch, gl > 1e-6f ? gap / gl : face, face);
        }
        return best;
    }

    /// <inheritdoc/>
    public CollisionHit? CapsuleSweep(in Capsule capsule, Vector3 direction, float length, SpaceSurface mask = SpaceSurface.Solid) =>
        CapsuleSweep(capsule, direction, length, mask, null);

    CollisionHit? CapsuleSweep(in Capsule capsule, Vector3 direction, float length, SpaceSurface mask, bool[]? skip)
    {
        Current();
        var best = level.CapsuleSweep(capsule, direction, length, mask);
        var lowerAt = capsule.Lower; float h = capsule.Segment, r = capsule.Radius;
        var u = Vector3.UnitZ;
        var below = new Vector3(r, r, h + r); var above = new Vector3(r);
        for (int p = 0; p < rest.Length; p++)
        {
            float reach = best?.Distance ?? length;
            if (rest[p].Length == 0 || (skip is not null && skip[p]) || !SweepMath.SlabHit(lowerAt, direction, min[p] - below, max[p] + above, reach)) continue;
            int bestT = -1; float near = reach;
            var a = at[p];
            for (int t = 0; t < normal[p].Length; t++)
                if ((surface[p][t] & mask) != 0 && SweepMath.CapsuleTriangle(lowerAt, u, h, direction, near, r, a[3 * t], a[3 * t + 1], a[3 * t + 2]) is { } d
                    && (d < near || bestT < 0)) { near = d; bestT = t; }
            if (bestT < 0 || (best is { } b && near >= b.Distance)) continue;
            var lower = lowerAt + direction * near;
            SweepMath.SegmentTriangle(lower, lower + u * h, a[3 * bestT], a[3 * bestT + 1], a[3 * bestT + 2], out var onSeg, out var onTri);
            var face = normal[p][bestT];
            if (Vector3.Dot(onSeg - onTri, face) < 0f) face = -face;
            var gap = onSeg - onTri;
            float gl = gap.Length();
            best = new CollisionHit(near, first[p] + bestT, onTri, gl > 1e-6f ? gap / gl : face, face);
        }
        return best;
    }

    /// <inheritdoc/>
    public float Penetration(in Capsule capsule, SpaceSurface mask, out int triangle) => Penetration(capsule, mask, out triangle, null);

    float Penetration(in Capsule capsule, SpaceSurface mask, out int triangle, bool[]? skip)
    {
        Current();
        float deepest = level.Penetration(capsule, mask, out triangle);
        var lowerAt = capsule.Lower; var upper = capsule.Upper; float r = capsule.Radius;
        var bMin = new Vector3(lowerAt.X - r, lowerAt.Y - r, lowerAt.Z - r); var bMax = new Vector3(upper.X + r, upper.Y + r, upper.Z + r);
        for (int p = 0; p < rest.Length; p++)
        {
            if (rest[p].Length == 0 || (skip is not null && skip[p]) || !SweepMath.Overlaps(min[p], max[p], bMin, bMax)) continue;
            var a = at[p];
            for (int t = 0; t < normal[p].Length; t++)
            {
                if ((surface[p][t] & mask) == 0) continue;
                float d = MathF.Sqrt(SweepMath.SegmentTriangle(lowerAt, upper, a[3 * t], a[3 * t + 1], a[3 * t + 2], out _, out _));
                if (r - d > deepest) { deepest = r - d; triangle = first[p] + t; }
            }
        }
        return deepest;
    }

    /// <inheritdoc/>
    public Vector3 Depenetrate(ref Capsule capsule, float skin, SpaceSurface mask = SpaceSurface.Solid, int passes = 4) =>
        Depenetrate(ref capsule, skin, mask, passes, null);

    Vector3 Depenetrate(ref Capsule capsule, float skin, SpaceSurface mask, int passes, bool[]? skip)
    {
        Current();
        if (rest.Length == 0) return level.Depenetrate(ref capsule, skin, mask, passes);
        // Pushed out of the level's and each part's in turn, a round at a time, until a round pushes nothing.
        var start = capsule.Lower;
        for (int pass = 0; pass < passes; pass++)
        {
            bool pushed = level.Depenetrate(ref capsule, skin, mask, 1) != Vector3.Zero;
            for (int p = 0; p < rest.Length; p++) if (skip is null || !skip[p]) pushed |= PushOut(p, ref capsule, skin, mask);
            if (!pushed) break;
        }
        return capsule.Lower - start;
    }

    /// <summary>One round of pushing a capsule out of part <paramref name="part"/>'s triangles, as the level's collision pushes out of its own.</summary>
    bool PushOut(int part, ref Capsule capsule, float skin, SpaceSurface mask)
    {
        if (rest[part].Length == 0) return false;
        float r = capsule.Radius, h = capsule.Segment;
        var u = Vector3.UnitZ;
        var p0 = capsule.Lower;
        var bMin = new Vector3(p0.X - r - skin, p0.Y - r - skin, p0.Z - r - skin);
        var bMax = new Vector3(p0.X + r + skin, p0.Y + r + skin, p0.Z + h + r + skin);
        if (!SweepMath.Overlaps(min[part], max[part], bMin, bMax)) return false;
        bool pushed = false;
        var v = at[part];
        for (int t = 0; t < normal[part].Length; t++)
        {
            if ((surface[part][t] & mask) == 0) continue;
            var (a, b, c) = (v[3 * t], v[3 * t + 1], v[3 * t + 2]);
            var p = capsule.Lower; var q = p + u * h;
            float d2 = SweepMath.SegmentTriangle(p, q, a, b, c, out var onSeg, out var onTri);
            if (d2 >= (r - 1e-5f) * (r - 1e-5f)) continue;
            float d = MathF.Sqrt(d2);
            Vector3 push;
            if (d > 1e-6f) push = (onSeg - onTri) / d * (r + skin - d);
            else
            {
                // Through the face: out along its normal, to the nearer side.
                var n = normal[part][t];
                float sp = Vector3.Dot(p - a, n), sq = Vector3.Dot(q - a, n);
                float plus = r + skin - MathF.Min(sp, sq), minus = r + skin + MathF.Max(sp, sq);
                push = plus <= minus ? n * plus : -n * minus;
            }
            capsule = capsule.Moved(push);
            pushed = true;
        }
        return pushed;
    }

    /// <inheritdoc/>
    public float? Floor(float x, float y, float z, float window, SpaceSurface mask = SpaceSurface.Walk) => Floor(x, y, z, window, mask, null);

    float? Floor(float x, float y, float z, float window, SpaceSurface mask, bool[]? skip)
    {
        Current();
        var best = level.Floor(x, y, z, window, mask);
        float lo = z - window, hi = z + window;
        for (int p = 0; p < rest.Length; p++)
        {
            if (rest[p].Length == 0 || (skip is not null && skip[p]) || x < min[p].X || x > max[p].X || y < min[p].Y || y > max[p].Y || max[p].Z < lo || min[p].Z > hi) continue;
            var a = at[p];
            for (int t = 0; t < normal[p].Length; t++)
            {
                if ((surface[p][t] & mask) == 0 || HeightIn(a[3 * t], a[3 * t + 1], a[3 * t + 2], x, y) is not { } f || f < lo || f > hi) continue;
                if (best is not { } was || MathF.Abs(f - z) < MathF.Abs(was - z)) best = f;
            }
        }
        return best;
    }

    /// <summary>The height of a triangle's plane over a point inside its outline seen from above, or null (as the level's floor finds it).</summary>
    static float? HeightIn(Vector3 a, Vector3 b, Vector3 c, float x, float y)
    {
        float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (MathF.Abs(d) < 1e-9f) return null;
        float l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d;
        float l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d;
        float l3 = 1f - l1 - l2;
        const float E = -1e-5f;
        if (l1 < E || l2 < E || l3 < E) return null;
        return l1 * a.Z + l2 * b.Z + l3 * c.Z;
    }

    /// <inheritdoc/>
    public int Triangles => triangles;

    /// <inheritdoc/>
    public (Vector3 A, Vector3 B, Vector3 C) Corners(int triangle)
    {
        int p = PartOf(triangle);
        if (p < 0) return level.Corners(triangle);
        Current();
        int k = 3 * (triangle - first[p]);
        return (at[p][k], at[p][k + 1], at[p][k + 2]);
    }

    /// <inheritdoc/>
    public Vector3 Normal(int triangle)
    {
        int p = PartOf(triangle);
        if (p < 0) return level.Normal(triangle);
        Current();
        return normal[p][triangle - first[p]];
    }

    /// <inheritdoc/>
    public SpaceSurface Surface(int triangle)
    {
        int p = PartOf(triangle);
        if (p < 0) return level.Surface(triangle);
        Current();
        return surface[p][triangle - first[p]];
    }

    /// <inheritdoc/>
    public ushort Material(int triangle)
    {
        int p = PartOf(triangle);
        return p < 0 ? level.Material(triangle) : material[p];
    }

    /// <inheritdoc/>
    public bool NoStand(int triangle) => PartOf(triangle) < 0 && level.NoStand(triangle);

    /// <inheritdoc/>
    public bool NoClimb(int triangle, Vector3 point) => PartOf(triangle) >= 0 || level.NoClimb(triangle, point);

    /// <inheritdoc/>
    public HoldsArea? HoldsAt(Vector3 point) => level.HoldsAt(point);
    /// <inheritdoc/>
    public bool HoldNear(Vector3 point, float reach, out Vector3 hold) => level.HoldNear(point, reach, out hold);
    /// <inheritdoc/>
    public IReadOnlyList<Ladder> Ladders => level.Ladders;
    /// <inheritdoc/>
    public PlaceKind PlaceAt(Vector3 point) => level.PlaceAt(point);
    /// <inheritdoc/>
    public LevelPlaces Places => level.Places;
    /// <inheritdoc/>
    public IReadOnlyList<LevelExit> Exits => level.Exits;
    /// <inheritdoc/>
    public IReadOnlyList<LevelAnchor> Anchors => level.Anchors;
    /// <inheritdoc/>
    public IReadOnlyList<SpaceFixture> Fixtures => level.Fixtures;
    /// <inheritdoc/>
    public IReadOnlyList<SpaceMover> Movers => level.Movers;
    /// <inheritdoc/>
    public IReadOnlyList<SpaceMoverPart> MoverParts => level.MoverParts;
    /// <inheritdoc/>
    public SpaceSky? Sky => level.Sky;
    /// <summary>The level's navigation, its routes kept off the ways the parts shut where they are now; null for a level without one.</summary>
    public INavigation? Navigation
    {
        get
        {
            Current();
            if (level.Navigation is not { } inner) return null;
            if (navigation is null || !ReferenceEquals(navigation.Inner, inner)) navigation = new MovingNavigation(inner, shut);
            return navigation;
        }
    }

    /// <summary>The level's navigation with the parts' shut ways: its routes keep off them; the rest is the level's.</summary>
    sealed class MovingNavigation(INavigation inner, ShutWays shut) : INavigation
    {
        public INavigation Inner => inner;
        public NavAgent? Agent => inner.Agent;
        public bool MixedAgents => inner.MixedAgents;
        public string? Ledges => inner.Ledges;
        public int Polygons => inner.Polygons;
        public long Nearest(Vector3 point, out Vector3 onMesh, Vector2? reach = null) => inner.Nearest(point, out onMesh, reach);
        public int Route(Vector3 from, Vector3 to, Span<Vector3> corners) => inner.Route(from, to, corners, shut);
        public int Route(Vector3 from, Vector3 to, Span<Vector3> corners, ShutWays? other) => inner.Route(from, to, corners, other ?? shut);
        public List<Vector3>? Route(Vector3 from, Vector3 to)
        {
            Span<Vector3> buffer = new Vector3[INavigation.MaxCorners];
            int n = inner.Route(from, to, buffer, shut);
            return n < 0 ? null : [.. buffer[..n]];
        }
        public bool RandomPoint(Rng rng, out Vector3 point) => inner.RandomPoint(rng, out point);
        public bool RandomReachable(Vector3 centre, float radius, Rng rng, out Vector3 point) => inner.RandomReachable(centre, radius, rng, out point);
        public void Draw(Hosting.IDebugDraw draw, Vector3 near, float reach) => inner.Draw(draw, near, reach);
    }
}
