// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Space;

/// <summary>
/// <b>The ways a level's parts shut</b> (Vitomir's own; the levels' parts that move): where a route may not cross while a part stands
/// there. Each part's triangles where it is now, seen from above, shut the ground under them to a body that would walk through them:
/// those that stand between a step's height and a head's above the ground walked on (a shut door's leaf, a lowered portcullis), not
/// those a body steps over (a lid lying on a well's mouth) or walks under (a portcullis raised). The navigation is baked as if every
/// part were out of the way, so nothing is baked again: a route is kept off a shut way, and one that can only go through it is no
/// route (<see cref="INavigation.Route(Vector3, Vector3, Span{Vector3}, ShutWays?)"/>). Keyed by the part's number.
/// </summary>
public sealed class ShutWays
{
    /// <summary>The height above the ground walked on below which a part is stepped over, meters (a body's step).</summary>
    public const float StepHeight = 0.35f;

    /// <summary>The height above the ground walked on above which a part is walked under, meters (a body's head).</summary>
    public const float HeadHeight = 1.8f;

    readonly Vector2[][] corners;
    readonly float[][] low, high;
    readonly Vector2[] min, max;
    readonly bool[] set;

    /// <summary>Ways for parts numbered 0 to <paramref name="count"/> − 1, none shut.</summary>
    public ShutWays(int count)
    {
        corners = new Vector2[count][]; low = new float[count][]; high = new float[count][];
        min = new Vector2[count]; max = new Vector2[count]; set = new bool[count];
        for (int k = 0; k < count; k++) { corners[k] = []; low[k] = []; high[k] = []; }
    }

    /// <summary>How many parts it keys.</summary>
    public int Count => set.Length;

    /// <summary>Counts the changes, so what is made from the ways knows when to look again.</summary>
    public long Version { get; private set; }

    /// <summary>Part <paramref name="key"/>'s way shut where its triangles are (three corners each, the level's frame, meters); none clears it.</summary>
    public void Set(int key, ReadOnlySpan<Vector3> triangles)
    {
        int n = triangles.Length / 3;
        if (corners[key].Length != n * 3) { corners[key] = new Vector2[n * 3]; low[key] = new float[n]; high[key] = new float[n]; }
        var lo = new Vector2(float.MaxValue); var hi = new Vector2(float.MinValue);
        for (int t = 0; t < n; t++)
        {
            float zl = float.MaxValue, zh = float.MinValue;
            for (int i = 0; i < 3; i++)
            {
                var p = triangles[3 * t + i];
                var q = new Vector2(p.X, p.Y);
                corners[key][3 * t + i] = q;
                lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q);
                zl = MathF.Min(zl, p.Z); zh = MathF.Max(zh, p.Z);
            }
            low[key][t] = zl; high[key][t] = zh;
        }
        (min[key], max[key], set[key]) = (lo, hi, n > 0);
        Version++;
    }

    /// <summary>Opens part <paramref name="key"/>'s way.</summary>
    public void Clear(int key)
    {
        if (!set[key]) return;
        set[key] = false;
        Version++;
    }

    /// <summary>
    /// Whether walking from <paramref name="a"/> to <paramref name="b"/> (on the ground, meters) passes through a shut way: a part's
    /// triangle that the line crosses seen from above and that stands between a step's height and a head's above the lower end.
    /// </summary>
    public bool Crosses(Vector3 a, Vector3 b)
    {
        float ground = MathF.Min(a.Z, b.Z);
        float bottom = ground + StepHeight, top = ground + HeadHeight;
        var p = new Vector2(a.X, a.Y); var q = new Vector2(b.X, b.Y);
        var lo = Vector2.Min(p, q); var hi = Vector2.Max(p, q);
        for (int k = 0; k < set.Length; k++)
        {
            if (!set[k] || hi.X < min[k].X || lo.X > max[k].X || hi.Y < min[k].Y || lo.Y > max[k].Y) continue;
            var c = corners[k];
            for (int t = 0; t < low[k].Length; t++)
            {
                if (high[k][t] <= bottom || low[k][t] >= top) continue;
                if (Meets(p, q, c[3 * t], c[3 * t + 1], c[3 * t + 2])) return true;
            }
        }
        return false;
    }

    static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    /// <summary>Whether a line meets a triangle, both seen from above: an end inside it, or the line across one of its sides.</summary>
    static bool Meets(Vector2 p, Vector2 q, Vector2 a, Vector2 b, Vector2 c)
    {
        float area = Cross(a, b, c);
        if (MathF.Abs(area) > 1e-9f && (Inside(p, a, b, c, area) || Inside(q, a, b, c, area))) return true;
        return Across(p, q, a, b) || Across(p, q, b, c) || Across(p, q, c, a);
    }

    static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float area)
    {
        float s = MathF.Sign(area);
        return Cross(a, b, p) * s >= 0f && Cross(b, c, p) * s >= 0f && Cross(c, a, p) * s >= 0f;
    }

    /// <summary>Whether two lines meet (touching counts), seen from above.</summary>
    static bool Across(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
    {
        float d1 = Cross(a, b, p), d2 = Cross(a, b, q), d3 = Cross(p, q, a), d4 = Cross(p, q, b);
        if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return true;
        return (d1 == 0 && On(a, b, p)) || (d2 == 0 && On(a, b, q)) || (d3 == 0 && On(p, q, a)) || (d4 == 0 && On(p, q, b));
    }

    static bool On(Vector2 a, Vector2 b, Vector2 p) =>
        MathF.Min(a.X, b.X) <= p.X && p.X <= MathF.Max(a.X, b.X) && MathF.Min(a.Y, b.Y) <= p.Y && p.Y <= MathF.Max(a.Y, b.Y);
}
