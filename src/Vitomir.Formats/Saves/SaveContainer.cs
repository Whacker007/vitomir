// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's save file (Vitomir's own): moved here from the platform's SaveService.cs in 2.0, so the Classic game's saves and the
// platform's write the one container without the game reaching the platform's implementation.
using System.IO.Compression;
using System.Text;

namespace Vitomir.Formats.Saves;

/// <summary>
/// The save container: one file, a zip of readable text parts, written crash-safe (beside the slot, forced to the disk
/// and read back whole before the slot is touched, the version it replaces kept as <see cref="PreviousOf"/>), or a loose
/// folder of the same parts (the development form). It is the Classic game's save file made the platform's: the Classic save
/// keeps its own parts inside it, as it always has; the platform's saves write theirs in it too.
/// </summary>
public static class SaveContainer
{
    /// <summary>The previous version of a slot, kept beside it when it is saved over.</summary>
    public static string PreviousOf(string path) => path + ".previous";

    /// <summary>
    /// Writes <paramref name="parts"/> (names with <c>/</c> between folders) as one zip at <paramref name="path"/>, crash-safe:
    /// the slot is replaced only once the new file has read back (every part, and <paramref name="check"/> when given).
    /// </summary>
    public static void Write(string path, IEnumerable<(string Name, string Text)> parts, Action<string>? check = null)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir is not null) Directory.CreateDirectory(dir);
        string temp = path + ".writing";
        using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var (name, text) in parts)
                {
                    var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                    using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                    w.Write(text);
                }
            file.Flush(flushToDisk: true);
        }
        Read(temp);                                                     // it must read back, or the slot is not touched
        check?.Invoke(temp);
        if (File.Exists(path)) File.Copy(path, PreviousOf(path), overwrite: true);
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Writes the parts as a loose folder (the development form).</summary>
    public static void WritePlain(string folder, IEnumerable<(string Name, string Text)> parts)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, text) in parts)
        {
            string at = Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            File.WriteAllText(at, text, new UTF8Encoding(false));
        }
    }

    /// <summary>Every part of a save (a zip, or a loose folder's <c>.jsonc</c> files), by name with <c>/</c> between folders, whatever the case.</summary>
    public static IReadOnlyDictionary<string, string> Read(string path)
    {
        if (Directory.Exists(path))
            return Directory.EnumerateFiles(path, "*.jsonc", SearchOption.AllDirectories).ToDictionary(
                f => Path.GetRelativePath(path, f).Replace(Path.DirectorySeparatorChar, '/'), File.ReadAllText, StringComparer.OrdinalIgnoreCase);
        using var zip = ZipFile.OpenRead(path);
        return zip.Entries.Where(e => e.Name.Length > 0).ToDictionary(e => e.FullName.Replace('\\', '/'), e =>
        {
            using var r = new StreamReader(e.Open(), Encoding.UTF8);
            return r.ReadToEnd();
        }, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>One part only (what a load list needs), or null when the save has none of that name.</summary>
    public static string? ReadPart(string path, string name)
    {
        if (Directory.Exists(path))
        {
            string at = Path.Combine(path, name.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(at) ? File.ReadAllText(at) : null;
        }
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), name, StringComparison.OrdinalIgnoreCase));
        if (entry is null) return null;
        using var r = new StreamReader(entry.Open(), Encoding.UTF8);
        return r.ReadToEnd();
    }
}
