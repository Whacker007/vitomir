// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own (a request of the levels'): a part of a glTF scene that moves, a node whose <c>extras.motion</c> is one of
/// <see cref="L2Mover.Motions"/>, read by <see cref="GltfMovers"/>. Its axis and pivot in the engine's frame (meters, Z up), its
/// range and states, its clips, and its parts (<see cref="GltfScene.MoverParts"/>, by index).
/// </summary>
internal sealed class GltfMover
{
    public string Name = "";
    public string Motion = "";
    public Vector3 Axis = Vector3.UnitZ;
    public Vector3 Pivot;
    public float Range;
    public List<L2MoverClip> Clips { get; } = [];
    public List<string> States { get; } = [];
    /// <summary>The state its rest pose is (the scene's own transforms).</summary>
    public string Rest = "";
    /// <summary>Its parts: indices into <see cref="GltfScene.MoverParts"/>.</summary>
    public List<int> Parts { get; } = [];
    /// <summary>The settings its node's extras give (<c>walkOpen</c>, <c>closesAfter</c>), null where they don't.</summary>
    public bool? WalkOpen;
    public float? ClosesAfter;
    /// <summary>
    /// What its node's extras say of its states when it has no clips of its own (a rigid part the levels place, turned or slid by its
    /// extras): its two states' names (<c>states</c>), the one it is placed in (<c>state</c>), how long a move takes (<c>seconds</c>),
    /// and the move back when it takes another time (<c>secondsBack</c>).
    /// </summary>
    public List<string> Named { get; } = [];
    public string? Placed;
    public float? Seconds, SecondsBack;
    /// <summary>Its axis in its node's own frame (the extras' <c>axis</c>), for a clip made from its extras.</summary>
    public Vector3 LocalAxis = Vector3.UnitY;
    /// <summary>Each clip's seconds as its extras give them (the level assets' <c>clips</c>), for a clip made from its extras.</summary>
    public Dictionary<string, float> ClipSeconds { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Its node's rest world, glTF's frame, meters (a placed asset's clips are counted from it).</summary>
    public Matrix4x4 RestWorld = Matrix4x4.Identity;
    /// <summary>Whether its clip was made from its extras, not read from the file.</summary>
    public bool Made;
    /// <summary>The mover it is inside (a wicket in a leaf), which carries it; null for none.</summary>
    public string? CarriedBy;
    /// <summary>A mover the file's clips move with it (one animation moving both: a pair of leaves, the well's drum, rope and bucket); null for none.</summary>
    public string? Linked;
    /// <summary>For a prop on a skin (<c>skin</c> its motion): the skin's name, which a layout may name it by as well as its node's.</summary>
    public string? Skin;
    /// <summary>A swinging part's length and its swing's time there and back (its extras' <c>length_m</c>, <c>period_s</c>); null where they don't say.</summary>
    public float? Length, Period;
    /// <summary>Where hands take hold of it (a node under it that is the level assets' <c>socket_hold</c>) and the way the holder faces, the engine's frame; null for none.</summary>
    public Vector3? Hold, HoldFacing;
}

/// <summary>One part of a <see cref="GltfMover"/>: a node its clips move, and its poses by clip (<see cref="L2MoverPart.Poses"/>).</summary>
internal sealed class GltfMoverPart
{
    public int Mover;
    public string Node = "";
    public List<float[]> Poses { get; } = [];
}

/// <summary>
/// Vitomir's own: the movers of a glTF scene (a request of the levels'). <see cref="Plan"/> finds them before the scene is walked: each
/// node whose <c>extras.motion</c> names a motion is a mover, and each node under it that the scene's animations move (or the mover's
/// own node) is a part; every mesh under the mover belongs to its nearest such part (<see cref="PartOf"/>). <see cref="Sample"/> then
/// samples each clip (an animation on the mover's nodes, named <c>node.clip</c> in a level, or <c>clip</c> in an asset's own file) at
/// <see cref="L2Mover.Rate"/> poses a second into each part's poses: its change from rest, in the engine's frame and meters.
/// </summary>
internal sealed class GltfMovers
{
    readonly JsonElement root;
    readonly int[] parent;
    readonly Matrix4x4[] restLocal;
    readonly (Vector3 T, Quaternion R, Vector3 S)[] restTrs;
    readonly int[] partOf;
    readonly List<(int Node, GltfMover Mover)> movers = [];
    readonly List<int> partNodes = [];
    // A prop on a skin (ours): each skinned mesh's node that is a mover, its skin's joints by slot and the part each is (−1 for a
    // joint that never moves), and what carries a vertex from where the file draws it to a joint's frame (glTF's, meters).
    readonly Dictionary<int, (int[] Joints, int[] Parts)> skins = [];
    readonly Dictionary<int, Matrix4x4> partFrom = [];

    /// <summary>
    /// For a prop on a skin (the mesh's node <paramref name="node"/>), each of its skin's joints' mover part (1 and up, as
    /// <see cref="PartOf"/>; 0 for a joint that doesn't move), by the joint's slot in the skin; null for any other node.
    /// </summary>
    public int[]? SkinPartsOf(int node) => skins.TryGetValue(node, out var s) ? [.. s.Parts.Select(p => p + 1)] : null;

    /// <summary>The mover part a mesh on node <paramref name="node"/> belongs to (1 and up, as <see cref="L2MeshDraw.Mover"/>), or 0.</summary>
    public int PartOf(int node) => node >= 0 && node < partOf.Length && partOf[node] >= 0 ? partOf[node] + 1 : 0;
    public bool Any => movers.Count > 0;

    GltfMovers(JsonElement root, int count)
    {
        this.root = root;
        parent = new int[count]; Array.Fill(parent, -1);
        restLocal = new Matrix4x4[count];
        restTrs = new (Vector3, Quaternion, Vector3)[count];
        partOf = new int[count]; Array.Fill(partOf, -1);
    }

    /// <summary>
    /// A node's extras that say how it moves: its <c>extras</c> when they name a <c>motion</c>, else its <c>extras.vitomir</c> when those
    /// do (the level assets keep theirs there); null for a node that doesn't move.
    /// </summary>
    static JsonElement? MotionExtras(JsonElement node)
    {
        if (!node.TryGetProperty("extras", out var x) || x.ValueKind != JsonValueKind.Object) return null;
        if (x.TryGetProperty("motion", out _)) return x;
        if (x.TryGetProperty("vitomir", out var v) && v.ValueKind == JsonValueKind.Object && v.TryGetProperty("motion", out _)) return v;
        return null;
    }

    /// <summary>A range in the extras: a number, or the span between two (<c>[0, 90]</c>); null when the key isn't there.</summary>
    /// <summary>Whether a node is a hold for the hands: named <c>socket_hold</c>, or its extras (or their <c>vitomir</c>) saying <c>socket: hold</c>.</summary>
    static bool IsHold(JsonElement node)
    {
        if (node.TryGetProperty("name", out var n) && n.GetString() is { } name && name.StartsWith("socket_hold", StringComparison.OrdinalIgnoreCase)) return true;
        if (!node.TryGetProperty("extras", out var x) || x.ValueKind != JsonValueKind.Object) return false;
        static bool Says(JsonElement o) => o.TryGetProperty("socket", out var s) && s.ValueKind == JsonValueKind.String && string.Equals(s.GetString(), "hold", StringComparison.OrdinalIgnoreCase);
        return Says(x) || (x.TryGetProperty("vitomir", out var v) && v.ValueKind == JsonValueKind.Object && Says(v));
    }

    static float? Positive(JsonElement x, string key) =>
        x.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.GetSingle() > 0f ? v.GetSingle() : null;

    static float? Span(JsonElement x, string key)
    {
        if (!x.TryGetProperty(key, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number) return v.GetSingle();
        if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() == 2 && v[0].ValueKind == JsonValueKind.Number && v[1].ValueKind == JsonValueKind.Number)
            return MathF.Abs(v[1].GetSingle() - v[0].GetSingle());
        return null;
    }

    /// <summary>The movers of <paramref name="root"/>'s nodes, with what is odd added to <paramref name="warnings"/>; null when it has none.</summary>
    public static GltfMovers? Plan(JsonElement root, List<string> warnings, Func<int, float[]>? floats = null)
    {
        if (!root.TryGetProperty("nodes", out var nodes)) return null;
        int count = nodes.GetArrayLength();
        var roots = new List<int>();
        for (int i = 0; i < count; i++)
            if (MotionExtras(nodes[i]) is { } x && x.GetProperty("motion").ValueKind == JsonValueKind.String) roots.Add(i);
        var skinned = SkinnedProps(root, nodes, count, roots, floats, warnings);
        if (roots.Count == 0 && skinned.Count == 0) return null;
        var plan = new GltfMovers(root, count);
        for (int i = 0; i < count; i++)
        {
            var node = nodes[i];
            if (node.TryGetProperty("children", out var c)) foreach (var k in c.EnumerateArray()) if (k.GetInt32() < count) plan.parent[k.GetInt32()] = i;
            plan.restLocal[i] = GltfReaderLocal(node);
            Matrix4x4.Decompose(plan.restLocal[i], out var s, out var r, out var t);
            plan.restTrs[i] = (t, r, s);
        }
        var animated = new HashSet<int>();
        if (root.TryGetProperty("animations", out var anims))
            foreach (var a in anims.EnumerateArray())
                if (a.TryGetProperty("channels", out var chs))
                    foreach (var ch in chs.EnumerateArray())
                        if (ch.GetProperty("target").TryGetProperty("node", out var tn) && ch.GetProperty("target").GetProperty("path").GetString() is "translation" or "rotation" or "scale")
                            animated.Add(tn.GetInt32());
        var isRoot = new HashSet<int>(roots);
        foreach (int r in roots)
        {
            var x = MotionExtras(nodes[r])!.Value;
            string motion = x.GetProperty("motion").GetString()!.Trim().ToLowerInvariant();
            string name = nodes[r].TryGetProperty("name", out var nm) ? nm.GetString() ?? $"node{r}" : $"node{r}";
            // The level assets' pendulum (their `sway`, kind pendulum or swing, with its length and time): a part that swings from where
            // it hangs, whatever its motion says (their `turn` with its authored sway clip).
            var sway = x.TryGetProperty("sway", out var sw) && sw.ValueKind == JsonValueKind.Object ? sw : (JsonElement?)null;
            if (sway is { } pendulum && pendulum.TryGetProperty("kind", out var sk) && sk.ValueKind == JsonValueKind.String && sk.GetString() is "pendulum" or "swing")
                motion = "swing";
            // The level assets' `scale` (the bellows' leather, a pyx's cord paying out: a node stretched as its clips key it, its
            // extras' rule only for a hand driving its partner) is moved only by its clips, as a `clip` part is.
            if (motion == "scale") motion = "clip";
            if (!L2Mover.Motions.Contains(motion))
            {
                warnings.Add($"mover {name}: motion '{motion}' is not one of {string.Join(", ", L2Mover.Motions)}; drawn fixed");
                continue;
            }
            string? carrier = null;
            for (int up = plan.parent[r]; up >= 0; up = plan.parent[up])
                if (isRoot.Contains(up)) { carrier = nodes[up].TryGetProperty("name", out var cn) ? cn.GetString() ?? $"node{up}" : $"node{up}"; break; }
            var mover = new GltfMover { Name = name, Motion = motion, CarriedBy = carrier };
            mover.Length = Positive(x, "length_m") ?? (sway is { } sl ? Positive(sl, "length_m") : null);
            mover.Period = Positive(x, "period_s") ?? (sway is { } sp ? Positive(sp, "period_s") : null);
            mover.Range = Span(x, "open_deg") ?? Span(x, "range_deg") ?? Span(x, "travel_m") ?? Span(x, "range_m") ?? 0f;
            // A swing's range is how far it may go from straight down (its extras' `most_deg`); the level assets' `range_deg` is
            // their authored sway clip's, not a knock's, so it is left (the platform's most then holds).
            if (motion == "swing") mover.Range = Positive(x, "most_deg") ?? 0f;
            // The level assets' `turn`: which way a turn goes about its axis (positive by the right hand's rule; negative the other way).
            if (x.TryGetProperty("turn", out var tw) && tw.ValueKind == JsonValueKind.String && tw.GetString() == "negative") mover.Range = -MathF.Abs(mover.Range);
            if (x.TryGetProperty("clips", out var cs) && cs.ValueKind == JsonValueKind.Object)
                foreach (var c in cs.EnumerateObject()) if (c.Value.ValueKind == JsonValueKind.Number && c.Value.GetSingle() > 0f) mover.ClipSeconds[c.Name] = c.Value.GetSingle();
            if (x.TryGetProperty("walkOpen", out var wo) && wo.ValueKind is JsonValueKind.True or JsonValueKind.False) mover.WalkOpen = wo.GetBoolean();
            if (x.TryGetProperty("closesAfter", out var ca) && ca.ValueKind == JsonValueKind.Number && ca.GetSingle() >= 0f) mover.ClosesAfter = ca.GetSingle();
            if (x.TryGetProperty("states", out var st) && st.ValueKind == JsonValueKind.Array)
                foreach (var e1 in st.EnumerateArray()) if (e1.ValueKind == JsonValueKind.String && e1.GetString() is { Length: > 0 } sn) mover.Named.Add(sn.Trim());
            if (x.TryGetProperty("state", out var ps) && ps.ValueKind == JsonValueKind.String) mover.Placed = ps.GetString()?.Trim();
            if (x.TryGetProperty("seconds", out var sc) && sc.ValueKind == JsonValueKind.Number && sc.GetSingle() > 0f) mover.Seconds = sc.GetSingle();
            if (x.TryGetProperty("secondsBack", out var sb) && sb.ValueKind == JsonValueKind.Number && sb.GetSingle() > 0f) mover.SecondsBack = sb.GetSingle();
            // (A cart's axis is the way it goes when pulled: the level assets' vehicles face +Z.)
            var localAxis = x.TryGetProperty("axis", out var ax) && ax.ValueKind == JsonValueKind.Array && ax.GetArrayLength() == 3
                ? new Vector3(ax[0].GetSingle(), ax[1].GetSingle(), ax[2].GetSingle()) : motion == "pull" ? Vector3.UnitZ : Vector3.UnitY;
            mover.LocalAxis = localAxis.LengthSquared() > 1e-12f ? Vector3.Normalize(localAxis) : Vector3.UnitY;
            var world = plan.RestWorld(r);
            mover.RestWorld = world;
            var e = GltfReader.ToEngine(1f);
            mover.Pivot = Vector3.Transform(Vector3.Zero, world * e);
            var axis = Vector3.TransformNormal(localAxis, world * e);
            mover.Axis = axis.LengthSquared() > 1e-12f ? Vector3.Normalize(axis) : Vector3.UnitZ;
            plan.movers.Add((r, mover));
        }
        // A hold for the hands (the level assets' `socket_hold`, its extras' `socket: hold`): the nearest mover over it is held there.
        for (int i = 0; i < count; i++)
        {
            if (!IsHold(nodes[i])) continue;
            for (int up = plan.parent[i]; up >= 0; up = plan.parent[up])
            {
                if (!isRoot.Contains(up)) continue;
                var held = plan.movers.FirstOrDefault(m => m.Node == up).Mover;
                if (held is null || held.Hold is not null) break;
                var e = GltfReader.ToEngine(1f);
                var at = plan.RestWorld(i) * e;
                held.Hold = Vector3.Transform(Vector3.Zero, at);
                var facing = Vector3.TransformNormal(Vector3.UnitZ, at);
                facing.Z = 0f;
                held.HoldFacing = facing.LengthSquared() > 1e-8f ? Vector3.Normalize(facing) : null;
                break;
            }
        }
        // Each node under a mover belongs to its nearest part: itself when it is animated or the mover's own node, else its parent's.
        foreach (var (r, mover) in plan.movers)
        {
            void Assign(int node, int part)
            {
                if (node != r && isRoot.Contains(node)) return;       // a mover of its own
                if (node == r || animated.Contains(node))
                {
                    part = plan.partNodes.Count;
                    plan.partNodes.Add(node);
                    mover.Parts.Add(part);
                }
                plan.partOf[node] = part;
                if (nodes[node].TryGetProperty("children", out var c)) foreach (var k in c.EnumerateArray()) Assign(k.GetInt32(), part);
            }
            Assign(r, -1);
        }
        // The props on skins (ours; the levels' parts that move, stage 7): each joint the file's clips move is a part, with the nodes
        // under it; a vertex is drawn by its joint, carried from where the file draws it (the mesh's node at rest) by the joint's bind.
        var toEngine = GltfReader.ToEngine(1f);
        foreach (var (node, joints, ibm) in skinned)
        {
            bool inMover = false;
            for (int up = node; up >= 0 && !inMover; up = plan.parent[up]) inMover = isRoot.Contains(up);
            string name = nodes[node].TryGetProperty("name", out var nm) ? nm.GetString() ?? $"node{node}" : $"node{node}";
            if (inMover) { warnings.Add($"skin {name}: under a mover; drawn as that mover's"); continue; }
            var skin = root.GetProperty("skins")[nodes[node].GetProperty("skin").GetInt32()];
            var world = plan.RestWorld(node);
            Matrix4x4.Invert(world, out var worldInv);
            var mover = new GltfMover
            {
                Name = name, Motion = "skin", RestWorld = world, Pivot = Vector3.Transform(Vector3.Zero, world * toEngine),
                Skin = skin.TryGetProperty("name", out var sn) ? sn.GetString() : null,
            };
            var parts = new int[joints.Length];
            Array.Fill(parts, -1);
            for (int k = 0; k < joints.Length; k++)
            {
                int j = joints[k];
                if (j < 0 || j >= count || !animated.Contains(j) || plan.partOf[j] >= 0) continue;
                int part = plan.partNodes.Count;
                plan.partNodes.Add(j);
                mover.Parts.Add(part);
                parts[k] = part;
                plan.partFrom[part] = worldInv * ibm[k];
                void Under(int n)
                {
                    plan.partOf[n] = part;
                    if (nodes[n].TryGetProperty("children", out var c)) foreach (var ch in c.EnumerateArray()) if (!isRoot.Contains(ch.GetInt32())) Under(ch.GetInt32());
                }
                Under(j);
            }
            if (mover.Parts.Count == 0) continue;
            plan.skins[node] = (joints, parts);
            plan.movers.Add((node, mover));
        }
        return plan.movers.Count > 0 ? plan : null;
    }

    /// <summary>
    /// The props on skins in the file (ours): each node with a mesh and a skin some of whose joints the file's animations move, its
    /// joints and their inverse binds; a skin whose vertices are shared between joints (a weight under 0.99: the bellows' leather
    /// between its boards) is left drawn as the file binds it, and said, until skins blend; a skin is only read with
    /// <paramref name="floats"/>.
    /// </summary>
    static List<(int Node, int[] Joints, Matrix4x4[] Binds)> SkinnedProps(JsonElement root, JsonElement nodes, int count, List<int> roots,
                                                                          Func<int, float[]>? floats, List<string> warnings)
    {
        var found = new List<(int, int[], Matrix4x4[])>();
        if (floats is null || !root.TryGetProperty("skins", out var skins) || !root.TryGetProperty("animations", out var anims)) return found;
        var animated = new HashSet<int>();
        foreach (var a in anims.EnumerateArray())
            if (a.TryGetProperty("channels", out var chs))
                foreach (var ch in chs.EnumerateArray())
                    if (ch.GetProperty("target").TryGetProperty("node", out var tn)) animated.Add(tn.GetInt32());
        for (int i = 0; i < count; i++)
        {
            var node = nodes[i];
            if (!node.TryGetProperty("mesh", out var mi) || !node.TryGetProperty("skin", out var si) || si.GetInt32() >= skins.GetArrayLength()) continue;
            var skin = skins[si.GetInt32()];
            if (!skin.TryGetProperty("joints", out var js)) continue;
            int[] joints = [.. js.EnumerateArray().Select(j => j.GetInt32())];
            if (!joints.Any(animated.Contains)) continue;
            string name = node.TryGetProperty("name", out var nm) ? nm.GetString() ?? $"node{i}" : $"node{i}";
            int blended = 0, total = 0;
            foreach (var prim in root.GetProperty("meshes")[mi.GetInt32()].GetProperty("primitives").EnumerateArray())
            {
                var attrs = prim.GetProperty("attributes");
                if (!attrs.TryGetProperty("JOINTS_0", out _) || !attrs.TryGetProperty("WEIGHTS_0", out var wa)) { blended = -1; break; }
                var w = floats(wa.GetInt32());
                for (int v = 0; v + 4 <= w.Length; v += 4)
                {
                    total++;
                    if (MathF.Max(MathF.Max(w[v], w[v + 1]), MathF.Max(w[v + 2], w[v + 3])) < 0.99f) blended++;
                }
            }
            if (blended != 0)
            {
                warnings.Add(blended < 0 ? $"skin {name}: its mesh has no joints and weights; drawn as the file binds it"
                                         : $"skin {name}: {blended} of {total} vertices shared between joints; drawn as the file binds it until skins blend");
                continue;
            }
            var binds = new Matrix4x4[joints.Length];
            Array.Fill(binds, Matrix4x4.Identity);
            if (skin.TryGetProperty("inverseBindMatrices", out var ib))
            {
                var f = floats(ib.GetInt32());
                // glTF's column-major column-vector matrix is, element for element, System.Numerics' row-vector one.
                for (int k = 0; k < joints.Length && (k + 1) * 16 <= f.Length; k++)
                    binds[k] = new Matrix4x4(f[k * 16], f[k * 16 + 1], f[k * 16 + 2], f[k * 16 + 3], f[k * 16 + 4], f[k * 16 + 5], f[k * 16 + 6], f[k * 16 + 7],
                                             f[k * 16 + 8], f[k * 16 + 9], f[k * 16 + 10], f[k * 16 + 11], f[k * 16 + 12], f[k * 16 + 13], f[k * 16 + 14], f[k * 16 + 15]);
            }
            found.Add((i, joints, binds));
        }
        return found;
    }

    /// <summary>
    /// The movers, their parts and their clips' poses into <paramref name="scene"/>; <paramref name="floats"/> reads an accessor.
    /// A clip's states are the level assets' names for it (<see cref="L2Mover.Known"/>), else <c>rest</c> to the clip's own name.
    /// </summary>
    public void Sample(GltfScene scene, Func<int, float[]> floats, List<string> warnings)
    {
        int firstPart = scene.MoverParts.Count, firstMover = scene.Movers.Count;
        foreach (int node in partNodes)
            scene.MoverParts.Add(new GltfMoverPart
            {
                Node = root.GetProperty("nodes")[node].TryGetProperty("name", out var nm) ? nm.GetString() ?? $"node{node}" : $"node{node}",
            });
        for (int mi = 0; mi < movers.Count; mi++)
        {
            scene.Movers.Add(movers[mi].Mover);
            foreach (int p in movers[mi].Mover.Parts) scene.MoverParts[firstPart + p].Mover = firstMover + mi;
        }
        var anims = root.TryGetProperty("animations", out var a) ? a : default;
        var e = GltfReader.ToEngine(1f);
        Matrix4x4.Invert(e, out var eInv);
        var moverNodes = movers.Select(m => m.Node).ToHashSet();
        var drives = new Dictionary<int, List<GltfMover>>();   // each animation and the movers it gave a clip
        foreach (var (moverNode, mover) in movers)
        {
            // Its own nodes: its node and everything under it but another mover's (a wicket in a leaf has clips of its own).
            var subtree = new HashSet<int>();
            void Collect(int n)
            {
                if (n != moverNode && moverNodes.Contains(n)) return;
                subtree.Add(n);
                if (root.GetProperty("nodes")[n].TryGetProperty("children", out var c)) foreach (var k in c.EnumerateArray()) Collect(k.GetInt32());
            }
            // A prop on a skin's own nodes are its moving joints and what is under them.
            if (skins.ContainsKey(moverNode)) foreach (int p in mover.Parts) Collect(partNodes[p]);
            else Collect(moverNode);
            var sampledOf = new Dictionary<L2MoverClip, List<float[]>>();   // each state-of-its-own clip's poses, for its way back
            if (anims.ValueKind == JsonValueKind.Array)
                for (int ai = 0; ai < anims.GetArrayLength(); ai++)
                {
                    var anim = anims[ai];
                    string animName = anim.TryGetProperty("name", out var an) ? an.GetString() ?? $"clip{ai}" : $"clip{ai}";
                    string clipName = animName;
                    int dot = animName.LastIndexOf('.');
                    if (dot > 0)
                    {
                        if (!string.Equals(animName[..dot], mover.Name, StringComparison.OrdinalIgnoreCase)) continue;
                        clipName = animName[(dot + 1)..];
                    }
                    var channels = Channels(anim, floats).Where(c => subtree.Contains(c.Node)).ToList();
                    if (channels.Count == 0) continue;
                    if (mover.Clips.Any(c => string.Equals(c.Name, clipName, StringComparison.OrdinalIgnoreCase)))
                    {
                        warnings.Add($"mover {mover.Name}: a second clip '{clipName}'; left out");
                        continue;
                    }
                    float seconds = channels.Max(c => c.Times.Length > 0 ? c.Times[^1] : 0f);
                    int samples = Math.Max(2, (int)MathF.Ceiling(seconds * L2Mover.Rate) + 1);
                    var sampled = new List<float[]>(mover.Parts.Count);
                    foreach (int p in mover.Parts)
                    {
                        int partNode = partNodes[p];
                        // A joint's vertices from where the file draws them (its bind); any other part's from where it rests.
                        if (!partFrom.TryGetValue(p, out var restInv)) Matrix4x4.Invert(RestWorld(partNode), out restInv);
                        var poses = new List<float>(samples * 12);
                        for (int i = 0; i < samples; i++)
                        {
                            float t = MathF.Min(i / (float)L2Mover.Rate, seconds);
                            var now = WorldAt(partNode, channels, t);
                            L2MoverPart.Write(eInv * restInv * now * e, poses);
                        }
                        sampled.Add([.. poses]);
                    }
                    // A clip that ends where it began goes from its rest back to it: by its name (a bell's `ring`), or, for a name that
                    // isn't a pair's, by its poses (a sheave's whole `turn`, a steelyard's `tip_load` and back): each part from its rest
                    // and back to it.
                    var known = L2Mover.Known(clipName);
                    bool round = L2Mover.Round(clipName) || (known is null && EndsWhereItBegan(sampled));
                    var (from, to) = round ? ("rest", "rest") : known ?? ("rest", clipName.ToLowerInvariant());
                    // A second clip between the same states (a pair's `open` and its left leaf's `open_l`): the first is kept.
                    if (!round && mover.Clips.Any(c => string.Equals(c.From, from, StringComparison.OrdinalIgnoreCase) && string.Equals(c.To, to, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    var made = new L2MoverClip { Name = clipName, From = from, To = to, Seconds = seconds, OneWay = L2Mover.OneWay(clipName) ? true : null };
                    mover.Clips.Add(made);
                    if (!round && known is null) sampledOf[made] = sampled;
                    if (!drives.TryGetValue(ai, out var driven)) drives[ai] = driven = [];
                    driven.Add(mover);
                    for (int k = 0; k < mover.Parts.Count; k++) scene.MoverParts[firstPart + mover.Parts[k]].Poses.Add(sampled[k]);
                }
            // A clip of a name that isn't a pair's which begins where another such clip ends and ends at rest is that one's way
            // back (an eagle lectern's `back` after its half `turn`): from that clip's state to rest, not a state of its own.
            foreach (var (back, poses) in sampledOf)
            {
                if (!EndsAtRest(poses) || EndsAtRest(poses, first: true)) continue;
                foreach (var (there, other) in sampledOf)
                    if (there != back && Same(other, poses)) { (back.From, back.To) = (there.To, "rest"); break; }
            }
            // Its states: every clip's ends, in the order met; its rest the state whose pose a clip's end leaves it at rest.
            foreach (var c in mover.Clips)
            {
                if (!mover.States.Contains(c.From, StringComparer.OrdinalIgnoreCase)) mover.States.Add(c.From);
                if (!mover.States.Contains(c.To, StringComparer.OrdinalIgnoreCase)) mover.States.Add(c.To);
            }
            if (mover.Clips.Count == 0 && mover.Motion is "pull" or "swing")
            {
                // A cart and a swinging part need no clip of their own: the game places the one and swings the other. Held, or swinging.
                mover.States.Add("rest"); mover.States.Add(mover.Motion == "pull" ? "held" : "swinging");
            }
            else if (mover.Clips.Count == 0 && !MadeFromExtras(moverNode, mover, scene, firstPart, eInv, e))
                warnings.Add($"mover {mover.Name}: no clips on its nodes and no range in its extras; drawn where it rests");
            if (mover.States.Count > L2Mover.MaxStates) warnings.Add($"mover {mover.Name}: more than {L2Mover.MaxStates} states");
            mover.Rest = RestState(mover, scene, firstPart);
        }
        // Movers one animation moves together are linked: each to the first of them (working one works them all).
        foreach (var group in drives.Values)
            for (int k = 1; k < group.Count; k++) group[k].Linked ??= group[0].Name;
        // The movers' parts as the scene's (the plan's own indices are this file's).
        foreach (var (_, mover) in movers)
            for (int k = 0; k < mover.Parts.Count; k++) mover.Parts[k] += firstPart;
    }

    /// <summary>Degrees a second a part turned by its extras turns, and meters a second one slid so slides, when its extras give no <c>seconds</c>.</summary>
    public const float TurnDegreesPerSecond = 75f, SlideMetresPerSecond = 0.5f;

    /// <summary>
    /// A clip made from a rigid part's extras, when the file has none for it (Vitomir's own; the levels' placed parts): a <c>turn</c> by
    /// its range in degrees about its node's own axis through its origin, or a <c>slide</c> by its range in meters along it, between
    /// its two states (the extras' <c>states</c>, else shut and open for a turn or a level slide, down and up for one that rises), in
    /// the extras' <c>seconds</c> or at <see cref="TurnDegreesPerSecond"/> or <see cref="SlideMetresPerSecond"/>. Placed in the second
    /// state (the extras' <c>state</c>), the part's poses are counted from there. With <c>secondsBack</c> other than the way there's
    /// time, a second clip takes it back in that time (a portcullis raised in 24 s drops in 4); else the way back is the first played
    /// backward. False when there is nothing to make it from.
    /// </summary>
    bool MadeFromExtras(int node, GltfMover mover, GltfScene scene, int firstPart, Matrix4x4 eInv, Matrix4x4 e)
    {
        if (mover.Range == 0f || mover.Motion is not ("turn" or "slide") || mover.Parts.Count == 0) return false;
        bool rises = mover.Motion == "slide" && MathF.Abs(mover.Axis.Z) > 0.7f;
        var (from, to, clipName) = mover.Named.Count >= 2 ? (mover.Named[0], mover.Named[1], "") : rises ? ("down", "up", "raise") : ("shut", "open", "open");
        if (clipName.Length == 0) clipName = Same(from, "shut") && Same(to, "open") ? "open" : Same(from, "down") && Same(to, "up") ? "raise" : to;
        float seconds = mover.Seconds ?? (mover.ClipSeconds.TryGetValue(clipName, out var given) ? given
                        : mover.Motion == "turn" ? MathF.Abs(mover.Range) / TurnDegreesPerSecond : MathF.Abs(mover.Range) / SlideMetresPerSecond);
        seconds = MathF.Max(seconds, 0.2f);
        bool placedAway = mover.Placed is { } pl && Same(pl, to);
        mover.Clips.Add(new L2MoverClip { Name = clipName, From = from, To = to, Seconds = seconds });
        var parentWorld = parent[node] >= 0 ? RestWorld(parent[node]) : Matrix4x4.Identity;
        var rest = RestWorld(node);
        Matrix4x4.Invert(rest, out var restInv);
        // The node's own change at a share of the move: about or along its own axis, from where it is placed.
        Matrix4x4 Move(float share) => mover.Motion == "turn"
            ? Matrix4x4.CreateFromAxisAngle(mover.LocalAxis, mover.Range * share * MathF.PI / 180f)
            : Matrix4x4.CreateTranslation(mover.LocalAxis * mover.Range * share);
        // A clip's poses, a part's at each sample: from the first state to the second, or from the second back.
        float[] Poses(float length, bool back)
        {
            int samples = Math.Max(2, (int)MathF.Ceiling(length * L2Mover.Rate) + 1);
            var poses = new List<float>(samples * 12);
            for (int i = 0; i < samples; i++)
            {
                float share = MathF.Min(i / (float)L2Mover.Rate, length) / length;
                if (back) share = 1f - share;
                var now = Move(placedAway ? share - 1f : share) * restLocal[node] * parentWorld;
                L2MoverPart.Write(eInv * restInv * now * e, poses);
            }
            return [.. poses];
        }
        scene.MoverParts[firstPart + mover.Parts[0]].Poses.Add(Poses(seconds, back: false));
        if (mover.SecondsBack is { } backSeconds && MathF.Abs(MathF.Max(backSeconds, 0.2f) - seconds) > 1e-3f)
        {
            backSeconds = MathF.Max(backSeconds, 0.2f);
            string backName = clipName == "open" ? "close" : clipName == "raise" ? "lower" : from;
            mover.Clips.Add(new L2MoverClip { Name = backName, From = to, To = from, Seconds = backSeconds });
            scene.MoverParts[firstPart + mover.Parts[0]].Poses.Add(Poses(backSeconds, back: true));
        }
        mover.States.Clear();
        mover.States.Add(from); mover.States.Add(to);
        mover.Made = true;
        return true;
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The state a mover rests in: a clip's end whose every part's pose is the identity there (its start first, then its end).</summary>
    static string RestState(GltfMover mover, GltfScene scene, int firstPart)
    {
        for (int ci = 0; ci < mover.Clips.Count; ci++)
        {
            bool AtRest(int index) => mover.Parts.All(p =>
            {
                var part = scene.MoverParts[firstPart + p];
                if (ci >= part.Poses.Count) return true;
                int n = part.Poses[ci].Length / 12;
                return Identity(part.Poses[ci], index < 0 ? n - 1 : index);
            });
            if (AtRest(0)) return mover.Clips[ci].From;   // its start first: a drum turned whole turns is at rest at both ends
            if (AtRest(-1)) return mover.Clips[ci].To;
        }
        return mover.States.Count > 0 ? mover.States[0] : "rest";
        static bool Identity(float[] p, int i)
        {
            ReadOnlySpan<float> id = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
            for (int k = 0; k < 12; k++) if (MathF.Abs(p[i * 12 + k] - id[k]) > (k >= 9 ? 1e-3f : 1e-4f)) return false;
            return true;
        }
    }

    Matrix4x4 RestWorld(int node)
    {
        var m = Matrix4x4.Identity;
        for (int n = node; n >= 0; n = parent[n]) m *= restLocal[n];
        return m;
    }

    /// <summary>
    /// Whether every part's poses (12 floats a pose) start at its rest and end where they started: a clip a hand can work again and
    /// again from rest. Within a millimetre and a thousandth of a turn's matrix entries.
    /// </summary>
    /// <summary>Whether every part of a clip ends (or, with <paramref name="first"/>, begins) where it rests.</summary>
    internal static bool EndsAtRest(IReadOnlyList<float[]> parts, bool first = false)
    {
        const float Near = 1e-3f;
        float[] rest = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
        foreach (var poses in parts)
        {
            if (poses.Length < 12) return false;
            int at = first ? 0 : poses.Length - 12;
            for (int i = 0; i < 12; i++) if (MathF.Abs(poses[at + i] - rest[i]) > Near) return false;
        }
        return parts.Count > 0;
    }

    /// <summary>Whether a clip ends, every part, where <paramref name="next"/> begins.</summary>
    static bool Same(IReadOnlyList<float[]> ends, IReadOnlyList<float[]> next)
    {
        if (ends.Count != next.Count) return false;
        for (int p = 0; p < ends.Count; p++)
        {
            if (ends[p].Length < 12 || next[p].Length < 12) return false;
            int at = ends[p].Length - 12;
            for (int i = 0; i < 12; i++) if (MathF.Abs(ends[p][at + i] - next[p][i]) > 1e-2f) return false;
        }
        return true;
    }

    internal static bool EndsWhereItBegan(IReadOnlyList<float[]> parts)
    {
        const float Near = 1e-3f;
        float[] rest = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
        foreach (var poses in parts)
        {
            if (poses.Length < 24) return false;
            for (int i = 0; i < 12; i++)
                if (MathF.Abs(poses[i] - rest[i]) > Near || MathF.Abs(poses[poses.Length - 12 + i] - poses[i]) > Near) return false;
        }
        return parts.Count > 0;
    }

    Matrix4x4 WorldAt(int node, List<Channel> channels, float t)
    {
        var m = Matrix4x4.Identity;
        for (int n = node; n >= 0; n = parent[n])
        {
            var (tr, ro, sc) = restTrs[n];
            bool moved = false;
            foreach (var c in channels)
            {
                if (c.Node != n) continue;
                moved = true;
                switch (c.Path)
                {
                    case Path.Translation: tr = c.Vec3(t); break;
                    case Path.Rotation: ro = c.Quat(t); break;
                    case Path.Scale: sc = c.Vec3(t); break;
                }
            }
            m *= moved ? Matrix4x4.CreateScale(sc) * Matrix4x4.CreateFromQuaternion(ro) * Matrix4x4.CreateTranslation(tr) : restLocal[n];
        }
        return m;
    }

    enum Path { Translation, Rotation, Scale }

    /// <summary>One animated property of one node: its keys' times and values, and how they are joined.</summary>
    sealed record Channel(int Node, Path Path, float[] Times, float[] Values, int Width, string Interpolation)
    {
        public Vector3 Vec3(float t)
        {
            var v = Eval(t);
            return new Vector3(v[0], v[1], v[2]);
        }

        public Quaternion Quat(float t)
        {
            var v = Eval(t);
            var q = new Quaternion(v[0], v[1], v[2], v[3]);
            return q.LengthSquared() > 0 ? Quaternion.Normalize(q) : Quaternion.Identity;
        }

        float[] Eval(float t)
        {
            bool cubic = Interpolation == "CUBICSPLINE";
            int stride = cubic ? 3 : 1;                       // a cubic key holds an in-tangent, the value, an out-tangent
            float[] Key(int k, int slot)
            {
                var r = new float[Width];
                Array.Copy(Values, (k * stride + slot) * Width, r, 0, Width);
                return r;
            }
            int n = Times.Length;
            if (n == 0) return new float[Width];
            int valueSlot = cubic ? 1 : 0;
            if (t <= Times[0] || n == 1) return Key(0, valueSlot);
            if (t >= Times[^1]) return Key(n - 1, valueSlot);
            int i = Array.BinarySearch(Times, t);
            if (i >= 0) return Key(i, valueSlot);
            i = ~i - 1;
            float dt = Times[i + 1] - Times[i];
            float u = dt > 0 ? (t - Times[i]) / dt : 0f;
            if (Interpolation == "STEP") return Key(i, valueSlot);
            var a = Key(i, valueSlot); var b = Key(i + 1, valueSlot);
            var r = new float[Width];
            if (cubic)
            {
                var outA = Key(i, 2); var inB = Key(i + 1, 0);
                float u2 = u * u, u3 = u2 * u;
                for (int k = 0; k < Width; k++)
                    r[k] = (2 * u3 - 3 * u2 + 1) * a[k] + (u3 - 2 * u2 + u) * dt * outA[k] + (-2 * u3 + 3 * u2) * b[k] + (u3 - u2) * dt * inB[k];
                return r;
            }
            if (Path == Path.Rotation && Width == 4)
            {
                var q = Quaternion.Slerp(new Quaternion(a[0], a[1], a[2], a[3]), new Quaternion(b[0], b[1], b[2], b[3]), u);
                return [q.X, q.Y, q.Z, q.W];
            }
            for (int k = 0; k < Width; k++) r[k] = a[k] + (b[k] - a[k]) * u;
            return r;
        }
    }

    static IEnumerable<Channel> Channels(JsonElement anim, Func<int, float[]> floats)
    {
        if (!anim.TryGetProperty("channels", out var chs) || !anim.TryGetProperty("samplers", out var sms)) yield break;
        foreach (var ch in chs.EnumerateArray())
        {
            var target = ch.GetProperty("target");
            if (!target.TryGetProperty("node", out var tn)) continue;
            Path? path = target.GetProperty("path").GetString() switch
            {
                "translation" => Path.Translation, "rotation" => Path.Rotation, "scale" => Path.Scale, _ => null,
            };
            if (path is not { } p) continue;
            var sampler = sms[ch.GetProperty("sampler").GetInt32()];
            var times = floats(sampler.GetProperty("input").GetInt32());
            var values = floats(sampler.GetProperty("output").GetInt32());
            string interp = sampler.TryGetProperty("interpolation", out var ip) ? ip.GetString() ?? "LINEAR" : "LINEAR";
            int width = p == Path.Rotation ? 4 : 3;
            if (times.Length == 0 || values.Length < times.Length * width * (interp == "CUBICSPLINE" ? 3 : 1)) continue;
            yield return new Channel(tn.GetInt32(), p, times, values, width, interp);
        }
    }

    static Matrix4x4 GltfReaderLocal(JsonElement node) => GltfReader.Local(node);
}
