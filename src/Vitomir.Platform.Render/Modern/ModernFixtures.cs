// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// <b>The picture of a level's fixtures</b> (Vitomir's own; a request of the levels', stage 1): each fixture's lights eased to its state's
/// share of their brightness and its colour, and its parts drawn only in the states that list them (<see cref="Shown"/>, a draw's
/// <see cref="L2MeshDraw.Part"/>). The states are the world's, handed in each frame (<see cref="Follow"/>); with none handed in, each
/// fixture is in its start, by day or by night as the sun is. A light no fixture names burns as it always did. The flames' meshes
/// change at once; the light eases: a candle, lamp, lantern or torch going out in a fifth of a second, a fire falling to its embers
/// over three; a flame lit grows over half a second, a fire over two.
/// </summary>
internal sealed class ModernFixtures
{
    readonly IReadOnlyList<L2Fixture> fixtures;
    readonly List<L2FixturePart> parts;
    readonly List<ModernPointLight> lights;
    readonly (int Light, ModernPointLight Base)[][] own;   // each fixture's lights: their index in the scene's and as cooked
    readonly int[] current;
    readonly Vector3[][] drawn;   // each fixture's lights' colours as drawn now (eased)
    double? last;

    public ModernFixtures(L2Manifest manifest, IReadOnlyList<L2Light> levelLights, List<ModernPointLight> sceneLights, int firstLight)
    {
        fixtures = manifest.Fixtures ?? [];
        parts = manifest.FixtureParts ?? [];
        lights = sceneLights;
        own = new (int, ModernPointLight)[fixtures.Count][];
        for (int f = 0; f < fixtures.Count; f++)
        {
            var list = new List<(int, ModernPointLight)>();
            foreach (var name in fixtures[f].Lights)
                for (int i = 0; i < levelLights.Count; i++)
                    if (string.Equals(levelLights[i].Name, name, StringComparison.OrdinalIgnoreCase) && firstLight + i < sceneLights.Count)
                        list.Add((firstLight + i, sceneLights[firstLight + i]));
            own[f] = [.. list];
        }
        current = new int[fixtures.Count];
        drawn = [.. own.Select(o => new Vector3[o.Length])];
        Array.Fill(current, -1);
    }

    /// <summary>How many fixtures the level has.</summary>
    public int Count => fixtures.Count;

    /// <summary>The state fixture <paramref name="fixture"/> is drawn in now (−1 before the first frame).</summary>
    public int StateOf(int fixture) => current[fixture];

    /// <summary>Whether a draw of part <paramref name="part"/> is drawn now: always for 0; else while its fixture is in one of its part's states.</summary>
    public bool Shown(int part)
    {
        if (part <= 0 || part > parts.Count) return true;
        var p = parts[part - 1];
        if (p.Fixture < 0 || p.Fixture >= fixtures.Count || current[p.Fixture] < 0) return true;
        string state = fixtures[p.Fixture].States[current[p.Fixture]].Name;
        foreach (var s in p.States) if (string.Equals(s, state, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>
    /// This frame's states: <paramref name="wanted"/> by fixture (a missing entry or −1: its start, by night when
    /// <paramref name="night"/>); then each fixture's lights eased toward its state at <paramref name="seconds"/> of the clock.
    /// </summary>
    public void Follow(IReadOnlyList<int> wanted, bool night, double seconds)
    {
        float dt = last is { } before ? (float)Math.Clamp(seconds - before, 0, 1) : float.PositiveInfinity;
        last = seconds;
        for (int f = 0; f < fixtures.Count; f++)
        {
            var fx = fixtures[f];
            int s = f < wanted.Count && wanted[f] >= 0 && wanted[f] < fx.States.Count ? wanted[f]
                  : Math.Max(0, fx.StateIndex(night ? fx.Start.Night : fx.Start.Day));
            current[f] = s;
            var state = fx.States[s];
            bool fire = fx.Kind == "fire";
            for (int k = 0; k < own[f].Length; k++)
            {
                var (i, b) = own[f][k];
                float brightness = Max(b.Colour);
                // The state's share of the light's own colour, or its own colour at the light's brightness.
                var to = state.Colour is { Length: 3 } c ? new Vector3(c[0], c[1], c[2]) * brightness * state.Share : b.Colour * state.Share;
                // Brighter or darker: lit over half a second (a fire two), out over a fifth (a fire three); a step is the whole light's.
                bool rising = Max(to) > Max(drawn[f][k]);
                float over = rising ? (fire ? 2f : 0.5f) : (fire ? 3f : 0.2f);
                drawn[f][k] = float.IsInfinity(dt) ? to : Toward(drawn[f][k], to, brightness * dt / over);
                lights[i] = b with { Colour = drawn[f][k] };
            }
        }
    }

    /// <summary>
    /// The plumes of hot air over the fixtures burning now (the heat haze; <see cref="ModernHazeSource"/>) into <paramref name="into"/>
    /// (cleared first): one at each light of a <c>fire</c> or a <c>torch</c>, by its kind (<see cref="HazeOf"/>) and the share of its
    /// light it gives now as drawn (so a fire's haze dies down with its light). Lamps, lanterns and candles give none: their
    /// flames are small or behind glass.
    /// </summary>
    public void Haze(List<ModernHazeSource> into)
    {
        into.Clear();
        for (int f = 0; f < fixtures.Count; f++)
        {
            if (HazeOf(fixtures[f].Kind) is not { } plume) continue;
            for (int k = 0; k < own[f].Length; k++)
            {
                var (_, b) = own[f][k];
                float full = Max(b.Colour);
                float share = full > 0f ? Math.Clamp(Max(drawn[f][k]) / full, 0f, 1f) : 0f;
                if (share <= 0.02f) continue;
                into.Add(new ModernHazeSource(b.Position, plume.Radius * ModernMath.UnitsPerMetre, plume.Height * ModernMath.UnitsPerMetre,
                                              plume.Strength * share));
            }
        }
    }

    /// <summary>
    /// A kind's plume (meters, and its strength at full burn): a fire's (a cresset, a brazier, a hearth) wide and tall, a torch's
    /// narrower and half as strong; null for a kind that gives none.
    /// </summary>
    public static (float Radius, float Height, float Strength)? HazeOf(string kind) => kind switch
    {
        "fire" => (0.45f, 1.8f, 1f),
        "torch" => (0.16f, 0.9f, 0.5f),
        _ => null,
    };

    static float Max(Vector3 v) => MathF.Max(v.X, MathF.Max(v.Y, v.Z));

    /// <summary>A step of at most <paramref name="step"/> from <paramref name="from"/> toward <paramref name="to"/>, in each channel.</summary>
    static Vector3 Toward(Vector3 from, Vector3 to, float step)
    {
        var d = to - from;
        return from + Vector3.Clamp(d, new Vector3(-step), new Vector3(step));
    }
}
