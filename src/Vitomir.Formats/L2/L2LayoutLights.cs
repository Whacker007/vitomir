// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json.Nodes;

namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: the lights a generator's layout places (<c>layout.json</c>'s <c>lights</c>;
/// areas). Until now a cooked level's only lights were the cook's own torches, one of a
/// fixed strength at every cluster of flame-colored triangles; a room needs lights that are placed and
/// measured -- the forge's fire lighting the workshop from before the hearth, a lantern's light under its
/// lantern -- so the layout may list them:
/// <c>{"name": "smithy_forge", "position": [x, y, z], "colour": [r, g, b], "intensity": 3, "range": 11}</c>,
/// meters in the level's frame, the intensity in the renderer's units (the irradiance a meter away, the looks'
/// suns being about 6), the range where it reaches nothing; <c>"shadows": false</c> for a small light (a candle, a votive
/// lamp) that lights but never takes one of the renderer's few shadowed lights (a missing key: it may); <c>"clear": m</c>, meters
/// round the light within which nothing casts its shadow, for a fixture's own pan, ring or chains close round its flame (a
/// missing key: none; up to <see cref="MaxClear"/>; a wall nearer the light than it lets the light through within it, so keep
/// it under the light's distance to any wall); <c>"size": m</c>, the flame's or the glass's own size (a radius, meters), which makes
/// the edge of its shadow soft as a real flame's is (a candle 0.03, a torch 0.05, a lantern's glass 0.1, a cresset's fire 0.25; a
/// missing key: the renderer's own, 3 cm; up to <see cref="MaxSize"/>); <c>"clearPlane": [nx, ny, nz, d]</c>, the wall a fixture
/// is fixed to (its normal toward the light, any length, and its offset, meters: a point p is on the light's side when
/// <c>n·p + d</c> is above 0), so that within the clearance only what is on the light's side of that wall, by more than
/// <see cref="ClearPlaneMargin"/>, is left out and the wall casts as ever (a wall torch's clearance can then reach past its
/// wall; a missing key, or a normal of nought: all within the clearance left out). They go into the cells' <c>LITE</c> chunks beside
/// the torches, and a torch nearer than <see cref="Join"/> to a placed light is left out: the placed light is
/// that flame's.
/// </summary>
public static class L2LayoutLights
{
    /// <summary>How near a placed light a flame's own torch is taken to be the same light, meters (Vitomir's own: the cook's own distance for joining flames).</summary>
    public const float Join = 0.6f;
    /// <summary>The reach of a placed light that gives none, meters (Vitomir's own: the torches').</summary>
    public const float DefaultRange = 8f;
    /// <summary>The largest clearance round a light, meters (Vitomir's own: a hanging wheel's ring of candles).</summary>
    public const float MaxClear = 1f;
    /// <summary>The largest size of a light, meters (Vitomir's own: a bonfire's).</summary>
    public const float MaxSize = 0.5f;
    /// <summary>How far on the light's side of a clearance's plane a caster must be to be left out, meters (the renderer's).</summary>
    public const float ClearPlaneMargin = 0.005f;

    /// <summary>The layout's lights; those without a name, a position of three finite numbers or an intensity above zero are left out.</summary>
    public static List<L2Light> FromLayout(JsonNode? layout)
    {
        var lights = new List<L2Light>();
        if (layout?["lights"] is not JsonArray list) return lights;
        foreach (var node in list)
        {
            if (node is not JsonObject o || Text(o["name"]) is not { Length: > 0 } name || Three(o["position"]) is not { } position) continue;
            if (Number(o["intensity"]) is not { } intensity || intensity <= 0) continue;
            var colour = Three(o["colour"]) ?? Vector3.One;
            float range = Number(o["range"]) is { } r && r > 0 ? r : DefaultRange;
            bool shadows = o["shadows"] is not JsonValue sv || !sv.TryGetValue(out bool cast) || cast;
            float clear = Number(o["clear"]) is { } c && c > 0 ? MathF.Min(c, MaxClear) : 0f;
            float size = Number(o["size"]) is { } z && z > 0 ? MathF.Min(z, MaxSize) : 0f;
            lights.Add(new L2Light(name, L2Light.Point, position, colour, intensity, range, shadows, clear, size, Plane(o["clearPlane"])));
        }
        return lights;
    }

    /// <summary>A clearance's plane (<c>[nx, ny, nz, d]</c>), its normal made a unit one and its offset with it; zeros for none or a normal of nought.</summary>
    static Vector4 Plane(JsonNode? node)
    {
        if (node is not JsonArray a || a.Count != 4) return Vector4.Zero;
        var v = new float[4];
        for (int k = 0; k < 4; k++) if (Number(a[k]) is { } f && float.IsFinite(f)) v[k] = f; else return Vector4.Zero;
        float length = MathF.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
        return length > 1e-6f ? new Vector4(v[0], v[1], v[2], v[3]) / length : Vector4.Zero;
    }

    /// <summary>The cook's torches and the layout's lights together: each torch nearer than <see cref="Join"/> to a placed light left out, the placed lights after the rest.</summary>
    public static List<L2Light> With(IReadOnlyList<L2Light> torches, IReadOnlyList<L2Light> placed) =>
        [.. torches.Where(t => !placed.Any(p => Vector3.Distance(p.Position, t.Position) < Join)), .. placed];

    /// <summary>
    /// Vitomir's own: the street's lanterns by day. 1.1 has two Old Towns, the day one with unlit lanterns
    /// (<c>lantern1_off</c>) and no light at them, the night one with lit ones; a generated level has one layout
    /// with a date, and the generator says in <c>layout.json</c>'s <c>lanterns</c> whether its street lanterns
    /// burn at that date: <c>{"state": "out", "reason": "…", "flames": [[x, y, z], …]}</c>, the flames' places
    /// in meters. This is the reason when they are out, and null when they burn or the layout says nothing.
    /// </summary>
    public static string? LanternsOut(JsonNode? layout) =>
        layout?["lanterns"] is JsonObject o && Text(o["state"]) == "out" ? Text(o["reason"]) ?? "the layout says so" : null;

    /// <summary>Where the layout's street lanterns' flames are (or would be, unlit): <c>lanterns.flames</c>; those that are not three finite numbers are left out.</summary>
    public static List<Vector3> LanternFlames(JsonNode? layout) =>
        layout?["lanterns"]?["flames"] is JsonArray list ? [.. list.Select(Three).OfType<Vector3>()] : [];

    /// <summary>
    /// The cook's torches without those at an unlit lantern: a torch nearer than <see cref="Join"/> to one of the
    /// <paramref name="flames"/> is left out. The generator builds an unlit lantern without a flame, so there is
    /// normally none to leave out; this holds for a scene whose lanterns still carry one.
    /// </summary>
    public static List<L2Light> WithoutLanterns(IReadOnlyList<L2Light> torches, IReadOnlyList<Vector3> flames) =>
        [.. torches.Where(t => !flames.Any(f => Vector3.Distance(f, t.Position) < Join))];

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s : null;
    static float? Number(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? (float)d : null;
    static Vector3? Three(JsonNode? n) =>
        n is JsonArray { Count: 3 } a && Number(a[0]) is { } x && Number(a[1]) is { } y && Number(a[2]) is { } z ? new Vector3(x, y, z) : null;
}
