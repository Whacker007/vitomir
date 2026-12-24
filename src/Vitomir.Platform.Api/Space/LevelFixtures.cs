// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json.Nodes;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Space;

/// <summary>
/// One of a level's lights a player can put out and light, as a game sees it (Vitomir's own; preview; the level's manifest's
/// <c>fixtures</c>): its name, kind (<c>candle</c>, <c>lamp</c>, <c>lantern</c>, <c>torch</c>, <c>fire</c>), its states by name
/// (<c>lit</c> first, <c>out</c> among them), the state it starts in by day and by night, what puts it out (<c>hand</c>,
/// <c>water</c>; empty for nothing), whether someone keeps it burning, and where a hand reaches for it (null: its flames).
/// </summary>
/// <param name="Name">Its name, unique in the level.</param>
/// <param name="Kind">Its kind: <c>candle</c>, <c>lamp</c>, <c>lantern</c>, <c>torch</c> or <c>fire</c>.</param>
/// <param name="States">Its states by name, <c>lit</c> first and <c>out</c> among them.</param>
/// <param name="StartDay">The state it starts in by day.</param>
/// <param name="StartNight">The state it starts in by night.</param>
/// <param name="PutOut">What puts it out (<c>hand</c>, <c>water</c>); empty for nothing.</param>
/// <param name="Kept">Whether someone keeps it burning.</param>
/// <param name="At">Where a hand reaches for it, in the level's frame; null for its flames.</param>
public sealed record SpaceFixture(string Name, string Kind, IReadOnlyList<string> States, string StartDay, string StartNight,
                                  IReadOnlyList<string> PutOut, bool Kept, Vector3? At)
{
    /// <summary>
    /// Each state's share of its lights' brightness, by the order of <see cref="States"/> (the manifest's; <c>lit</c> 1 and
    /// <c>out</c> 0 when it gives none). Empty: 1 for <c>lit</c>, 0 for every other.
    /// </summary>
    public IReadOnlyList<float> Shares { get; init; } = [];

    /// <summary>Its own lights (the level's placed lights it names), where they stand and how bright they are when it burns fully.</summary>
    public IReadOnlyList<SpaceLight> Lights { get; init; } = [];

    /// <summary>The share of its lights' brightness in state <paramref name="state"/> (an index of <see cref="States"/>; <see cref="Shares"/>).</summary>
    public float ShareOf(int state) =>
        (uint)state < (uint)Shares.Count ? Shares[state]
        : (uint)state < (uint)States.Count && string.Equals(States[state], "lit", StringComparison.OrdinalIgnoreCase) ? 1f : 0f;

    /// <summary>The index of the state named <paramref name="state"/> (case does not matter), or −1.</summary>
    public int StateIndex(string state)
    {
        for (int i = 0; i < States.Count; i++) if (string.Equals(States[i], state, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
}

/// <summary>
/// One of a level's placed lights, as a game sees it (Vitomir's own; a request of the levels').
/// </summary>
/// <param name="Position">Where it stands, meters in the level's frame.</param>
/// <param name="Brightness">How bright it is: its colour's brightest channel times its intensity, on the level's scale where the sun is 6 and a torch about 2.</param>
/// <param name="Range">How far it reaches before it has faded out, meters.</param>
public sealed record SpaceLight(Vector3 Position, float Brightness, float Range);

/// <summary>
/// <b>A level's lights a player can put out and light</b> (Vitomir's own; a request of the levels', stage 1; preview): the level's
/// fixtures (<see cref="ISpace.Fixtures"/>, <see cref="SpaceFixture"/>) and the state each is in, a service the game puts in its world. Each starts in its start for the hour
/// (<see cref="Start(float, int)"/>: by day, or by night when the sun is down); the game changes one with <see cref="Set"/>. The states are
/// the world's: in its digest, saved with it by fixture name (so a level cooked again keeps what it can), and handed to the
/// picture each frame (<see cref="States"/>, the frame's <c>FixtureStates</c>), which eases the lights to them and shows the parts
/// of each state. What puts a fixture out and when, being noticed and relighting are the game's rules, not this.
/// </summary>
public sealed class LevelFixtures : IDigestedService, IKeptState
{
    readonly int[] state;
    readonly long[] since;

    /// <summary>A level with none.</summary>
    public static LevelFixtures None => new([]);

    /// <summary>
    /// The level's fixtures (<see cref="ISpace.Fixtures"/>), each in its first state until <see cref="Start(float, int)"/> or
    /// <see cref="Set"/> puts it in another.
    /// </summary>
    public LevelFixtures(IReadOnlyList<SpaceFixture> fixtures)
    {
        Fixtures = fixtures;
        state = new int[fixtures.Count];
        since = new long[fixtures.Count];
    }

    /// <summary>The fixtures, in the manifest's order: a fixture's index is its number in <see cref="States"/>.</summary>
    public IReadOnlyList<SpaceFixture> Fixtures { get; }

    /// <summary>How many there are.</summary>
    public int Count => Fixtures.Count;

    /// <summary>The index of the fixture named <paramref name="name"/> (case does not matter), or −1.</summary>
    public int IndexOf(string name)
    {
        for (int i = 0; i < Fixtures.Count; i++) if (string.Equals(Fixtures[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    /// <summary>The state fixture <paramref name="fixture"/> is in, an index into its <see cref="SpaceFixture.States"/>.</summary>
    public int StateOf(int fixture) => state[fixture];

    /// <summary>The name of the state fixture <paramref name="fixture"/> is in.</summary>
    public string StateName(int fixture) => Fixtures[fixture].States[state[fixture]];

    /// <summary>The world's tick at which fixture <paramref name="fixture"/> last changed (0 for its start).</summary>
    public long Since(int fixture) => since[fixture];

    /// <summary>Every fixture's state, by its index: what the frame hands the picture.</summary>
    public IReadOnlyList<int> States => state;

    /// <summary>
    /// Puts fixture <paramref name="fixture"/> in <paramref name="stateName"/> (case does not matter) at tick <paramref name="tick"/>;
    /// false, changing nothing, for a state it doesn't have.
    /// </summary>
    public bool Set(int fixture, string stateName, long tick)
    {
        int s = Fixtures[fixture].StateIndex(stateName);
        if (s < 0) return false;
        if (s != state[fixture]) (state[fixture], since[fixture]) = (s, tick);
        return true;
    }

    /// <summary>Puts every fixture in its start for <paramref name="hour"/> on day <paramref name="dayOfYear"/> (<see cref="IsNight"/>).</summary>
    public void Start(float hour, int dayOfYear) => Start(IsNight(hour, dayOfYear));

    /// <summary>Puts every fixture in its start by night or by day (a game whose time is one of the two).</summary>
    public void Start(bool night)
    {
        for (int i = 0; i < Fixtures.Count; i++)
        {
            var f = Fixtures[i];
            state[i] = Math.Max(0, f.StateIndex(night ? f.StartNight : f.StartDay));
            since[i] = 0;
        }
    }

    /// <summary>The latitude the sun is worked out at, degrees north: Prague's and Vienna's, the levels' towns.</summary>
    public const float Latitude = 50f;

    /// <summary>
    /// Whether the sun is down at <paramref name="hour"/> (local solar time, 0 to 24) on day <paramref name="dayOfYear"/> at
    /// <see cref="Latitude"/>: its height under the horizon, from the day's declination. In mid-May that is from about 20:15 to 3:45.
    /// </summary>
    public static bool IsNight(float hour, int dayOfYear)
    {
        // The platform's own trigonometry (DetMath), so every machine starts the same fixtures.
        const float Degree = MathF.PI / 180f;
        float declination = -23.44f * DetMath.Cos(2f * MathF.PI / 365f * (dayOfYear + 10)) * Degree;
        float lat = Latitude * Degree, hourAngle = (hour - 12f) * 15f * Degree;
        float sinHeight = DetMath.Sin(lat) * DetMath.Sin(declination) + DetMath.Cos(lat) * DetMath.Cos(declination) * DetMath.Cos(hourAngle);
        return sinHeight < 0f;
    }

    /// <summary>A still's switch that puts every fixture in one state (<see cref="Ask"/>): <c>lit</c>, <c>out</c>, <c>start</c> or another.</summary>
    public const string AllSwitch = "--fixtures";

    /// <summary>A still's switch that puts one fixture in a state, <c>name=state</c>, as often as wanted (<see cref="Ask"/>).</summary>
    public const string OneSwitch = "--fixture";

    /// <summary>
    /// The states a still asks for (<c>--fixtures lit|out|start</c>, <c>--fixture name=state</c>, the levels' rule that every view is a
    /// switch): every fixture to <paramref name="all"/> when given (<c>start</c> leaves each at its start; a fixture without that state
    /// is left too), then each <paramref name="one"/>; what can't be done is said in <paramref name="problems"/>.
    /// </summary>
    public void Ask(string? all, IEnumerable<string> one, long tick, List<string> problems)
    {
        if (all is not null && !all.Equals("start", StringComparison.OrdinalIgnoreCase))
        {
            int moved = 0;
            for (int i = 0; i < Count; i++) if (Set(i, all, tick)) moved++;
            if (moved == 0 && Count > 0) problems.Add($"--fixtures {all}: no fixture has that state");
        }
        foreach (var ask in one)
        {
            int eq = ask.IndexOf('=');
            if (eq <= 0) { problems.Add($"--fixture {ask}: not name=state"); continue; }
            int f = IndexOf(ask[..eq].Trim());
            if (f < 0) { problems.Add($"--fixture {ask}: the level has no fixture {ask[..eq].Trim()}"); continue; }
            if (!Set(f, ask[(eq + 1)..].Trim(), tick))
                problems.Add($"--fixture {ask}: its states are {string.Join(", ", Fixtures[f].States)}");
        }
    }

    /// <summary>The states, in the fixtures' order.</summary>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(state.Length);
        for (int i = 0; i < state.Length; i++) { hash.Add(state[i]); hash.Add(since[i]); }
    }

    /// <summary>Each fixture's state and since, by its name.</summary>
    public JsonNode Keep()
    {
        var o = new JsonObject();
        for (int i = 0; i < Count; i++) o[Fixtures[i].Name] = new JsonObject { ["state"] = StateName(i), ["since"] = since[i] };
        return o;
    }

    /// <summary>The kept states, by name: a fixture the level no longer has, or a state it no longer has, is passed over.</summary>
    public void Restore(JsonNode kept)
    {
        if (kept is not JsonObject o) return;
        foreach (var (name, value) in o)
        {
            int f = IndexOf(name);
            if (f < 0 || value?["state"]?.GetValue<string>() is not { } s) continue;
            int k = Fixtures[f].StateIndex(s);
            if (k < 0) continue;
            state[f] = k;
            since[f] = value["since"] is JsonValue v && v.TryGetValue(out long t) ? t : 0;
        }
    }
}
