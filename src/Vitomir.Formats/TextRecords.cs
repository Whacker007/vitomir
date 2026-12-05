// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Formats;

/// <summary>
/// **Partial overwrites of 1.1's text tables** (ours, 2026-12-03; Q168: in a parsed, structured file every part can be replaced): the
/// discipline, group, clan, effect and treasure tables, the particle emitters, the player characters and the chronicles, patched
/// with <see cref="TextPatch"/>'s sectioned grammar. Each file is read as **records** — a row of a table (<c>[discipline Feed]</c>, its
/// columns by the names the file's own legend gives them), a block (<c>[gas coldMist]</c>, its <c>key value</c> lines), a treasure class and
/// its item lines (<c>[CLASS 1]</c>, <c>CITEM = …</c>), a chronicle's location or exit — and, in a player character and a chronicle, the file's
/// own keys before any header. Only the records a patch changes are written again; every other line, comments included, is kept as
/// the file has it, so what the game reads of it is what 1.1 reads.
/// </summary>
public static class TextRecords
{
    /// <summary>How a kind of record is written in its file.</summary>
    /// <param name="Word">The line's first word that opens it (<c>location</c>, <c>CLASS:</c>), or null when the first word is the record's name (a table's row).</param>
    /// <param name="Section">The section name a patch gives it: <c>[Section name]</c>.</param>
    /// <param name="Columns">A row's columns after its name, by name; empty for a block.</param>
    /// <param name="Optional">How many of the last columns a row may leave out (a chronicle's flags).</param>
    /// <param name="Rest">The last column takes the rest of the line (a list: a treasure group's effects).</param>
    /// <param name="Child">A class's item lines' first word (<c>CITEM:</c>): the record is its header and the lines after it that start so.</param>
    /// <param name="Ended">A block of <c>key value</c> lines closed by <c>end</c> (an emitter).</param>
    /// <param name="Starts">For a block: the words its header's first word starts with (the emitter kinds).</param>
    public sealed record Kind(string? Word, string Section, string[] Columns, int Optional = 0, bool Rest = false,
                              string? Child = null, bool Ended = false, string[]? Starts = null)
    {
        public bool IsRow => Columns.Length > 0 && Child is null && !Ended;
    }

    /// <summary>A file's layout: its kinds of record, and whether its other lines are its own keys (a player character, a chronicle).</summary>
    public sealed record Layout(string Name, Kind[] Kinds, bool OwnKeys);

    static string[] Numbered(string prefix, int count) => [.. Enumerable.Range(0, count).Select(i => prefix + i)];
    static string[] Numbered1(string prefix, int count) => [.. Enumerable.Range(1, count).Select(i => prefix + i)];

    /// <summary>The nineteen stats in a clan's row, as the engine numbers them.</summary>
    static readonly string[] Stats =
        ["strength", "dexterity", "stamina", "perception", "intelligence", "wits", "blood", "humanity", "frenzy", "generation", "faith",
         "charisma", "manipulation", "appearance", "frenzyrating", "bloodrating", "bloodpool", "mana", "manapool"];

    static readonly string[] EmitterKinds =
        ["gas", "fire", "liquid", "flame", "trail", "rain", "sparks", "shock", "beam", "magic", "ring", "pad", "spurt", "object"];

    // The column names are the files' own legends' (game.ndd's, effects.ned's, game.ndg's; game.ncd's legend names the stats in
    // capitals and twice MAN, so they are the engine's stat names here; the treasure table's are its line kinds' own words).
    static readonly Layout Disciplines = new("discipline table", [new(null, "discipline",
        ["group", "icon", "script", "sound", "flags", "type", "minDist", "maxDist", "fData", "cast", "xpc",
         .. Numbered("c", 5), .. Numbered("r", 5), "cs0", "cv0", "cs1", "cv1", "cs2", "cv2"])], false);
    static readonly Layout Groups = new("discipline group table", [new(null, "group", ["icon", "xpCost", "flags"])], false);
    static readonly Layout ClanTable = new("clan table", [new(null, "clan",
        ["icon", "beckon", "shape", "flags", "advantages", "weaknesses", "group1", "group2", "group3", .. Stats])], false);
    static readonly Layout Effects = new("effect table", [new(null, "effect",
        ["icon", "row", "script", "type", "subtype", "compose", "flags", "tick", "pc", "dc", .. Numbered1("v", 6)])], false);
    static readonly Layout Treasure = new("treasure table",
    [
        new("GROUP:", "GROUP", ["effects"], Rest: true),
        new("ALTER:", "ALTER", ["kind", "group", "min", "max", "dmin", "dmax", "amin", "amax"]),
        new("CATEG:", "CATEG", ["templates"], Rest: true),
        new("CLASS:", "CLASS", [], Child: "CITEM:"),
    ], false);
    static readonly Layout Emitters = new("particle emitters", [new(null, "emitter", [], Ended: true, Starts: EmitterKinds)], false);
    static readonly Layout Player = new("player character", [], true);
    static readonly Layout Chronicle = new("chronicle",
    [
        new("location", "location", ["level", "scene", "nui", "map", "flags"], Optional: 1),
        new("exit", "exit", ["to", "flags"], Optional: 1),
    ], true);

    /// <summary>The layout of a game path's file, or null when it is not one of these tables.</summary>
    public static Layout? LayoutOf(string path)
    {
        path = path.Replace('\\', '/').TrimStart('/');
        string name = Path.GetFileName(path), ext = Path.GetExtension(name);
        if (ext.Equals(".npc", StringComparison.OrdinalIgnoreCase)) return Player;
        if (ext.Equals(".nsc", StringComparison.OrdinalIgnoreCase)) return Chronicle;
        if (!path.StartsWith("misc/", StringComparison.OrdinalIgnoreCase) || path.IndexOf('/', 5) >= 0) return null;
        return name.ToLowerInvariant() switch
        {
            "game.ndd" => Disciplines,
            "game.ndg" => Groups,
            "game.ncd" => ClanTable,
            "effects.ned" => Effects,
            "game.ntt" => Treasure,
            "game.npd" => Emitters,
            _ => null,
        };
    }

    // ---- the file as records ------------------------------------------------------------------------------------------------------

    /// <summary>One record: its kind, its section and name as a patch names it, and its lines (null once written again).</summary>
    sealed class Record(Kind kind, string section, string name, List<string> lines)
    {
        public Kind Kind = kind;
        public string Section = section, Name = name;
        public List<string> Lines = lines;
        public bool Changed;
        public bool Removed;
    }

    /// <summary>A line of the file: as it is (a comment, a blank, a line no record holds), one of its own keys, or a record.</summary>
    sealed class Item
    {
        public string? Raw;
        public string? Key;
        public Record? Record;
    }

    static bool Comment(string t) => t.Length == 0 || t[0] is '#' or ';' || t.StartsWith("//", StringComparison.Ordinal);

    static string[] Words(string line) => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

    static string FirstWord(string t)
    {
        int cut = t.IndexOfAny([' ', '\t']);
        return cut < 0 ? t : t[..cut];
    }

    static List<Item> Read(string text, Layout layout)
    {
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        var items = new List<Item>();
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i], t = line.Trim();
            if (Comment(t)) { items.Add(new Item { Raw = line }); continue; }
            var w = Words(t);
            var kind = KindOf(layout, w);
            if (kind is null)
            {
                items.Add(layout.OwnKeys ? new Item { Raw = line, Key = w[0] } : new Item { Raw = line });
                continue;
            }
            string name = kind.Word is null && !kind.Ended ? w[0] : w.Length > 1 ? w[1] : "";
            string section = kind.Ended ? w[0] : kind.Section;
            var record = new List<string> { line };
            if (kind.Ended)
            {
                while (i + 1 < lines.Count)
                {
                    string next = lines[++i];
                    record.Add(next);
                    if (FirstWord(next.Trim()).Equals("end", StringComparison.OrdinalIgnoreCase)) break;
                }
            }
            else if (kind.Child is { } child)
            {
                // Its item lines, and the comments and blanks between them (not the ones after its last).
                int last = i;
                for (int j = i + 1; j < lines.Count; j++)
                {
                    string n = lines[j].Trim();
                    if (Comment(n)) continue;
                    if (!FirstWord(n).Equals(child, StringComparison.OrdinalIgnoreCase)) break;
                    last = j;
                }
                record.AddRange(lines.Skip(i + 1).Take(last - i));
                i = last;
            }
            items.Add(new Item { Record = new Record(kind, section, name, record) });
        }
        return items;
    }

    static Kind? KindOf(Layout layout, string[] w)
    {
        foreach (var k in layout.Kinds)
        {
            if (k.Ended)
            {
                if (w.Length >= 2 && k.Starts!.Any(s => w[0].StartsWith(s, StringComparison.OrdinalIgnoreCase))) return k;
            }
            else if (k.Word is null) return k;
            else if (w[0].Equals(k.Word, StringComparison.OrdinalIgnoreCase) && w.Length >= 2) return k;
        }
        return null;
    }

    // ---- checking a patch ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Whether a patch of a table is well made for its layout (the import's check): its grammar (<see cref="TextPatch"/>), each section
    /// a kind the file has, each key of a row one of its columns. Throws naming the line when not.
    /// </summary>
    public static void Check(Layout layout, byte[] patch, string name)
    {
        foreach (var op in TextPatch.ReadSections(Encoding.Latin1.GetString(patch), name))
            Validate(layout, op, name);
    }

    static Kind? SectionKind(Layout layout, string section) =>
        layout.Kinds.FirstOrDefault(k => k.Ended ? k.Starts!.Any(s => section.StartsWith(s, StringComparison.OrdinalIgnoreCase))
                                                 : k.Section.Equals(section, StringComparison.OrdinalIgnoreCase));

    static string KindsOf(Layout layout) =>
        layout.Kinds.Length == 0 ? "none" : string.Join(", ", layout.Kinds.Select(k => k.Ended ? "an emitter kind (" + string.Join(", ", k.Starts!) + ")" : k.Section));

    static void Validate(Layout layout, TextPatch.Op op, string name)
    {
        string where = $"{name}({op.Line})";
        switch (op)
        {
            case TextPatch.RemoveAll:
                throw new InvalidDataException($"{where}: a {layout.Name} cannot be taken out whole (give the file whole instead)");
            case TextPatch.RemoveSection r:
                if (SectionKind(layout, r.Name) is null) throw new InvalidDataException($"{where}: a {layout.Name} has no [{r.Name}]: its sections are {KindsOf(layout)}");
                if (r.Label.Length == 0) throw new InvalidDataException($"{where}: [{r.Name}] needs the name of the one to take out");
                break;
            case TextPatch.RemoveKey r:
                if (r.Section.Length == 0)
                {
                    if (!layout.OwnKeys) throw new InvalidDataException($"{where}: {r.Key} is outside any section, and a {layout.Name} has none of its own: give [{KindsOf(layout)} name] first");
                    break;
                }
                if (SectionKind(layout, r.Section) is { IsRow: true } row)
                    throw new InvalidDataException($"{where}: a {row.Section}'s columns cannot be taken out, only set ({string.Join(", ", row.Columns)})");
                if (SectionKind(layout, r.Section) is { Child: { } c } && !r.Key.Equals(Bare(c), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{where}: a [{r.Section}] holds only {Bare(c)} lines");
                break;
            case TextPatch.Set s:
                if (s.Section.Length == 0)
                {
                    if (!layout.OwnKeys) throw new InvalidDataException($"{where}: {s.Key} is outside any section, and a {layout.Name} has none of its own: give [{KindsOf(layout)} name] first");
                    break;
                }
                var kind = SectionKind(layout, s.Section)
                           ?? throw new InvalidDataException($"{where}: a {layout.Name} has no [{s.Section}]: its sections are {KindsOf(layout)}");
                if (s.Label.Length == 0) throw new InvalidDataException($"{where}: [{s.Section}] needs a name ([{s.Section} name])");
                if (kind.IsRow)
                {
                    if (Column(kind, s.Key) < 0)
                        throw new InvalidDataException($"{where}: a {kind.Section} has no column {s.Key}: its columns are {string.Join(", ", kind.Columns)}");
                    if (s.Values.Count > 1) throw new InvalidDataException($"{where}: {s.Key} is one column, set once");
                    if (s.Values[0] == TextPatch.Null || s.Values[0].Length == 0)
                        throw new InvalidDataException($"{where}: a column always has a value (write the table's own word for none, as its other rows do)");
                    if (!(kind.Rest && Column(kind, s.Key) == kind.Columns.Length - 1) && Words(s.Values[0]).Length != 1)
                        throw new InvalidDataException($"{where}: {s.Key} is one word");
                }
                else if (kind.Child is { } child && !s.Key.Equals(Bare(child), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{where}: a [{s.Section}] holds only {Bare(child)} lines ({Bare(child)} = …)");
                break;
        }
    }

    static string Bare(string word) => word.TrimEnd(':');

    static int Column(Kind kind, string key) => Array.FindIndex(kind.Columns, c => c.Equals(key, StringComparison.OrdinalIgnoreCase));

    // ---- applying a patch ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// A table with a patch applied over what the layers under it give (<paramref name="under"/>; null when none has the file: the patch
    /// makes it from nothing). A row's column set is changed where the row stands; a row the patch names that the file lacks is added at
    /// the end, and must then name every column; a block's or the file's own key set replaces all of that key's lines where the first
    /// stood (or is added at the end); a removed record goes with its lines.
    /// </summary>
    public static byte[] Apply(Layout layout, byte[]? under, byte[] patch, string name)
    {
        var ops = TextPatch.ReadSections(Encoding.Latin1.GetString(patch), name);
        foreach (var op in ops) Validate(layout, op, name);
        var items = Read(under is null ? "" : Encoding.Latin1.GetString(under), layout);

        IEnumerable<Record> Find(string section, string label) =>
            items.Where(i => i.Record is { Removed: false } r && Matches(r, section) && r.Name.Equals(label, StringComparison.OrdinalIgnoreCase))
                 .Select(i => i.Record!);

        foreach (var op in ops)
            switch (op)
            {
                case TextPatch.RemoveSection r:
                    foreach (var rec in Find(r.Name, r.Label)) rec.Removed = true;
                    break;
                case TextPatch.RemoveKey r when r.Section.Length == 0:
                    items.RemoveAll(i => i.Key is { } k && k.Equals(r.Key, StringComparison.OrdinalIgnoreCase));
                    break;
                case TextPatch.RemoveKey r:
                    foreach (var rec in Find(r.Section, r.Label)) SetBlockKey(rec, r.Key, null);
                    break;
                case TextPatch.Set s when s.Section.Length == 0:
                    {
                        int at = items.FindIndex(i => i.Key is { } k && k.Equals(s.Key, StringComparison.OrdinalIgnoreCase));
                        items.RemoveAll(i => i.Key is { } k && k.Equals(s.Key, StringComparison.OrdinalIgnoreCase));
                        var lines = s.Values.Select(v => new Item { Raw = KeyLine(s.Key, v), Key = s.Key });
                        if (at < 0) items.AddRange(lines); else items.InsertRange(Math.Min(at, items.Count), lines);
                        break;
                    }
                case TextPatch.Set s:
                    {
                        var found = Find(s.Section, s.Label).ToList();
                        if (found.Count == 0)
                        {
                            var kind = SectionKind(layout, s.Section)!;
                            var made = new Record(kind, kind.Ended ? s.Section : kind.Section, s.Label, New(kind, s.Section, s.Label)) { Changed = true };
                            items.Add(new Item { Record = made });
                            found.Add(made);
                        }
                        foreach (var rec in found)
                            if (rec.Kind.IsRow) SetColumn(rec, s.Key, s.Values[0], name, s.Line);
                            else SetBlockKey(rec, s.Key, s.Values);
                        break;
                    }
            }

        // A row added must have every column it may not leave out.
        foreach (var rec in items.Select(i => i.Record).OfType<Record>().Where(r => !r.Removed && r.Kind.IsRow))
        {
            var w = Words(rec.Lines[0].Trim());
            int first = rec.Kind.Word is null ? 1 : 2, needed = rec.Kind.Columns.Length - rec.Kind.Optional;
            for (int c = 0; c < needed; c++)
                if (first + c >= w.Length || w[first + c] == Missing)
                    throw new InvalidDataException($"{name}: [{rec.Section} {rec.Name}] is new and needs every column; {rec.Kind.Columns[c]} is not given");
        }

        var output = new StringBuilder();
        foreach (var item in items)
        {
            if (item.Record is { } r)
            {
                if (r.Removed) continue;
                foreach (var l in r.Lines) output.Append(l).Append("\r\n");
            }
            else output.Append(item.Raw).Append("\r\n");
        }
        return Encoding.Latin1.GetBytes(output.ToString());
    }

    /// <summary>A column a new row has not been given yet (never in a file: the row is refused until it is).</summary>
    const string Missing = "\u0001";

    static bool Matches(Record r, string section) =>
        r.Kind.Ended ? r.Section.Equals(section, StringComparison.OrdinalIgnoreCase) : r.Kind.Section.Equals(section, StringComparison.OrdinalIgnoreCase);

    static string KeyLine(string key, string value) => value == TextPatch.Null ? key : $"{key}\t{value}";

    static List<string> New(Kind kind, string section, string name)
    {
        if (kind.IsRow)
        {
            var w = new List<string>();
            if (kind.Word is not null) w.Add(kind.Word);
            w.Add(name);
            w.AddRange(Enumerable.Repeat(Missing, kind.Columns.Length - kind.Optional));
            return [string.Join('\t', w)];
        }
        if (kind.Ended) return [$"{section}\t{name}", "end"];
        return [$"{kind.Word}\t{name}"];
    }

    static void SetColumn(Record rec, string key, string value, string name, int line)
    {
        var w = Words(rec.Lines[0].Trim()).ToList();
        int first = rec.Kind.Word is null ? 1 : 2, at = first + Column(rec.Kind, key);
        bool rest = rec.Kind.Rest && Column(rec.Kind, key) == rec.Kind.Columns.Length - 1;
        while (w.Count < at) w.Add(Missing);
        if (rest) { w.RemoveRange(at, w.Count - at); w.AddRange(Words(value)); }
        else if (at < w.Count) w[at] = value;
        else w.Add(value);
        if (w.Skip(first).Take(at - first).Contains(Missing) && !rec.Changed)
            throw new InvalidDataException($"{name}({line}): [{rec.Section} {rec.Name}] has no column before {key} to keep (a short row): give the row whole");
        rec.Lines[0] = string.Join('\t', w);
        rec.Changed = true;
    }

    /// <summary>A block's (or a class's) key: all of its lines replaced where the first stood, or taken out (<paramref name="values"/> null).</summary>
    static void SetBlockKey(Record rec, string key, List<string>? values)
    {
        string word = rec.Kind.Child is { } child ? child : key;
        if (rec.Kind.Child is not null && !key.Equals(Bare(word), StringComparison.OrdinalIgnoreCase)) return;
        int end = rec.Kind.Ended && rec.Lines.Count > 1 && FirstWord(rec.Lines[^1].Trim()).Equals("end", StringComparison.OrdinalIgnoreCase)
            ? rec.Lines.Count - 1 : rec.Lines.Count;
        int at = -1;
        for (int i = end - 1; i >= 1; i--)
        {
            string t = rec.Lines[i].Trim();
            if (Comment(t) || !FirstWord(t).Equals(word, StringComparison.OrdinalIgnoreCase)) continue;
            rec.Lines.RemoveAt(i);
            end--;
            at = i;
        }
        if (values is not null)
        {
            var lines = values.Select(v => rec.Kind.Child is not null ? $"{word}\t{v}" : KeyLine(word, v)).ToList();
            rec.Lines.InsertRange(at < 0 ? end : at, lines);
        }
        rec.Changed = true;
    }
}
