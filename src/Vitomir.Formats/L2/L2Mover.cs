// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: a part of the level that moves (manifest key <c>movers</c>; a request of the levels'): a door leaf, a lid, a
/// portcullis, a windlass's drum, a rope that lengthens. It is a node of the level's glTF scene whose <c>extras</c> carry
/// <c>motion</c> (<see cref="Motions"/>), with everything under it: its meshes are drawn apart from the static cells (the draws'
/// <see cref="L2MeshDraw.Mover"/>), its collision kept by its parts (<see cref="L2MoverPart"/>), and its clips (the scene's
/// animations on its nodes) sampled into poses. It has named <see cref="States"/>, a <see cref="Clip"/> from one to another, and
/// starts in <see cref="Start"/>; the platform keeps its state, plays its moves, and saves it.
/// </summary>
public sealed class L2Mover
{
    /// <summary>What the levels' assets say a part does (the node's <c>extras.motion</c>): turn about an axis through its origin, slide
    /// along one, stretch along one (a rope that lengthens), move on a skin, each joint the file's clips move a part of it (a
    /// loom's heddle), be pulled about the level on its wheels by a hand at its handles or shafts (a cart: <c>pull</c>, its axis the
    /// way it goes when pulled, the parts under it carried with it), swing from where it hangs (<c>swing</c>, its node at the
    /// bearing: a lantern, a sign, a horn on its hook), or move only as its clips key it (<c>clip</c>: a board set over a stove's
    /// mouth and taken off, turned and moved at once).</summary>
    public static readonly string[] Motions = ["turn", "slide", "stretch", "skin", "pull", "swing", "clip"];
    /// <summary>The rate its clips are sampled at, poses a second.</summary>
    public const int Rate = 30;
    /// <summary>The most states a mover may have.</summary>
    public const int MaxStates = 8;

    /// <summary>Its node's name, unique in the level (<c>gate_leaf_n</c>).</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    /// <summary>Its name in the layout's <c>parts</c> (<c>twingate_windlass</c>), when the layout gives one: a still's switches and scripts may name it so.</summary>
    [JsonPropertyName("label")] public string? Label { get; set; }
    /// <summary>One of <see cref="Motions"/>.</summary>
    [JsonPropertyName("motion")] public string Motion { get; set; } = "";
    /// <summary>Its axis in the level's frame (a unit vector, Z up): a turn's about it, a slide's and a stretch's along it.</summary>
    [JsonPropertyName("axis")] public float[] Axis { get; set; } = [0, 0, 1];
    /// <summary>Its node's origin at rest, meters in the level's frame: a turn's pivot.</summary>
    [JsonPropertyName("pivot")] public float[] Pivot { get; set; } = [0, 0, 0];
    /// <summary>How far it moves, from its extras (<c>open_deg</c>, <c>travel_m</c>, <c>range_m</c>): degrees for a turn, meters
    /// otherwise; 0 when they don't say.</summary>
    [JsonPropertyName("range")] public float Range { get; set; }
    /// <summary>Its states in order, at least two.</summary>
    [JsonPropertyName("states")] public List<string> States { get; set; } = [];
    /// <summary>Its clips: each takes it from one state to another.</summary>
    [JsonPropertyName("clips")] public List<L2MoverClip> Clips { get; set; } = [];
    /// <summary>The state it starts in, by day and by night.</summary>
    [JsonPropertyName("start")] public L2MoverStart Start { get; set; } = new();
    /// <summary>The state the level places it in (its rest pose, the scene's own transforms).</summary>
    [JsonPropertyName("rest")] public string Rest { get; set; } = "";
    /// <summary>Whether walking into it works it, as well as Use; null for no.</summary>
    [JsonPropertyName("walkOpen")] public bool? WalkOpen { get; set; }
    /// <summary>Seconds after which it goes back to its start by itself once worked; null for never.</summary>
    [JsonPropertyName("closesAfter")] public float? ClosesAfter { get; set; }
    /// <summary>Where a hand works it from, meters in the level's frame; null for the nearest of its parts.</summary>
    [JsonPropertyName("at")] public float[]? At { get; set; }
    /// <summary>The mover that moves with it, on the same clips' times (the portcullis and its windlass); null for none.</summary>
    [JsonPropertyName("linked")] public string? Linked { get; set; }
    /// <summary>The mover it is inside and carried by (a wicket in a leaf), its own clips moving it within the other; null for none.</summary>
    [JsonPropertyName("carriedBy")] public string? CarriedBy { get; set; }
    /// <summary>Where hands take hold of it to pull or push it (the level assets' <c>socket_hold</c>), meters in the level's frame
    /// where it rests; null for none.</summary>
    [JsonPropertyName("hold")] public float[]? Hold { get; set; }
    /// <summary>The way one who holds it there faces (the socket's +Z), a unit vector in the level's frame; null with no hold.</summary>
    [JsonPropertyName("holdFacing")] public float[]? HoldFacing { get; set; }
    /// <summary>A swinging part's length from its bearing to where its weight hangs, meters (its extras' <c>length_m</c>); null for
    /// what its parts' size gives.</summary>
    [JsonPropertyName("length")] public float? Length { get; set; }
    /// <summary>A swinging part's time for one swing there and back, seconds (its extras' <c>period_s</c>); null for what its length
    /// gives.</summary>
    [JsonPropertyName("period")] public float? Period { get; set; }
    /// <summary>Properties this build does not know, kept for the write.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>The index of the state named <paramref name="state"/> (case does not matter), or −1.</summary>
    public int StateIndex(string state) => States.FindIndex(s => string.Equals(s, state, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The state it is in when out of the way (Vitomir's own): its first state that isn't where it rests (a door's <c>open</c>, a
    /// portcullis's <c>up</c>); the navigation is baked with it there.
    /// </summary>
    [JsonIgnore] public string Away => States.FirstOrDefault(s => !string.Equals(s, Rest, StringComparison.OrdinalIgnoreCase)) ?? Rest;

    /// <summary>The clip that takes it from <paramref name="from"/> to <paramref name="to"/>: its index, and whether it is played
    /// backward (a clip the other way round, when there is none this way); (−1, false) when there is neither.</summary>
    public (int Clip, bool Backward) Clip(string from, string to)
    {
        int ahead = Clips.FindIndex(c => Same(c.From, from) && Same(c.To, to));
        if (ahead >= 0) return (ahead, false);
        int back = Clips.FindIndex(c => c.OneWay != true && Same(c.From, to) && Same(c.To, from));
        return back >= 0 ? (back, true) : (-1, false);
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The states a clip named <paramref name="clip"/> goes between, by the level assets' names (<c>open</c> from shut to open,
    /// <c>close</c> back; <c>raise</c> from down to up, <c>lower</c> back; a well's <c>draw</c> from down to up); null for a name
    /// that isn't one of them (the clip is then a state of its own, from <c>rest</c>).
    /// </summary>
    public static (string From, string To)? Known(string clip)
    {
        if (Exact(clip) is { } known) return known;
        // One leaf's or one part's own clip, by the level assets' names: `open_l` and `close_r` (a pair's left or right leaf),
        // `wicket_open` (the wicket in a leaf): the clip it is a side's or a part's of.
        var c = clip.ToLowerInvariant();
        foreach (var side in (ReadOnlySpan<string>)["_left", "_right", "_l", "_r"])
            if (c.EndsWith(side, StringComparison.Ordinal) && Exact(c[..^side.Length]) is { } bySide) return bySide;
        int under = c.IndexOf('_');
        if (under > 0 && Exact(c[(under + 1)..]) is { } byPart) return byPart;
        // A part's own clip named verb first (`lift_lid`, `lower_lid`: the censer's lid up its chain): the verb's.
        int last = c.LastIndexOf('_');
        return last > 0 && Exact(c[..last]) is { } byVerb ? byVerb : null;
    }

    /// <summary>
    /// Whether a clip of this name plays once and ends where it began (Vitomir's own; the level assets' bells' <c>ring</c> and
    /// <c>toll</c>, a knock's <c>sway</c>, the balance's <c>weigh</c>, <c>tip_l</c> and <c>level</c>, the bellows' <c>blow</c>, a
    /// wheel's whole turn <c>roll</c>): from its mover's rest back to it, worked by a hand as often as wanted.
    /// </summary>
    public static bool Round(string clip)
    {
        var c = clip.ToLowerInvariant();
        foreach (var side in (ReadOnlySpan<string>)["_left", "_right", "_front", "_rear", "_l", "_r"])
            if (c.EndsWith(side, StringComparison.Ordinal)) { c = c[..^side.Length]; break; }
        return c is "ring" or "toll" or "sway" or "weigh" or "tip" or "level" or "blow" or "roll";
    }

    static (string From, string To)? Exact(string clip) => clip.ToLowerInvariant() switch
    {
        "open" => ("shut", "open"),
        "close" or "shut" => ("open", "shut"),
        "raise" or "draw" or "up" or "hoist" => ("down", "up"),   // a crane's or a hoist's hook hoisted (back by `lower`)
        "lower" or "down" => ("up", "down"),
        "lift" => ("down", "up"),             // a cart's body tipped up off its prop by its handles or shafts
        "set_down" => ("up", "down"),         // and set back down
        "lift_off" => ("shut", "off"),        // a coffin's lid lifted clear and laid on the floor
        "set_on" => ("off", "shut"),          // and put back
        "burst" => ("shut", "burst"),         // thrown off from within, one way
        "shed" => ("rest", "shed"),           // a loom's heddle drawn out, opening the shed
        "release" => ("shed", "rest"),        // and let back
        "spring" => ("set", "sprung"),        // a mousetrap's door let fall
        "set" => ("sprung", "set"),           // and raised again, its peg pushed home
        "drop" => ("up", "down"),             // a cauldron's bail let down (it comes up by `lift`)
        "fold" => ("open", "folded"),         // a faldstool folded
        "unfold" => ("folded", "open"),       // and opened
        _ => null,
    };

    /// <summary>Whether a clip of this name goes one way only, never played backward to go back (a lid's <c>burst</c>).</summary>
    public static bool OneWay(string clip) => string.Equals(clip, "burst", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Name} ({Motion}; {string.Join("/", States)})";
}

/// <summary>One of a mover's clips: its name in the file, the states it goes between, and how long it plays.</summary>
public sealed class L2MoverClip
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("from")] public string From { get; set; } = "";
    [JsonPropertyName("to")] public string To { get; set; } = "";
    /// <summary>Seconds.</summary>
    [JsonPropertyName("seconds")] public float Seconds { get; set; }
    /// <summary>True when it goes one way only and is never played backward to go back (a lid's <c>burst</c>); null for no.</summary>
    [JsonPropertyName("oneWay")] public bool? OneWay { get; set; }
}

/// <summary>A mover's start: its state by day and by night.</summary>
public sealed class L2MoverStart
{
    [JsonPropertyName("day")] public string Day { get; set; } = "";
    [JsonPropertyName("night")] public string Night { get; set; } = "";
}

/// <summary>
/// One part of a mover (manifest key <c>moverParts</c>; a draw's <see cref="L2MeshDraw.Mover"/> <c>k</c> is entry <c>k − 1</c>): a node
/// under the mover that its clips move (the mover's own node, or one of its children with clips of its own: the bucket under the rope).
/// Its <see cref="Poses"/> by clip, and its collision at rest.
/// </summary>
public sealed class L2MoverPart
{
    /// <summary>The mover, an index into the manifest's <c>movers</c>.</summary>
    [JsonPropertyName("mover")] public int Mover { get; set; }
    /// <summary>Its node's name.</summary>
    [JsonPropertyName("node")] public string Node { get; set; } = "";
    /// <summary>
    /// For each of its mover's clips, in order, the part's pose at each <see cref="L2Mover.Rate"/>th of a second from the clip's start
    /// to its end (the last at the end itself), each twelve numbers: the change from where the part rests, as a matrix acting on row
    /// vectors in meters in the level's frame (its first three rows, then the translation). A pose at rest is the identity.
    /// </summary>
    [JsonPropertyName("poses")] public List<float[]> Poses { get; set; } = [];
    /// <summary>Its collision triangles at rest, meters in the level's frame, nine numbers each; empty for none.</summary>
    [JsonPropertyName("collision")] public float[] Collision { get; set; } = [];
    /// <summary>
    /// The material its collision is of, by its number among the level's materials (as a cell's <c>COLL</c> numbers its triangles'),
    /// so a step or a blow on it sounds as the stuff does; null when not known.
    /// </summary>
    [JsonPropertyName("material")] public int? Material { get; set; }

    /// <summary>The number of poses clip <paramref name="clip"/> has.</summary>
    public int PoseCount(int clip) => clip >= 0 && clip < Poses.Count ? Poses[clip].Length / 12 : 0;

    /// <summary>
    /// The part's pose at rest in <paramref name="state"/> of its <paramref name="mover"/> (Vitomir's own): the identity where it
    /// rests, else the end of a clip to the state, or the start of one from it; the identity for a state no clip reaches.
    /// </summary>
    public Matrix4x4 PoseIn(L2Mover mover, string state)
    {
        if (string.Equals(state, mover.Rest, StringComparison.OrdinalIgnoreCase)) return Matrix4x4.Identity;
        for (int c = 0; c < mover.Clips.Count; c++)
            if (string.Equals(mover.Clips[c].To, state, StringComparison.OrdinalIgnoreCase)) return Pose(c, PoseCount(c) - 1);
        for (int c = 0; c < mover.Clips.Count; c++)
            if (string.Equals(mover.Clips[c].From, state, StringComparison.OrdinalIgnoreCase)) return Pose(c, 0);
        return Matrix4x4.Identity;
    }

    /// <summary>Pose <paramref name="index"/> of clip <paramref name="clip"/> as a matrix (row vectors); the identity when there is none.</summary>
    public Matrix4x4 Pose(int clip, int index)
    {
        if (clip < 0 || clip >= Poses.Count || index < 0 || index * 12 + 12 > Poses[clip].Length) return Matrix4x4.Identity;
        var p = Poses[clip].AsSpan(index * 12, 12);
        return new Matrix4x4(p[0], p[1], p[2], 0, p[3], p[4], p[5], 0, p[6], p[7], p[8], 0, p[9], p[10], p[11], 1);
    }

    /// <summary>The twelve numbers of a pose (rounded to a hundred-thousandth, so the manifest stays small).</summary>
    public static void Write(Matrix4x4 m, List<float> into)
    {
        foreach (float f in (ReadOnlySpan<float>)[m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, m.M41, m.M42, m.M43])
            into.Add(MathF.Round(f, 5));
    }
}

/// <summary>
/// The layout's <c>movers</c> (Vitomir's own; the levels' key): a mover's settings the level's glTF can't carry, by its node's name.
/// An entry only where the defaults won't do:
/// <code>{ "node": "gate_leaf_n", "start": { "day": "open", "night": "shut" }, "linked": "gate_leaf_s", "at": [x, y, z],
///   "walkOpen": true, "closesAfter": 8 }</code>
/// <c>start</c> may be one state for both; the default is the state the level places it in.
/// </summary>
public static class L2LayoutMovers
{
    /// <summary>
    /// One part as the layout gives it: the level's node that moves (its drawn node), its start by day and night, its linked part
    /// (by the level's node), where it is worked from, whether it opens when walked into, after how long it closes by itself, its
    /// name in the layout, and the level's node of its collision (moved with it), each null where the layout doesn't say.
    /// </summary>
    public sealed record Entry(string Node, string? Day, string? Night, string? Linked, float[]? At, bool? WalkOpen, float? ClosesAfter,
                               string? Label = null, string? Collision = null)
    {
        /// <summary>The placed asset (the entry's <c>asset</c>) and its node that this part is (<c>node</c>), when the layout says: its clips come from there.</summary>
        public string? Asset { get; init; }
        public string? AssetNode { get; init; }
        /// <summary>The state the level places it in (the entry's <c>state</c>), when the layout says.</summary>
        public string? Placed { get; init; }
        /// <summary>The part that carries it (the entry's <c>carriedBy</c>, another part's name; a cart's body and wheels its cart's), by the level's node.</summary>
        public string? CarriedBy { get; init; }
        /// <summary>Where hands take hold of it (the entry's <c>hold</c>, a point) and the way the holder faces (<c>holdFacing</c>), the level's frame.</summary>
        public float[]? Hold { get; init; }
        public float[]? HoldFacing { get; init; }
    }

    /// <summary>
    /// The layout's parts that move, by the level's node that is drawn (the levels' <c>parts</c>, an entry each: <c>name</c>;
    /// <c>meshes.drawn</c> and <c>meshes.collision</c>, the level's nodes; <c>start</c>, one state or <c>{day, night}</c>;
    /// <c>linked</c>, another part's <c>name</c>; <c>workedFrom</c>, a point; <c>opensOnTouch</c>; <c>closesAfter</c>, seconds;
    /// <c>carriedBy</c>, another part's <c>name</c>; <c>hold</c> and <c>holdFacing</c>, a point and a way). The list may stand under
    /// <c>parts.items</c>, beside a note (the levels' own layouts).
    /// What is wrong is added to <paramref name="problems"/>, one line each.
    /// </summary>
    public static Dictionary<string, Entry> FromLayout(JsonNode? layout, List<string> problems)
    {
        var map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        // The list itself, or (the levels' layouts) an object with a note beside the list under `items`.
        if ((layout?["parts"] is JsonObject wrapped ? wrapped["items"] : layout?["parts"]) is not JsonArray array) return map;
        var nodeOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in array)
            if (e is JsonObject o && Text(o["name"]) is { Length: > 0 } n && Drawn(o) is { Length: > 0 } d) nodeOf.TryAdd(n, d);
        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonObject o) { problems.Add($"part {i}: not an object; left out"); continue; }
            string label = Text(o["name"]) ?? $"{i}";
            if (Drawn(o) is not { Length: > 0 } node) { problems.Add($"part {label}: no meshes.drawn, the level's node that moves; left out"); continue; }
            if (map.ContainsKey(node)) { problems.Add($"part {label}: a second entry for node {node}; left out"); continue; }
            string? day = null, night = null;
            if (o["start"] is JsonObject s) { day = Text(s["day"]); night = Text(s["night"]); }
            else day = night = Text(o["start"]);
            float[]? at = Point(o["workedFrom"]);
            bool? walk = o["opensOnTouch"] is JsonValue wv && wv.TryGetValue(out bool w) ? w : null;
            float? after = Number(o["closesAfter"]);
            if (after is < 0f) { problems.Add($"part {label}: closesAfter below 0; never"); after = null; }
            string? linked = Text(o["linked"]);
            if (linked is not null)
            {
                if (nodeOf.TryGetValue(linked, out var ln)) linked = ln;
                else { problems.Add($"part {label}: linked to {linked}, which is not a part's name; not linked"); linked = null; }
            }
            string? carrier = Text(o["carriedBy"]);
            if (carrier is not null)
            {
                if (nodeOf.TryGetValue(carrier, out var cn) && !string.Equals(cn, node, StringComparison.OrdinalIgnoreCase)) carrier = cn;
                else { problems.Add($"part {label}: carried by {carrier}, which is not another part's name; not carried"); carrier = null; }
            }
            map[node] = new Entry(node, day, night, linked, at, walk, after, Text(o["name"]), o["meshes"] is JsonObject m ? Text(m["collision"]) : null)
            {
                Asset = Text(o["asset"]), AssetNode = Text(o["node"]), Placed = Text(o["state"]),
                CarriedBy = carrier, Hold = Point(o["hold"]), HoldFacing = Point(o["holdFacing"]),
            };
        }
        return map;
    }

    /// <summary>
    /// Whether the layout's parts take their placed assets' own clips (with the cook's <c>--assets</c>): a plain list does, as ever; a
    /// list kept under <c>parts.items</c> beside a note (the levels' own layouts, whose parts went unread before) only when the
    /// object says <c>"assetClips": true</c>. Until then their clips are those made from their nodes' extras, as they have played.
    /// </summary>
    public static bool AssetClips(JsonNode? layout) =>
        layout?["parts"] is JsonArray || (layout?["parts"] is JsonObject o && o["assetClips"] is JsonValue v && v.TryGetValue(out bool on) && on);

    static float[]? Point(JsonNode? n) => n is JsonArray a && a.Count == 3 && a.All(x => Number(x) is not null) ? [.. a.Select(x => Number(x)!.Value)] : null;

    static string? Drawn(JsonObject o) => o["meshes"] is JsonObject m ? Text(m["drawn"]) : null;

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s.Trim() : null;
    static float? Number(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? (float)d : null;
}
