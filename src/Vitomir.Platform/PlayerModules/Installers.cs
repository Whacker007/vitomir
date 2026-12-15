// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using System.Text.RegularExpressions;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// Handles a pack that is an installer, and a pack made for 1.1's <c>-user</c> switch. Some of 1.1's mods shipped as installers. Vitomir
/// runs no program a pack brings; it reads inside the kinds it can read without running them (<see cref="Readable"/>: a Windows
/// Installer package, a cabinet, or a self-extracting zip, 7-Zip or RAR) and refuses the rest by their kind (Inno Setup's among them),
/// saying to install the mod into a copy of 1.1 and add that folder (the import then takes only what isn't 1.1's own,
/// <see cref="PlayerModuleImport"/>). A mod started with <c>-user &lt;folder&gt;</c> (1.1's switch: that folder's files and archives
/// take precedence over the game's) has its data in that folder, which the import finds from the line that starts it.
/// </summary>
public static partial class Installers
{
    /// <summary>How much of a program is searched for an installer's marks (an installer's own code is near its start).</summary>
    const int Searched = 4 << 20;

    /// <summary>
    /// Returns what kind of installer or self-extracting archive a file is, by its first bytes and the marks its maker leaves, or null when
    /// it is none that Vitomir knows (a plain program, or not a program).
    /// </summary>
    public static string? Kind(Stream file, string name)
    {
        var buffer = new byte[Searched];
        int n = file.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        var head = buffer.AsSpan(0, n);
        if (head.StartsWith("MSCF"u8)) return Cab;
        if (head.StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]))
            return name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) ? Msi : null;
        if (!head.StartsWith("MZ"u8)) return null;
        if (head.IndexOf("Inno Setup Setup Data"u8) >= 0 || head.IndexOf("Inno Setup"u8) >= 0) return "an Inno Setup installer";
        if (head.IndexOf("NullsoftInst"u8) >= 0 || head.IndexOf("Nullsoft Install System"u8) >= 0) return "an NSIS installer (Nullsoft's)";
        if (head.IndexOf("InstallShield"u8) >= 0) return "an InstallShield installer";
        if (head.IndexOf("Wise Installation"u8) >= 0 || head.IndexOf("WISE Installation"u8) >= 0) return "a Wise installer";
        if (head.IndexOf((ReadOnlySpan<byte>)[(byte)'7', (byte)'z', 0xBC, 0xAF, 0x27, 0x1C]) >= 0) return SevenZip;
        if (head.IndexOf("Rar!\u001a\u0007"u8) >= 0) return Rar;
        if (head.IndexOf("Setup was unable to decompress"u8) >= 0) return "an installer";
        return null;
    }

    /// <summary>The same as <see cref="Kind(Stream, string)"/>, for a file on disk.</summary>
    public static string? Kind(string path)
    {
        using var s = File.OpenRead(path);
        return Kind(s, Path.GetFileName(path));
    }

    /// <summary>
    /// Returns how to unpack an installer or self-extractor that Vitomir reads without running it (a Windows Installer package,
    /// <see cref="WindowsInstaller"/>; a cabinet, <see cref="Cabinet"/>; a self-extracting zip, 7-Zip or RAR, through SharpCompress) into a
    /// folder, returning how the mod is started where the package says so; null for anything else (a pack, or an installer of a kind it
    /// can't read, Inno Setup's among them).
    /// </summary>
    public static Func<string, string, IReadOnlyList<string>>? Readable(string path)
    {
        Span<byte> head = stackalloc byte[8];
        using (var f = File.OpenRead(path)) head = head[..f.ReadAtLeast(head, 8, throwOnEndOfStream: false)];
        if (Cabinet.Is(head))
            return (from, to) => { foreach (var (name, data) in Cabinet.Read(File.ReadAllBytes(from), Path.GetFileName(from))) Put(to, name, data); return []; };
        if (CompoundFile.Is(head) && path.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            return (from, to) => { var msi = new WindowsInstaller(from); foreach (var (name, data) in msi.Files) Put(to, name, data); return msi.StartLines; };
        if (!head.StartsWith("MZ"u8)) return null;
        string? kind;
        using (var f = File.OpenRead(path)) kind = Kind(f, Path.GetFileName(path));
        if (kind is null && IsZip(path))
            return (from, to) => { using var zip = System.IO.Compression.ZipFile.OpenRead(from); foreach (var e in zip.Entries.Where(e => e.Name.Length > 0)) { using var s = e.Open(); Put(to, e.FullName, s); } return []; };
        if (kind == SevenZip)
            return (from, to) =>
            {
                var bytes = File.ReadAllBytes(from);
                int at = bytes.AsSpan().IndexOf((ReadOnlySpan<byte>)[(byte)'7', (byte)'z', 0xBC, 0xAF, 0x27, 0x1C]);
                using var archive = SharpCompress.Archives.SevenZip.SevenZipArchive.Open(new MemoryStream(bytes, at, bytes.Length - at));
                Extract(archive, to);
                return [];
            };
        if (kind == Rar)
            return (from, to) =>
            {
                using var archive = SharpCompress.Archives.Rar.RarArchive.Open(from, new SharpCompress.Readers.ReaderOptions { LookForHeader = true });
                Extract(archive, to);
                return [];
            };
        return null;
    }

    const string SevenZip = "a self-extracting 7-Zip archive", Rar = "a self-extracting RAR archive";
    const string Msi = "a Windows Installer package (.msi)", Cab = "a cabinet archive (Microsoft's .cab)";

    /// <summary>Returns whether a kind that <see cref="Kind(Stream, string)"/> names is one Vitomir reads inside when it is added on its own.</summary>
    public static bool CanRead(string kind) => kind is Msi or Cab or SevenZip or Rar;

    /// <summary>What a pack's installer of a kind Vitomir reads is told: to add it on its own.</summary>
    public const string AddAlone = "Vitomir reads inside this kind: add it on its own (vitomir-platform --setup module-add with its path), not inside a pack";

    static bool IsZip(string path)
    {
        try { using var zip = System.IO.Compression.ZipFile.OpenRead(path); return zip.Entries.Count > 0; }
        catch (Exception e) when (e is InvalidDataException or IOException) { return false; }
    }

    static void Extract(SharpCompress.Archives.IArchive archive, string to)
    {
        using var reader = archive.ExtractAllEntries();
        while (reader.MoveToNextEntry())
            if (!reader.Entry.IsDirectory && reader.Entry.Key is { } key)
                using (var s = reader.OpenEntryStream()) Put(to, key, s);
    }

    static void Put(string to, string name, byte[] data) { using var s = new MemoryStream(data); Put(to, name, s); }

    /// <summary>Unpacks a file under <paramref name="to"/>, refusing it when its name would put it anywhere else.</summary>
    static void Put(string to, string name, Stream data)
    {
        var parts = name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Any(p => p is "." or ".." || p.Contains(':')))
            throw new InvalidDataException($"a file named {name}, which would be put outside the folder it unpacks into");
        string target = Path.Combine([to, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var file = File.Create(target);
        data.CopyTo(file);
    }

    /// <summary>Why an installer is refused, and what to do instead: one line, shown after its name and kind.</summary>
    public const string Why =
        "Vitomir cannot read inside this kind of installer, and it runs no program a pack brings, so it cannot install it either. " +
        "Install it into a copy of 1.1 (never the copy Vitomir imported from) and add that folder: the import takes only the files " +
        "that are not 1.1's own";

    /// <summary>
    /// Returns the folder that a start line names with <c>-user</c> (<c>vampire -user ChroniclesDamned -console</c>), in a script's text or a
    /// shortcut's (whose arguments are UTF-16), or null.
    /// </summary>
    public static string? UserFolder(byte[] file)
    {
        foreach (var text in new[] { Encoding.Latin1.GetString(file), Encoding.Unicode.GetString(file) })
            if (UserSwitch().Match(text) is { Success: true } m) return m.Groups[1].Value.Trim('"', '\\', '/');
        return null;
    }

    /// <summary>Returns whether a pack's file is a start line that may name a <c>-user</c> folder (a script or a shortcut).</summary>
    public static bool IsStartLine(string path) =>
        path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("""-user\s+("[^"]+"|[^\s"]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex UserSwitch();
}
