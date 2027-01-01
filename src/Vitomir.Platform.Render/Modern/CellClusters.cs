// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own (a request of the levels' about the sun's casters): one cell draw's triangles in clusters, each a run of the draw's
/// own indices with a box of its own. The cook merges a cell's meshes by material, so a draw's box spans much of its cell and nothing
/// could be left out by it; its clusters are the things it was made of (the triangles that share vertices, one placed mesh each, as
/// the cook keeps a mesh's vertices its own), gathered by where their middles are into boxes about <see cref="Size"/> across. The
/// draw itself is unchanged: its indices are only put in the clusters' order, so the surfaces still draw it in one call, and a pass
/// that leaves some clusters out draws the rest as runs (<see cref="Runs"/>). <see cref="SunHidden"/> marks those the sun can't
/// reach (<see cref="SunOcclusion"/>).
/// </summary>
internal sealed class CellClusters
{
    /// <summary>Each cluster's first index, from the draw's own first index.</summary>
    public required int[] Offset { get; init; }
    /// <summary>Each cluster's index count.</summary>
    public required int[] Count { get; init; }
    /// <summary>Each cluster's box (engine units).</summary>
    public required Vector3[] Min { get; init; }
    public required Vector3[] Max { get; init; }
    /// <summary>Which clusters the sun can't reach (1 hidden), found by the marks of <see cref="SunOcclusion.Version"/> <paramref name="Version"/>.</summary>
    public sealed record Marks(int Version, byte[] Hidden);

    /// <summary>The latest marks (<see cref="SunOcclusion"/>), or null before any; set whole by its work, read by the shadow pass.</summary>
    public volatile Marks? SunMarks;

    public int Clusters => Offset.Length;

    /// <summary>The meters across a cluster is gathered to (<see cref="Build"/>).</summary>
    public const float Size = 4f;

    /// <summary>The fewest triangles a draw must have to be put in clusters.</summary>
    public const int Fewest = 256;

    /// <summary>
    /// The clusters of each of <paramref name="lod"/>'s draws (null where a draw keeps as it is: too few triangles, or no wider than a
    /// cluster), its indices put in their order within each draw's own range. In the file's meters; the boxes are given times
    /// <paramref name="scale"/> (to engine units). <paramref name="keep"/>: whether a draw may be clustered at all (by its material).
    /// </summary>
    public static CellClusters?[] Build(L2MeshLod lod, float scale, Func<L2MeshDraw, bool>? keep = null, float size = Size, int fewest = Fewest)
    {
        var result = new CellClusters?[lod.Draws.Count];
        var v = lod.Vertices;
        var idx = lod.Indices;
        uint[] scratch = [];
        for (int di = 0; di < lod.Draws.Count; di++)
        {
            var d = lod.Draws[di];
            int tris = d.IndexCount / 3;
            var extent = d.Max - d.Min;
            if (tris < fewest || (extent.X <= size && extent.Y <= size && extent.Z <= size) || d.FirstIndex + d.IndexCount > idx.Length
                || (keep is not null && !keep(d))) continue;
            // The draw's vertices are its own run (the cook shares them within a draw only): find the things by shared vertices.
            uint lo = uint.MaxValue, hi = 0;
            for (int k = d.FirstIndex; k < d.FirstIndex + d.IndexCount; k++) { lo = Math.Min(lo, idx[k]); hi = Math.Max(hi, idx[k]); }
            if (hi >= v.Length) continue;
            var parent = new int[hi - lo + 1];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            for (int t = 0; t < tris; t++)
            {
                int i = d.FirstIndex + 3 * t;
                int a = Find((int)(idx[i] - lo)), b = Find((int)(idx[i + 1] - lo));
                if (b != a) parent[b] = a;
                int c = Find((int)(idx[i + 2] - lo));
                if (c != a) parent[c] = a;
            }
            // Each thing's box.
            var thingOf = new int[parent.Length];
            Array.Fill(thingOf, -1);
            var thingMin = new List<Vector3>(); var thingMax = new List<Vector3>();
            var triThing = new int[tris];
            for (int t = 0; t < tris; t++)
            {
                int i = d.FirstIndex + 3 * t, root = Find((int)(idx[i] - lo));
                int th = thingOf[root];
                if (th < 0) { th = thingOf[root] = thingMin.Count; thingMin.Add(new Vector3(float.MaxValue)); thingMax.Add(new Vector3(float.MinValue)); }
                triThing[t] = th;
                for (int k = 0; k < 3; k++)
                {
                    var p = v[idx[i + k]].Position;
                    thingMin[th] = Vector3.Min(thingMin[th], p); thingMax[th] = Vector3.Max(thingMax[th], p);
                }
            }
            // Things into clusters by the grid cell their middle is in; a thing wider than a cluster on its own.
            int nx = Math.Max(1, (int)MathF.Ceiling(extent.X / size)), ny = Math.Max(1, (int)MathF.Ceiling(extent.Y / size)), nz = Math.Max(1, (int)MathF.Ceiling(extent.Z / size));
            var clusterOfThing = new int[thingMin.Count];
            var keyToCluster = new Dictionary<long, int>();
            int clusters = 0;
            for (int th = 0; th < thingMin.Count; th++)
            {
                var e = thingMax[th] - thingMin[th];
                long key;
                if (e.X > size || e.Y > size || e.Z > size) key = -1 - th;   // its own
                else
                {
                    var mid = (thingMin[th] + thingMax[th]) * 0.5f - d.Min;
                    long gx = Math.Clamp((int)(mid.X / size), 0, nx - 1), gy = Math.Clamp((int)(mid.Y / size), 0, ny - 1), gz = Math.Clamp((int)(mid.Z / size), 0, nz - 1);
                    key = (gz * ny + gy) * nx + gx;
                }
                if (!keyToCluster.TryGetValue(key, out int cl)) { cl = keyToCluster[key] = clusters++; }
                clusterOfThing[th] = cl;
            }
            if (clusters <= 1) continue;
            // The triangles in cluster order (a counting sort, stable), and each cluster's run and box.
            var count = new int[clusters];
            for (int t = 0; t < tris; t++) count[clusterOfThing[triThing[t]]]++;
            var start = new int[clusters];
            for (int c = 0, s = 0; c < clusters; c++) { start[c] = s; s += count[c]; }
            var next = (int[])start.Clone();
            if (scratch.Length < d.IndexCount) scratch = new uint[d.IndexCount];
            for (int t = 0; t < tris; t++)
            {
                int o = 3 * next[clusterOfThing[triThing[t]]]++, i = d.FirstIndex + 3 * t;
                scratch[o] = idx[i]; scratch[o + 1] = idx[i + 1]; scratch[o + 2] = idx[i + 2];
            }
            Array.Copy(scratch, 0, idx, d.FirstIndex, d.IndexCount);
            var min = new Vector3[clusters]; var max = new Vector3[clusters];
            Array.Fill(min, new Vector3(float.MaxValue)); Array.Fill(max, new Vector3(float.MinValue));
            for (int th = 0; th < thingMin.Count; th++)
            {
                int c = clusterOfThing[th];
                min[c] = Vector3.Min(min[c], thingMin[th] * scale); max[c] = Vector3.Max(max[c], thingMax[th] * scale);
            }
            var offset = new int[clusters]; var counts = new int[clusters];
            for (int c = 0; c < clusters; c++) { offset[c] = 3 * start[c]; counts[c] = 3 * count[c]; }
            result[di] = new CellClusters { Offset = offset, Count = counts, Min = min, Max = max };
        }
        return result;
    }

    /// <summary>
    /// The runs of clusters to draw, consecutive ones joined, as (first index from the draw's, index count): each cluster not marked in
    /// <paramref name="hidden"/> (none when null) whose box <paramref name="planes"/> meet. When the draw's box
    /// <paramref name="drawMin"/>..<paramref name="drawMax"/> lies wholly inside the planes, the runs for <paramref name="hidden"/> alone
    /// are found once and kept; otherwise they are found into <paramref name="scratch"/>. <paramref name="kept"/>: the index count kept.
    /// </summary>
    public IReadOnlyList<(int Offset, int Count)> Runs(byte[]? hidden, ReadOnlySpan<Vector4> planes, Vector3 drawMin, Vector3 drawMax,
                                                       List<(int Offset, int Count)> scratch, out int kept)
    {
        if (ModernMath.BoxInside(planes, drawMin, drawMax))
        {
            // With no marks (the camera's, ours): every cluster, found once and kept apart from the sun's marks' runs.
            if (hidden is null)
            {
                if (allRuns is null)
                {
                    var list = new List<(int, int)>();
                    allKept = Gather(null, default, list, frustum: false);
                    allRuns = [.. list];
                }
                kept = allKept;
                return allRuns;
            }
            if (cachedRuns is null || !ReferenceEquals(cachedFor, hidden))
            {
                var list = new List<(int, int)>();
                cachedKept = Gather(hidden, default, list, frustum: false);
                cachedRuns = [.. list];
                cachedFor = hidden;
            }
            kept = cachedKept;
            return cachedRuns;
        }
        kept = Gather(hidden, planes, scratch, frustum: true);
        return scratch;
    }

    (int, int)[]? cachedRuns, allRuns;
    byte[]? cachedFor;
    int cachedKept, allKept;

    int Gather(byte[]? hidden, ReadOnlySpan<Vector4> planes, List<(int Offset, int Count)> runs, bool frustum)
    {
        runs.Clear();
        int kept = 0, from = -1, length = 0;
        for (int c = 0; c < Offset.Length; c++)
        {
            if ((hidden is not null && c < hidden.Length && hidden[c] != 0) || (frustum && !ModernMath.BoxVisible(planes, Min[c], Max[c]))) continue;
            if (from >= 0 && from + length == Offset[c]) length += Count[c];
            else
            {
                if (from >= 0) runs.Add((from, length));
                from = Offset[c]; length = Count[c];
            }
            kept += Count[c];
        }
        if (from >= 0) runs.Add((from, length));
        return kept;
    }
}
