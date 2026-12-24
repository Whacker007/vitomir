// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own (a request of the levels' about the sun's casters, the furniture in rooms under roofs): which of a streamed level's
/// clusters (<see cref="CellClusters"/>) the sun can't reach, found on a helper thread and used by the sun's shadow pass to leave
/// them out of every cascade. A shadow map keeps at each texel only what is nearest the sun, so a thing wholly behind other
/// casters, seen from the sun, never shows in it: leaving it out changes nothing in the map. The occluders are the casters
/// themselves (the cells' solid draws as drawn, at their full detail), drawn from the sun into a small depth picture on the
/// processor (<see cref="Map"/>); a cluster is hidden where every texel of its box's outline, grown by one, holds something nearer
/// the sun than the box's nearest corner. Its marks are made again when the sun moves, when the occluders change (a cell
/// streamed in or out, or drawn at another level of detail) and when the eye has gone a quarter of the picture's reach; until
/// they are, the shadow pass draws every cluster (<see cref="Version"/>).
/// </summary>
internal sealed class SunOcclusion
{
    /// <summary>A cell's occluders: its full detail's positions (engine units), indices, and the index runs of its solid draws.</summary>
    public sealed record Source(Vector3[] Positions, uint[] Indices, (int First, int Count)[] Ranges);

    /// <summary>A depth picture from the sun round a point (<see cref="Make"/>).</summary>
    public sealed class Map
    {
        public required Vector3 U, V, Forward;
        public required float MinU, MinV, Texel;
        public required int Width, Height;
        /// <summary>The nearest occluder's distance along <see cref="Forward"/> at each texel's middle (+∞ for none), rows of <see cref="Width"/>.</summary>
        public required float[] Depth;
        /// <summary>Each 8 × 8 tile's farthest <see cref="Depth"/>.</summary>
        public required float[] TileMax;
        public int TilesX => (Width + 7) >> 3;
    }

    /// <summary>The marks in use: the <see cref="CellClusters.Marks.Version"/> they carry, or −1 for none.</summary>
    public int Version => Volatile.Read(ref version);
    int version = -1;

    /// <summary>The sun the marks in use were found for.</summary>
    public Vector3 ToSun { get; private set; }

    /// <summary>How many marks have been made, and how many clusters the last left hidden of how many.</summary>
    public int Builds { get; private set; }
    public (int Hidden, int Clusters, int HiddenIndices, long Indices) LastMarks { get; private set; }
    /// <summary>The last marks' time (ms): the picture drawn, and the clusters marked.</summary>
    public (double Picture, double Marks) LastMilliseconds { get; private set; }
    /// <summary>The last picture's size, and the cells drawn into it.</summary>
    public (int Width, int Height, int Cells) LastSize { get; private set; }

    /// <summary>The marks made so far, in one line (the streamer says it after the first, and at the end).</summary>
    public string Report()
    {
        lock (gate)
        {
            var (hidden, all, hi, ind) = LastMarks;
            return Builds == 0 ? "sun occlusion: no marks made yet"
                : $"sun occlusion: {Builds} marks made, the last of {LastSize.Cells} cells in a {LastSize.Width} × {LastSize.Height} picture from the sun in "
                  + $"{LastMilliseconds.Picture:0} ms and its clusters marked in {LastMilliseconds.Marks:0} ms: {hidden:N0} of {all:N0} clusters hidden, "
                  + $"{hi / 3:N0} of {ind / 3:N0} triangles ({(ind > 0 ? 100.0 * hi / ind : 0):0} %)" + (Version < 0 ? "; not in use (the occluders changed since)" : "");
        }
    }

    readonly object gate = new();
    int nextId, invalidations;
    Task? running;

    /// <summary>The marks put out of use at once (the occluders changed); new ones are made by the next <see cref="Start"/>.</summary>
    public void Invalidate()
    {
        lock (gate) { invalidations++; Volatile.Write(ref version, -1); }
    }

    /// <summary>Waits for marks being made, if any.</summary>
    public void WaitIdle()
    {
        Task? t;
        lock (gate) t = running;
        t?.Wait();
    }

    /// <summary>Whether marks are being made now.</summary>
    public bool Busy { get { lock (gate) return running is { IsCompleted: false }; } }

    /// <summary>
    /// Makes new marks on a helper thread (nothing when marks are already being made): the occluders <paramref name="sources"/> drawn
    /// into a picture of <paramref name="half"/> either side of <paramref name="centre"/> at <paramref name="texel"/> (engine units)
    /// from <paramref name="toSun"/>, and each of <paramref name="clusters"/> marked. With <paramref name="wait"/> the work is done
    /// before it returns (a still's first frame).
    /// </summary>
    public void Start(IReadOnlyList<Source> sources, IReadOnlyList<CellClusters> clusters, Vector3 toSun, Vector3 centre, float half, float texel,
                      float tolerance, bool wait = false)
    {
        int id, basis;
        lock (gate)
        {
            if (running is { IsCompleted: false }) { if (wait) running.Wait(); return; }
            id = ++nextId; basis = invalidations;
        }
        void Work()
        {
            try { Mark(); }
            catch (Exception e) { Console.Error.WriteLine($"sun occlusion: {e.GetType().Name}: {e.Message}; every cluster drawn"); }
        }
        void Mark()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var map = Make(sources, toSun, centre, half, texel);
            double made = watch.Elapsed.TotalMilliseconds;
            int hidden = 0, all = 0, hiddenIndices = 0; long indices = 0;
            foreach (var cl in clusters)
            {
                var marks = new byte[cl.Clusters];
                for (int c = 0; c < marks.Length; c++)
                {
                    all++; indices += cl.Count[c];
                    if (Hidden(map, cl.Min[c], cl.Max[c], tolerance)) { marks[c] = 1; hidden++; hiddenIndices += cl.Count[c]; }
                }
                cl.SunMarks = new CellClusters.Marks(id, marks);
            }
            lock (gate)
            {
                Builds++;
                LastMarks = (hidden, all, hiddenIndices, indices);
                LastMilliseconds = (made, watch.Elapsed.TotalMilliseconds - made);
                LastSize = (map.Width, map.Height, sources.Count);
                if (invalidations != basis) return;   // the occluders changed while it worked: these marks are not used
                ToSun = toSun;
                Volatile.Write(ref version, id);
            }
        }
        var task = wait ? Task.CompletedTask : new Task(Work, TaskCreationOptions.LongRunning);
        lock (gate) running = task;
        if (wait) Work();
        else task.Start();
    }

    /// <summary>The occluders drawn into a depth picture from the sun (see <see cref="Map"/>).</summary>
    public static Map Make(IReadOnlyList<Source> sources, Vector3 toSun, Vector3 centre, float half, float texel)
    {
        var forward = -Vector3.Normalize(toSun);
        var u = Vector3.Normalize(Vector3.Cross(forward, MathF.Abs(forward.Z) > 0.99f ? Vector3.UnitX : Vector3.UnitZ));
        var v = Vector3.Cross(u, forward);
        float minU = Vector3.Dot(centre, u) - half, minV = Vector3.Dot(centre, v) - half;
        int w = Math.Max(1, (int)MathF.Ceiling(2f * half / texel)), h = w;
        var depth = new float[w * h];
        Array.Fill(depth, float.PositiveInfinity);
        float inv = 1f / texel;
        foreach (var s in sources)
        {
            var p = s.Positions;
            // Each vertex in the picture's frame once: its texel coordinates and its distance along the sun's rays.
            var px = new float[p.Length]; var py = new float[p.Length]; var pz = new float[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                px[i] = (Vector3.Dot(p[i], u) - minU) * inv; py[i] = (Vector3.Dot(p[i], v) - minV) * inv; pz[i] = Vector3.Dot(p[i], forward);
            }
            var idx = s.Indices;
            foreach (var (first, count) in s.Ranges)
                for (int k = first; k + 2 < first + count; k += 3)
                {
                    uint a = idx[k], b = idx[k + 1], c = idx[k + 2];
                    if (a >= p.Length || b >= p.Length || c >= p.Length) continue;
                    Triangle(depth, w, h, px[a], py[a], pz[a], px[b], py[b], pz[b], px[c], py[c], pz[c]);
                }
        }
        int tx = (w + 7) >> 3, ty = (h + 7) >> 3;
        var tileMax = new float[tx * ty];
        Array.Fill(tileMax, float.NegativeInfinity);
        for (int y = 0; y < h; y++)
        {
            int row = (y >> 3) * tx;
            for (int x = 0; x < w; x++)
            {
                ref float t = ref tileMax[row + (x >> 3)];
                float d = depth[y * w + x];
                if (d > t) t = d;
            }
        }
        return new Map { U = u, V = v, Forward = forward, MinU = minU, MinV = minV, Texel = texel, Width = w, Height = h, Depth = depth, TileMax = tileMax };
    }

    /// <summary>One triangle into the picture: the nearest distance at each texel whose middle it covers (its edges' own included).</summary>
    static void Triangle(float[] depth, int w, int h, float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz)
    {
        float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (MathF.Abs(area) < 1e-12f) return;
        if (area < 0f) { (bx, cx) = (cx, bx); (by, cy) = (cy, by); (bz, cz) = (cz, bz); area = -area; }
        int x0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ax, MathF.Min(bx, cx)) - 0.5f));
        int x1 = Math.Min(w - 1, (int)MathF.Floor(MathF.Max(ax, MathF.Max(bx, cx)) - 0.5f));
        int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ay, MathF.Min(by, cy)) - 0.5f));
        int y1 = Math.Min(h - 1, (int)MathF.Floor(MathF.Max(ay, MathF.Max(by, cy)) - 0.5f));
        if (x0 > x1 || y0 > y1) return;
        float invArea = 1f / area;
        // Edge functions stepped across the rows: w0 against bc, w1 against ca, w2 against ab.
        float e0x = -(cy - by), e1x = -(ay - cy), e2x = -(by - ay);
        for (int y = y0; y <= y1; y++)
        {
            float py = y + 0.5f, px = x0 + 0.5f;
            float w0 = (cx - bx) * (py - by) - (cy - by) * (px - bx);
            float w1 = (ax - cx) * (py - cy) - (ay - cy) * (px - cx);
            float w2 = (bx - ax) * (py - ay) - (by - ay) * (px - ax);
            int row = y * w;
            for (int x = x0; x <= x1; x++, w0 += e0x, w1 += e1x, w2 += e2x)
            {
                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                float z = (w0 * az + w1 * bz + w2 * cz) * invArea;
                ref float d = ref depth[row + x];
                if (z < d) d = z;
            }
        }
    }

    /// <summary>
    /// Whether the box <paramref name="min"/>..<paramref name="max"/> is wholly behind the picture's occluders: its outline on the
    /// picture grown by a texel lies wholly inside the picture, and every texel there holds something nearer the sun than the box's
    /// nearest corner by more than <paramref name="tolerance"/>.
    /// </summary>
    public static bool Hidden(Map m, Vector3 min, Vector3 max, float tolerance)
    {
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, near = float.MaxValue;
        float inv = 1f / m.Texel;
        for (int q = 0; q < 8; q++)
        {
            var p = new Vector3((q & 1) == 0 ? min.X : max.X, (q & 2) == 0 ? min.Y : max.Y, (q & 4) == 0 ? min.Z : max.Z);
            float x = (Vector3.Dot(p, m.U) - m.MinU) * inv, y = (Vector3.Dot(p, m.V) - m.MinV) * inv;
            x0 = MathF.Min(x0, x); x1 = MathF.Max(x1, x); y0 = MathF.Min(y0, y); y1 = MathF.Max(y1, y);
            near = MathF.Min(near, Vector3.Dot(p, m.Forward));
        }
        int X0 = (int)MathF.Floor(x0) - 1, X1 = (int)MathF.Floor(x1) + 1, Y0 = (int)MathF.Floor(y0) - 1, Y1 = (int)MathF.Floor(y1) + 1;
        if (X0 < 0 || Y0 < 0 || X1 >= m.Width || Y1 >= m.Height) return false;
        float limit = near - tolerance;
        int tilesX = m.TilesX;
        for (int ty = Y0 >> 3; ty <= Y1 >> 3; ty++)
            for (int tx = X0 >> 3; tx <= X1 >> 3; tx++)
            {
                int ax = tx << 3, ay = ty << 3, bx = ax + 7, by = ay + 7;
                bool whole = ax >= X0 && bx <= X1 && ay >= Y0 && by <= Y1 && bx < m.Width && by < m.Height;
                if (whole)
                {
                    if (!(m.TileMax[ty * tilesX + tx] < limit)) return false;
                    continue;
                }
                for (int y = Math.Max(ay, Y0); y <= Math.Min(by, Y1); y++)
                {
                    int row = y * m.Width;
                    for (int x = Math.Max(ax, X0); x <= Math.Min(bx, X1); x++)
                        if (!(m.Depth[row + x] < limit)) return false;
                }
            }
        return true;
    }
}
