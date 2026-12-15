// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The files an earlier release left in the Vitomir folder, found through the lists of files that every release carries, and removed.
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Vitomir.Platform.Setup;

/// <summary>A file an earlier release left: its path under the Vitomir folder (with <c>/</c>), its size, its SHA-256, and the releases that shipped it that way.</summary>
public sealed record OldProgramFile(string Path, long Bytes, string Sha256, IReadOnlyList<string> Releases);

/// <summary>What <see cref="OldProgramFiles.Find"/> found: the Vitomir folder, the files, and the releases whose lists were read.</summary>
public sealed record OldProgramFilesPlan(string Top, IReadOnlyList<OldProgramFile> Files, IReadOnlyList<string> Releases)
{
    /// <summary>The files' total bytes.</summary>
    public long Bytes => Files.Sum(f => f.Bytes);
}

/// <summary>What <see cref="OldProgramFiles.Remove"/> did: the files removed and their bytes, the folders they left empty and that were removed, and each file kept, with the reason.</summary>
public sealed record OldProgramFilesReport(int Removed, long Bytes, int Folders, IReadOnlyList<(string Path, string Why)> Kept)
{
    /// <summary>The report in words (for example: <i>Removed 11 files and 1 folder no longer needed (4.9 MB).</i>).</summary>
    public string Line
    {
        get
        {
            string files = Removed == 1 ? "1 file" : $"{Removed} files";
            string folders = Folders switch { 0 => "", 1 => " and 1 folder", _ => $" and {Folders} folders" };
            string kept = Kept.Count switch { 0 => "", 1 => " 1 file could not be removed.", _ => $" {Kept.Count} files could not be removed." };
            return $"Removed {files}{folders} no longer needed ({SetupWords.Size(Bytes)}).{kept}";
        }
    }
}

/// <summary>
/// The files an earlier release left in the Vitomir folder. A new version unzipped over an old one replaces the files they share, but the
/// old version's files that the new one no longer has are left behind. Every release's package lists its own files (<c>bin\files.sha256</c>:
/// each file's SHA-256 and its path, in the coreutils format) and carries the lists of the releases before it
/// (<c>bin\releases\&lt;version&gt;.sha256</c>, each that release's own <c>files.sha256</c> as it shipped). A file here is an old one when
/// an earlier release's list has its path with its SHA-256 and this version's list doesn't have its path: it is exactly a file that release
/// shipped, and this version doesn't use it. Nothing else is touched: not a file no list names (the player's own, another program's), one
/// changed since it was unzipped, one this version uses, <c>vitomir.ini</c>, the portable user folder (<c>UserData</c>), or the user folder
/// in use when it is inside. Only the paths the lists name are looked at; the folder is never walked. A path is also looked for under a
/// <c>Vitomir</c> folder at the top: 1.0.0's zip had its files in one, so unzipped into <c>C:\Games\Vitomir</c> it made
/// <c>C:\Games\Vitomir\Vitomir</c>.
/// </summary>
public static class OldProgramFiles
{
    /// <summary>The name of a package's list of its own files, next to its programs.</summary>
    public const string ListName = "files.sha256";

    /// <summary>The folder next to the programs that holds the earlier releases' lists, one <c>&lt;version&gt;.sha256</c> each.</summary>
    public const string ReleasesFolder = "releases";

    /// <summary>The folder 1.0.0's zip had its files in.</summary>
    public const string NestedFolder = "Vitomir";

    static readonly Regex Entry = new(@"^([0-9a-fA-F]{64}) [ *](.+)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Returns null when the Vitomir folder of <paramref name="programFolder"/> can be looked through (its own list and an earlier release's
    /// are next to its programs), or else the reason it can't; it checks only whether the files are there, so it is cheap enough for a page.
    /// </summary>
    public static string? Why(string programFolder)
    {
        if (!File.Exists(Path.Combine(programFolder, ListName))) return $"this Vitomir has no list of its own files ({ListName} beside its programs): only a release's package has one";
        string releases = Path.Combine(programFolder, ReleasesFolder);
        if (!Directory.Exists(releases) || Directory.GetFiles(releases, "*.sha256").Length == 0) return "this Vitomir carries no list of an earlier release's files";
        return null;
    }

    /// <summary>
    /// Finds the old files: each path an earlier release's list names that this version's doesn't, present, not behind a link, and with a
    /// SHA-256 that release listed for it. Returns null, with the reason, when a list is missing or isn't one (a line that isn't a SHA-256 and a
    /// path, or a path that leaves the folder): nothing is then removed. <paramref name="userFolder"/>, when inside the Vitomir folder, is
    /// never looked in.
    /// </summary>
    public static OldProgramFilesPlan? Find(string programFolder, string? userFolder, out string? refused)
    {
        refused = Why(programFolder);
        if (refused is not null) return null;
        string top = UserFolderPlace.TopOf(programFolder);
        var current = Read(Path.Combine(programFolder, ListName), out refused);
        if (current is null) return null;
        var now = new HashSet<string>(current.Select(e => e.Path), StringComparer.OrdinalIgnoreCase);

        // Each earlier path, as listed and under the nested folder, with the SHA-256s and the releases that listed it.
        var earlier = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.OrdinalIgnoreCase);
        var releases = new List<string>();
        foreach (string list in Directory.GetFiles(Path.Combine(programFolder, ReleasesFolder), "*.sha256").Order(StringComparer.Ordinal))
        {
            string release = Path.GetFileNameWithoutExtension(list);
            var entries = Read(list, out refused);
            if (entries is null) return null;
            releases.Add(release);
            foreach (var (path, sha) in entries)
                foreach (string at in new[] { path, NestedFolder + "/" + path })
                {
                    if (!earlier.TryGetValue(at, out var shas)) earlier[at] = shas = new(StringComparer.OrdinalIgnoreCase);
                    if (!shas.TryGetValue(sha, out var by)) shas[sha] = by = [];
                    by.Add(release);
                }
        }

        string? user = userFolder is { Length: > 0 } ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(userFolder)) : null;
        var found = new List<OldProgramFile>();
        foreach (var (path, shas) in earlier.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (now.Contains(path) || Kept(path)) continue;
            string full = Path.GetFullPath(Path.Combine(top, path));
            if (user is not null && Under(full, user)) continue;
            if (!Plain(top, full, out var file)) continue;
            string sha;
            try { sha = Sha(full); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }   // one it cannot read is not known to be old
            if (shas.TryGetValue(sha, out var by)) found.Add(new(path, file!.Length, sha, by.Distinct().ToList()));
        }
        return new(top, found, releases);
    }

    /// <summary>
    /// Removes the old files: each is checked again first (still there, not behind a link, and with the SHA-256 found), then deleted; then
    /// each folder they were in, up to the Vitomir folder, is removed when left empty. A file that can't be deleted is kept, with the reason.
    /// </summary>
    public static OldProgramFilesReport Remove(OldProgramFilesPlan plan, Action<string>? say = null)
    {
        int removed = 0, folders = 0;
        long bytes = 0;
        var kept = new List<(string, string)>();
        var emptied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in plan.Files)
        {
            string full = Path.GetFullPath(Path.Combine(plan.Top, f.Path));
            try
            {
                if (!Plain(plan.Top, full, out var file)) continue;                               // gone since (or now behind a link)
                if (!Sha(full).Equals(f.Sha256, StringComparison.OrdinalIgnoreCase)) { kept.Add((f.Path, "it was changed after it was found")); continue; }
                if (file!.IsReadOnly) file.IsReadOnly = false;
                File.Delete(full);
                removed++;
                bytes += f.Bytes;
                emptied.Add(Path.GetDirectoryName(full)!);
                say?.Invoke($"removed {f.Path} ({f.Bytes} bytes, as {string.Join(", ", f.Releases)} shipped it)");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                kept.Add((f.Path, SetupWords.Plain(e.Message)));
                say?.Invoke($"kept {f.Path}: {e.Message}");
            }
        }
        string top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(plan.Top));
        foreach (string folder in emptied.OrderByDescending(d => d.Length))
            for (string? d = folder; d is not null && Under(d, top) && !d.Equals(top, StringComparison.OrdinalIgnoreCase); d = Path.GetDirectoryName(d))
            {
                try
                {
                    var info = new DirectoryInfo(d);
                    if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.EnumerateFileSystemInfos().Any()) break;
                    info.Delete();
                    folders++;
                    say?.Invoke($"removed the empty folder {Path.GetRelativePath(top, d)}");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { break; }
            }
        return new(removed, bytes, folders, kept);
    }

    /// <summary>Reads a list (each line a SHA-256, two spaces or a space and <c>*</c>, and a path under the folder with <c>/</c>), or returns null with the reason.</summary>
    public static IReadOnlyList<(string Path, string Sha256)>? Read(string list, out string? refused)
    {
        refused = null;
        var entries = new List<(string, string)>();
        string[] lines;
        try { lines = File.ReadAllLines(list); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { refused = $"{Path.GetFileName(list)} could not be read ({SetupWords.Plain(e.Message)})"; return null; }
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0) continue;
            var m = Entry.Match(line);
            if (!m.Success || !Inside(m.Groups[2].Value)) { refused = $"{Path.GetFileName(list)}, line {i + 1}, is not a SHA-256 and a path in the Vitomir folder"; return null; }
            entries.Add((m.Groups[2].Value, m.Groups[1].Value.ToLowerInvariant()));
        }
        if (entries.Count == 0) { refused = $"{Path.GetFileName(list)} lists no file"; return null; }
        return entries;
    }

    /// <summary>Returns whether a path is one a list may name: relative, with <c>/</c>, with no empty, <c>.</c> or <c>..</c> part, and no <c>\</c> or <c>:</c>.</summary>
    static bool Inside(string path) =>
        path.IndexOfAny(['\\', ':']) < 0 && !path.StartsWith('/') && path.Split('/').All(p => p.Length > 0 && p is not ("." or ".."));

    /// <summary>
    /// Returns whether a path is the player's own in the Vitomir folder, never an old file whatever a list says: <c>vitomir.ini</c>, its kept
    /// copy, and the portable user folder (<c>UserData</c>), in use or not.
    /// </summary>
    static bool Kept(string path) =>
        path.Equals(VitomirIni.FileName, StringComparison.OrdinalIgnoreCase) || path.Equals(VitomirIni.FileName + ".previous", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(UserFolderPlace.PortableName + "/", StringComparison.OrdinalIgnoreCase);

    static bool Under(string full, string folder) =>
        full.Equals(folder, StringComparison.OrdinalIgnoreCase) || full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns whether <paramref name="full"/> is a file inside <paramref name="top"/>, with neither it nor any folder between them a link (a junction or a symbolic link).</summary>
    static bool Plain(string top, string full, out FileInfo? file)
    {
        file = null;
        top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(top));
        if (!full.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
        var info = new FileInfo(full);
        if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        for (var d = info.Directory; d is not null && !d.FullName.TrimEnd(Path.DirectorySeparatorChar).Equals(top, StringComparison.OrdinalIgnoreCase); d = d.Parent)
            if (d.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        file = info;
        return true;
    }

    static string Sha(string full)
    {
        using var s = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }
}
