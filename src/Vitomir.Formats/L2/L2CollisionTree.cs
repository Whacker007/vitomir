// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: the <c>COLL</c> chunk's tree, built and asked, in one place for the cook that writes it and the platform that reads
/// it (until 2.0 each kept its own copy). <see cref="Build"/> sorts a cell's triangles into the bounding-volume tree a package
/// holds; <see cref="Floor(L2Collision, float, float, float, float, L2Surface)"/> finds the walkable height under a point in such a tree (the cook's navigation check and the game's
/// ground ask the same). Both work in whatever units the vertices are in.
/// </summary>
public static class L2CollisionTree
{
    /// <summary>Triangles a leaf of the tree holds at most.</summary>
    public const int LeafSize = 4;

    /// <summary>How deep a tree may be walked (a merged level's depth is its cells' plus a few).</summary>
    public const int StackDepth = 128;

    /// <summary>
    /// The chunk the cook writes: <paramref name="indices"/>' triangles sorted into a bounding-volume tree (split at the median of
    /// the longest axis of the triangles' centers, <see cref="LeafSize"/> to a leaf, flattened depth first), with their flags and
    /// materials carried along.
    /// </summary>
    public static L2Collision Build(Vector3[] vertices, int[] indices, L2Surface[] surfaces, ushort[] materials)
    {
        int count = indices.Length / 3;
        var order = Enumerable.Range(0, count).ToArray();
        var centre = new Vector3[count];
        var lo = new Vector3[count]; var hi = new Vector3[count];
        for (int t = 0; t < count; t++)
        {
            var (a, b, c) = (vertices[indices[3 * t]], vertices[indices[3 * t + 1]], vertices[indices[3 * t + 2]]);
            lo[t] = Vector3.Min(a, Vector3.Min(b, c)); hi[t] = Vector3.Max(a, Vector3.Max(b, c));
            centre[t] = (lo[t] + hi[t]) * 0.5f;
        }
        var nodes = new List<L2BvhNode>(Math.Max(1, count / 2));
        void Split(int from, int to)
        {
            var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
            var cmin = min; var cmax = max;
            for (int i = from; i < to; i++)
            {
                int t = order[i];
                min = Vector3.Min(min, lo[t]); max = Vector3.Max(max, hi[t]);
                cmin = Vector3.Min(cmin, centre[t]); cmax = Vector3.Max(cmax, centre[t]);
            }
            int at = nodes.Count;
            if (to - from <= LeafSize) { nodes.Add(new L2BvhNode(min, max, from, to - from)); return; }
            nodes.Add(default);
            var extent = cmax - cmin;
            int axis = extent.X >= extent.Y && extent.X >= extent.Z ? 0 : extent.Y >= extent.Z ? 1 : 2;
            int mid = (from + to) / 2;
            Array.Sort(order, from, to - from, Comparer<int>.Create((p, q) => Axis(centre[p], axis).CompareTo(Axis(centre[q], axis))));
            Split(from, mid);
            int right = nodes.Count;
            Split(mid, to);
            nodes[at] = new L2BvhNode(min, max, right, 0);
        }
        if (count > 0) Split(0, count);
        var sortedIndices = new int[indices.Length];
        var sortedSurfaces = new L2Surface[count];
        var sortedMaterials = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            int t = order[i];
            sortedIndices[3 * i] = indices[3 * t]; sortedIndices[3 * i + 1] = indices[3 * t + 1]; sortedIndices[3 * i + 2] = indices[3 * t + 2];
            sortedSurfaces[i] = surfaces[t]; sortedMaterials[i] = materials[t];
        }
        return new L2Collision { Vertices = vertices, Indices = sortedIndices, Surfaces = sortedSurfaces, Materials = sortedMaterials, Nodes = [.. nodes] };
    }

    /// <summary>A vector's component by its axis's number (0 X, 1 Y, 2 Z).</summary>
    public static float Axis(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    /// <summary>A chunk's triangles and tree in other units: every vertex and box times <paramref name="scale"/>, the rest shared.</summary>
    public static L2Collision Scaled(L2Collision chunk, float scale) => new()
    {
        Vertices = [.. chunk.Vertices.Select(v => v * scale)],
        Indices = chunk.Indices,
        Surfaces = chunk.Surfaces,
        Materials = chunk.Materials,
        Nodes = [.. chunk.Nodes.Select(n => n with { Min = n.Min * scale, Max = n.Max * scale })],
    };

    /// <summary>
    /// The height of the ground under (<paramref name="x"/>, <paramref name="y"/>) nearest <paramref name="z"/> within
    /// <paramref name="window"/> above or below it, or null: every triangle carrying <paramref name="mask"/> that the vertical line
    /// meets in that span is a candidate, so a floor under an awning or a bridge over a street is found at the height asked about.
    /// Allocates nothing.
    /// </summary>
    public static float? Floor(Vector3[] vertices, int[] indices, L2Surface[] surfaces, L2BvhNode[] nodes,
                               float x, float y, float z, float window, L2Surface mask)
    {
        if (nodes.Length == 0) return null;
        float lo = z - window, hi = z + window;
        float? best = null;
        Span<int> stack = stackalloc int[StackDepth];
        int top = 0; stack[top++] = 0;
        while (top > 0)
        {
            int at = stack[--top];
            var node = nodes[at];
            if (x < node.Min.X || x > node.Max.X || y < node.Min.Y || y > node.Max.Y || node.Max.Z < lo || node.Min.Z > hi) continue;
            if (!node.IsLeaf) { stack[top++] = node.Right; stack[top++] = at + 1; continue; }
            for (int t = node.First; t < node.First + node.Count; t++)
            {
                if ((surfaces[t] & mask) == 0) continue;
                var (a, b, c) = (vertices[indices[3 * t]], vertices[indices[3 * t + 1]], vertices[indices[3 * t + 2]]);
                if (HeightIn(a, b, c, x, y) is not { } h || h < lo || h > hi) continue;
                if (best is not { } was || MathF.Abs(h - z) < MathF.Abs(was - z)) best = h;
            }
        }
        return best;
    }

    /// <summary><see cref="Floor(Vector3[], int[], L2Surface[], L2BvhNode[], float, float, float, float, L2Surface)"/> in a chunk.</summary>
    public static float? Floor(L2Collision chunk, float x, float y, float z, float window, L2Surface mask = L2Surface.Walk) =>
        Floor(chunk.Vertices, chunk.Indices, chunk.Surfaces, chunk.Nodes, x, y, z, window, mask);

    /// <summary>The height of a triangle's plane over a point inside its outline seen from above, or null.</summary>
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
}
