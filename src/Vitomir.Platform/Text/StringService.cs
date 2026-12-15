// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;
using Vitomir.Formats;

namespace Vitomir.Platform.Text;

/// <summary>
/// The platform's strings (<see cref="IStrings"/>): the tables of every language held separately; an id is looked for in the language
/// being played, then in the tables with no language, then in the base language.
/// </summary>
public sealed class StringService : IStrings
{
    /// <summary>The language in which a game has every text, unless it says otherwise.</summary>
    public const string English = "en";

    /// <summary>The key for the tables with no language among the languages' entries.</summary>
    const string AnyLanguage = "";

    readonly Dictionary<string, Dictionary<string, (string Text, string Table)>> byLanguage = new(StringComparer.Ordinal);
    readonly List<StringTable> tables = [];
    readonly List<bool> overriding = [];
    readonly List<StringOverride> overrides = [];

    public StringService(string language = English, string baseLanguage = English)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseLanguage);
        Language = language;
        BaseLanguage = baseLanguage;
    }

    public string Language { get; }
    public string BaseLanguage { get; }
    public IReadOnlyList<StringTable> Tables => tables;
    public IReadOnlyList<StringOverride> Overrides => overrides;

    /// <summary>How many ids the tables define, in every language together.</summary>
    public int Count => byLanguage.Values.Sum(e => e.Count);

    public string? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return In(Language, id) ?? In(AnyLanguage, id) ?? (BaseLanguage != Language ? In(BaseLanguage, id) : null);
    }

    public string this[string id] => Find(id) ?? id;

    public void Add(StringTable table)
    {
        Put(table);
        tables.Add(table);
        overriding.Add(false);
    }

    public void Override(StringTable table)
    {
        Restate(table);
        tables.Add(table);
        overriding.Add(true);
    }

    public void Withdraw(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!tables.Any(t => t.Owner == owner)) return;
        var kept = tables.Zip(overriding).Where(t => t.First.Owner != owner).ToList();
        tables.Clear();
        overriding.Clear();
        byLanguage.Clear();
        overrides.Clear();
        foreach (var (table, over) in kept)
            if (over) Override(table);
            else Add(table);
    }

    void Put(StringTable table)
    {
        var entries = Entries(table);
        foreach (var (id, text) in table.Entries) entries.TryAdd(id, (text, table.Name));
    }

    void Restate(StringTable table)
    {
        var entries = Entries(table);
        foreach (var (id, text) in table.Entries)
        {
            if (entries.TryGetValue(id, out var was) && was.Text != text) overrides.Add(new StringOverride(id, table.Language, table.Name, was.Table));
            entries[id] = (text, table.Name);
        }
    }

    string? In(string language, string id) =>
        byLanguage.TryGetValue(language, out var entries) && entries.TryGetValue(id, out var e) ? e.Text : null;

    Dictionary<string, (string Text, string Table)> Entries(StringTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var key = table.Language ?? AnyLanguage;
        if (!byLanguage.TryGetValue(key, out var entries)) byLanguage[key] = entries = new(StringComparer.Ordinal);
        return entries;
    }
}

/// <summary>
/// A module's own texts: <c>Language\&lt;language&gt;\*.json</c> in its folder, each file one table, an object whose every property is an
/// id and its text. The tables come in language order and, within a language, by file name.
/// </summary>
public static class ModuleStrings
{
    /// <summary>The module folder that holds its texts.</summary>
    public const string Folder = "Language";

    /// <summary>Reads the tables of the module in <paramref name="moduleFolder"/>; a file that isn't such an object is a problem, and named.</summary>
    public static IReadOnlyList<StringTable> Read(string moduleFolder, string owner, List<string> problems)
    {
        var root = Path.Combine(moduleFolder, Folder);
        if (!Directory.Exists(root)) return [];
        var found = new List<StringTable>();
        foreach (var dir in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            var language = Path.GetFileName(dir);
            foreach (var file in Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal))
            {
                var name = $"{owner}:{language}/{Path.GetFileName(file)}";
                var entries = Parse(File.ReadAllText(file), name, problems);
                if (entries is not null) found.Add(new StringTable(name, owner, language, entries));
            }
        }
        return found;
    }

    /// <summary>Parses a table's entries from its JSON, or returns null with the problem named.</summary>
    public static IReadOnlyDictionary<string, string>? Parse(string json, string name, List<string> problems)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { problems.Add($"{name}: a string table is an object of ids and their texts"); return null; }
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.String) { problems.Add($"{name}: {p.Name} is not a text"); return null; }
                if (!entries.TryAdd(p.Name, p.Value.GetString()!)) { problems.Add($"{name}: {p.Name} is stated twice"); return null; }
            }
            return entries;
        }
        catch (JsonException e)
        {
            problems.Add($"{name}: not JSON ({e.Message})");
            return null;
        }
    }
}
