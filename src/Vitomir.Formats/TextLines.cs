// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Partial overwrites of 1.1's keyed-line text files: AI, motion sets, materials, foley, stores, voices, interface layouts, journals.
using System.Text;

namespace Vitomir.Formats;

/// <summary>
/// **Patches of 1.1's keyed-line text files** (ours, 2026-12-03; Q168: in a file the game reads by its parts, every part can be
/// replaced). Each of these files is lines of words, the first word (or the first two) naming what the line is; a patch is written in
/// the file's own syntax, and its lines replace **all** the lines of their key in the file, where the first of them stood (a key the
/// file lacks is added at the end). <c>remove KEY</c> takes every line of a key out; <c>KEY null</c> leaves the key with no words after it.
/// Comments and every line a patch does not name are kept as the file has them.
/// <list type="table">
/// <item><term><c>.nai</c> (an AI)</term><description><c>attackRate 0.5</c>; <c>discipline Feed 2</c> by the discipline's name</description></item>
/// <item><term><c>.nms</c> (a motion set)</term><description>a mode's lines (all its variants together); <c>tag Head 21</c> and <c>mouth</c> by their name</description></item>
/// <item><term><c>.nam</c> (a material)</term><description><c>addblend</c>, <c>texture</c> (all its frames together); <c>pass 0</c> and <c>slide 0</c> by their number</description></item>
/// <item><term><c>.nag</c> (foley)</term><description>a mode's lines (all its sounds together)</description></item>
/// <item><term><c>.nbs</c> (a store)</term><description><c>D template copies</c>, <c>R class copies</c>: by the kind and the template or class (all its lines together)</description></item>
/// <item><term><c>.nvo</c> (the voices)</term><description>a line by its id</description></item>
/// <item><term><c>.nui</c> (an interface layout)</term><description><c>name=</c>, <c>pos=</c> and the like; <c>element … name=X …</c> by its name; the <c>quad</c>s all together</description></item>
/// <item><term><c>.ntx</c> (journals and books)</term><description>a <c>&lt;TEXT id …&gt;</c> … <c>&lt;/TEXT&gt;</c> block by its id; <c>remove id</c></description></item>
/// </list>
/// An explosion (<c>.nex</c>, a timeline whose lines are run in order) and a quest (<c>.nqd</c>, one line) are replaced whole.
/// </summary>
public static class TextLines
{
    /// <summary>A kind of keyed-line file: its name for a person, and the first words that take a second word into their key.</summary>
    public sealed record Kind(string Name, string Extension, string[] TwoWordKeys, bool Blocks = false, bool Interface = false);

    static readonly Kind[] Kinds =
    [
        new("AI", ".nai", ["discipline"]),
        new("motion set", ".nms", ["tag", "mouth"]),
        new("material", ".nam", ["pass", "slide"]),
        new("foley set", ".nag", []),
        new("store", ".nbs", ["d", "r"]),
        new("voice table", ".nvo", []),
        new("interface layout", ".nui", [], Interface: true),
        new("text table", ".ntx", [], Blocks: true),
    ];

    /// <summary>The kind of a game path's file, or null when it is not one of these.</summary>
    public static Kind? KindOf(string path) =>
        Kinds.FirstOrDefault(k => path.EndsWith(k.Extension, StringComparison.OrdinalIgnoreCase));

    static bool Comment(string t) => t.Length == 0 || t[0] is ';' or '#' || t.StartsWith("//", StringComparison.Ordinal);

    static string[] Words(string t) => t.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The key of a line of <paramref name="kind"/> (its words as written, in the file's case), or null for a comment or a blank.</summary>
    internal static string? KeyOf(Kind kind, string line)
    {
        string t = line.Trim();
        if (Comment(t)) return null;
        var w = Words(t);
        if (kind.Interface)
        {
            // name=BuySellPane: the word before '='; an element by its name= (element button name=bsBuyButton …).
            string first = w[0].Split('=')[0];
            if (first.Equals("element", StringComparison.OrdinalIgnoreCase)
                && w.Skip(1).FirstOrDefault(x => x.StartsWith("name=", StringComparison.OrdinalIgnoreCase)) is { } named)
                return "element " + named[5..].TrimEnd(',');
            return first;
        }
        return w.Length > 1 && kind.TwoWordKeys.Contains(w[0], StringComparer.OrdinalIgnoreCase) ? w[0] + " " + w[1] : w[0];
    }

    static string? BlockId(string t)
    {
        if (!t.StartsWith("<TEXT", StringComparison.OrdinalIgnoreCase)) return null;
        var w = Words(t.TrimEnd('>'));
        return w.Length > 1 ? w[1] : null;
    }

    static bool BlockEnd(string t) => t.StartsWith("</TEXT", StringComparison.OrdinalIgnoreCase);

    /// <summary>One entry a patch sets (its lines, in order) or takes out (<see cref="Lines"/> null).</summary>
    internal sealed record Op(string Key, List<string>? Lines, int Line);

    /// <summary>The lines of a text, without their ends.</summary>
    static List<string> Split(string text)
    {
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    internal static List<Op> Read(Kind kind, byte[] patch, string name)
    {
        var ops = new List<Op>();
        var lines = Split(Encoding.Latin1.GetString(patch));
        for (int i = 0; i < lines.Count; i++)
        {
            string t = lines[i].Trim();
            if (Comment(t)) continue;
            var w = Words(t);
            if (w[0].Equals("remove", StringComparison.OrdinalIgnoreCase))
            {
                if (w.Length < 2) throw new InvalidDataException($"{name}({i + 1}): remove takes the key of the lines to take out");
                string key = string.Join(' ', w.Skip(1));
                Add(new(key, null, i + 1));
                continue;
            }
            if (kind.Blocks)
            {
                if (BlockId(t) is not { } id) throw new InvalidDataException($"{name}({i + 1}): expected a <TEXT id …> block or remove id");
                var block = new List<string> { lines[i] };
                int start = i;
                while (++i < lines.Count && !BlockEnd(lines[i].Trim())) block.Add(lines[i]);
                if (i >= lines.Count) throw new InvalidDataException($"{name}({start + 1}): the block {id} has no </TEXT>");
                block.Add(lines[i]);
                Add(new(id, block, start + 1));
                continue;
            }
            string k = KeyOf(kind, lines[i])!;
            // KEY null: the key with nothing after it.
            string written = w.Length >= 2 && w[^1] == TextPatch.Null && string.Join(' ', w[..^1]).Equals(k, StringComparison.OrdinalIgnoreCase) ? k : t;
            if (ops.Count > 0 && ops[^1] is { Lines: { } open } last && last.Key.Equals(k, StringComparison.OrdinalIgnoreCase)) { open.Add(written); continue; }
            Add(new(k, [written], i + 1));
        }
        return ops;

        void Add(Op op)
        {
            if (ops.Any(o => o.Key.Equals(op.Key, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"{name}({op.Line}): {op.Key} is named twice (the lines of one key go together)");
            ops.Add(op);
        }
    }

    /// <summary>Whether a patch of <paramref name="kind"/> is well made (the import's check); throws naming the line when not.</summary>
    public static void Check(Kind kind, byte[] patch, string name) => Read(kind, patch, name);

    /// <summary>
    /// A file of <paramref name="kind"/> with a patch applied: <paramref name="under"/> is what the layers under it give (null: none has
    /// it, and the patch makes it). The file's line ends are kept (<c>\r\n</c> when it has none to go by).
    /// </summary>
    public static byte[] Apply(Kind kind, byte[]? under, byte[] patch, string name)
    {
        var ops = Read(kind, patch, name);
        string text = under is null ? "" : Encoding.Latin1.GetString(under);
        string end = under is null || text.Contains("\r\n", StringComparison.Ordinal) || !text.Contains('\n') ? "\r\n" : "\n";
        // The file as entries: each line with its key (a block's lines all with its id), comments and blanks with none.
        var lines = new List<(string? Key, string Text)>();
        var raw = Split(text);
        for (int i = 0; i < raw.Count; i++)
        {
            string t = raw[i].Trim();
            if (kind.Blocks && BlockId(t) is { } id)
            {
                lines.Add((id, raw[i]));
                while (i + 1 < raw.Count && !BlockEnd(raw[i].Trim())) lines.Add((id, raw[++i]));
                continue;
            }
            lines.Add((kind.Blocks ? null : KeyOf(kind, raw[i]), raw[i]));
        }
        foreach (var op in ops)
        {
            int at = lines.FindIndex(l => l.Key is { } k && k.Equals(op.Key, StringComparison.OrdinalIgnoreCase));
            lines.RemoveAll(l => l.Key is { } k && k.Equals(op.Key, StringComparison.OrdinalIgnoreCase));
            if (op.Lines is null) continue;
            var put = op.Lines.Select(l => ((string?)op.Key, l)).ToList();
            if (at < 0) lines.AddRange(put); else lines.InsertRange(at, put);
        }
        return Encoding.Latin1.GetBytes(string.Concat(lines.Select(l => l.Text + end)));
    }

    /// <summary>The entries a patch changes (the override report's unit): each key, what it is set to (its lines after the key, joined by <c> | </c>) or taken out.</summary>
    public static IReadOnlyList<TextPatch.Change> Changes(Kind kind, byte[] patch, string name) =>
        [.. Read(kind, patch, name).Select(op => new TextPatch.Change("", op.Key, op.Lines is null ? null
            : kind.Blocks ? $"a block of {op.Lines.Count} lines"
            : string.Join(" | ", op.Lines.Select(l => After(l.Trim(), op.Key)))))];

    /// <summary>A line's words after its key, when it starts with it (an interface element's whole line otherwise).</summary>
    static string After(string line, string key) =>
        line.StartsWith(key, StringComparison.OrdinalIgnoreCase) ? line[key.Length..].Trim() : line;
}
