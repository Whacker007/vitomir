// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Space;

/// <summary>
/// A level's places, read from its package's manifest (Vitomir's own; the data is the API's <see cref="LevelPlaces"/>): each area whose
/// <c>masquerade</c> key says <c>"public"</c> or <c>"free"</c> (the manifest keeps an area's keys it doesn't know,
/// <see cref="L2Area.Unknown"/>), and the manifest's own top-level <c>masquerade</c> for the whole level. A value that is neither word is a
/// problem reported once, and the area counts as unmarked; an area whose box isn't sound is passed over.
/// </summary>
public static class LevelPlacesReading
{
    /// <summary>Returns the places of a manifest.</summary>
    public static LevelPlaces From(L2Manifest manifest)
    {
        var problems = new List<string>();
        PlaceKind? whole = Read(manifest.Unknown, "the level", problems);
        var found = new List<LevelPlace>();
        foreach (var a in manifest.Areas ?? [])
        {
            if (Read(a.Unknown, $"area {a.Name}", problems) is not { } kind) continue;
            if (SpaceBoxes.From(a.Box) is not { } box) { problems.Add($"area {a.Name}: its box is not sound; its masquerade mark is passed over"); continue; }
            found.Add(new LevelPlace(a.Name, box, kind));
        }
        if (whole is null && found.Count == 0 && problems.Count == 0) return LevelPlaces.None;
        return LevelPlaces.Of(found, whole, problems);   // the smallest first; of one size, public first; then the manifest's order
    }

    static PlaceKind? Read(Dictionary<string, JsonElement>? keys, string what, List<string> problems)
    {
        if (keys is null || !keys.TryGetValue(LevelPlaces.Key, out var v)) return null;
        string? word = v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        switch (word)
        {
            case "public": return PlaceKind.Public;
            case "free": return PlaceKind.Free;
            default:
                problems.Add($"{what}: masquerade is {v.GetRawText()}, which is neither \"public\" nor \"free\"; it is taken as unmarked (public unless another place says otherwise)");
                return null;
        }
    }
}

/// <summary>The platform's levels for a game (<see cref="ILevelSpaces"/>): a package by <see cref="LevelSpace.Open"/>, a ground built in code by <see cref="BuiltInGrounds"/>.</summary>
public sealed class LevelSpaces : ILevelSpaces
{
    public bool IsBuiltIn(string? level) => BuiltInGrounds.Is(level);

    public bool IsPackage(string folder) => File.Exists(Path.Combine(folder, "level.json"));

    public ISpace Open(string level) => BuiltInGrounds.Is(level) ? BuiltInGrounds.Open(level) : LevelSpace.Open(level);
}
