// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The level's space as a game queries it: the queries a body, a blow, an observer or a camera makes of the level, and the
// data they return. The platform's collision world, its marks and its navigation answer them behind the interface.
using System.Numerics;
using System.Runtime.Intrinsics;
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Navigation;

namespace Vitomir.Platform.Space;

/// <summary>
/// What a level's triangle means to a query, as flags (the level format's surface flags, value for value): it stops a body and a
/// ray, can be stood on, must not be climbed, or must not be stood on. A query names the flags it hits (its mask).
/// </summary>
[Preview]
[Flags]
public enum SpaceSurface : byte
{
    /// <summary>Nothing.</summary>
    None = 0,
    /// <summary>Stops a body and a ray.</summary>
    Solid = 1,
    /// <summary>Can be stood on.</summary>
    Walk = 2,
    /// <summary>Must not be climbed: a lip on it is never used.</summary>
    NoClimb = 4,
    /// <summary>Must not be stood on.</summary>
    NoStand = 8,
}

/// <summary>
/// What a query hit: how far along it (meters, measured along the query's direction), which triangle, the point of contact on the
/// triangle, the <b>contact normal</b> (the unit vector from the contact toward the query's shape: for a ray, or a face touched
/// flat, it is the face's own normal turned toward the query; at an edge or corner it points from the edge to the shape), and the
/// triangle's face normal turned the same way.
/// </summary>
[Preview]
public readonly record struct CollisionHit(float Distance, int Triangle, Vector3 Point, Vector3 Normal, Vector3 FaceNormal);

/// <summary>
/// A vertical capsule: a sphere of <see cref="Radius"/> swept along the segment from <see cref="Lower"/> (the lower sphere's center)
/// straight up for <see cref="Segment"/> meters. A body of height h and radius r standing with its feet at f is
/// <c>new Capsule(f + (0, 0, r), h − 2r, r)</c> (<see cref="OfBody"/>).
/// </summary>
[Preview]
public readonly record struct Capsule(Vector3 Lower, float Segment, float Radius)
{
    /// <summary>The upper sphere's center.</summary>
    public Vector3 Upper => Lower + new Vector3(0, 0, Segment);

    /// <summary>Returns the capsule of a body of <paramref name="height"/> and <paramref name="radius"/> whose feet (its lowest point) are at <paramref name="feet"/>.</summary>
    public static Capsule OfBody(Vector3 feet, float radius, float height) =>
        new(feet + new Vector3(0, 0, radius), MathF.Max(0f, height - 2f * radius), radius);

    /// <summary>Returns the same capsule moved by <paramref name="by"/>.</summary>
    public Capsule Moved(Vector3 by) => this with { Lower = Lower + by };
}

/// <summary>The closed-form tests the sweeps are built from (after Ericson, <i>Real-Time Collision Detection</i>, chapter 5).</summary>
[Preview]
public static class SweepMath
{
    /// <summary>Returns the point of the triangle <paramref name="a"/>, <paramref name="b"/>, <paramref name="c"/> nearest <paramref name="p"/> (Ericson 5.1.5).</summary>
    public static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        var ab = b - a; var ac = c - a; var ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return a;
        var bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        var cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        float denom = 1f / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    /// <summary>
    /// A shape already touching something stops immediately only when it moves into it by more than this (the cosine of its direction
    /// against the surface), so rounding can't stop it while it slides along a face it rests on.
    /// </summary>
    public const float Grazing = 1e-5f;

    /// <summary>
    /// A triangle whose doubled area is less than this fraction of its longest edge squared (its height is under a hundred-thousandth
    /// of that edge) is a sliver, and is hit only by its edges and corners.
    /// </summary>
    public const float SliverRatio = 1e-5f;

    /// <summary>
    /// Returns how far a sphere of radius <paramref name="r"/>, whose center moves from <paramref name="o"/> along the unit
    /// <paramref name="d"/>, travels within <paramref name="length"/> before it touches the triangle (<paramref name="a"/>,
    /// <paramref name="b"/>, <paramref name="c"/>); null if it doesn't. The face is tried first (its plane reached at distance r, with
    /// the contact inside the triangle); failing that, the three edges and the three corners. Taken from the earlier build's
    /// <c>CellSphereSweep.Triangle</c>, with its back-face bug fixed.
    /// </summary>
    public static float? SphereTriangle(Vector3 o, Vector3 d, float length, float r, Vector3 a, Vector3 b, Vector3 c)
    {
        var n = Vector3.Cross(b - a, c - a);
        float nl = n.Length();
        if (nl < 1e-12f) return null;
        // A sliver (its corners almost in a line, as a cook leaves along the foot or top of a wall) has no real face: its normal is
        // rounding noise, and a face test with it hit spheres nowhere near it (a body walking in line with one on P1_OTDY was held
        // in the air). Only its edges and corners are tested.
        float longest = MathF.Max((b - a).LengthSquared(), MathF.Max((c - b).LengthSquared(), (a - c).LengthSquared()));
        if (nl > SliverRatio * longest)
        {
            n /= nl;
            // The inside test uses the winding's normal. The earlier build's copy used the normal turned toward the sphere, so a
            // sphere approaching a triangle's back face was not hit by the face (only, too late, by an edge).
            var winding = n;
            float s0 = Vector3.Dot(o - a, n);
            if (s0 < 0f) { n = -n; s0 = -s0; }                  // the face towards the start: both faces count
            float dn = Vector3.Dot(d, n);
            if (s0 <= r)
            {
                // Already touching the plane: hit immediately, if the touch is on the face and the line heads into it.
                if (dn < -Grazing && Inside(o - n * s0, a, b, c, winding)) return 0f;
            }
            else if (dn < 0f)
            {
                float t = (s0 - r) / -dn;
                if (t > length) return null;                      // the plane itself is out of reach, so is all of it
                if (Inside(o + d * t - n * r, a, b, c, winding)) return t;
            }
        }
        float? best = null;
        Keep(ref best, Edge(o, d, r, a, b));
        Keep(ref best, Edge(o, d, r, b, c));
        Keep(ref best, Edge(o, d, r, c, a));
        Keep(ref best, Corner(o, d, r, a));
        Keep(ref best, Corner(o, d, r, b));
        Keep(ref best, Corner(o, d, r, c));
        return best is { } found && found <= length ? found : null;
    }

    /// <summary>
    /// Returns how far a capsule (the sphere of radius <paramref name="r"/> swept along the segment from <paramref name="p"/> along the
    /// unit <paramref name="u"/> for <paramref name="h"/>), moving along the unit <paramref name="d"/>, travels within
    /// <paramref name="length"/> before it touches a triangle (see <c>CollisionWorld.CapsuleSweep</c> for the features).
    /// </summary>
    public static float? CapsuleTriangle(Vector3 p, Vector3 u, float h, Vector3 d, float length, float r, Vector3 a, Vector3 b, Vector3 c)
    {
        float? best = SphereTriangle(p, d, length, r, a, b, c);
        if (h > 1e-6f)
        {
            float reach = best ?? length;
            Keep(ref best, SphereTriangle(p + u * h, d, reach, r, a, b, c));
            Keep(ref best, SegmentEdge(p, u, h, d, r, a, b));
            Keep(ref best, SegmentEdge(p, u, h, d, r, b, c));
            Keep(ref best, SegmentEdge(p, u, h, d, r, c, a));
            Keep(ref best, SegmentCorner(p, u, h, d, r, a));
            Keep(ref best, SegmentCorner(p, u, h, d, r, b));
            Keep(ref best, SegmentCorner(p, u, h, d, r, c));
        }
        return best is { } found && found <= length ? found : null;
    }

    /// <summary>
    /// Tests the inside of the moving segment (from <paramref name="p"/> along <paramref name="u"/> for <paramref name="h"/>, moving
    /// along <paramref name="d"/>) against the edge from <paramref name="a"/> to <paramref name="b"/>. The distance between the lines is
    /// linear in the travel, and they meet at <paramref name="r"/> when the closest points lie inside both segments. Parallel lines are
    /// left to the end and corner tests.
    /// </summary>
    static float? SegmentEdge(Vector3 p, Vector3 u, float h, Vector3 d, float r, Vector3 a, Vector3 b)
    {
        var e = b - a;
        var n = Vector3.Cross(u, e);
        float nl = n.Length(), el = e.Length();
        if (el < 1e-9f || nl < 1e-6f * el) return null;
        n /= nl;
        float g0 = Vector3.Dot(p - a, n), gd = Vector3.Dot(d, n);
        if (MathF.Abs(g0) <= r)
        {
            if (!InsideBoth(p, u, h, a, e)) return null;
            return (g0 > 0f ? gd < -Grazing : g0 < 0f ? gd > Grazing : MathF.Abs(gd) > Grazing) ? 0f : null;   // touching already: only when moving in
        }
        if (g0 * gd >= 0f) return null;                        // moving away, or alongside
        float t = (g0 > 0f ? g0 - r : g0 + r) / -gd;
        if (t < 0f) return null;
        return InsideBoth(p + d * t, u, h, a, e) ? t : null;
    }

    /// <summary>Returns whether the closest points of the line through <paramref name="p"/> along unit <paramref name="u"/> and the line through <paramref name="a"/> along <paramref name="e"/> lie inside the segments [0, h] and [0, 1].</summary>
    static bool InsideBoth(Vector3 p, Vector3 u, float h, Vector3 a, Vector3 e)
    {
        var w0 = p - a;
        float b = Vector3.Dot(u, e), c = Vector3.Dot(e, e), dd = Vector3.Dot(u, w0), ee = Vector3.Dot(e, w0);
        float denom = c - b * b;
        if (denom <= 1e-12f) return false;
        float s = (b * ee - c * dd) / denom, w = (ee - b * dd) / denom;
        return s >= 0f && s <= h && w >= 0f && w <= 1f;
    }

    /// <summary>Tests a corner <paramref name="v"/> against the moving segment's cylinder (its inside only; the ends are covered by the sphere tests).</summary>
    static float? SegmentCorner(Vector3 p, Vector3 u, float h, Vector3 d, float r, Vector3 v)
    {
        var q0 = v - p;
        var q0p = q0 - Vector3.Dot(q0, u) * u;
        var dp = d - Vector3.Dot(d, u) * u;
        float qq = Vector3.Dot(q0p, q0p), bq = Vector3.Dot(q0p, dp);
        if (qq < r * r)
        {
            float s0 = Vector3.Dot(q0, u);
            if (s0 < 0f || s0 > h) return null;
            return bq > Grazing * MathF.Sqrt(qq) ? 0f : null;  // inside already: only when moving in
        }
        float a = Vector3.Dot(dp, dp);
        if (a < 1e-12f || bq <= 0f) return null;
        float disc = bq * bq - a * (qq - r * r);
        if (disc < 0f) return null;
        float t = (bq - MathF.Sqrt(disc)) / a;
        if (t < 0f) return null;
        float s = Vector3.Dot(v - p - d * t, u);
        return s >= 0f && s <= h ? t : null;
    }

    static void Keep(ref float? best, float? t)
    {
        if (t is { } v && (best is not { } was || v < was)) best = v;
    }

    /// <summary>Returns whether a point on the triangle's plane lies inside it (on each edge's inward side, by the normal).</summary>
    static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
    {
        const float E = -1e-4f;
        return Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= E * (b - a).Length()
            && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= E * (c - b).Length()
            && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= E * (a - c).Length();
    }

    /// <summary>Tests the line from <paramref name="o"/> along unit <paramref name="d"/> against the cylinder of radius r around the segment p–q, within the segment's span (0 when already inside and heading in).</summary>
    public static float? Edge(Vector3 o, Vector3 d, float r, Vector3 p, Vector3 q)
    {
        var e = q - p; var m = o - p;
        float ee = Vector3.Dot(e, e), ed = Vector3.Dot(e, d), em = Vector3.Dot(e, m);
        if (ee < 1e-12f) return null;
        float qa = ee - ed * ed;                              // |d| = 1
        if (qa < 1e-9f * ee) return null;                     // along the edge: the corners answer
        float qb = ee * Vector3.Dot(m, d) - em * ed;
        float qc = ee * (Vector3.Dot(m, m) - r * r) - em * em;
        float t;
        if (qc < 0f)
        {
            if (qb >= -Grazing * ee * r) return null;         // inside the cylinder already and leaving it (or grazing)
            t = 0f;
        }
        else
        {
            float disc = qb * qb - qa * qc;
            if (disc < 0f) return null;
            t = (-qb - MathF.Sqrt(disc)) / qa;
            if (t < 0f) return null;
        }
        float s = (em + t * ed) / ee;
        return s >= 0f && s <= 1f ? t : null;
    }

    /// <summary>Tests the line from <paramref name="o"/> along unit <paramref name="d"/> against the sphere of radius r around <paramref name="v"/> (0 when already inside and heading in).</summary>
    public static float? Corner(Vector3 o, Vector3 d, float r, Vector3 v)
    {
        var m = o - v;
        float b = Vector3.Dot(m, d), c = Vector3.Dot(m, m) - r * r;
        if (c < 0f) return b < -Grazing * r ? 0f : null;  // inside already: only when moving in
        float disc = b * b - c;
        if (disc < 0f) return null;
        float t = -b - MathF.Sqrt(disc);
        return t >= 0f ? t : null;
    }

    /// <summary>
    /// Tests the line from <paramref name="o"/> along unit <paramref name="d"/> against a vertical capsule (lower center
    /// <paramref name="lower"/>, segment <paramref name="segment"/>, radius <paramref name="r"/>): returns how far until it touches, or
    /// null. Also used to sweep a capsule against a capsule: the moving one's lower center against the static one grown by the moving
    /// one's radius and extended downward by its segment (their Minkowski sum).
    /// </summary>
    public static float? RayCapsule(Vector3 o, Vector3 d, float length, Vector3 lower, float segment, float r)
    {
        var top = lower + new Vector3(0, 0, segment);
        float? best = null;
        if (segment > 1e-6f) Keep(ref best, Edge(o, d, r, lower, top));
        Keep(ref best, Corner(o, d, r, lower));
        if (segment > 1e-6f) Keep(ref best, Corner(o, d, r, top));
        return best is { } t && t <= length ? t : null;
    }

    /// <summary>Returns the squared distance between the segment p–q and a triangle, with the closest points (Ericson 5.1.10: a crossing, or else an end against the face or the segment against an edge).</summary>
    public static float SegmentTriangle(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c, out Vector3 onSeg, out Vector3 onTri)
    {
        var pq = q - p;
        if (SegmentMeets(p, pq, a, b, c, out float tx))
        {
            onSeg = onTri = p + pq * tx;
            return 0f;
        }
        onTri = ClosestOnTriangle(p, a, b, c); onSeg = p;
        float best = Vector3.DistanceSquared(p, onTri);
        var cq = ClosestOnTriangle(q, a, b, c);
        float dq = Vector3.DistanceSquared(q, cq);
        if (dq < best) { best = dq; onSeg = q; onTri = cq; }
        Try(ref best, ref onSeg, ref onTri, p, q, a, b);
        Try(ref best, ref onSeg, ref onTri, p, q, b, c);
        Try(ref best, ref onSeg, ref onTri, p, q, c, a);
        return best;

        static void Try(ref float best, ref Vector3 onSeg, ref Vector3 onTri, Vector3 p, Vector3 q, Vector3 a, Vector3 b)
        {
            float d = SegmentSegment(p, q, a, b, out var c1, out var c2);
            if (d < best) { best = d; onSeg = c1; onTri = c2; }
        }
    }

    /// <summary>Returns whether the segment from <paramref name="o"/> along <paramref name="d"/> (its whole length) crosses the triangle, and where (0 to 1).</summary>
    static bool SegmentMeets(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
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
        float v = Vector3.Dot(d, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        t = Vector3.Dot(e2, q) * inv;
        return t >= 0f && t <= 1f;
    }

    /// <summary>Returns the squared distance between segments p1–q1 and p2–q2, with the closest points (Ericson 5.1.9).</summary>
    public static float SegmentSegment(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
    {
        const float Eps = 1e-12f;
        var d1 = q1 - p1; var d2 = q2 - p2; var r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= Eps && e <= Eps) { s = t = 0; }
        else if (a <= Eps) { s = 0; t = Math.Clamp(f / e, 0f, 1f); }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= Eps) { t = 0; s = Math.Clamp(-c / a, 0f, 1f); }
            else
            {
                float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                s = denom > Eps ? Math.Clamp((b * f - c * e) / denom, 0f, 1f) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Math.Clamp(-c / a, 0f, 1f); }
                else if (t > 1f) { t = 1f; s = Math.Clamp((b - c) / a, 0f, 1f); }
            }
        }
        c1 = p1 + d1 * s; c2 = p2 + d2 * t;
        return Vector3.DistanceSquared(c1, c2);
    }

    /// <summary>
    /// Returns whether the segment from <paramref name="o"/> along <paramref name="d"/> for <paramref name="length"/> hits a box: where it
    /// crosses each axis's two planes, the latest entry no later than the earliest exit within the segment; an axis it lies flat along
    /// (under 1e−12) only by whether it starts between that axis's planes. The three axes at once in the processor's vector lanes
    /// (Vitomir's own), each the same division as one axis at a time, so the answers are the same to the bit (a million random boxes,
    /// flat axes and corners among them, agree with the axis-at-a-time test it replaced, at about two-thirds of its time).
    /// </summary>
    public static bool SlabHit(Vector3 o, Vector3 d, Vector3 min, Vector3 max, float length)
    {
        var vo = new Vector4(o, 0f).AsVector128(); var vd = new Vector4(d, 0f).AsVector128();
        var lo = new Vector4(min, 0f).AsVector128(); var hi = new Vector4(max, 0f).AsVector128();
        var flat = Vector128.LessThan(Vector128.Abs(vd), Vector128.Create(1e-12f));
        if (Vector128.BitwiseAnd(flat, Vector128.BitwiseOr(Vector128.LessThan(vo, lo), Vector128.GreaterThan(vo, hi))) != Vector128<float>.Zero) return false;
        var t1 = (lo - vo) / vd; var t2 = (hi - vo) / vd;
        var near = Vector128.ConditionalSelect(flat, Vector128.Create(float.NegativeInfinity), Vector128.Min(t1, t2));
        var far = Vector128.ConditionalSelect(flat, Vector128.Create(float.PositiveInfinity), Vector128.Max(t1, t2));
        float tmin = MathF.Max(MathF.Max(near.GetElement(0), near.GetElement(1)), MathF.Max(near.GetElement(2), 0f));
        float tmax = MathF.Min(MathF.Min(far.GetElement(0), far.GetElement(1)), MathF.Min(far.GetElement(2), length));
        return tmin <= tmax;
    }

    public static bool Overlaps(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax) =>
        aMax.X >= bMin.X && aMin.X <= bMax.X && aMax.Y >= bMin.Y && aMin.Y <= bMax.Y && aMax.Z >= bMin.Z && aMin.Z <= bMax.Z;
}

/// <summary>
/// A ladder as the simulation uses it: its index in the level's list, its name (or <c>ladder &lt;index&gt;</c>), the middle of its
/// climbing face at the ground (<see cref="Foot"/>) and at the top floor's height (<see cref="Top"/>), its width, and the level unit
/// vector its climbing side faces (<see cref="Out"/>; a body on it faces <c>−Out</c>), worked out once with <see cref="DetMath"/>.
/// </summary>
[Preview]
public readonly record struct Ladder(int Index, string Name, Vector3 Foot, Vector3 Top, float Width, Vector3 Out)
{
    /// <summary>How high it rises (m).</summary>
    public float Rise => Top.Z - Foot.Z;

    /// <summary>The level unit vector across it, to the right of a body on it facing it (<c>Out</c> turned a quarter clockwise).</summary>
    public Vector3 Side => new(-Out.Y, Out.X, 0f);

    /// <summary>Returns the point on the climbing face's middle line at height <paramref name="z"/> (the line continues past its ends).</summary>
    public Vector3 FaceAt(float z)
    {
        float t = Rise > 1e-5f ? (z - Foot.Z) / Rise : 0f;
        return Foot + (Top - Foot) * t;
    }

    /// <summary>How far in front of or behind the face a lip still counts as on the ladder (m): its rails and rungs.</summary>
    public const float FaceReach = 0.3f;

    /// <summary>How far past the sides a lip still counts as on it (m).</summary>
    public const float SideReach = 0.05f;

    /// <summary>
    /// How close to the top's height a lip counts as the top floor's own edge, which a pull-up and a grab still use (m), and how far
    /// above the top the rails can continue (m).
    /// </summary>
    public const float TopEdge = 0.1f, AboveTop = 1.2f;

    /// <summary>
    /// Returns whether <paramref name="point"/> (a lip) lies on the ladder: within its width (plus <see cref="SideReach"/>), within
    /// <see cref="FaceReach"/> of its climbing face, and from a little below its foot to its top, continuing above the top by
    /// <see cref="AboveTop"/> for rails that go higher, but not within <see cref="TopEdge"/> of the top's height, which is the top
    /// floor's own edge. This is the rule the platform's ladders follow (API 2.16.0).
    /// </summary>
    public bool OnFace(Vector3 point)
    {
        if (point.Z < Foot.Z - TopEdge || point.Z > Top.Z + AboveTop || MathF.Abs(point.Z - Top.Z) <= TopEdge) return false;
        var d = point - FaceAt(point.Z);
        return MathF.Abs(d.X * Out.X + d.Y * Out.Y) <= FaceReach && MathF.Abs(d.X * Side.X + d.Y * Side.Y) <= Width * 0.5f + SideReach;
    }
}

/// <summary>
/// A box rotated about Z: an exit's walk-in volume as an L2 manifest writes it (<c>L2AreaBox</c>). It has the corner its sides run
/// from, the rotation of its own x side from the level's x (radians, counterclockwise seen from above), and its sizes along its own
/// x, y and the vertical (meters). Its sine and cosine are worked out once, with <see cref="DetMath"/>, when it is created.
/// </summary>
[Preview]
public readonly struct TurnedBox
{
    public Vector3 Origin { get; }
    public float RotZ { get; }
    public Vector3 Size { get; }
    readonly float sin, cos;

    public TurnedBox(Vector3 origin, float rotZ, Vector3 size)
    {
        Origin = origin; RotZ = rotZ; Size = size;
        (sin, cos) = DetMath.SinCos(rotZ);
    }

    /// <summary>The box's own x side as a direction in the level's plane.</summary>
    public Vector2 AxisX => new(cos, sin);
    /// <summary>The box's own y side as a direction in the level's plane.</summary>
    public Vector2 AxisY => new(-sin, cos);

    /// <summary>Converts a level point to the box's own frame: along its x and y sides from the corner, and up from it.</summary>
    public Vector3 ToLocal(Vector3 p)
    {
        float dx = p.X - Origin.X, dy = p.Y - Origin.Y;
        return new Vector3(dx * cos + dy * sin, -dx * sin + dy * cos, p.Z - Origin.Z);
    }

    /// <summary>Converts a point in the box's own frame to the level's.</summary>
    public Vector3 ToLevel(Vector3 local) =>
        new(Origin.X + local.X * cos - local.Y * sin, Origin.Y + local.X * sin + local.Y * cos, Origin.Z + local.Z);

    /// <summary>The middle of the box, in the level's frame.</summary>
    public Vector3 Centre => ToLevel(Size * 0.5f);

    /// <summary>Returns whether <paramref name="p"/> is inside the box.</summary>
    public bool Contains(Vector3 p)
    {
        var l = ToLocal(p);
        return l.X >= 0 && l.X <= Size.X && l.Y >= 0 && l.Y <= Size.Y && l.Z >= 0 && l.Z <= Size.Z;
    }

    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{Size.X:0.##}x{Size.Y:0.##}x{Size.Z:0.##} m from {Origin.X:0.##},{Origin.Y:0.##},{Origin.Z:0.##}{(RotZ != 0 ? $" turned {RotZ * DetMath.RadToDeg:0.#}°" : "")}");
}

/// <summary>
/// One of a level's exits as the platform knows it: the number the chronicle and the scripts use for it, the place it leads to and
/// that place's level, whether the package marks it closed, the door or gate it is at, where its sign stands (1.1's
/// <c>ClickExit</c> "tracker", in meters), and the volume the player's body walks into to use it (null for an exit that is only
/// clicked).
/// </summary>
[Preview]
public sealed record LevelExit(int Number, string To, string ToLevel, bool Closed, string? Door, Vector3? At, TurnedBox? Volume)
{
    /// <summary>Returns the exit as the log and the status line name it: <c>exit 9: to SmithyDay (P1_SMYD)</c>.</summary>
    public string Name => $"exit {Number}{(Closed ? " (shut)" : "")}: to {(To.Length > 0 ? To : "?")}{(ToLevel.Length > 0 ? $" ({ToLevel})" : "")}";
}

/// <summary>
/// What a place means for the Masquerade: <b>public</b>, where a Kindred passing for human is seen (a populated town), or
/// <b>free</b>, a "free fire zone" (a dungeon, a mission area: the monastery, the mines) where nothing is a breach. An unmarked place
/// is public.
/// </summary>
[Preview]
public enum PlaceKind
{
    Public = 0,
    Free = 1,
}

/// <summary>
/// One of a level's anchors as the simulation uses it: its id, kind (<c>start</c>, <c>actor</c>, and so on), 1.1 name, position in
/// meters, yaw in radians (the anchor's rotation about Z) and group (a start's entrance).
/// </summary>
[Preview]
public readonly record struct LevelAnchor(string Id, string Kind, string Name, Vector3 Position, float Yaw, int Group);

/// <summary>One of a level's areas where climbing is not allowed: its name and its box.</summary>
[Preview]
public sealed record NoClimbArea(string Name, TurnedBox Box);

/// <summary>
/// One of a level's areas whose upright faces are <b>walls with holds</b> (<c>"climb": "holds"</c>): anyone can climb them, Masquerade
/// or not. It has a name, a box and the level's own holds in it (<c>"holds": [[x, y, z], ...]</c>: each hold's top middle, in meters,
/// in the level's frame; when empty, the holds are a lattice on the face at the clips' spacing, BodyMotor.Wall.cs).
/// </summary>
[Preview]
public sealed record HoldsArea(string Name, TurnedBox Box, Vector3[] Holds);

/// <summary>
/// The level's space as a game queries it (through the services door; preview): what a ray or sweep hits first, how deep a capsule
/// is inside anything and how to push it out, the floor under a point, a triangle's corners, normal, surface and material, the
/// level's marks (where no one can stand or climb, the holds placed for climbing), its ladders, the Masquerade's places, its exits
/// and anchors, and its navigation. The platform's collision world answers (both faces of a triangle count; nothing allocates).
/// </summary>
[Preview]
public interface ISpace
{
    /// <summary>The level's name (empty for a space made only of triangles).</summary>
    string Name { get; }

    /// <summary>Where the level came from (its package's folder), or empty.</summary>
    string Source { get; }

    /// <summary>The level's bounds.</summary>
    (Vector3 Min, Vector3 Max) Bounds { get; }

    /// <summary>Returns the first triangle with any of <paramref name="mask"/>'s flags that a ray hits within <paramref name="length"/>.</summary>
    CollisionHit? Ray(Vector3 origin, Vector3 direction, float length, SpaceSurface mask = SpaceSurface.Solid);

    /// <summary>Returns where a sphere of <paramref name="radius"/> swept along a line first touches.</summary>
    CollisionHit? SphereSweep(Vector3 origin, Vector3 direction, float length, float radius, SpaceSurface mask = SpaceSurface.Solid);

    /// <summary>Returns where a capsule swept along a line first touches.</summary>
    CollisionHit? CapsuleSweep(in Capsule capsule, Vector3 direction, float length, SpaceSurface mask = SpaceSurface.Solid);

    /// <summary>Returns how deep the capsule is inside anything (0 when clear), and the deepest triangle.</summary>
    float Penetration(in Capsule capsule, SpaceSurface mask, out int triangle);

    /// <summary>Pushes the capsule out of anything it is inside, in at most <paramref name="passes"/> pushes, with <paramref name="skin"/> to spare; returns how far it moved.</summary>
    Vector3 Depenetrate(ref Capsule capsule, float skin, SpaceSurface mask = SpaceSurface.Solid, int passes = 4);

    /// <summary>Returns the height of the floor under a point, within <paramref name="window"/> up and down, or null.</summary>
    float? Floor(float x, float y, float z, float window, SpaceSurface mask = SpaceSurface.Walk);

    /// <summary>How many triangles the space has (every triangle's number is below this).</summary>
    int Triangles { get; }

    /// <summary>Returns a triangle's corners.</summary>
    (Vector3 A, Vector3 B, Vector3 C) Corners(int triangle);

    /// <summary>Returns a triangle's face normal.</summary>
    Vector3 Normal(int triangle);

    /// <summary>Returns a triangle's surface flags.</summary>
    SpaceSurface Surface(int triangle);

    /// <summary>Returns a triangle's material number.</summary>
    ushort Material(int triangle);

    /// <summary>Returns whether no body can stand on the triangle.</summary>
    bool NoStand(int triangle);

    /// <summary>Returns whether a lip on the triangle at <paramref name="point"/> must not be climbed (by the triangle's mark or an area's).</summary>
    bool NoClimb(int triangle, Vector3 point);

    /// <summary>Returns the area of placed holds that a point is in, or null.</summary>
    HoldsArea? HoldsAt(Vector3 point);

    /// <summary>Returns the placed hold nearest <paramref name="point"/> within <paramref name="reach"/>, when there is one.</summary>
    bool HoldNear(Vector3 point, float reach, out Vector3 hold);

    /// <summary>The level's ladders, in the level's order.</summary>
    IReadOnlyList<Ladder> Ladders { get; }

    /// <summary>Returns what a point means for the Masquerade.</summary>
    PlaceKind PlaceAt(Vector3 point);

    /// <summary>The level's places as marked (what <see cref="PlaceAt"/> answers from, for the log; added in API 2.16.0); none by default.</summary>
    LevelPlaces Places => LevelPlaces.None;

    /// <summary>The level's exits, in the level's order.</summary>
    IReadOnlyList<LevelExit> Exits { get; }

    /// <summary>The level's anchors (its starts and its other named places).</summary>
    IReadOnlyList<LevelAnchor> Anchors { get; }

    /// <summary>The level's lights a player can put out and light (Vitomir's own; <see cref="LevelFixtures"/> keeps their states); none by default.</summary>
    IReadOnlyList<SpaceFixture> Fixtures => [];

    /// <summary>The level's parts that move (Vitomir's own; <see cref="LevelMovers"/> keeps their states); none by default.</summary>
    IReadOnlyList<SpaceMover> Movers => [];

    /// <summary>The movers' parts, each with its poses and its collision at rest (Vitomir's own; <see cref="SpaceMoverPart"/>); none by default.</summary>
    IReadOnlyList<SpaceMoverPart> MoverParts => [];

    /// <summary>The open sky about the level, from its baked light probes (Vitomir's own; <see cref="SpaceSky"/>); null for a level with none.</summary>
    SpaceSky? Sky => null;

    /// <summary>The level's navigation, when it has any.</summary>
    INavigation? Navigation { get; }
}

/// <summary>Shorthand queries on a space: whether a capsule overlaps anything by more than <c>tolerance</c>, and how deep it is.</summary>
[Preview]
public static class SpaceQueries
{
    /// <summary>Returns whether <paramref name="capsule"/> is inside anything by more than <paramref name="tolerance"/>.</summary>
    public static bool Overlaps(this ISpace space, in Capsule capsule, float tolerance = 0f, SpaceSurface mask = SpaceSurface.Solid) =>
        space.Penetration(capsule, mask, out _) > tolerance;

    /// <summary>Returns how deep <paramref name="capsule"/> is inside anything.</summary>
    public static float Penetration(this ISpace space, in Capsule capsule, SpaceSurface mask = SpaceSurface.Solid) =>
        space.Penetration(capsule, mask, out _);
}

/// <summary>
/// The level's navigation as a game queries it (preview): the nearest point on the walkable mesh, a route's corners, and a point a
/// body could walk to, chosen by the game's own random stream.
/// </summary>
[Preview]
public interface INavigation
{
    /// <summary>The most corners a route returns (a longer route is cut off there).</summary>
    public const int MaxCorners = 256;

    /// <summary>The agent the navigation was baked for, as recorded in its cells, or null when they record none.</summary>
    NavAgent? Agent => null;

    /// <summary>Whether the cells' records disagree (a package assembled from cooks for different agents); <see cref="Agent"/> is then the first cell's.</summary>
    bool MixedAgents => false;

    /// <summary>The ledge filter the navigation was baked with, when it isn't Recast's own (<c>stairs</c> for the cook's stairs filter), or null.</summary>
    string? Ledges => null;

    /// <summary>Returns the walkable point nearest <paramref name="point"/> within <paramref name="reach"/> (across, up and down), and its polygon (0 for none).</summary>
    long Nearest(Vector3 point, out Vector3 onMesh, Vector2? reach = null);

    /// <summary>Writes a route's corners into <paramref name="corners"/>; returns how many (0 for no route).</summary>
    int Route(Vector3 from, Vector3 to, Span<Vector3> corners);

    /// <summary>Returns a route's corners, or null.</summary>
    List<Vector3>? Route(Vector3 from, Vector3 to);

    /// <summary>
    /// Writes a route's corners that keeps off <paramref name="shut"/>'s ways (Vitomir's own; the level's parts that move): one that
    /// could only go through a shut way is no route, as when there is none. With none shut, as
    /// <see cref="Route(Vector3, Vector3, Span{Vector3})"/>; by default that, a navigation that knows no parts.
    /// </summary>
    int Route(Vector3 from, Vector3 to, Span<Vector3> corners, ShutWays? shut) => Route(from, to, corners);

    /// <summary>Returns a walkable point anywhere, chosen by <paramref name="rng"/>.</summary>
    bool RandomPoint(Rng rng, out Vector3 point);

    /// <summary>Returns a walkable point within <paramref name="radius"/> of <paramref name="centre"/> that can be reached from it on foot, chosen by <paramref name="rng"/>.</summary>
    bool RandomReachable(Vector3 centre, float radius, Rng rng, out Vector3 point);

    /// <summary>How many polygons the mesh has (for the log); 0 by default.</summary>
    int Polygons => 0;

    /// <summary>
    /// Draws the mesh's polygons within <paramref name="reach"/> of <paramref name="near"/> as lines (the developer window's overlay):
    /// edges inside a tile dim, and the tile borders and the mesh's outer edges in their own colors. Does nothing by default.
    /// </summary>
    [Preview]
    void Draw(Hosting.IDebugDraw draw, Vector3 near, float reach) { }
}
