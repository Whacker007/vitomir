// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: a light a player can put out and light (manifest key <c>fixtures</c>, from the layout's own; a request of the
/// levels'). A fixture is a few of the level's placed lights (<see cref="Lights"/>, by name) and the meshes that show its flame in
/// each of its <see cref="States"/> (the draws' <see cref="L2FixturePart"/>s); each state gives the lights a share of their
/// brightness, and a colour of its own when it has one (embers redder than a flame). It starts in <see cref="Start"/>, by day and
/// by night. What puts it out (<see cref="PutOut"/>) and whether someone keeps it burning (<see cref="Kept"/>) are for the
/// game's rules; the platform keeps its state, shows it, and saves it.
/// </summary>
public sealed class L2Fixture
{
    /// <summary>The five kinds: the game's rules hang off the kind (its time by hand, whether a gust or rain reaches it).</summary>
    public static readonly string[] Kinds = ["candle", "lamp", "lantern", "torch", "fire"];

    /// <summary>The state every fixture has, its lights at their whole brightness.</summary>
    public const string Lit = "lit";

    /// <summary>The state every fixture has, its lights dark.</summary>
    public const string Out = "out";

    /// <summary>The most states a fixture may have.</summary>
    public const int MaxStates = 8;

    /// <summary>Its name, unique in the level (<c>nave_wheel</c>).</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    /// <summary>One of <see cref="Kinds"/>.</summary>
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    /// <summary>What puts it out (<c>hand</c>, <c>water</c>); null for the kind's own, by hand; empty for nothing.</summary>
    [JsonPropertyName("putOut")] public List<string>? PutOut { get; set; }
    /// <summary>Its states, <see cref="Lit"/> first and <see cref="Out"/> among them.</summary>
    [JsonPropertyName("states")] public List<L2FixtureState> States { get; set; } = [];
    /// <summary>The state it starts in, by day and by night.</summary>
    [JsonPropertyName("start")] public L2FixtureStart Start { get; set; } = new();
    /// <summary>Where a hand reaches for it, meters in the level's frame; null for the nearest of its lit parts.</summary>
    [JsonPropertyName("at")] public float[]? At { get; set; }
    /// <summary>Whether someone keeps it burning (a sanctuary lamp, a gate's watch lantern).</summary>
    [JsonPropertyName("kept")] public bool? Kept { get; set; }
    /// <summary>The names of the level's placed lights that are its own.</summary>
    [JsonPropertyName("lights")] public List<string> Lights { get; set; } = [];
    /// <summary>Properties this build does not know, kept for the write.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>What puts it out: <see cref="PutOut"/>, or by hand when it names nothing.</summary>
    [JsonIgnore] public IReadOnlyList<string> PutOutBy => PutOut ?? ["hand"];

    /// <summary>The index of the state named <paramref name="state"/> (case does not matter), or −1.</summary>
    public int StateIndex(string state) => States.FindIndex(s => string.Equals(s.Name, state, StringComparison.OrdinalIgnoreCase));
}

/// <summary>One of a fixture's states: a share of its lights' brightness, and a colour of its own or none.</summary>
public sealed class L2FixtureState
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    /// <summary>The share of the lights' brightness, 0 to 1.</summary>
    [JsonPropertyName("share")] public float Share { get; set; }
    /// <summary>The lights' colour in this state, linear RGB; null for each light's own.</summary>
    [JsonPropertyName("colour")] public float[]? Colour { get; set; }
}

/// <summary>The state a fixture starts in by day and by night.</summary>
public sealed class L2FixtureStart
{
    [JsonPropertyName("day")] public string Day { get; set; } = L2Fixture.Lit;
    [JsonPropertyName("night")] public string Night { get; set; } = L2Fixture.Lit;
}

/// <summary>
/// One of the level's fixture parts (manifest key <c>fixtureParts</c>): a draw whose part is <c>k</c> (1 and up; MESH version 3)
/// belongs to entry <c>k − 1</c>, and is drawn only while its fixture is in one of its <see cref="States"/>.
/// </summary>
public sealed class L2FixturePart
{
    /// <summary>The fixture, an index into the manifest's <c>fixtures</c>.</summary>
    [JsonPropertyName("fixture")] public int Fixture { get; set; }
    /// <summary>The states it shows in.</summary>
    [JsonPropertyName("states")] public List<string> States { get; set; } = [];
}

/// <summary>
/// The layout's <c>fixtures</c> (Vitomir's own; the levels' key):
/// <code>{ "name": "forge_hearth", "kind": "fire", "putOut": ["water"], "kept": false, "at": [x, y, z],
///   "lights": ["forge_light"],
///   "states": { "lit": 1.0, "low": 0.45, "smoulder": { "share": 0.12, "colour": [1.0, 0.35, 0.12] }, "out": 0 },
///   "parts": { "lit": ["forge_hearth_flame", "forge_hearth_embers"], "smoulder": ["forge_hearth_embers"] },
///   "start": { "night": "low", "day": "lit" } }</code>
/// <c>states</c> left out is <c>lit</c> 1 and <c>out</c> 0, and either left out of a list is added; <c>start</c> is one state or
/// one by day and one by night (left out: lit); <c>parts</c> names the level's meshes (a <c>*</c> at the end takes every mesh so
/// named), each shown only in the states that list it, a mesh in several states taking them all; anything not listed shows always.
/// What can't be read is left out and said (<see cref="FromLayout"/>'s problems).
/// </summary>
public static class L2LayoutFixtures
{
    /// <summary>A fixture and the patterns of its meshes, by state, as the layout gives them.</summary>
    public sealed record Read(L2Fixture Fixture, IReadOnlyList<(string State, string Pattern)> Parts);

    /// <summary>The layout's fixtures, each sound one in order; what is wrong is added to <paramref name="problems"/>, one line each.</summary>
    public static List<Read> FromLayout(JsonNode? layout, List<string> problems)
    {
        var list = new List<Read>();
        if (layout?["fixtures"] is not JsonArray array) return list;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonObject o || Text(o["name"]) is not { Length: > 0 } name)
            {
                problems.Add($"fixture {i}: no name; left out");
                continue;
            }
            if (!names.Add(name)) { problems.Add($"fixture {name}: a second fixture of that name; left out"); continue; }
            if (Text(o["kind"]) is not { } kind || !L2Fixture.Kinds.Contains(kind))
            {
                problems.Add($"fixture {name}: kind '{Text(o["kind"])}' is not one of {string.Join(", ", L2Fixture.Kinds)}; left out");
                continue;
            }
            var f = new L2Fixture { Name = name, Kind = kind };
            if (o["putOut"] is JsonArray by)
            {
                f.PutOut = [.. by.Select(Text).OfType<string>()];
                if (f.PutOut.Count == 1 && f.PutOut[0] == "hand") f.PutOut = null;     // the kind's own, by hand
            }
            if (o["kept"] is JsonValue kv && kv.TryGetValue(out bool kept) && kept) f.Kept = true;
            if (Three(o["at"]) is { } at) f.At = [at.X, at.Y, at.Z];
            if (o["lights"] is JsonArray lights) f.Lights = [.. lights.Select(Text).OfType<string>().Where(s => s.Length > 0)];
            if (f.Lights.Count == 0) problems.Add($"fixture {name}: no lights named; it shows and hides its parts only");
            // The states: a share, or a share and a colour.
            if (o["states"] is JsonObject states)
                foreach (var (stateName, value) in states)
                {
                    if (f.States.Count == L2Fixture.MaxStates) { problems.Add($"fixture {name}: more than {L2Fixture.MaxStates} states; '{stateName}' left out"); break; }
                    float? share = Number(value);
                    float[]? colour = null;
                    if (value is JsonObject so)
                    {
                        share = Number(so["share"]);
                        if (Three(so["colour"]) is { } c) colour = [c.X, c.Y, c.Z];
                    }
                    if (share is not { } s || s < 0f) { problems.Add($"fixture {name}: state '{stateName}' has no share of 0 or more; left out"); continue; }
                    f.States.Add(new L2FixtureState { Name = stateName, Share = MathF.Min(s, 1f), Colour = colour });
                }
            if (f.StateIndex(L2Fixture.Lit) < 0) f.States.Insert(0, new L2FixtureState { Name = L2Fixture.Lit, Share = 1f });
            if (f.StateIndex(L2Fixture.Out) < 0) f.States.Add(new L2FixtureState { Name = L2Fixture.Out, Share = 0f });
            // The start: one state, or one by day and one by night.
            string Known(string? state, string when)
            {
                if (state is null) return L2Fixture.Lit;
                if (f.StateIndex(state) is int k and >= 0) return f.States[k].Name;
                problems.Add($"fixture {name}: the start{when} '{state}' is not one of its states; lit");
                return L2Fixture.Lit;
            }
            if (o["start"] is JsonObject so2) f.Start = new L2FixtureStart { Day = Known(Text(so2["day"]), " by day"), Night = Known(Text(so2["night"]), " by night") };
            else { var one = Known(Text(o["start"]), ""); f.Start = new L2FixtureStart { Day = one, Night = one }; }
            // The parts, by state.
            var parts = new List<(string, string)>();
            if (o["parts"] is JsonObject partStates)
                foreach (var (stateName, value) in partStates)
                {
                    if (f.StateIndex(stateName) is not (int k and >= 0)) { problems.Add($"fixture {name}: parts for '{stateName}', which is not one of its states; left out"); continue; }
                    IEnumerable<string> patterns = value is JsonArray pa ? pa.Select(Text).OfType<string>() : Text(value) is { } one ? new[] { one } : [];
                    foreach (var pattern in patterns)
                        if (pattern.Length > 0 && pattern != "*") parts.Add((f.States[k].Name, pattern));
                }
            list.Add(new Read(f, parts));
        }
        return list;
    }

    /// <summary>Whether <paramref name="mesh"/> is the mesh <paramref name="pattern"/> names: the same name, or, for a pattern ending in <c>*</c>, a name starting with the rest; case does not matter.</summary>
    public static bool Matches(string pattern, string mesh) =>
        pattern.EndsWith('*') ? mesh.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase) : string.Equals(pattern, mesh, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The fixture part of the mesh <paramref name="mesh"/>: the first fixture any of whose parts' patterns name it, and every state of
    /// that fixture whose patterns name it; null for a mesh no fixture names, which shows always.
    /// </summary>
    public static (int Fixture, List<string> States)? PartOf(IReadOnlyList<Read> fixtures, string mesh)
    {
        for (int f = 0; f < fixtures.Count; f++)
        {
            var states = fixtures[f].Parts.Where(p => Matches(p.Pattern, mesh)).Select(p => p.State).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (states.Count > 0) return (f, states);
        }
        return null;
    }

    /// <summary>
    /// The level's parts and each mesh's part: every mesh named by a fixture is given the part (1 and up) of its fixture and set of
    /// states, the same part for every mesh of the same pair, in the order met; a mesh no fixture names, 0.
    /// </summary>
    public static (List<L2FixturePart> Parts, int[] PartOfMesh) Parts(IReadOnlyList<Read> fixtures, IReadOnlyList<string> meshes)
    {
        var parts = new List<L2FixturePart>();
        var byKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var of = new int[meshes.Count];
        for (int m = 0; m < meshes.Count; m++)
        {
            if (PartOf(fixtures, meshes[m]) is not { } p) continue;
            string key = p.Fixture + ":" + string.Join(",", p.States.Order(StringComparer.OrdinalIgnoreCase));
            if (!byKey.TryGetValue(key, out int k))
            {
                parts.Add(new L2FixturePart { Fixture = p.Fixture, States = p.States });
                k = byKey[key] = parts.Count;
            }
            of[m] = k;
        }
        return (parts, of);
    }

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s.Trim() : null;

    static float? Number(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? (float)d : null;

    static Vector3? Three(JsonNode? n) =>
        n is JsonArray a && a.Count == 3 && Number(a[0]) is { } x && Number(a[1]) is { } y && Number(a[2]) is { } z ? new Vector3(x, y, z) : null;
}
