// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Formats;

/// <summary>
/// **Partial overwrites** (ours, 2026-12-02; Q159 to Q166): a module's <c>Patches</c> folder mirrors the game's paths and holds only the
/// entries it changes, applied over whatever the layers under it give, field by field. A file anywhere else in a module replaces
/// the file whole, as every 1.1-style mod does.
/// <list type="bullet">
/// <item><b>Sectioned text</b> (<see cref="Form.Sections"/>): a template's, a scene's and a camera path's recooked text
/// (<see cref="RecookText"/>). <c>[name label]</c> picks a section (<c>[thing 12]</c>; the lines before any header are the file's own);
/// <c>KEY = value</c> sets that key there (several lines of one key together replace all of that key's lines: a scene thing's
/// <c>param</c>s, in order); <c>remove KEY</c> takes a key out (a template's then inherits its parent's); <c>remove [name label]</c> takes a
/// section out; <c>remove</c> alone, the first line, takes the whole record out (a template). A section or key a patch names that is
/// not there is added, at the end.</item>
/// <item><b>Strings</b> (<see cref="Form.Strings"/>, <c>.nls</c>): <c>KEY value</c> sets or adds a string; <c>remove KEY</c> takes it out.</item>
/// <item><b>Keyed lines</b> (<see cref="Form.Lines"/>, <see cref="TextLines"/>): the AIs, motion sets, materials, foley sets, stores, voices,
/// interface layouts and journals, in the file's own syntax, each key's lines replacing all of that key's.</item>
/// <item><b>Tables</b> (<see cref="Form.Records"/>, <see cref="TextRecords"/>): the discipline, group, clan, effect and treasure tables, the
/// particle emitters, the player characters and the chronicles, in the sectioned grammar: <c>[discipline Feed]</c>, <c>cast = 2</c>.</item>
/// </list>
/// <b><c>null</c> keeps a key with no data</b> (Q166): <c>KEY = null</c>, for any kind of value (<c>0</c> is a value, <c>""</c> an
/// empty text); a text that is that word is written in quotes. In a string table 1.1 keeps nothing for a key with no text, so there
/// it reads as taken out.
/// </summary>
public static class TextPatch
{
    /// <summary>The folder of a module's data its patches are in.</summary>
    public const string Folder = "Patches";

    /// <summary>The word for a key with no data.</summary>
    public const string Null = "null";

    public enum Form { None, Sections, Strings, Records, Lines }

    /// <summary>The form a patch of this game path takes, or <see cref="Form.None"/> when the file cannot be patched (it replaces whole).</summary>
    public static Form FormOf(string path)
    {
        path = path.Replace('\\', '/');
        if (path.EndsWith(".nls", StringComparison.OrdinalIgnoreCase)) return Form.Strings;
        if (TextRecords.LayoutOf(path) is not null) return Form.Records;
        if (TextLines.KindOf(path) is not null) return Form.Lines;
        if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) return Form.None;
        var parts = path.Split('/');
        if (parts.Length == 4 && parts[0].Equals("misc", StringComparison.OrdinalIgnoreCase) && parts[1].Equals("Templates", StringComparison.OrdinalIgnoreCase))
            return Form.Sections;                                                         // misc/Templates/<file>/<template>.txt
        if (parts.Length == 2 && (parts[0].Equals("scenes", StringComparison.OrdinalIgnoreCase) || parts[0].Equals("paths", StringComparison.OrdinalIgnoreCase)))
            return Form.Sections;
        return Form.None;
    }

    /// <summary>A patch's path for a game path (<c>Patches/strings/game.nls</c>).</summary>
    public static string PathOf(string path) => Folder + "/" + path.Replace('\\', '/').TrimStart('/');

    /// <summary>The game path a module path is a patch of, or null when it is not under <see cref="Folder"/>.</summary>
    public static string? Patched(string modulePath)
    {
        modulePath = modulePath.Replace('\\', '/').TrimStart('/');
        return modulePath.Length > Folder.Length + 1 && modulePath.StartsWith(Folder + "/", StringComparison.OrdinalIgnoreCase)
            ? modulePath[(Folder.Length + 1)..] : null;
    }

    // ---- sectioned text ----------------------------------------------------------------------------------------------------------

    /// <summary>One operation of a sectioned patch, in order.</summary>
    internal abstract record Op(int Line);
    internal sealed record RemoveAll(int Line) : Op(Line);
    internal sealed record RemoveSection(string Name, string Label, int Line) : Op(Line);
    internal sealed record RemoveKey(string Section, string Label, string Key, int Line) : Op(Line);
    internal sealed record Set(string Section, string Label, string Key, List<string> Values, int Line) : Op(Line);

    internal static List<Op> ReadSections(string text, string name)
    {
        var ops = new List<Op>();
        string section = "", label = "";
        Set? last = null;
        int number = 0;
        bool first = true;
        foreach (var raw in text.Split('\n'))
        {
            number++;
            string line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line.Equals("remove", StringComparison.OrdinalIgnoreCase))
            {
                if (!first) throw new InvalidDataException($"{name}({number}): remove alone takes the whole record out, and must be its only line");
                ops.Add(new RemoveAll(number));
                first = false;
                continue;
            }
            if (ops.Count == 1 && ops[0] is RemoveAll) throw new InvalidDataException($"{name}({number}): nothing may follow a remove of the whole record");
            first = false;
            if (line.StartsWith("remove ", StringComparison.OrdinalIgnoreCase) && line.IndexOf('=') < 0)
            {
                string what = line[7..].Trim();
                if (what.StartsWith('['))
                {
                    var (n, l) = Header(what, name, number);
                    ops.Add(new RemoveSection(n, l, number));
                }
                else ops.Add(new RemoveKey(section, label, what, number));
                last = null;
                continue;
            }
            if (line[0] == '[') { (section, label) = Header(line, name, number); last = null; continue; }
            int eq = line.IndexOf('=');
            if (eq <= 0) throw new InvalidDataException($"{name}({number}): expected KEY = value, remove KEY, remove [section] or a [section]");
            string key = line[..eq].Trim(), value = line[(eq + 1)..].Trim();
            if (last is { } l2 && l2.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) { l2.Values.Add(value); continue; }
            if (ops.OfType<Set>().Any(s => s.Section.Equals(section, StringComparison.OrdinalIgnoreCase) && s.Label == label
                                           && s.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"{name}({number}): {key} is set twice in one section (lines of one key go together)");
            ops.Add(last = new Set(section, label, key, [value], number));
        }
        return ops;
    }

    static (string Name, string Label) Header(string line, string name, int number)
    {
        if (line[^1] != ']') throw new InvalidDataException($"{name}({number}): a section header must end with ]");
        string inside = line[1..^1].Trim();
        int space = inside.IndexOf(' ');
        var result = space < 0 ? (inside, "") : (inside[..space], inside[(space + 1)..].Trim());
        if (result.Item1.Length == 0) throw new InvalidDataException($"{name}({number}): a section header needs a name");
        return result;
    }

    /// <summary>Whether a sectioned patch is well made (the import's check); throws naming the line when not.</summary>
    public static void CheckSections(byte[] patch, string name) => ReadSections(Encoding.Latin1.GetString(patch), name);

    /// <summary>
    /// A sectioned record with a patch applied: <paramref name="under"/> is what the layers under the patch give (null when none has
    /// it: the patch makes it). Null when the patch takes the whole record out.
    /// </summary>
    public static string? ApplySections(string? under, byte[] patch, string name)
    {
        var ops = ReadSections(Encoding.Latin1.GetString(patch), name);
        if (ops.Count == 1 && ops[0] is RemoveAll) return null;
        var doc = under is null ? RecookText.Parse("", name) : RecookText.Parse(under, name);
        var sections = doc.Sections.Select(s => (s.Name, s.Label, Entries: s.Entries.Select(e => (e.Key, e.Value)).ToList())).ToList();
        int Find(string n, string l) => sections.FindIndex(s => s.Name.Equals(n, StringComparison.OrdinalIgnoreCase) && s.Label == l);
        foreach (var op in ops)
            switch (op)
            {
                case RemoveSection r:
                    if (Find(r.Name, r.Label) is var at and > 0) sections.RemoveAt(at);
                    break;
                case RemoveKey r:
                    if (Find(r.Section, r.Label) is var k and >= 0) sections[k].Entries.RemoveAll(e => e.Key.Equals(r.Key, StringComparison.OrdinalIgnoreCase));
                    break;
                case Set s:
                    int i = Find(s.Section, s.Label);
                    if (i < 0) { sections.Add((s.Section, s.Label, [])); i = sections.Count - 1; }
                    var entries = sections[i].Entries;
                    int first = entries.FindIndex(e => e.Key.Equals(s.Key, StringComparison.OrdinalIgnoreCase));
                    entries.RemoveAll(e => e.Key.Equals(s.Key, StringComparison.OrdinalIgnoreCase));
                    entries.InsertRange(first < 0 ? entries.Count : first, s.Values.Select(v => (s.Key, v)));
                    break;
            }
        var w = new RecookText.Writer();
        foreach (var h in doc.Heading) w.Comment(h);
        foreach (var (n, l, entries) in sections)
        {
            if (n.Length > 0) w.Section(n, l.Length > 0 ? l : null);
            foreach (var (key, value) in entries) w.Key(key, value);
        }
        return w.ToString();
    }

    // ---- strings ------------------------------------------------------------------------------------------------------------------

    /// <summary>Whether a string table's patch is well made (the import's check).</summary>
    public static void CheckStrings(byte[] patch, string name) => ReadStrings(patch, name);

    static List<(string Key, string? Value)> ReadStrings(byte[] patch, string name)
    {
        var ops = new List<(string, string?)>();
        int number = 0;
        foreach (var raw in Encoding.Latin1.GetString(patch).Split('\n'))
        {
            number++;
            string line = raw.TrimEnd('\r');
            string t = line.TrimStart(' ', '\t');
            if (t.Length == 0 || t[0] == '#' || t.StartsWith("//", StringComparison.Ordinal)) continue;
            int cut = t.IndexOfAny([' ', '\t']);
            string key = cut < 0 ? t : t[..cut], value = cut < 0 ? "" : t[cut..].TrimStart(' ', '\t');
            if (key.Equals("remove", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Length == 0 || value.IndexOfAny([' ', '\t']) >= 0) throw new InvalidDataException($"{name}({number}): remove takes one key");
                ops.Add((value, null));
                continue;
            }
            if (value.Length == 0) throw new InvalidDataException($"{name}({number}): {key} has no text (write {key} {Null} for a key with none, or remove {key})");
            ops.Add((key, value == Null ? "" : value));
        }
        return ops;
    }

    /// <summary>
    /// A string table with a patch applied: each key's line changed where it stands, a key taken out with its line, a new key added at
    /// the end. Comments and the rest are kept as they are.
    /// </summary>
    public static byte[] ApplyStrings(byte[]? under, byte[] patch, string name)
    {
        var ops = ReadStrings(patch, name);
        var lines = under is null ? [] : Encoding.Latin1.GetString(under).Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        static string? KeyOf(string line)
        {
            string t = line.TrimStart(' ', '\t');
            if (t.Length == 0 || t[0] == '#' || t.StartsWith("//", StringComparison.Ordinal)) return null;
            int cut = t.IndexOfAny([' ', '\t']);
            return cut < 0 ? t : t[..cut];
        }
        foreach (var (key, value) in ops)
        {
            int at = lines.FindIndex(l => KeyOf(l) is { } k && k.Equals(key, StringComparison.OrdinalIgnoreCase));
            lines.RemoveAll(l => KeyOf(l) is { } k && k.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (value is null) continue;
            string line = $"{key}\t{value}";
            if (at < 0) lines.Add(line); else lines.Insert(at, line);
        }
        return Encoding.Latin1.GetBytes(string.Concat(lines.Select(l => l + "\r\n")));
    }

    // ---- what a patch changes ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// **One entry a patch changes** (the override report's and the clash check's unit): a key of a section (<c>[discipline Feed]</c>
    /// <c>cast</c>), a whole section taken out (<see cref="Key"/> null), or the whole record taken out (<see cref="Section"/> null too).
    /// <see cref="Section"/> is <c>""</c> for the lines before any header and for every key of a string table. <see cref="Value"/> is
    /// what it is set to (its lines joined by <c> | </c>), or null when the entry is taken out.
    /// </summary>
    public sealed record Change(string? Section, string? Key, string? Value)
    {
        /// <summary>The entry as a person reads it: <c>[discipline Feed] cast</c>, <c>RPG_DIED</c>, <c>[thing 12]</c>, <c>the whole record</c>.</summary>
        public string Entry => Section is null ? "the whole record" : Key is null ? Section : Section.Length == 0 ? Key : Section + " " + Key;

        /// <summary>What it does to the entry: <c>sets 3</c>, <c>takes it out</c>.</summary>
        public string Does => Value is null ? "takes it out" : Value.Length == 0 ? "blanks it" : "sets " + Value;

        /// <summary>Whether this change and <paramref name="other"/> touch one entry: the same key, or a section or the record either takes out.</summary>
        public bool Meets(Change other)
        {
            if (Section is null || other.Section is null) return true;
            if (!Section.Equals(other.Section, StringComparison.OrdinalIgnoreCase)) return false;
            return Key is null || other.Key is null || Key.Equals(other.Key, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// The entries a patch of <paramref name="path"/> changes, in its order (one per key, however many lines the key has). Throws
    /// <see cref="InvalidDataException"/> as <see cref="Check"/> does for a patch that does not read.
    /// </summary>
    public static IReadOnlyList<Change> Changes(string path, byte[] patch, string name)
    {
        if (FormOf(path) == Form.Strings)
            return [.. ReadStrings(patch, name).Select(o => new Change("", o.Key, o.Value))];
        if (FormOf(path) == Form.None) throw new InvalidDataException($"{name}: {path} cannot be patched");
        if (TextLines.KindOf(path) is { } lines) return TextLines.Changes(lines, patch, name);
        static string Header(string n, string l) => l.Length == 0 ? $"[{n}]" : $"[{n} {l}]";
        return [.. ReadSections(Encoding.Latin1.GetString(patch), name).Select(op => op switch
        {
            RemoveAll => new Change(null, null, null),
            RemoveSection r => new Change(Header(r.Name, r.Label), null, null),
            RemoveKey r => new Change(r.Section.Length == 0 ? "" : Header(r.Section, r.Label), r.Key, null),
            Set x => new Change(x.Section.Length == 0 ? "" : Header(x.Section, x.Label), x.Key,
                                x.Values.Count == 1 && x.Values[0] == Null ? "" : string.Join(" | ", x.Values)),
            _ => throw new InvalidOperationException(),
        })];
    }

    // ---- any form -----------------------------------------------------------------------------------------------------------------

    /// <summary>Whether a patch of <paramref name="path"/> is well made (the import's check); throws naming the line when not.</summary>
    public static void Check(string path, byte[] patch, string name)
    {
        switch (FormOf(path))
        {
            case Form.Strings: CheckStrings(patch, name); break;
            case Form.Sections: CheckSections(patch, name); break;
            case Form.Records: TextRecords.Check(TextRecords.LayoutOf(path)!, patch, name); break;
            case Form.Lines: TextLines.Check(TextLines.KindOf(path)!, patch, name); break;
            default: throw new InvalidDataException($"{name}: {path} cannot be patched");
        }
    }
}
