// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// Reads a Windows Installer package (<c>.msi</c>) without running it, so that Vitomir can read inside an installer where it is able to.
/// The package is a compound file (<see cref="CompoundFile"/>) of database tables and streams. Its files are in cabinets
/// (<see cref="Cabinet"/>), inside it or next to it, keyed by the File table; where each goes comes from the Directory and Component
/// tables; and how the mod is started comes from its shortcuts' arguments (Age of Redemption's <c>-console -user AoR -chron aor_sp</c>).
/// What it lays out is given as the folder it installs into, so that the import reads it as it reads an installed mod. [Q157]
/// </summary>
public sealed class WindowsInstaller
{
    const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz._";

    readonly CompoundFile cfb;
    readonly Dictionary<string, string> streams = new(StringComparer.Ordinal);   // decoded name -> stored name
    readonly List<string?> strings = [null];
    readonly int stringRef;
    readonly Dictionary<string, List<(string Name, int Type)>> columns = new(StringComparer.Ordinal);

    /// <summary>Each file the package installs: its path under the folder it installs into, and its bytes.</summary>
    public IReadOnlyList<(string Path, byte[] Data)> Files { get; }

    /// <summary>The arguments of the package's shortcuts (how the mod is started).</summary>
    public IReadOnlyList<string> StartLines { get; }

    public WindowsInstaller(string path)
    {
        string what = Path.GetFileName(path);
        cfb = new CompoundFile(File.ReadAllBytes(path));
        foreach (var stored in cfb.Streams.Keys) streams[Decode(stored)] = stored;
        if (!streams.ContainsKey("!_StringPool") || !streams.ContainsKey("!_Columns"))
            throw new InvalidDataException($"{what} is a compound file but not a Windows Installer package");

        // The string pool: entry n is string n (0 is no string); a zero length with references means the length is in the next entry.
        var pool = Stream("!_StringPool");
        var data = Stream("!_StringData");
        int codepage = (pool[0] | pool[1] << 8) | (pool[2] | (pool[3] & 0x7f) << 8) << 16;
        stringRef = (pool[3] & 0x80) != 0 ? 3 : 2;
        var text = codepage is > 0 and not 65001 && codepage < 65536 ? CodePage(codepage) : Encoding.UTF8;
        int offset = 0;
        for (int i = 1; i * 4 + 3 < pool.Length; i++)
        {
            long length = pool[i * 4] | pool[i * 4 + 1] << 8;
            int refs = pool[i * 4 + 2] | pool[i * 4 + 3] << 8;
            if (length == 0 && refs != 0 && (i + 1) * 4 + 3 < pool.Length)
            {
                i++;
                length = (uint)(pool[i * 4] | pool[i * 4 + 1] << 8 | pool[i * 4 + 2] << 16 | pool[i * 4 + 3] << 24);
            }
            if (offset + length > data.Length) throw new InvalidDataException($"{what}: its string pool runs past its strings");
            strings.Add(length == 0 && refs == 0 ? null : text.GetString(data, offset, (int)length));
            offset += (int)length;
        }

        // The columns of every table (the _Columns table's own layout is fixed: Table, Number, Name, Type).
        foreach (var row in Rows("!_Columns", [("Table", 0x0800), ("Number", 0x0502), ("Name", 0x0800), ("Type", 0x0502)]))
            if (row["Table"] is string table && row["Name"] is string name && row["Number"] is int number && row["Type"] is int type)
            {
                if (!columns.TryGetValue(table, out var list)) columns[table] = list = [];
                while (list.Count < number) list.Add(("", 0));
                list[number - 1] = (name, type);
            }

        var directories = Table("Directory").ToDictionary(r => (string)r["Directory"]!, StringComparer.Ordinal);
        var components = Table("Component").ToDictionary(r => (string)r["Component"]!, r => r["Directory_"] as string, StringComparer.Ordinal);
        var dirPaths = new Dictionary<string, string>(StringComparer.Ordinal);
        string DirPath(string key, int depth = 0)
        {
            if (dirPaths.TryGetValue(key, out var known)) return known;
            if (depth > 64 || !directories.TryGetValue(key, out var d)) return "";
            string parent = d["Directory_Parent"] is string p && p != key ? DirPath(p, depth + 1) : "";
            string own = d["DefaultDir"] is string dd ? LongName(dd.Split(':')[0]) : "";
            string full = own is "" or "." || parent.Length == 0 && own == "SourceDir" ? parent : parent.Length == 0 ? own : parent + "/" + own;
            return dirPaths[key] = full;
        }

        // The cabinets: in the package (a Media row's "#name" is its stream) or next to it.
        var cabinets = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in Table("Media"))
            if (m["Cabinet"] is string cab && cab.Length > 0)
            {
                byte[] bytes;
                if (cab[0] == '#')
                {
                    if (!streams.ContainsKey(cab[1..])) throw new InvalidDataException($"{what}: its cabinet {cab[1..]} is not in it");
                    bytes = Stream(cab[1..]);
                }
                else
                {
                    string beside = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, cab);
                    if (!File.Exists(beside)) throw new InvalidDataException($"{what}: its cabinet {cab} is not beside it");
                    bytes = File.ReadAllBytes(beside);
                }
                foreach (var (name, content) in Cabinet.Read(bytes, $"{what}'s cabinet {cab.TrimStart('#')}")) cabinets.TryAdd(name, content);
            }

        var files = new List<(string Path, byte[] Data)>();
        foreach (var f in Table("File"))
        {
            string key = (string)f["File"]!;
            if (!cabinets.TryGetValue(key, out var bytes))
                throw new InvalidDataException($"{what}: its file {key} is in none of its cabinets (a package laid out beside its files): add the folder it installs instead");
            string dir = f["Component_"] is string c && components.TryGetValue(c, out var d) && d is not null ? DirPath(d) : "";
            string name = f["FileName"] is string fn ? LongName(fn) : key;
            files.Add((dir.Length == 0 ? name : dir + "/" + name, bytes));
        }
        // Under the folder it installs into: the deepest folder all its files share.
        var common = files.Count == 0 ? [] : files.Select(f => f.Path.Split('/')[..^1]).Aggregate((a, b) => [.. a.Zip(b).TakeWhile(p => p.First == p.Second).Select(p => p.First)]);
        Files = [.. files.Select(f => (string.Join('/', f.Path.Split('/')[common.Length..]), f.Data))];
        StartLines = [.. Table("Shortcut").Select(s => s["Arguments"] as string).OfType<string>().Where(a => a.Length > 0)];
    }

    static Encoding CodePage(int codepage)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try { return Encoding.GetEncoding(codepage); } catch (ArgumentException) { return Encoding.Latin1; }
        catch (NotSupportedException) { return Encoding.Latin1; }
    }

    /// <summary>Decodes a Windows Installer stream's stored name (its tables are <c>!Name</c>).</summary>
    public static string Decode(string stored)
    {
        var s = new StringBuilder();
        foreach (char c in stored)
        {
            if (c is >= (char)0x3800 and < (char)0x4800) { int v = c - 0x3800; s.Append(Alphabet[v & 0x3f]).Append(Alphabet[v >> 6 & 0x3f]); }
            else if (c is >= (char)0x4800 and < (char)0x4840) s.Append(Alphabet[c - 0x4800]);
            else if (c == (char)0x4840) s.Append('!');
            else s.Append(c);
        }
        return s.ToString();
    }

    /// <summary>Returns the long name from a name as the tables write it (<c>short|long</c>).</summary>
    static string LongName(string name) => name.Contains('|') ? name[(name.IndexOf('|') + 1)..] : name;

    byte[] Stream(string decoded) => cfb.Read(streams[decoded]);

    IEnumerable<Dictionary<string, object?>> Table(string name) =>
        columns.TryGetValue(name, out var list) && streams.ContainsKey("!" + name) ? Rows("!" + name, list) : [];

    /// <summary>Returns a table's rows. A table is stored column by column; a string is stored as its number in the pool, and an integer with its top bit flipped.</summary>
    List<Dictionary<string, object?>> Rows(string stream, List<(string Name, int Type)> cols)
    {
        var bytes = Stream(stream);
        int Width(int type) => (type & 0x0800) != 0 ? ((type & 0x0f00) == 0x0900 && (type & 0xff) == 0 ? 2 : stringRef) : (type & 0xff) <= 2 ? 2 : 4;
        int rowWidth = cols.Sum(c => Width(c.Type));
        int rows = rowWidth == 0 ? 0 : bytes.Length / rowWidth;
        var result = Enumerable.Range(0, rows).Select(_ => new Dictionary<string, object?>(StringComparer.Ordinal)).ToList();
        int at = 0;
        foreach (var (name, type) in cols)
        {
            int w = Width(type);
            for (int r = 0; r < rows; r++, at += w)
            {
                int raw = w switch { 2 => bytes[at] | bytes[at + 1] << 8, 3 => bytes[at] | bytes[at + 1] << 8 | bytes[at + 2] << 16, _ => BitConverter.ToInt32(bytes, at) };
                object? value = (type & 0x0800) != 0
                    ? (raw > 0 && raw < strings.Count ? strings[raw] : null)
                    : raw == 0 ? null : w == 2 ? raw ^ 0x8000 : raw ^ int.MinValue;
                result[r][name] = value;
            }
        }
        return result;
    }
}
