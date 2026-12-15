// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The game's string table, as the engine holds it: several `.nls` files stacked into one lookup.
//
// The string tables' loader reads **system, game, effects, chronicles** at start-up (then any table whose name
// begins with an underscore, a mod's: `Strings.Underscored`) and keeps a
// register of which files are in, so a chronicle's own table can be added later without reloading
// the rest. The important property: **the first file to state a key
// wins**, because the hash map refuses a key it already holds rather than replacing it.
//
// The tables go into the program's strings (`IStrings`, given at the services door: Q277 (a)), each `.nls` a table of no
// language put with `Add`, whose rule is the same: the first table to state an id keeps it; the program takes a run's tables
// away as the next run starts. A run with no program's strings (a tool's, a test's) holds them itself (`OwnTables`, the same
// rule). This class keeps what is the original game's own: which files, in which order, the upper-casing of a key, the
// formatting of its `%` slots.
using Vitomir.Engine.Vfs;
using Vitomir.Formats;
using Vitomir.Platform.Text;

namespace Vitomir.Engine.Ui;

/// <summary>Every loaded `.nls`, stacked. Ask it for a key; it answers the key back if nothing has it.</summary>
public sealed class Strings
{
    readonly IStrings service;
    readonly HashSet<string> ids = new(StringComparer.Ordinal);
    readonly List<string> loaded = [];
    readonly GameFiles files;

    /// <summary>Files that were asked for and are not in the install.</summary>
    public IReadOnlyList<string> Missing => missing;
    readonly List<string> missing = [];

    /// <summary>Names of the tables that are in, in load order.</summary>
    public IReadOnlyList<string> Loaded => loaded;

    /// <summary>How many ids the tables this put state.</summary>
    public int Count => ids.Count;

    /// <summary>The strings the tables are in: the program's (a game's run under the program), or their own.</summary>
    public IStrings Service => service;

    /// <summary>The owner the original game's tables are put under.</summary>
    public const string Owner = "classic";

    /// <summary>
    /// Loads the four the engine loads at start-up, in its order, then <b>every table in `strings\` whose name begins with an
    /// underscore</b> (<see cref="Underscored"/>). Into <paramref name="into"/>, else the program's strings
    /// (<see cref="PlatformDoor.Strings"/>), else tables of its own.
    /// </summary>
    public Strings(GameFiles files, IStrings? into = null)
    {
        this.files = files;
        service = into ?? PlatformDoor.Strings ?? new OwnTables();
        foreach (var name in NlsFile.Startup) Add(name);
        foreach (var name in Underscored(files)) Add(name);
    }

    /// <summary>
    /// A mod's own string table, by its name alone: as the game starts, after the four, 1.1 lists the `strings` folder's
    /// `.nls` files and loads each whose name begins with `_`, a hook no shipped file uses and mods do — Age of Redemption's
    /// `_aorMod.nls` (its disciplines' messages, `RPG_DISC_NOBLOODHEALINGSLOW` among them, which showed as the bare key until
    /// ). Loaded after the four, so a key the game states keeps the game's text, as for any later table. In name order.
    /// </summary>
    public static IEnumerable<string> Underscored(GameFiles files) =>
        files.List(NlsFile.Folder)
             .Select(path => path.Replace('\\', '/')[NlsFile.Folder.Length..])
             .Where(name => !name.Contains('/') && name.StartsWith('_') && name.EndsWith(NlsFile.Extension, StringComparison.OrdinalIgnoreCase))
             .Select(name => name[..^NlsFile.Extension.Length])
             .Distinct(StringComparer.OrdinalIgnoreCase)
             .Order(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds one more table — a chronicle's own, or a mod's. It cannot overwrite what is already
    /// here, which is the engine's behavior and not a simplification: see the file header.
    /// </summary>
    public bool Add(string name)
    {
        if (loaded.Contains(name, StringComparer.OrdinalIgnoreCase)) return true;
        string path = NlsFile.PathFor(name);
        if (!files.TryRead(path, out var data)) { missing.Add(path); return false; }

        var table = NlsTables.Table(NlsFile.Read(data, path), path, Owner);
        service.Add(table);
        ids.UnionWith(table.Entries.Keys);
        loaded.Add(name);
        return true;
    }

    /// <summary>
    /// Everything a chronicle's <b>metafile</b> declares, in the order it declares it. That is where
    /// the list actually lives — `Chronicles/&lt;name&gt;.nmf`, one `NLS` line per table — which settles
    /// a question that had been on the deferred list since the format was decoded.
    ///
    /// <b>And it is not one table per chronicle.</b> `vienna.nmf` names one `NLS`, but the shape is a list and a mod
    /// will use it; the four the engine loads at start-up are stacked before any of these.
    /// </summary>
    public int AddFrom(NmfFile? meta)
    {
        int added = 0;
        foreach (var name in meta?.Nls ?? [])
            if (Add(name)) added++;
        return added;
    }

    /// <summary>The text for a key, or null when nothing states it.</summary>
    public string? Find(string key) => service.Find(key.ToUpperInvariant());

    /// <summary>
    /// What the panes bind to. An unknown key comes back <b>as itself</b> rather than as an empty
    /// box — which is how `UI_STATUS_HUMAN0` was visible on the character sheet at all, and is
    /// worth keeping: a missing string should look missing.
    /// </summary>
    public string this[string key] => Find(key) ?? key;

    /// <summary>
    /// `FormatNLS`: the text of <paramref name="id"/> with its `%X` slots filled from
    /// <paramref name="format"/>, which is a run of `%` + key letter + value — the discipline
    /// messages pass `"%C" + casterName + "%d" + disciplineName` into `RPG_DISCMSG_CASTS`'s
    /// "%C uses Discipline %d."
    /// <list type="bullet">
    /// <item>a key that is an <b>upper-case</b> letter puts its value in as it is (`isupper`);
    /// any other key's value is itself looked up as a string id — so `%d` turns the discipline's
    /// name into its localized one — and a value that is no id goes in as itself;</item>
    /// <item>a slot whose key the format does not give comes out as nothing;</item>
    /// <item>an id that is in no table is its own text, as everywhere else.</item>
    /// </list>
    /// With no format at all (null) it is the plain lookup, blanks and all (the lookup's half); an
    /// empty one still drops every blank.
    /// </summary>
    public static string Format(Func<string, string?> find, string id, string? format)
    {
        string text = find(id) ?? id;
        if (format is null) return text;
        // The format's pairs: `%` and a key letter, then the value up to the next `%`.
        var pairs = new List<(char Key, string Value)>();
        for (int i = 0; i + 1 < format.Length;)
        {
            char key = format[i + 1];
            int start = i + 2, end = start;
            while (end < format.Length && format[end] != '%') end++;
            pairs.Add((key, start <= format.Length ? format[Math.Min(start, format.Length)..end] : ""));
            i = end;
        }
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < text.Length;)
        {
            if (text[i] != '%') { sb.Append(text[i++]); continue; }
            if (i + 1 >= text.Length) break;
            char key = text[i + 1];
            i += 2;
            foreach (var (k, v) in pairs)
            {
                if (k != key) continue;
                sb.Append(char.IsAsciiLetterUpper(key) ? v : find(v) ?? v);
                break;
            }
        }
        return sb.ToString();
    }
}

/// <summary>The original game's string tables (<c>.nls</c>) as the platform's strings hold tables: a table of no language, its ids as the file keeps them.</summary>
public static class NlsTables
{
    public static StringTable Table(NlsFile file, string name, string owner) =>
        new(name, owner, null, file.Entries);
}

/// <summary>
/// The game's own tables as strings (<see cref="IStrings"/>): tables of no language, the first to state an id keeping it (the
/// original game's rule, and the platform's <c>Add</c>), an override recorded as the platform's are. What <see cref="Strings"/>
/// holds the original game's tables in.
/// </summary>
sealed class OwnTables : IStrings
{
    readonly Dictionary<string, (string Text, string Table)> entries = new(StringComparer.Ordinal);
    readonly List<StringTable> tables = [];
    readonly List<bool> overriding = [];
    readonly List<StringOverride> overrides = [];

    public string Language => "en";
    public string BaseLanguage => "en";
    public IReadOnlyList<StringTable> Tables => tables;
    public IReadOnlyList<StringOverride> Overrides => overrides;

    /// <summary>How many ids the tables state.</summary>
    public int Count => entries.Count;

    public void Withdraw(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var kept = tables.Zip(overriding).Where(t => t.First.Owner != owner).ToList();
        tables.Clear();
        overriding.Clear();
        entries.Clear();
        overrides.Clear();
        foreach (var (t, over) in kept)
            if (over) Override(t);
            else Add(t);
    }

    public string? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return entries.TryGetValue(id, out var e) ? e.Text : null;
    }

    public string this[string id] => Find(id) ?? id;

    public void Add(StringTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var (id, text) in table.Entries) entries.TryAdd(id, (text, table.Name));
        tables.Add(table);
        overriding.Add(false);
    }

    public void Override(StringTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var (id, text) in table.Entries)
        {
            if (entries.TryGetValue(id, out var was) && was.Text != text) overrides.Add(new StringOverride(id, table.Language, table.Name, was.Table));
            entries[id] = (text, table.Name);
        }
        tables.Add(table);
        overriding.Add(true);
    }
}
