// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What the texture streamer holds at a place in a cooked level, estimated from the package (Vitomir's own; a request of the levels').
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.LevelCook;

/// <summary>
/// An estimate of the texture memory the renderer's streamer holds while the eye is in a cell of a cooked level, by the
/// streamer's own rule: every map's mips up to <see cref="SmallEdge"/> texels are always in, and a map a surface uses is
/// held from the mip whose texels a metre are no more than the screen's pixels a metre at the nearest the eye can come to
/// that surface. The eye stands on the cell's walkable faces (collision no steeper than 50 degrees) at
/// <see cref="EyeHeight"/>, counts no surface nearer than <see cref="Nearest"/> (as the renderer does), and sees the surfaces of
/// its own cell and its eight neighbours, on a reference screen <see cref="ReferenceHeight"/> pixels tall with the game
/// camera's view (80 degrees across a 4:3 frame, so <see cref="ReferenceFovDegrees"/> high).
/// <para>
/// A level's resident cell (loaded with it, never unloaded) is seen from every place and is no place of its own; an
/// ungridded level's cells are all loaded at once, so each sees them all. Walkable faces are gathered in
/// <see cref="EyeTile"/>-metre tiles, each tile's eye box the span of its faces (nearer than the faces themselves, so the
/// estimate errs high). Only the draws' finest level (LOD0) is counted, and nothing beyond the neighbours: the far versions
/// and the skyline ask for small mips. A level's detail maps are held whole and counted always in. Not counted: the budget
/// (the estimate is what the frame asks for, the budget what it gets), grazing angles (the streamer goes by distance
/// alone), and moving things.
/// </para>
/// </summary>
public static class WorkingSet
{
    /// <summary>Mips no bigger than this (texels on the long side) are always in: the streamer's <c>SmallEdge</c>.</summary>
    public const int SmallEdge = 64;
    /// <summary>The reference screen's height in pixels (2560 × 1440).</summary>
    public const int ReferenceHeight = 1440;
    /// <summary>The reference view's vertical angle, degrees: the game camera's, 80 degrees across a 4:3 frame.</summary>
    public static readonly float ReferenceFovDegrees = 2f * MathF.Atan(MathF.Tan(40f * MathF.PI / 180f) * 0.75f) * 180f / MathF.PI;
    /// <summary>The eye's height over a walkable face, metres.</summary>
    public const float EyeHeight = 1.6f;
    /// <summary>The nearest distance the renderer counts for a surface, metres.</summary>
    public const float Nearest = 0.25f;
    /// <summary>The side of the tiles walkable faces are gathered in, metres.</summary>
    public const float EyeTile = 2f;
    /// <summary>The steepest walkable face: its normal's up component at least cos 50°.</summary>
    public const float WalkableCos = 0.6428f;

    /// <summary>A map: its file, its size and each mip's bytes (level 0 the full size).</summary>
    public sealed record Map(string File, int Width, int Height, long[] LevelBytes)
    {
        /// <summary>The bytes held from <paramref name="top"/> down to the smallest mip.</summary>
        public long From(int top) { long b = 0; for (int l = Math.Clamp(top, 0, LevelBytes.Length); l < LevelBytes.Length; l++) b += LevelBytes[l]; return b; }
        /// <summary>The first level no bigger than <see cref="SmallEdge"/> on its long side.</summary>
        public int Small { get { int l = 0; while (l < LevelBytes.Length - 1 && Math.Max(Width, Height) >> l > SmallEdge) l++; return l; } }
    }

    /// <summary>A drawn surface: its box, the maps its material uses (indices into the maps) and its texture density.</summary>
    public sealed record Draw(Vector3 Min, Vector3 Max, int[] Maps, float UvPerMetre);

    /// <summary>
    /// A cell: its id, its place in the grid (null for one seen from everywhere: the resident cell, or any cell of an
    /// ungridded level), the boxes the eye can be in there (its walkable faces raised to eye height), its draws.
    /// </summary>
    public sealed record Cell(string Id, (int X, int Y)? At, IReadOnlyList<(Vector3 Min, Vector3 Max)> Eyes, IReadOnlyList<Draw> Draws);

    /// <summary>The estimate: what is always in, each cell's need (always in included), the median cell's and the largest.</summary>
    public sealed record Result(long Always, IReadOnlyList<(string Id, long Bytes)> Cells, long Median, (string Id, long Bytes)? Largest, long OnDisk)
    {
        /// <summary>
        /// The largest cell's heaviest maps, heaviest first, at most <see cref="Heaviest"/>: each map's file and what of it is held
        /// there (the mips it needs, down to the smallest) — which stuff to halve first (a request of the levels').
        /// </summary>
        public IReadOnlyList<(string File, long Bytes)> LargestMaps { get; init; } = [];
    }

    /// <summary>How many of the largest cell's maps the estimate names.</summary>
    public const int Heaviest = 3;

    /// <summary>The screen's pixels a metre at a distance on the reference screen (its pixels a radian over the distance, as the renderer asks).</summary>
    public static float PixelsPerMetre(float distance) =>
        ReferenceHeight / 2f / MathF.Tan(ReferenceFovDegrees * MathF.PI / 360f) / MathF.Max(distance, Nearest);

    /// <summary>The streamer's mip choice (its <c>MipFor</c>, the same arithmetic): the finest level whose texels a metre are no more than the pixels a metre.</summary>
    public static int MipFor(int width, int height, float pixelsPerMetre, float uvPerMetre, int levels)
    {
        if (uvPerMetre <= 0 || pixelsPerMetre <= 0) return levels - 1;
        float texelsPerMetre = Math.Max(width, height) * uvPerMetre;
        int level = (int)MathF.Floor(MathF.Log2(MathF.Max(texelsPerMetre / pixelsPerMetre, 1f)));
        return Math.Clamp(level, 0, levels - 1);
    }

    /// <summary>The distance between two boxes (0 where they meet).</summary>
    public static float Distance(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax)
    {
        var d = Vector3.Max(Vector3.Zero, Vector3.Max(aMin - bMax, bMin - aMax));
        return d.Length();
    }

    /// <summary>
    /// The estimate from cells and maps already read (pure); <paramref name="whole"/> is what is held whole, not by need
    /// (a level's detail maps), counted always in and on disk.
    /// </summary>
    public static Result Compute(IReadOnlyList<Cell> cells, IReadOnlyList<Map> maps, long whole = 0)
    {
        long always = maps.Sum(m => m.From(m.Small)) + whole;
        var byPlace = cells.Where(c => c.At is not null).GroupBy(c => c.At!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var everywhere = cells.Where(c => c.At is null).ToList();
        var places = byPlace.Count > 0 ? cells.Where(c => c.At is not null).ToList() : [.. cells];
        var need = new List<(string, long)>();
        var held = new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal);
        foreach (var cell in places)
        {
            var seenCells = new List<Cell>(everywhere);
            if (cell.At is { } at)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (byPlace.TryGetValue((at.X + dx, at.Y + dy), out var near)) seenCells.AddRange(near);
            var finest = new Dictionary<int, int>();
            foreach (var seen in seenCells)
                foreach (var draw in seen.Draws)
                {
                    float d = float.MaxValue;
                    foreach (var (eMin, eMax) in cell.Eyes)
                    {
                        d = MathF.Min(d, Distance(draw.Min, draw.Max, eMin, eMax));
                        if (d <= Nearest) break;
                    }
                    if (d == float.MaxValue) continue;
                    float ppm = PixelsPerMetre(d);
                    foreach (int m in draw.Maps)
                    {
                        var map = maps[m];
                        int mip = Math.Min(MipFor(map.Width, map.Height, ppm, draw.UvPerMetre, map.LevelBytes.Length), map.Small);
                        finest[m] = finest.TryGetValue(m, out int was) ? Math.Min(was, mip) : mip;
                    }
                }
            long bytes = always;
            foreach (var (m, mip) in finest) bytes += maps[m].From(mip) - maps[m].From(maps[m].Small);
            need.Add((cell.Id, bytes));
            held[cell.Id] = finest;
        }
        var sorted = need.OrderBy(n => n.Item2).ToList();
        long median = sorted.Count == 0 ? always : sorted[sorted.Count / 2].Item2;
        (string Id, long Bytes)? largest = sorted.Count == 0 ? null : sorted[^1];
        List<(string, long)> heaviest = largest is { } l && held.TryGetValue(l.Id, out var its)
            ? [.. its.Select(kv => (maps[kv.Key].File, maps[kv.Key].From(kv.Value))).OrderByDescending(x => x.Item2).ThenBy(x => x.Item1, StringComparer.Ordinal).Take(Heaviest)]
            : [];
        return new Result(always, need, median, largest, maps.Sum(m => m.From(0)) + whole) { LargestMaps = heaviest };
    }

    /// <summary>The estimate for a cooked level's package (its folder), read from its manifest, materials, maps and cells.</summary>
    public static Result Of(string folder)
    {
        var package = L2Package.Open(folder);
        var manifest = package.Manifest;
        var maps = new List<Map>();
        var mapIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int MapOf(string file)
        {
            if (mapIndex.TryGetValue(file, out int i)) return i;
            string path = Path.Combine(folder, file);
            if (!File.Exists(path)) return -1;
            using var fs = File.OpenRead(path);
            var head = new byte[Math.Min(fs.Length, 4096)];
            fs.ReadExactly(head);
            var h = Ktx2.ReadHeader(head, fs.Length, file);
            maps.Add(new Map(file, h.Width, h.Height, h.Levels.Select(l => l.Length).ToArray()));
            return mapIndex[file] = maps.Count - 1;
        }
        var materialMaps = new List<int[]>();
        for (int i = 0; i < manifest.Materials.Count; i++)
        {
            string? file = manifest.MaterialFiles is { } files && i < files.Count ? files[i] : null;
            if (file is null || !File.Exists(Path.Combine(folder, file))) { materialMaps.Add([]); continue; }
            var material = L2Material.Read(File.ReadAllText(Path.Combine(folder, file)), file);
            materialMaps.Add(material.Maps().Select(m => MapOf(m.Map.File)).Where(m => m >= 0).Distinct().ToArray());
        }
        var cells = new List<Cell>();
        foreach (var entry in manifest.Cells)
        {
            var cell = L2Cell.ReadFile(Path.Combine(folder, entry.File), tag => tag is L2Collision.Tag or L2MeshBuffers.Tag);
            var tiles = new Dictionary<(int, int), (Vector3 Min, Vector3 Max)>();
            var up = new Vector3(0, 0, EyeHeight);
            if (cell.Find(L2Collision.Tag) is { } coll)
            {
                var c = L2Collision.Decode(coll);
                for (int t = 0; t < c.Triangles; t++)
                {
                    Vector3 a = c.Vertices[c.Indices[3 * t]], b = c.Vertices[c.Indices[3 * t + 1]], v = c.Vertices[c.Indices[3 * t + 2]];
                    var n = Vector3.Cross(b - a, v - a);
                    if (n.LengthSquared() < 1e-12f || Vector3.Normalize(n).Z < WalkableCos) continue;
                    var centre = (a + b + v) / 3f;
                    var key = ((int)MathF.Floor(centre.X / EyeTile), (int)MathF.Floor(centre.Y / EyeTile));
                    Vector3 lo = Vector3.Min(a, Vector3.Min(b, v)) + up, hi = Vector3.Max(a, Vector3.Max(b, v)) + up;
                    tiles[key] = tiles.TryGetValue(key, out var was) ? (Vector3.Min(was.Min, lo), Vector3.Max(was.Max, hi)) : (lo, hi);
                }
            }
            var eyes = tiles.Values.ToList();
            if (eyes.Count == 0)   // no floor of its own (its ground in the resident cell): the eye anywhere across its foot
                eyes.Add((new Vector3(entry.Bounds.Min[0], entry.Bounds.Min[1], entry.Bounds.Min[2] + EyeHeight),
                          new Vector3(entry.Bounds.Max[0], entry.Bounds.Max[1], entry.Bounds.Min[2] + EyeHeight)));
            var draws = new List<Draw>();
            if (cell.Find(L2MeshBuffers.Tag) is { } mesh && L2MeshBuffers.Decode(mesh).Lods is { Count: > 0 } lods)
                foreach (var d in lods[0].Draws)
                    draws.Add(new Draw(d.Min, d.Max, d.Material >= 0 && d.Material < materialMaps.Count ? materialMaps[d.Material] : [], d.UvDensity));
            cells.Add(new Cell(entry.Id, entry.At is { Length: >= 2 } at ? (at[0], at[1]) : null, eyes, draws));
        }
        // The detail maps are held whole once drawn: always in, at every preset that draws them.
        long whole = 0;
        foreach (var f in manifest.DetailMaps ?? [])
            if (File.Exists(Path.Combine(folder, f)))
            {
                using var fs = File.OpenRead(Path.Combine(folder, f));
                var head = new byte[Math.Min(fs.Length, 4096)];
                fs.ReadExactly(head);
                whole += Ktx2.ReadHeader(head, fs.Length, f).Levels.Sum(l => l.Length);
            }
        return Compute(cells, maps, whole);
    }

    /// <summary>The estimate as the cook prints it.</summary>
    public static string Line(Result r)
    {
        static string Mb(long b) => $"{b / 1048576.0:0.0} MB";
        return $"cook: textures held at a place (estimated by the streamer's rule, 1440 pixels high, the game camera's view): the median cell {Mb(r.Median)}, " +
               (r.Largest is { } l ? $"the largest {Mb(l.Bytes)} ({l.Id}), " : "") + $"{Mb(r.Always)} of it always in (every map to {SmallEdge} texels); on disk {Mb(r.OnDisk)}";
    }
}
