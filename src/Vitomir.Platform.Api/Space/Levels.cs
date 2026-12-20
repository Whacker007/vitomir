// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Space;

/// <summary>One of a level's areas that says what it means for the Masquerade: its name, its box and its kind.</summary>
[Preview]
public sealed record LevelPlace(string Name, TurnedBox Box, PlaceKind Kind)
{
    /// <summary>The box's volume (m³): when two places contain a point, the smaller one decides.</summary>
    public float Volume => Box.Size.X * Box.Size.Y * Box.Size.Z;
}

/// <summary>
/// A level's places, which the platform reads from a package's manifest: each area whose <c>masquerade</c> key is <c>"public"</c> or
/// <c>"free"</c> (the manifest keeps area keys it doesn't recognize), and the manifest's own top-level <c>masquerade</c> for the
/// whole level (the cook doesn't carry one over from a layout today; an area covering the whole level does the same thing).
/// <see cref="At"/> answers for a point: the <b>smallest</b> marked area containing it decides (a public square inside a free
/// district is public; between two of the same size, public wins), or else the level's own value, or else <b>public</b>. A value
/// that is neither word is reported once as a problem (<see cref="Problems"/>) and the area counts as unmarked. Read-only while the
/// world runs; the boxes' rotations are worked out once with <see cref="Core.DetMath"/> (<see cref="TurnedBox"/>), so the answer is
/// the same on every machine.
/// </summary>
[Preview]
public sealed class LevelPlaces
{
    /// <summary>The key an area (or the manifest) uses for it.</summary>
    public const string Key = "masquerade";

    readonly LevelPlace[] places;

    /// <summary>A level with no marked places: public everywhere.</summary>
    public static LevelPlaces None { get; } = new([], null, []);

    /// <summary>Returns a level that is the same kind of place everywhere (for a ground built in code).</summary>
    public static LevelPlaces All(PlaceKind kind) => new([], kind, []);

    LevelPlaces(LevelPlace[] places, PlaceKind? whole, IReadOnlyList<string> problems)
    {
        this.places = places;
        Whole = whole;
        Problems = problems;
    }

    /// <summary>The marked areas, smallest first (the order <see cref="At"/> tries them in).</summary>
    public IReadOnlyList<LevelPlace> Places => places;

    /// <summary>What the manifest says about the whole level, or null when it says nothing.</summary>
    public PlaceKind? Whole { get; }

    /// <summary>What was wrong with the marks (a value neither <c>public</c> nor <c>free</c>), one line each.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Returns public or free at <paramref name="point"/> (meters, in the level's frame).</summary>
    public PlaceKind At(Vector3 point)
    {
        for (int i = 0; i < places.Length; i++)
            if (places[i].Box.Contains(point)) return places[i].Kind;
        return Whole ?? PlaceKind.Public;
    }

    /// <summary>Returns the name of the place that decides at <paramref name="point"/>: an area's name, <c>the level</c>, or <c>unmarked</c>.</summary>
    public string NameAt(Vector3 point)
    {
        for (int i = 0; i < places.Length; i++)
            if (places[i].Box.Contains(point)) return places[i].Name;
        return Whole is null ? "unmarked" : "the level";
    }

    /// <summary>Returns a place's word as the files and the status line write it.</summary>
    public static string Word(PlaceKind kind) => kind == PlaceKind.Free ? "free" : "public";

    /// <summary>
    /// Creates places from areas (a manifest's, as the platform reads it, with any problems in its marks; also for tests and tools):
    /// the areas as given, smallest first, public first among areas of the same size, then in the order given.
    /// </summary>
    public static LevelPlaces Of(IEnumerable<LevelPlace> places, PlaceKind? whole = null, IReadOnlyList<string>? problems = null)
    {
        var list = places.Select((p, i) => (Place: p, Index: i)).ToList();
        list.Sort((x, y) =>
        {
            int c = x.Place.Volume.CompareTo(y.Place.Volume);
            if (c != 0) return c;
            c = x.Place.Kind.CompareTo(y.Place.Kind);
            return c != 0 ? c : x.Index.CompareTo(y.Index);
        });
        return new LevelPlaces([.. list.Select(l => l.Place)], whole, problems ?? []);
    }
}

/// <summary>
/// A level's starts: its anchors of kind <c>start</c>, in the manifest's order, and the start a player asks for (the program's
/// <c>--start</c>). A whole number is an index into them, clamped to the list's ends; anything else is a start's name (the proving
/// ground's <c>mantle</c> or <c>kerbs-0.35</c>), compared case-insensitively, taking the first with that name. A name the level
/// doesn't have is refused, listing the names it does have, in order.
/// </summary>
[Preview]
public static class LevelStarts
{
    /// <summary>The anchor kind of a start.</summary>
    public const string Kind = "start";

    /// <summary>Returns the level's starts, in order.</summary>
    public static IEnumerable<LevelAnchor> Of(ISpace level) => level.Anchors.Where(a => a.Kind == Kind);

    /// <summary>Finds the start <paramref name="text"/> names in <paramref name="level"/>; returns false, with the refusal's words, when it names none.</summary>
    public static bool TryFind(ISpace level, string? text, out int index, out string error)
    {
        var starts = Of(level).ToList();
        text = text?.Trim() ?? "";
        error = "";
        if (text.Length == 0) { index = 0; return true; }
        if (int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int number))
        {
            index = Math.Clamp(number, 0, Math.Max(0, starts.Count - 1));
            return true;
        }
        for (index = 0; index < starts.Count; index++)
            if (string.Equals(starts[index].Name, text, StringComparison.OrdinalIgnoreCase)) return true;
        index = 0;
        error = starts.Count == 0
            ? $"--start {text}: the level {level.Name} has no starts"
            : $"--start {text}: the level {level.Name} has no start of that name; its starts are: {string.Join(", ", starts.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase))}";
        return false;
    }
}

/// <summary>
/// The grounds built in code that the platform's levels can open: a level name <c>builtin:&lt;name&gt;</c> instead of a package's
/// folder. <b>The range</b> (<see cref="Range"/>) is a flat, open lane with no walls (<see cref="RangeArea"/>), a free place for the
/// Masquerade, with one start and navigation over the whole area; it has nothing to draw.
/// </summary>
[Preview]
public static class BuiltInGround
{
    /// <summary>The prefix every such name begins with.</summary>
    public const string Prefix = "builtin:";

    /// <summary>The range's level name.</summary>
    public const string Range = "builtin:range";

    /// <summary>The range's floor, in meters in the level's frame (+Z up): x 0 to 170, y −6 to 24, z 0.</summary>
    public static readonly (float X0, float X1, float Y0, float Y1, float Z) RangeArea = (0f, 170f, -6f, 24f, 0f);

    /// <summary>Returns whether <paramref name="level"/> names a ground built in code.</summary>
    public static bool Is(string? level) => level is not null && level.StartsWith(Prefix, StringComparison.Ordinal);
}

/// <summary>
/// Opens levels for a game: a level package's folder, or a ground built in code (its name begins with <c>builtin:</c>), opened in the
/// form the game queries (<see cref="ISpace"/>, with its navigation, places, exits and anchors). The platform's level space is behind
/// it; the program offers it to the Reimagined game.
/// </summary>
[Preview]
public interface ILevelSpaces
{
    /// <summary>Returns whether <paramref name="level"/> names a ground built in code (<c>builtin:…</c>).</summary>
    bool IsBuiltIn(string? level);

    /// <summary>Returns whether <paramref name="folder"/> holds a level package (its manifest).</summary>
    bool IsPackage(string folder);

    /// <summary>Opens the level <paramref name="level"/> names; throws an <see cref="IOException"/>, <see cref="InvalidDataException"/> or <see cref="UnauthorizedAccessException"/> when it can't be read.</summary>
    ISpace Open(string level);
}
