// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The sphere sweep is adapted from the Classic engine's CellSphereSweep.cs (its cell world, removed in 2.0), reworked for the platform;
// the capsule sweep, the overlap and the push-out are Vitomir's own.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Space;

public sealed partial class CollisionWorld
{
    // ---------------------------------------------------------------- sphere

    /// <summary>
    /// Returns the first triangle carrying any of <paramref name="mask"/>'s flags that a sphere of <paramref name="radius"/>, its center moving
    /// from <paramref name="origin"/> along the unit <paramref name="direction"/>, touches within <paramref name="length"/>: the distance its
    /// center has traveled by then, the triangle, the point of contact, the contact normal and the face normal (both turned toward the
    /// sphere). It is exact: each triangle is met by its face, its edges or its corners, whichever the sphere reaches first (Ericson,
    /// <i>Real-Time Collision Detection</i>, 5.5); a triangle the sphere already touches at the start counts at once only when the line heads
    /// into it. Used for the cameras' pull-in (the earlier build's <c>CellSweep.Camera</c>, 1.1's fat ray).
    /// </summary>
    public CollisionHit? SphereSweep(Vector3 origin, Vector3 direction, float length, float radius, L2Surface mask = L2Surface.Solid)
    {
        if (Nodes.Length == 0) return null;
        float best = length; int bestT = -1;
        var grow = new Vector3(radius);
        Span<int> stack = stackalloc int[StackDepth];
        int top = 0; stack[top++] = 0;
        while (top > 0)
        {
            int at = stack[--top];
            var node = Nodes[at];
            if (!SweepMath.SlabHit(origin, direction, node.Min - grow, node.Max + grow, best)) continue;
            if (!node.IsLeaf) { stack[top++] = node.Right; stack[top++] = at + 1; continue; }
            for (int t = node.First; t < node.First + node.Count; t++)
            {
                if ((Surfaces[t] & mask) == 0) continue;
                var (a, b, c) = Corners(t);
                if (SweepMath.SphereTriangle(origin, direction, best, radius, a, b, c) is { } d && (d < best || bestT < 0)) { best = d; bestT = t; }
            }
        }
        if (bestT < 0) return null;
        var centre = origin + direction * best;
        var (ta, tb, tc) = Corners(bestT);
        var touch = ClosestOnTriangle(centre, ta, tb, tc);
        var face = Normal(bestT);
        if (Vector3.Dot(centre - touch, face) < 0f) face = -face;
        var gap = centre - touch;
        float gl = gap.Length();
        return new CollisionHit(best, bestT, touch, gl > 1e-6f ? gap / gl : face, face);
    }

    // ---------------------------------------------------------------- capsule

    /// <summary>
    /// Returns the first triangle carrying any of <paramref name="mask"/>'s flags that a vertical <paramref name="capsule"/>, moved along the
    /// unit <paramref name="direction"/>, touches within <paramref name="length"/>: how far it traveled, the triangle, the contact point on it,
    /// the contact normal (from the contact toward the capsule's axis), and the face normal turned toward the capsule. Null when it touches
    /// nothing.
    ///
    /// <b>Exact</b> (Vitomir's own): a capsule is the set of points within its radius of its segment, so it first touches a triangle at one of
    /// these features, each solved in closed form, with the earliest kept: (1) either end's sphere against the triangle's face, edges and
    /// corners (the sphere sweep); (2) the segment's inside against each of the triangle's edges: two lines whose distance changes linearly as
    /// the capsule moves, met when it equals the radius with both closest points inside their segments; (3) the segment's inside against each
    /// corner: a point against the moving cylinder. A face can be touched by the segment's inside only when the segment lies parallel to it,
    /// and then its edges or the end spheres are touched at the same moment, so (1) to (3) are the whole contact. As with the sphere, a
    /// triangle already touched at the start stops the capsule at once only when it moves into it.
    /// </summary>
    public CollisionHit? CapsuleSweep(in Capsule capsule, Vector3 direction, float length, L2Surface mask = L2Surface.Solid)
    {
        if (Nodes.Length == 0) return null;
        var p = capsule.Lower; float h = capsule.Segment, r = capsule.Radius;
        var u = Vector3.UnitZ;
        float best = length; int bestT = -1;
        var below = new Vector3(r, r, h + r); var above = new Vector3(r);
        Span<int> stack = stackalloc int[StackDepth];
        int top = 0; stack[top++] = 0;
        while (top > 0)
        {
            int at = stack[--top];
            var node = Nodes[at];
            if (!SweepMath.SlabHit(p, direction, node.Min - below, node.Max + above, best)) continue;
            if (!node.IsLeaf) { stack[top++] = node.Right; stack[top++] = at + 1; continue; }
            for (int t = node.First; t < node.First + node.Count; t++)
            {
                if ((Surfaces[t] & mask) == 0) continue;
                var (a, b, c) = Corners(t);
                if (SweepMath.CapsuleTriangle(p, u, h, direction, best, r, a, b, c) is { } d && (d < best || bestT < 0)) { best = d; bestT = t; }
            }
        }
        if (bestT < 0) return null;
        var lower = p + direction * best;
        var (ta, tb, tc) = Corners(bestT);
        SweepMath.SegmentTriangle(lower, lower + u * h, ta, tb, tc, out var onSeg, out var onTri);
        var face = Normal(bestT);
        if (Vector3.Dot(onSeg - onTri, face) < 0f) face = -face;
        var gap = onSeg - onTri;
        float gl = gap.Length();
        return new CollisionHit(best, bestT, onTri, gl > 1e-6f ? gap / gl : face, face);
    }

    // ---------------------------------------------------------------- overlap

    /// <summary>
    /// Returns how far the <paramref name="capsule"/> is inside the deepest triangle carrying <paramref name="mask"/> that it overlaps: the
    /// radius minus the distance from its segment to the triangle, or 0 when it is clear of them all.
    /// </summary>
    public float Penetration(in Capsule capsule, L2Surface mask = L2Surface.Solid) => Penetration(capsule, mask, out _);

    /// <summary>The same as <see cref="Penetration(in Capsule, L2Surface)"/>, also naming the deepest triangle (−1 when there is none).</summary>
    public float Penetration(in Capsule capsule, L2Surface mask, out int triangle)
    {
        triangle = -1;
        if (Nodes.Length == 0) return 0f;
        var p = capsule.Lower; var q = capsule.Upper; float r = capsule.Radius;
        var min = new Vector3(p.X - r, p.Y - r, p.Z - r); var max = new Vector3(q.X + r, q.Y + r, q.Z + r);
        float deepest = 0f;
        Span<int> stack = stackalloc int[StackDepth];
        int top = 0; stack[top++] = 0;
        while (top > 0)
        {
            int at = stack[--top];
            var node = Nodes[at];
            if (!SweepMath.Overlaps(node.Min, node.Max, min, max)) continue;
            if (!node.IsLeaf) { stack[top++] = node.Right; stack[top++] = at + 1; continue; }
            for (int t = node.First; t < node.First + node.Count; t++)
            {
                if ((Surfaces[t] & mask) == 0) continue;
                var (a, b, c) = Corners(t);
                float d = MathF.Sqrt(SweepMath.SegmentTriangle(p, q, a, b, c, out _, out _));
                if (r - d > deepest) { deepest = r - d; triangle = t; }
            }
        }
        return deepest;
    }

    /// <summary>Returns whether the capsule is more than <paramref name="tolerance"/> inside any triangle carrying <paramref name="mask"/>.</summary>
    public bool Overlaps(in Capsule capsule, float tolerance = 0f, L2Surface mask = L2Surface.Solid) => Penetration(capsule, mask) > tolerance;

    /// <summary>
    /// Pushes a capsule out of every triangle carrying <paramref name="mask"/> that it is inside (Vitomir's own): for each, by the closest
    /// points of its segment and the triangle, along the line between them, until it is <paramref name="skin"/> clear; a segment that passes
    /// through a triangle is pushed along the face's normal to whichever side is nearer. Triangles are taken in the tree's order and each push
    /// moves the capsule at once, so both walls of a corner are left; up to <paramref name="passes"/> rounds are made, until one pushes
    /// nothing. Returns how far the capsule moved in all, and leaves in <paramref name="capsule"/> where it ended.
    /// </summary>
    public Vector3 Depenetrate(ref Capsule capsule, float skin, L2Surface mask = L2Surface.Solid, int passes = 4)
    {
        var start = capsule.Lower;
        if (Nodes.Length == 0) return Vector3.Zero;
        float r = capsule.Radius, h = capsule.Segment;
        var u = Vector3.UnitZ;
        Span<int> stack = stackalloc int[StackDepth];
        for (int pass = 0; pass < passes; pass++)
        {
            bool pushed = false;
            var p0 = capsule.Lower;
            var min = new Vector3(p0.X - r - skin, p0.Y - r - skin, p0.Z - r - skin);
            var max = new Vector3(p0.X + r + skin, p0.Y + r + skin, p0.Z + h + r + skin);
            int top = 0; stack[top++] = 0;
            while (top > 0)
            {
                int at = stack[--top];
                var node = Nodes[at];
                if (!SweepMath.Overlaps(node.Min, node.Max, min, max)) continue;
                if (!node.IsLeaf) { stack[top++] = node.Right; stack[top++] = at + 1; continue; }
                for (int t = node.First; t < node.First + node.Count; t++)
                {
                    if ((Surfaces[t] & mask) == 0) continue;
                    var (a, b, c) = Corners(t);
                    var p = capsule.Lower; var q = p + u * h;
                    float d2 = SweepMath.SegmentTriangle(p, q, a, b, c, out var onSeg, out var onTri);
                    if (d2 >= (r - 1e-5f) * (r - 1e-5f)) continue;
                    float d = MathF.Sqrt(d2);
                    Vector3 push;
                    if (d > 1e-6f) push = (onSeg - onTri) / d * (r + skin - d);
                    else
                    {
                        // Through the face: out along its normal, to the nearer side.
                        var n = Normal(t);
                        float sp = Vector3.Dot(p - a, n), sq = Vector3.Dot(q - a, n);
                        float plus = r + skin - MathF.Min(sp, sq), minus = r + skin + MathF.Max(sp, sq);
                        push = plus <= minus ? n * plus : -n * minus;
                    }
                    capsule = capsule.Moved(push);
                    pushed = true;
                }
            }
            if (!pushed) break;
        }
        return capsule.Lower - start;
    }
}

