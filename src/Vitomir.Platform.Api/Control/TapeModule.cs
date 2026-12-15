// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Control;

/// <summary>A module as a recording names it: its id, its version and the hash of its files (<c>ModuleLoader.FilesHash</c>).</summary>
[Preview]
public sealed record TapeModule(string Id, string Version, string Hash)
{
    /// <summary>
    /// Returns how the modules a game loads (<paramref name="here"/>, for game <paramref name="gameId"/>) differ from the ones a recording names
    /// (<paramref name="recorded"/>), in plain words. <paramref name="sameModules"/> is false when the ids, versions or order differ (a replay
    /// would mean nothing); a difference only in the file hashes leaves it true (the same versions rebuilt or edited, so the digests decide).
    /// </summary>
    [Preview]
    public static IReadOnlyList<string> Differences(string gameId, IReadOnlyList<TapeModule> here, IReadOnlyList<TapeModule> recorded, out bool sameModules)
    {
        var said = new List<string>();
        sameModules = true;
        if (recorded.Count == 0)
        {
            said.Add("the recording names no modules (it was made before recordings named them); checking it against this game's");
            return said;
        }
        foreach (var r in recorded)
        {
            var l = here.FirstOrDefault(h => h.Id == r.Id);
            if (l is null) { said.Add($"it was recorded with module {r.Id} {r.Version}, which game {gameId} does not load here"); sameModules = false; }
            else if (l.Version != r.Version) { said.Add($"module {r.Id} is version {l.Version} here and was {r.Version} when recorded"); sameModules = false; }
            else if (l.Hash != r.Hash) said.Add($"module {r.Id} {r.Version}'s files differ from the recording's (hash {Short(l.Hash)} here, {Short(r.Hash)} recorded)");
        }
        foreach (var l in here)
            if (!recorded.Any(r => r.Id == l.Id)) { said.Add($"module {l.Id} {l.Version} is loaded here and was not when recorded"); sameModules = false; }
        if (sameModules && !here.Select(h => h.Id).SequenceEqual(recorded.Select(r => r.Id)))
        {
            said.Add($"the modules load in another order here ({string.Join(", ", here.Select(h => h.Id))}) than recorded ({string.Join(", ", recorded.Select(r => r.Id))})");
            sameModules = false;
        }
        return said;
    }

    static string Short(string hash) => hash.Length > 12 ? hash[..12] : hash;
}
