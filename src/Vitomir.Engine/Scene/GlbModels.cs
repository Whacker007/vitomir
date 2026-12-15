// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A module's glTF item as the 1.1 look draws it: lying as a thing, and in the hand of every skeleton 1.1 has the like of in.
using System.Numerics;
using System.Text.Json;
using Vitomir.Engine.Vfs;
using Vitomir.Formats;
using Vitomir.Formats.Gltf;

namespace Vitomir.Engine.Scene;

/// <summary>
/// A module's glTF item in the 1.1 look (Vitomir's own, 2.0; the modules guide's *A new model*). A module puts a
/// <c>.glb</c> under <c>3d/models/</c> and names it where 1.1 names a model:
/// <list type="bullet">
/// <item><b>As a thing</b>, a template's <c>MODEL = myblade.glb</c>: the file's meshes as one model on one bone, laid as its
/// sidecar says (<see cref="Sidecar.Ground"/>: flat, its +Y along the floor and its +Z up, as a sword lies; or upright, its
/// +Y up), centered across and resting on the floor.</item>
/// <item><b>In the hand</b>, a weapon's <c>WEAPON_MODEL = myblade</c>: where 1.1 asks for <c>myblade_&lt;skeleton&gt;.nod</c> and a
/// module has none, the glTF is put in that skeleton's hand as 1.1's own copy of a like weapon lies in it
/// (<see cref="HeldSpec"/>): its <c>socket_grip</c> where the hand holds 1.1's, at the scale 1.1's copy is drawn at for that
/// body, every vertex on the hand's bone. A skeleton 1.1 has no copy of the like weapon for holds nothing, as 1.1 would.</item>
/// </list>
/// Its material is <c>3d/materials/&lt;stem&gt;</c> (the module's texture, a <c>.tga</c> or a <c>.nam</c> naming one), as a
/// 1.1 model names its own; a second glTF material is <c>&lt;stem&gt;_1</c> and so on. glTF meters are 1.1's units by
/// <see cref="Sidecar.UnitsPerMetre"/> times <see cref="Sidecar.Scale"/>; its coordinates' v runs down the picture, 1.1's
/// up, and is turned.
/// </summary>
public static class GlbModels
{
    /// <summary>How 1.1's copy of a like weapon lies in its ground model's frame, where the item's grip goes in it.</summary>
    /// <param name="Like">The 1.1 held model whose hand it takes: <c>&lt;Like&gt;_&lt;skeleton&gt;.nod</c>.</param>
    /// <param name="Ground">1.1's thing model of that weapon (<c>swordBroad.nod</c>), the frame the grip is given in: each held copy is found in it.</param>
    /// <param name="Grip">Where the item's <c>socket_grip</c> goes in that frame.</param>
    /// <param name="Along">The item's +Y (along the blade) in that frame.</param>
    /// <param name="Up">The item's +Z (off its flat) in that frame.</param>
    public sealed record HeldSpec(string Like, string Ground, Vector3 Grip, Vector3 Along, Vector3 Up);

    /// <summary>A glTF item's sidecar, <c>3d/models/&lt;stem&gt;.json</c>: how many units a meter, how it lies, how it is held.</summary>
    /// <param name="UnitsPerMetre">1.1's units a glTF meter: 72, the levels' scale, unless it says otherwise.</param>
    /// <param name="Scale">How much larger than life it is drawn (1, as made, unless it says otherwise): the 1.1 look's
    /// weapons are a third larger than life and read at its camera's distance; a module can match them.</param>
    /// <param name="Stretch">More besides along each of its own axes (1, 1, 1 unless it says otherwise): a blade made thicker
    /// along its +Z reads edge-on at the 1.1 look's distance as 1.1's thick blades do.</param>
    public sealed record Sidecar(float UnitsPerMetre, float Scale, Vector3 Stretch, bool Flat, HeldSpec? Held)
    {
        public static readonly Sidecar Default = new(72f, 1f, Vector3.One, false, null);

        /// <summary>A point of the glTF's (meters, its own axes) in 1.1's units, scaled and stretched.</summary>
        public Vector3 Size(Vector3 p) => p * Stretch * Units;

        /// <summary>1.1's units a glTF meter, the scale with it.</summary>
        public float Units => UnitsPerMetre * Scale;

        public static Sidecar Read(byte[] json, string name)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                float units = root.TryGetProperty("unitsPerMetre", out var u) ? u.GetSingle() : 72f;
                float scale = root.TryGetProperty("scale", out var sc) ? sc.GetSingle() : 1f;
                var stretch = root.TryGetProperty("stretch", out var st) ? Vec(st) : Vector3.One;
                bool flat = root.TryGetProperty("ground", out var g) && g.GetString() == "flat";
                HeldSpec? held = null;
                if (root.TryGetProperty("held", out var h))
                    held = new HeldSpec(h.GetProperty("like").GetString()!, h.GetProperty("ground").GetString()!,
                                        Vec(h.GetProperty("grip")), Vec(h.GetProperty("along")), Vec(h.GetProperty("up")));
                return new Sidecar(units, scale, stretch, flat, held);
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                throw new InvalidDataException($"{name}: {e.Message}", e);
            }
            static Vector3 Vec(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        }
    }

    /// <summary>Returns whether a model file's bytes are a binary glTF.</summary>
    public static bool IsGlb(ReadOnlySpan<byte> data) => GltfFile.IsGlb(data);

    /// <summary>A glTF item as a thing (<c>MODEL = &lt;stem&gt;.glb</c>): one bone, laid as its sidecar says.</summary>
    public static NodModel Thing(byte[] glb, string file, GameFiles files)
    {
        string stem = Stem(file);
        var side = SidecarOf(stem, files);
        var mesh = Mesh(glb, file, socket: null);
        // Flat: as it lies (its +Y along the floor, its +Z up); upright: its +Y up.
        var turn = side.Flat ? Matrix4x4.Identity : new Matrix4x4(1, 0, 0, 0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1);
        var placed = mesh.Positions.Select(p => Vector3.Transform(side.Size(p), turn)).ToArray();
        var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue);
        foreach (var p in placed) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
        var shift = placed.Length == 0 ? Vector3.Zero : new Vector3(-(lo.X + hi.X) / 2, -(lo.Y + hi.Y) / 2, -lo.Z);
        var bone = new NodBone(Vector3.Zero, [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0], -1, -1, -1);
        return Build(stem, mesh, [bone], 0, i => placed[i] + shift, n => Vector3.TransformNormal(n / side.Stretch, turn));
    }

    /// <summary>
    /// A glTF item in the hand of skeleton <paramref name="skeleton"/> (<c>&lt;stem&gt;_&lt;skeleton&gt;</c> with no <c>.nod</c>): its
    /// sidecar's like weapon's 1.1 copy for that skeleton gives the bones, the hand and where it lies; null when there is no
    /// glTF, no held spec, or no copy for that skeleton.
    /// </summary>
    public static NodModel? Held(string stem, int skeleton, GameFiles files, Func<string, NodModel?> oneOne)
    {
        string file = stem + ".glb";
        if (!files.TryRead("3d/models/" + file, out var glb) || !IsGlb(glb)) return null;
        if (SidecarOf(stem, files).Held is not { } spec) return null;
        if (oneOne($"{spec.Like}_{skeleton}") is not { Vertices.Length: > 0 } copy || oneOne(spec.Ground) is not { Vertices.Length: > 0 } lying) return null;
        var side = SidecarOf(stem, files);
        var (scale, turn, move) = Fit(lying, copy);
        int hand = copy.Vertices[0].Bone;
        // The item's grip frame in the 1.1 thing model's frame: its +Y along, its +Z up, its +X their cross (a turn, not a mirror).
        var along = Vector3.Normalize(spec.Along);
        var up = Vector3.Normalize(spec.Up - Vector3.Dot(spec.Up, along) * along);
        var across = Vector3.Cross(along, up);
        var frame = new Matrix4x4(across.X, across.Y, across.Z, 0, along.X, along.Y, along.Z, 0, up.X, up.Y, up.Z, 0, 0, 0, 0, 1);
        var mesh = Mesh(glb, file, socket: "socket_grip");
        Vector3 Place(Vector3 p) => Vector3.Transform(spec.Grip + Vector3.TransformNormal(side.Size(p), frame), turn) * scale + move;
        return Build(stem, mesh, copy.Bones, hand, i => Place(mesh.Positions[i]),
                     n => Vector3.TransformNormal(Vector3.TransformNormal(n / side.Stretch, frame), turn));
    }

    /// <summary>The held name's stem and skeleton (<c>myblade_3</c>: <c>myblade</c>, 3), or null for a name not so made.</summary>
    public static (string Stem, int Skeleton)? HeldName(string name)
    {
        int bar = name.LastIndexOf('_');
        if (bar <= 0 || bar == name.Length - 1 || name.Contains('.')) return null;
        return int.TryParse(name.AsSpan(bar + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n)
            ? (name[..bar], n) : null;
    }

    static string Stem(string file) => file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;

    static Sidecar SidecarOf(string stem, GameFiles files) =>
        files.TryRead($"3d/models/{stem}.json", out var json) ? Sidecar.Read(json, stem + ".json") : Sidecar.Default;

    /// <summary>A glTF's triangles in one frame: the file's world, or the named socket's when it has one.</summary>
    sealed record Triangles(Vector3[] Positions, Vector3[] Normals, Vector2[] Uvs, int[] Material, List<int> Indices, int Materials);

    static Triangles Mesh(byte[] glb, string file, string? socket)
    {
        var gltf = GltfFile.Read(glb);
        var into = Matrix4x4.Identity;
        if (socket is not null && gltf.FindNode(socket) is >= 0 and var s && Matrix4x4.Invert(gltf.WorldMatrix(s), out var inverse)) into = inverse;
        List<Vector3> positions = [], normals = [];
        List<Vector2> uvs = [];
        List<int> materials = [], indices = [];
        int most = 0;
        foreach (int n in gltf.SceneOrder())
        {
            var node = gltf.Nodes[n];
            if (node.Mesh < 0 || node.Mesh >= gltf.Meshes.Count) continue;
            var world = gltf.WorldMatrix(n) * into;
            foreach (var prim in gltf.Meshes[node.Mesh].Primitives)
            {
                if (prim.Mode != 4 || prim.Attribute("POSITION") < 0) continue;
                var p = gltf.ReadVector3(prim.Attribute("POSITION"));
                var nn = prim.Attribute("NORMAL") is >= 0 and var na ? gltf.ReadVector3(na) : new Vector3[p.Length];
                var uv = prim.Attribute("TEXCOORD_0") is >= 0 and var ua ? gltf.ReadVector2(ua) : new Vector2[p.Length];
                var idx = prim.Indices >= 0 ? gltf.ReadUInts(prim.Indices) : Enumerable.Range(0, p.Length).Select(i => (uint)i).ToArray();
                int first = positions.Count, material = Math.Max(0, prim.Material);
                most = Math.Max(most, material + 1);
                for (int i = 0; i < p.Length; i++)
                {
                    positions.Add(Vector3.Transform(p[i], world));
                    var t = Vector3.TransformNormal(nn[i], world);
                    normals.Add(t == Vector3.Zero ? t : Vector3.Normalize(t));
                    uvs.Add(uv[i]);
                    materials.Add(material);
                }
                foreach (var k in idx) indices.Add(first + (int)k);
            }
        }
        if (positions.Count == 0) throw new InvalidDataException($"{file}: no triangles");
        return new Triangles([.. positions], [.. normals], [.. uvs], [.. materials], indices, Math.Max(1, most));
    }

    /// <summary>
    /// The model: a group a glTF material (its triangles' corners each a vertex of their own group, indexed from the group's
    /// first; a group past 65,535 vertices is split), every vertex wholly on <paramref name="bone"/>.
    /// </summary>
    static NodModel Build(string stem, Triangles mesh, NodBone[] bones, int bone, Func<int, Vector3> place, Func<Vector3, Vector3> turn)
    {
        var vertices = new List<NodVertex>();
        var indices = new List<ushort>();
        var groups = new List<(int, int, int, byte)>();
        for (int m = 0; m < mesh.Materials; m++)
        {
            var local = new Dictionary<int, ushort>();
            int faces = 0, start = vertices.Count;
            void Close()
            {
                if (faces > 0) groups.Add((m, faces, vertices.Count - start, (byte)bone));
                local.Clear();
                faces = 0;
                start = vertices.Count;
            }
            for (int t = 0; t + 2 < mesh.Indices.Count; t += 3)
            {
                int a = mesh.Indices[t], b = mesh.Indices[t + 1], c = mesh.Indices[t + 2];
                if (mesh.Material[a] != m) continue;
                if (vertices.Count - start > 65_532) Close();
                foreach (int v in (ReadOnlySpan<int>)[a, b, c])
                {
                    if (!local.TryGetValue(v, out var at))
                    {
                        local[v] = at = (ushort)(vertices.Count - start);
                        var n = turn(mesh.Normals[v]);
                        vertices.Add(new NodVertex(place(v), n == Vector3.Zero ? n : Vector3.Normalize(n),
                                                   new Vector2(mesh.Uvs[v].X, 1f - mesh.Uvs[v].Y), 1f, (byte)bone));
                    }
                    indices.Add(at);
                }
                faces++;
            }
            Close();
        }
        string[] names = [.. Enumerable.Range(0, mesh.Materials).Select(i => i == 0 ? stem : $"{stem}_{i}")];
        return NodModel.Made(names, bones, [.. vertices], [.. indices], groups);
    }

    /// <summary>
    /// Returns where 1.1 put its held copy: the turn, scale and move that take the weapon's thing model onto its held copy for a
    /// skeleton (the same shape, the copy at a scale of the body's and sometimes made coarser), by the points' own axes for a
    /// start and then each point to its nearest until the fit settles, among the starts the one that fits closest. Worked out
    /// once a pair.
    /// </summary>
    public static (float Scale, Matrix4x4 Turn, Vector3 Move) Fit(NodModel from, NodModel to)
    {
        lock (fits)
        {
            if (fits.TryGetValue((from, to), out var have)) return have;
            var a = from.Vertices.Select(v => v.Position).ToArray();
            var b = to.Vertices.Select(v => v.Position).ToArray();
            var ca = Mean(a); var cb = Mean(b);
            var (_, ua) = Axes(a, ca); var (_, ub) = Axes(b, cb);
            (float, Matrix4x4, Vector3, double) best = (1f, Matrix4x4.Identity, Vector3.Zero, double.MaxValue);
            foreach (var (sx, sy) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
            {
                // Each frame right-handed: the third axis the cross of the first two.
                var fa = Frame(ua[0], ua[1]);
                var fb = Frame(ub[0] * sx, ub[1] * sy);
                var turn = Matrix4x4.Transpose(fa) * fb;
                float scale = MathF.Sqrt(Spread(b, cb) / MathF.Max(Spread(a, ca), 1e-12f));
                var move = cb - Vector3.Transform(ca, turn) * scale;
                var fit = Settle(a, b, scale, turn, move);
                if (fit.Error < best.Item4) best = (fit.Scale, fit.Turn, fit.Move, fit.Error);
            }
            return fits[(from, to)] = (best.Item1, best.Item2, best.Item3);
        }
    }

    static readonly Dictionary<(NodModel, NodModel), (float, Matrix4x4, Vector3)> fits = [];

    static Matrix4x4 Frame(Vector3 x, Vector3 y)
    {
        var z = Vector3.Cross(x, y);
        return new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
    }

    static Vector3 Mean(Vector3[] p) { var s = Vector3.Zero; foreach (var v in p) s += v; return s / Math.Max(1, p.Length); }

    static float Spread(Vector3[] p, Vector3 c) { float s = 0; foreach (var v in p) s += Vector3.DistanceSquared(v, c); return s / Math.Max(1, p.Length); }

    /// <summary>Each point to its nearest in <paramref name="b"/>, the best turn, scale and move for those pairs (Horn's), again until nothing changes.</summary>
    static (float Scale, Matrix4x4 Turn, Vector3 Move, double Error) Settle(Vector3[] a, Vector3[] b, float scale, Matrix4x4 turn, Vector3 move)
    {
        var pairs = new Vector3[a.Length];
        double error = double.MaxValue;
        for (int round = 0; round < 100; round++)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++)
            {
                var p = Vector3.Transform(a[i], turn) * scale + move;
                float best = float.MaxValue;
                foreach (var q in b) { float d = Vector3.DistanceSquared(p, q); if (d < best) { best = d; pairs[i] = q; } }
                sum += best;
            }
            double now = sum / a.Length;
            if (now >= error - 1e-9) { error = Math.Min(error, now); break; }
            error = now;
            (scale, turn, move) = Horn(a, pairs);
        }
        return (scale, turn, move, error);
    }

    /// <summary>The turn, scale and move taking points <paramref name="a"/> onto their pairs <paramref name="b"/> best (Horn 1987, the unit quaternion's way).</summary>
    static (float Scale, Matrix4x4 Turn, Vector3 Move) Horn(Vector3[] a, Vector3[] b)
    {
        var ca = Mean(a); var cb = Mean(b);
        double sxx = 0, sxy = 0, sxz = 0, syx = 0, syy = 0, syz = 0, szx = 0, szy = 0, szz = 0;
        for (int i = 0; i < a.Length; i++)
        {
            var p = a[i] - ca; var q = b[i] - cb;
            sxx += p.X * q.X; sxy += p.X * q.Y; sxz += p.X * q.Z;
            syx += p.Y * q.X; syy += p.Y * q.Y; syz += p.Y * q.Z;
            szx += p.Z * q.X; szy += p.Z * q.Y; szz += p.Z * q.Z;
        }
        var n = new double[4, 4]
        {
            { sxx + syy + szz, syz - szy, szx - sxz, sxy - syx },
            { syz - szy, sxx - syy - szz, sxy + syx, szx + sxz },
            { szx - sxz, sxy + syx, -sxx + syy - szz, syz + szy },
            { sxy - syx, szx + sxz, syz + szy, -sxx - syy + szz },
        };
        var q4 = LargestEigenvector(n);
        var rotation = Quaternion.Normalize(new Quaternion((float)q4[1], (float)q4[2], (float)q4[3], (float)q4[0]));
        // System.Numerics turns a row vector by the quaternion's matrix as the rotation q·p·q⁻¹ does.
        var turn = Matrix4x4.CreateFromQuaternion(rotation);
        float scale = MathF.Sqrt(Spread(b, cb) / MathF.Max(Spread(a, ca), 1e-12f));
        var move = cb - Vector3.Transform(ca, turn) * scale;
        return (scale, turn, move);
    }

    /// <summary>The eigenvector of a symmetric 4×4's largest eigenvalue (Jacobi's rotations).</summary>
    static double[] LargestEigenvector(double[,] m)
    {
        var a = (double[,])m.Clone();
        var v = new double[4, 4];
        for (int i = 0; i < 4; i++) v[i, i] = 1;
        for (int sweep = 0; sweep < 64; sweep++)
        {
            double off = 0;
            for (int p = 0; p < 4; p++) for (int q = p + 1; q < 4; q++) off += a[p, q] * a[p, q];
            if (off < 1e-24) break;
            for (int p = 0; p < 4; p++)
                for (int q = p + 1; q < 4; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-30) continue;
                    double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    if (theta == 0) t = 1;
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int k = 0; k < 4; k++)
                    {
                        double akp = a[k, p], akq = a[k, q];
                        a[k, p] = c * akp - s * akq; a[k, q] = s * akp + c * akq;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double apk = a[p, k], aqk = a[q, k];
                        a[p, k] = c * apk - s * aqk; a[q, k] = s * apk + c * aqk;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double vkp = v[k, p], vkq = v[k, q];
                        v[k, p] = c * vkp - s * vkq; v[k, q] = s * vkp + c * vkq;
                    }
                }
        }
        int best = 0;
        for (int i = 1; i < 4; i++) if (a[i, i] > a[best, best]) best = i;
        return [v[0, best], v[1, best], v[2, best], v[3, best]];
    }

    /// <summary>The points' axes about their middle, longest first (the covariance's eigenvectors, Jacobi's way).</summary>
    static (float[] Lengths, Vector3[] Axes) Axes(Vector3[] p, Vector3 c)
    {
        var m = new double[3, 3];
        foreach (var v in p)
        {
            var d = v - c;
            m[0, 0] += d.X * d.X; m[0, 1] += d.X * d.Y; m[0, 2] += d.X * d.Z;
            m[1, 1] += d.Y * d.Y; m[1, 2] += d.Y * d.Z; m[2, 2] += d.Z * d.Z;
        }
        m[1, 0] = m[0, 1]; m[2, 0] = m[0, 2]; m[2, 1] = m[1, 2];
        var vec = new double[3, 3];
        for (int i = 0; i < 3; i++) vec[i, i] = 1;
        for (int sweep = 0; sweep < 64; sweep++)
        {
            double off = m[0, 1] * m[0, 1] + m[0, 2] * m[0, 2] + m[1, 2] * m[1, 2];
            if (off < 1e-24) break;
            for (int pp = 0; pp < 3; pp++)
                for (int q = pp + 1; q < 3; q++)
                {
                    if (Math.Abs(m[pp, q]) < 1e-30) continue;
                    double theta = (m[q, q] - m[pp, pp]) / (2 * m[pp, q]);
                    double t = theta == 0 ? 1 : Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    double cc = 1 / Math.Sqrt(t * t + 1), s = t * cc;
                    for (int k = 0; k < 3; k++) { double a1 = m[k, pp], a2 = m[k, q]; m[k, pp] = cc * a1 - s * a2; m[k, q] = s * a1 + cc * a2; }
                    for (int k = 0; k < 3; k++) { double a1 = m[pp, k], a2 = m[q, k]; m[pp, k] = cc * a1 - s * a2; m[q, k] = s * a1 + cc * a2; }
                    for (int k = 0; k < 3; k++) { double a1 = vec[k, pp], a2 = vec[k, q]; vec[k, pp] = cc * a1 - s * a2; vec[k, q] = s * a1 + cc * a2; }
                }
        }
        var order = new[] { 0, 1, 2 }.OrderByDescending(i => m[i, i]).ToArray();
        return ([.. order.Select(i => (float)m[i, i])],
                [.. order.Select(i => Vector3.Normalize(new Vector3((float)vec[0, i], (float)vec[1, i], (float)vec[2, i])))]);
    }
}
