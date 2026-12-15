// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The override report: for every file and every patched entry that more than one source supplies, which sources supply it, in order, and which wins.
using Vitomir.Formats;

namespace Vitomir.Platform.PlayerModules;

/// <summary>One source of a file or an entry: <c>1.1</c> or a module's id, and what it does there (<c>gives it whole</c>, <c>sets 3</c>).</summary>
/// <param name="Used">False when a later module's whole file replaces this module's patch, so that it isn't used at all.</param>
/// <param name="Patch">Whether it is a module's patch (otherwise a file supplied whole, or 1.1's).</param>
public sealed record OverrideStep(string Source, string Does, bool Used = true, bool Patch = false);

/// <summary>
/// One line of the override report: a file (<see cref="Entry"/> is null) or one entry of a patched file, the sources that supply it in
/// the order they apply (1.1's first, then each module in load order), and the one whose file or value the game uses.
/// </summary>
public sealed record OverrideLine(string Path, string? Entry, IReadOnlyList<OverrideStep> Steps, string Winner)
{
    /// <summary>How many modules supply it (not counting 1.1's own).</summary>
    public int Modules => Steps.Count(s => s.Source != OverrideReport.Base);

    /// <summary>
    /// Whether two or more modules supply it: a clash, with the later one winning (for an entry, two modules' patches that are used; a
    /// patch over a module's whole file is how layering works, not a clash).
    /// </summary>
    public bool Clash => Entry is null
        ? Steps.Count(s => s.Source != OverrideReport.Base) > 1
        : Steps.Where(s => s.Patch && s.Used).Select(s => s.Source).Distinct().Count() > 1;

    /// <summary>The modules whose patches supply it, in order, whether used or not.</summary>
    public IEnumerable<string> Patchers => Steps.Where(s => s.Patch).Select(s => s.Source).Distinct();

    /// <summary>The line as the command line writes it: <c>misc/game.ndd [discipline Feed] cast: 1.1's, then aor sets 3, then mine sets 4 → mine</c>.</summary>
    public string Text =>
        $"{Path}{(Entry is null ? "" : " " + Entry)}: "
        + string.Join(", then ", Steps.Select(s => s.Source == OverrideReport.Base ? "1.1's" : $"{s.Source} {s.Does}{(s.Used ? "" : " (not used)")}"))
        + $" -> {(Winner == OverrideReport.Base ? "1.1's" : Winner + "'s")}";
}

/// <summary>
/// The override report (since 1.2.0; modeled on how MechWarrior 5 Mercenaries' mod loader shows it). For the enabled modules, in load
/// order, it lists every file that more than one source supplies (1.1 and the modules, or two modules) and every entry of a patched file,
/// with the sources in the order they apply and which one the game uses. A file a module supplies whole replaces it, <b>along with every
/// earlier module's patch of it</b>: only the patches of the modules after it apply (as the game reads it, <c>GameFiles.PatchesOf</c>).
/// 1.1's own file is named as one source, whatever form Vitomir reads it in (its archives, or the recooked text made from them).
/// <see cref="Clashes"/> are what the module check warns about. [Q164]
/// </summary>
public sealed class OverrideReport
{
    /// <summary>The name of the base game's own source.</summary>
    public const string Base = "1.1";

    public IReadOnlyList<OverrideLine> Lines { get; }

    /// <summary>The patches that couldn't be read (a module error the import already names): skipped here, and reported once each.</summary>
    public IReadOnlyList<string> Unread { get; }

    OverrideReport(List<OverrideLine> lines, List<string> unread) { Lines = lines; Unread = unread; }

    /// <summary>The lines that two or more modules supply: what the module check warns about.</summary>
    public IEnumerable<OverrideLine> Clashes => Lines.Where(l => l.Clash);

    /// <summary>Returns the report for the modules of <paramref name="layers"/>, in their load order.</summary>
    public static OverrideReport Of(LayeredFiles layers, CancellationToken cancel = default)
    {
        var lines = new List<OverrideLine>();
        var unread = new List<string>();
        int count = layers.Modules.Count;

        // ---- files supplied whole ------------------------------------------------------------------------------------------------------
        var whole = new SortedDictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < count; i++)
            foreach (var path in layers.FilesOf(i).Keys)
                if (TextPatch.Patched(path) is null)
                {
                    if (!whole.TryGetValue(path, out var who)) whole[path] = who = [];
                    who.Add(i);
                }
        foreach (var (path, who) in whole)
        {
            cancel.ThrowIfCancellationRequested();
            bool inBase = layers.Below(path, 0) == LayeredFiles.Base;
            if (who.Count + (inBase ? 1 : 0) < 2) continue;
            var steps = new List<OverrideStep>();
            if (inBase) steps.Add(new(Base, "gives it"));
            steps.AddRange(who.Select(i => new OverrideStep(layers.Name(i), "gives it whole")));
            lines.Add(new(path, null, steps, layers.Name(who[^1])));
        }

        // ---- patched files, entry by entry ---------------------------------------------------------------------------------------------
        var patched = new SortedDictionary<string, List<(int Layer, string ModulePath)>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < count; i++)
            foreach (var path in layers.FilesOf(i).Keys)
                if (TextPatch.Patched(path) is { } target && TextPatch.FormOf(target) != TextPatch.Form.None)
                {
                    if (!patched.TryGetValue(target, out var who)) patched[target] = who = [];
                    who.Add((i, path));
                }
        foreach (var (target, who) in patched)
        {
            cancel.ThrowIfCancellationRequested();
            // Under the patches: the last module before them that supplies the file whole, or else 1.1's (when it has it).
            int under = LayeredFiles.Base;
            bool any = false;
            foreach (var candidate in WholeForms(target))
                if (layers.Owner(candidate) is { } o && (!any || o > under)) { under = o; any = true; }
            var changes = new List<(int Layer, TextPatch.Change Change, bool Used)>();
            foreach (var (layer, modulePath) in who)
            {
                bool used = layer > under;                                     // the base game's is -1: under every module
                if (layers.Read(modulePath, layer) is not { } bytes) continue;
                try
                {
                    foreach (var c in TextPatch.Changes(target, bytes, $"{layers.Name(layer)}: {modulePath}"))
                        changes.Add((layer, c, used));
                }
                catch (InvalidDataException e) { unread.Add(e.Message); }
            }
            // An entry for each change of its own (a key, a section taken out, the record taken out), in the order first met; another module's
            // change that touches it (the same key, or its section or record taken out) is also one of its steps.
            var entries = new List<TextPatch.Change>();
            foreach (var (_, c, _) in changes)
                if (!entries.Any(e => Same(e, c))) entries.Add(c);
            foreach (var entry in entries)
            {
                var steps = new List<OverrideStep>();
                if (any) steps.Add(under == LayeredFiles.Base ? new(Base, "gives it") : new(layers.Name(under), "gives the file whole"));
                string? winner = any ? layers.Name(under) : null;
                foreach (var (layer, c, used) in changes.Where(x => x.Change.Meets(entry)))
                {
                    steps.Add(new(layers.Name(layer), Same(c, entry) ? c.Does : $"{c.Does} ({c.Entry})", used, Patch: true));
                    if (used) winner = layers.Name(layer);
                }
                if (steps.Count < 2) continue;                                  // one source alone (a file no layer has, made by one patch)
                lines.Add(new(target, entry.Entry, steps, winner ?? Base));
            }
        }
        return new(lines, unread);
    }

    static bool Same(TextPatch.Change a, TextPatch.Change b) =>
        string.Equals(a.Section, b.Section, StringComparison.OrdinalIgnoreCase) && string.Equals(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the paths that supply a patched file whole: the file's own, and, for a template's text or a scene's or camera path's text, the
    /// binary the original game keeps it in (<c>misc/Templates/darkAges.not</c>, <c>scenes/P1_HAVN.nsd</c>).
    /// </summary>
    internal static IEnumerable<string> WholeForms(string target)
    {
        yield return target;
        var parts = target.Split('/');
        if (parts.Length == 4 && parts[1].Equals("Templates", StringComparison.OrdinalIgnoreCase))
            yield return $"{parts[0]}/{parts[1]}/{parts[2]}.not";
        else if (parts.Length == 2 && target.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
        {
            string stem = target[..^4];
            if (parts[0].Equals("scenes", StringComparison.OrdinalIgnoreCase)) yield return stem + ".nsd";
            else if (parts[0].Equals("paths", StringComparison.OrdinalIgnoreCase)) yield return stem + ".ncp";
        }
    }
}
