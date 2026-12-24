// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: a named volume of a cell level (manifest key <c>areas</c>).
/// The first kind is an <see cref="Interior"/>: a room entered from the street through a real doorway, a part of
/// the same streamed map (the smithy of the Old Town is the first). An area is a box turned about the vertical
/// axis, in meters in the level's frame, with a name; later rounds hang scripts, sound and culling on it. What
/// reads it today is the modern renderer's exposure: inside an area the picture is exposed <see cref="Exposure"/>
/// stops brighter, as an eye opens in a dim room (<see cref="ExposureStops"/>), since a room lit by a fire and a
/// doorway has a hundredth of the street's light. A package without the key has no areas, and a build that does
/// not know the key keeps it and ignores it. 1.1 has nothing like it: its interiors are levels of their own.
/// </summary>
public sealed class L2Area
{
    /// <summary>The kind of an area that is a room indoors.</summary>
    public const string Interior = "interior";
    /// <summary>
    /// How far outside an area's box the exposure begins to rise, meters (Vitomir's own: a house wall's thickness, so it
    /// rises through the doorway's depth and an eye in the street, or the game's camera pulled in against a wall
    /// from either side, never stands in the blend).
    /// </summary>
    public const float BlendOutside = 0.4f;

    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = Interior;
    [JsonPropertyName("box")] public L2AreaBox Box { get; set; } = new();
    /// <summary>How many stops brighter the picture is exposed inside the area (0 for none).</summary>
    [JsonPropertyName("exposure")] public float Exposure { get; set; }
    /// <summary>
    /// How many stops brighter than the day's base the picture is exposed inside the area by night (Vitomir's own, optional; any
    /// value, below the night's own lift for a room its lights make brighter than the moon makes the street). Without it,
    /// by night the eye inside opens to the greater of the night's lift and <see cref="Exposure"/>: the two are not added
    /// (<see cref="StopsBy"/>).
    /// </summary>
    [JsonPropertyName("exposureNight")] public float? ExposureNight { get; set; }
    /// <summary>
    /// The chronicle place the area stands for (Vitomir's own): 1.1's location
    /// name, <c>SmithyDay</c> for the Old Town's smithy by day. Its scene's music, ambient loop and room type
    /// are the area's sound. Optional: an area without one is only a volume.
    /// </summary>
    [JsonPropertyName("place")] public string? Place { get; set; }
    /// <summary>
    /// The exit of the level's own place that 1.1 takes to the area's place (Vitomir's own): 9 for the Old
    /// Town's smithy. With the room in the map, taking that exit walks the party in through the door instead
    /// of changing the level. Optional.
    /// </summary>
    [JsonPropertyName("exit")] public int? Exit { get; set; }
    /// <summary>The area's doorways (Vitomir's own; typed): the thresholds the party crosses.</summary>
    [JsonPropertyName("doors")] public List<L2AreaDoor>? Doors { get; set; }
    /// <summary>
    /// Vitomir's own (a request of the levels'): the room's top as a roof's slopes under the box's own top, or null for the box's
    /// flat top (<see cref="L2AreaRoof"/>). Read where <see cref="Depth"/> is (the exposure, what may not be stood on) and by the
    /// light probes' rooms; the party's area and the places keep the box.
    /// </summary>
    [JsonPropertyName("roof")] public L2AreaRoof? Roof { get; set; }
    /// <summary>Properties this build does not know, kept for the write.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>
    /// Returns how deep a point (meters, the level's frame) is inside the area's box: the distance to the nearest face
    /// when inside (positive), minus the distance to the box when outside. Under a sound <see cref="Roof"/> its slopes are
    /// faces too: a point above them is outside, by at least its distance from the nearest slope.
    /// </summary>
    public float Depth(Vector3 point)
    {
        var b = Box;
        float c = MathF.Cos(b.RotZ), s = MathF.Sin(b.RotZ);
        float dx = point.X - b.Origin[0], dy = point.Y - b.Origin[1];
        // into the box's own frame: x and y along its sides from its lowest corner
        Vector3 p = new(c * dx + s * dy, -s * dx + c * dy, point.Z - b.Origin[2]);
        Vector3 size = new(b.Size[0], b.Size[1], b.Size[2]);
        Vector3 inside = Vector3.Min(p, size - p);                 // each axis: how far inside its nearer face
        float least = MathF.Min(inside.X, MathF.Min(inside.Y, inside.Z));
        float roof = Roof is { Sound: true } r ? r.Depth(p, size) : float.PositiveInfinity;
        if (least >= 0 && roof >= 0) return MathF.Min(least, roof);
        float box = least >= 0 ? 0f : Vector3.Max(-inside, Vector3.Zero).Length();
        return -MathF.Max(box, roof < 0 ? -roof : 0f);
    }

    /// <summary>
    /// The stops the picture is exposed brighter for an eye at <paramref name="point"/> (meters): the greatest of
    /// the areas' <see cref="Exposure"/>, each rising smoothly from nothing <see cref="BlendOutside"/> outside its
    /// box to the whole on the box's faces and inside it. 0 with no areas or in the street. By night
    /// <paramref name="nightLift"/> is the stops the night's look already lifts the picture over the day's, and each area's
    /// part is its <see cref="StopsBy"/>, on top of the night's (Vitomir's own: the two are not added).
    /// </summary>
    public static float ExposureStops(IReadOnlyList<L2Area>? areas, Vector3 point, float? nightLift = null)
    {
        float stops = 0;
        if (areas is null) return 0;
        foreach (var a in areas)
        {
            float target = a.StopsBy(nightLift);
            if (target == 0 || !float.IsFinite(target)) continue;
            float t = Math.Clamp(a.Depth(point) / BlendOutside + 1f, 0f, 1f);
            t = t * t * (3 - 2 * t);
            if (MathF.Abs(target * t) > MathF.Abs(stops)) stops = target * t;
        }
        return stops;
    }

    /// <summary>
    /// The stops this area adds to the picture's exposure inside it (Vitomir's own): by day (<paramref name="nightLift"/> null) its
    /// <see cref="Exposure"/>; by night, counted from the day's base, its <see cref="ExposureNight"/>, else the greater of
    /// the night's lift and its <see cref="Exposure"/>, less the night's lift the picture already has. So a room's +2.5 is
    /// not added to the night's lift (about as much), and a porch's +1 leaves it at the street's by night.
    /// </summary>
    public float StopsBy(float? nightLift) =>
        nightLift is not { } lift ? Exposure
        : (ExposureNight is { } night && float.IsFinite(night) ? night : MathF.Max(Exposure, lift)) - lift;

    /// <summary>
    /// The areas in a generator's <c>layout.json</c> (its <c>areas</c>: each <c>{"name": "smithy", "kind":
    /// "interior", "box": {"origin": [x, y, z], "rotZ": radians, "size": [x, y, z]}, "exposure": 2.5}</c>, what
    /// else it says kept for the manifest), or null when it has none. An area without a name or with a box that
    /// is not three finite sizes above zero is left out.
    /// </summary>
    public static List<L2Area>? FromLayout(JsonNode? layout)
    {
        if (layout?["areas"] is not JsonArray list) return null;
        var areas = new List<L2Area>();
        foreach (var node in list)
        {
            L2Area? a;
            try { a = node.Deserialize<L2Area>(L2Manifest.Json); }
            catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException) { continue; }
            if (a is null || a.Name.Length == 0 || !a.Box.Sound) continue;
            if (!float.IsFinite(a.Exposure)) a.Exposure = 0;
            if (a.ExposureNight is { } night && !float.IsFinite(night)) a.ExposureNight = null;
            if (a.Roof is { Sound: false }) { a.Unsound = a.Roof; a.Roof = null; }
            Threshold(a, layout!);
            areas.Add(a);
        }
        return areas.Count > 0 ? areas : null;
    }

    /// <summary>
    /// What the layout's <c>interiors</c> and <c>exits</c> say about an area that does not say it itself
    /// (Vitomir's own): the interior of the same name gives its door's <c>exit</c> number and the points
    /// just outside and inside the doorway, and the exit of that number names the place the area stands for
    /// (the chronicle's location, the layout's <c>exits[].to</c>). An area that carries <c>place</c>,
    /// <c>exit</c> or a door's points keeps its own.
    /// </summary>
    static void Threshold(L2Area a, JsonNode layout)
    {
        var room = (layout["interiors"] as JsonArray)?.OfType<JsonObject>()
            .FirstOrDefault(i => i["name"] is JsonValue n && n.TryGetValue<string>(out var s) && s == a.Name);
        if (room?["door"] is JsonObject door)
        {
            if (a.Exit is null && door["exit"] is JsonValue e && e.TryGetValue<int>(out var number)) a.Exit = number;
            if (a.Doors is { Count: > 0 } doors)
            {
                doors[0].Inside ??= Point(door["inside"]);
                doors[0].Outside ??= Point(door["outside"]);
            }
        }
        if (a.Place is null && a.Exit is { } exit)
            a.Place = (layout["exits"] as JsonArray)?.OfType<JsonObject>()
                .Where(x => x["number"] is JsonValue n && n.TryGetValue<int>(out var i) && i == exit)
                .Select(x => x["to"] is JsonValue t && t.TryGetValue<string>(out var s) ? s : null).FirstOrDefault();
    }

    static float[]? Point(JsonNode? node)
    {
        if (node is not JsonArray { Count: 3 } p) return null;
        var v = new float[3];
        for (int i = 0; i < 3; i++)
        {
            if (p[i] is not JsonValue n || !n.TryGetValue<double>(out var d) || !double.IsFinite(d)) return null;
            v[i] = (float)d;
        }
        return v;
    }

    /// <summary>A roof the layout gave that could not be read (<see cref="L2AreaRoof.Sound"/>), kept only to be said; never written.</summary>
    [JsonIgnore] public L2AreaRoof? Unsound { get; private set; }

    public override string ToString() => $"{Name} ({Kind}, {Box.Size[0]:0.#} × {Box.Size[1]:0.#} × {Box.Size[2]:0.#} m" +
                                         (Roof is { Sound: true } roof ? $", {roof}" : "") +
                                         (Unsound is not null ? $", its roof not read ({L2AreaRoof.Rule})" : "") +
                                         (Exposure != 0 ? $", {Exposure:+0.#;-0.#} stops" : "") +
                                         (ExposureNight is { } night ? $", by night {night:+0.#;-0.#;0}" : "") +
                                         (Place is { Length: > 0 } ? $", stands for {Place}" + (Exit is { } e ? $" by exit {e}" : "") : "") + ")";
}

/// <summary>
/// One doorway of an area (Vitomir's own): where its threshold is, how wide and high the opening, and — for the party
/// walking through it — a point just outside and one just inside, meters in the level's frame.
/// </summary>
public sealed class L2AreaDoor
{
    /// <summary>The middle of the threshold on the floor.</summary>
    [JsonPropertyName("position")] public float[] Position { get; set; } = [0, 0, 0];
    [JsonPropertyName("width")] public float Width { get; set; }
    [JsonPropertyName("height")] public float Height { get; set; }
    /// <summary>A point on the floor just inside the door (Vitomir's own), where the party is walked to when the area's exit is taken.</summary>
    [JsonPropertyName("inside")] public float[]? Inside { get; set; }
    /// <summary>A point on the ground just outside the door (Vitomir's own).</summary>
    [JsonPropertyName("outside")] public float[]? Outside { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// An area's top as a roof's slopes (Vitomir's own; a request of the levels': a tower's gallery whose box runs up into its
/// hipped roof): from <see cref="Eaves"/> meters above the box's floor each side slopes in at <see cref="Pitch"/> degrees, so a
/// hip, to an apex on a square box and a ridge on a longer one; with <see cref="Ridge"/> a gable, only the two sides along it
/// sloping. The box's own top still caps it. A point above the slopes is outside the room.
/// </summary>
public sealed class L2AreaRoof
{
    /// <summary>What a sound roof is, as the cook says it.</summary>
    public const string Rule = "eaves 0 m or more, pitch 5 to 85 degrees, ridge \"x\", \"y\" or none";
    /// <summary>Meters above the box's floor where the slopes begin.</summary>
    [JsonPropertyName("eaves")] public float Eaves { get; set; }
    /// <summary>The slopes' pitch from the horizontal, degrees.</summary>
    [JsonPropertyName("pitch")] public float Pitch { get; set; }
    /// <summary>
    /// <c>"x"</c> or <c>"y"</c>: a gable whose ridge runs along the box's own x or y side, only the two sides along it sloping;
    /// none: a hip, every side sloping.
    /// </summary>
    [JsonPropertyName("ridge")] public string? Ridge { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>The eaves finite and not below the floor, the pitch 5 to 85 degrees, the ridge <c>x</c>, <c>y</c> or none.</summary>
    [JsonIgnore] public bool Sound => float.IsFinite(Eaves) && Eaves >= 0 && float.IsFinite(Pitch) && Pitch >= 5 && Pitch <= 85
                                      && Ridge is null or "x" or "y";

    /// <summary>1 a hip; 2 a ridge along the box's x (its sides along x slope, those across it stand); 3 along its y. The shader's code.</summary>
    [JsonIgnore] public int Mode => Ridge switch { "x" => 2, "y" => 3, _ => 1 };

    /// <summary>
    /// How far a point <paramref name="p"/> in the box's own frame (meters from its lowest corner) is under the nearest slope,
    /// at a right angle to it: positive under, negative above. <paramref name="size"/> is the box's.
    /// </summary>
    public float Depth(Vector3 p, Vector3 size)
    {
        float rad = Pitch * MathF.PI / 180f;
        return Across(p, size) * MathF.Sin(rad) - (p.Z - Eaves) * MathF.Cos(rad);
    }

    /// <summary>The slope over <paramref name="p"/> (the box's own frame) as its outward normal: up and out through the nearest sloping side.</summary>
    public Vector3 Outward(Vector3 p, Vector3 size)
    {
        float rad = Pitch * MathF.PI / 180f;
        float hx = MathF.Min(p.X, size.X - p.X), hy = MathF.Min(p.Y, size.Y - p.Y);
        bool facesX = Mode == 3 || (Mode == 1 && hx <= hy);
        var side = facesX ? new Vector2(p.X < size.X * 0.5f ? -1f : 1f, 0f) : new Vector2(0f, p.Y < size.Y * 0.5f ? -1f : 1f);
        return new Vector3(side * MathF.Sin(rad), MathF.Cos(rad));
    }

    /// <summary>How far in from the nearest sloping side, along the floor.</summary>
    float Across(Vector3 p, Vector3 size)
    {
        float hx = MathF.Min(p.X, size.X - p.X), hy = MathF.Min(p.Y, size.Y - p.Y);
        return Mode switch { 2 => hy, 3 => hx, _ => MathF.Min(hx, hy) };
    }

    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{(Ridge is null ? "a hip" : $"a gable along {Ridge}")} from {Eaves:0.##} m at {Pitch:0.#}°");
}

/// <summary>An area's box (Vitomir's own): its lowest corner, its turn about the vertical axis and its sizes along its own sides, meters.</summary>
public sealed class L2AreaBox
{
    /// <summary>The corner the sides run from, meters, the level's frame (Z up).</summary>
    [JsonPropertyName("origin")] public float[] Origin { get; set; } = [0, 0, 0];
    /// <summary>The turn of the box's own x side from the level's x, radians, anticlockwise seen from above.</summary>
    [JsonPropertyName("rotZ")] public float RotZ { get; set; }
    /// <summary>The sizes along the box's own x, y and the vertical, meters.</summary>
    [JsonPropertyName("size")] public float[] Size { get; set; } = [0, 0, 0];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>Three finite numbers each, the sizes above zero.</summary>
    [JsonIgnore] public bool Sound => Origin.Length == 3 && Size.Length == 3 && float.IsFinite(RotZ)
                                      && Origin.All(float.IsFinite) && Size.All(v => float.IsFinite(v) && v > 0);
}
