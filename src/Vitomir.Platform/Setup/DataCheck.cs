// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The check of an install against the setup's manifest.
using System.Globalization;
using System.Security.Cryptography;
using Vitomir.Formats;

namespace Vitomir.Platform.Setup;

/// <summary>How far a check goes: every file's size (fast: a few milliseconds), or its size and SHA-256 (reading the whole 1.26 GB).</summary>
public enum CheckDepth { Sizes, Full }

/// <summary>
/// A step's progress, for the command line's percentages and the window's bar: which pass it is (<see cref="Step"/>: <see cref="Sizes"/>,
/// <see cref="Hashes"/>, <see cref="Copy"/>), the file it is at (only a file that the pass reads: a file missing from the install is never
/// named), and how far along it is.
/// </summary>
public sealed record SetupProgress(string Step, string Item, long Done, long Total)
{
    /// <summary>The check by size (also an import's first pass).</summary>
    public const string Sizes = "sizes";
    /// <summary>The full check: every file's size and SHA-256.</summary>
    public const string Hashes = "sizes and hashes";
    /// <summary>The import's copy: each file copied, read back and hashed (or kept when it is there and correct).</summary>
    public const string Copy = "copy and hash";
}

/// <summary>One file of the manifest that isn't as the manifest says: missing, of a different size, or with different bytes.</summary>
public sealed record FileProblem(string Part, string Path, string Why)
{
    public override string ToString() => $"{Path}: {Why}";
}

/// <summary>How an optional part stands in an install: all there and correct, not there at all, or partly there or wrong.</summary>
public enum PartState { Whole, Absent, Broken }

/// <summary>
/// What the check found: the files of the manifest's required part that are missing or changed, by name (<see cref="Problems"/>); the
/// optional part's state and its problems; the install's files that would override them (<see cref="Overriding"/>: an extra <c>.nob</c>,
/// loose files in a folder with one of the archives' folder names, an extra file among the loose folders Vitomir reads), which are left
/// out and reported; how many other files were passed over; and where each named file is (its spelling in this install).
/// </summary>
public sealed record DataCheckReport(
    string Folder, Store Store, DataManifest Manifest, CheckDepth Depth,
    IReadOnlyList<FileProblem> Problems, PartState Scripts, IReadOnlyList<FileProblem> ScriptProblems,
    IReadOnlyList<string> Overriding, int Ignored, IReadOnlyDictionary<string, string> Found)
{
    /// <summary>Whether every file of the required part is there and as the manifest says (by size, or by size and hash).</summary>
    public bool GameWhole => Problems.Count == 0;

    /// <summary>
    /// The files of <see cref="Overriding"/> that would <b>replace</b> one of 1.1's own files: a loose file with the same path as one of the
    /// manifest's archives' entries (a texture pack's <c>Materials/...</c> over the one in <c>LMaterials.nob</c>), or an extra <c>.nob</c>
    /// holding such a path (<see cref="DataCheck.Replacements"/>). The others only <see cref="Adding"/>: new files, reported as additions.
    /// </summary>
    public IReadOnlyList<string> Replacing { get; init; } = [];

    /// <summary>The files of <see cref="Overriding"/> that only add a file 1.1 doesn't have (as the SDK's loose <c>Materials</c> files do), not <see cref="Replacing"/>.</summary>
    public IReadOnlyList<string> Adding => [.. Overriding.Except(Replacing, StringComparer.OrdinalIgnoreCase)];
}

/// <summary>
/// Checks an install: the files Vitomir reads, not the folder, with files that would override them left out and reported. Only the
/// manifest's files are looked at, each found ignoring case, by its size (<see cref="CheckDepth.Sizes"/>) or its size and SHA-256
/// (<see cref="CheckDepth.Full"/>; an import always hashes, <see cref="DataImport"/>). Everything else in the folder is ignored, whatever it
/// is, except the files that would change what the game reads (<see cref="Overrides"/>). Nothing is written.
/// </summary>
public static class DataCheck
{
    /// <summary>Checks <paramref name="folder"/> against <paramref name="manifest"/>.</summary>
    public static DataCheckReport Run(string folder, DataManifest manifest, CheckDepth depth, IProgress<SetupProgress>? progress = null, CancellationToken cancel = default)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var index = Index(folder);
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var problems = new Dictionary<string, List<FileProblem>>();
        foreach (var p in manifest.Parts) problems[p.Name] = [];
        // The progress counts and names only the files this pass reads (those the install has): a GOG copy has no Codex sources, and a bar
        // labeled with them named files that were never read.
        string step = depth == CheckDepth.Full ? SetupProgress.Hashes : SetupProgress.Sizes;
        var present = manifest.Files.Where(f => index.ContainsKey(f.Path)).ToList();
        long total = depth == CheckDepth.Full ? present.Sum(f => f.Size) : present.Count, done = 0;
        foreach (var f in manifest.Files)
        {
            cancel.ThrowIfCancellationRequested();
            if (!index.TryGetValue(f.Path, out var full)) problems[f.Part].Add(new(f.Part, f.Path, "missing"));
            else
            {
                found[f.Path] = full;
                long size = new FileInfo(full).Length;
                if (size != f.Size) problems[f.Part].Add(new(f.Part, f.Path, $"{size.ToString("N0", CultureInfo.InvariantCulture)} bytes, not {f.Size.ToString("N0", CultureInfo.InvariantCulture)}"));
                else if (depth == CheckDepth.Full && Hash(full, f, progress, step, done, total, cancel) is var hash && hash != f.Sha256)
                    problems[f.Part].Add(new(f.Part, f.Path, $"other bytes of the same size (SHA-256 {hash[..12]}..., not {f.Sha256[..12]}...)"));
                done += depth == CheckDepth.Full ? f.Size : 1;
                progress?.Report(new(step, f.Path, done, total));
            }
        }

        var required = manifest.Parts.Where(p => p.Required).SelectMany(p => problems[p.Name]).ToList();
        var scriptProblems = problems.TryGetValue(DataManifest.Scripts, out var s) ? s : [];
        int scriptFiles = manifest.Of(DataManifest.Scripts).Count();
        var scripts = scriptProblems.Count == 0 ? PartState.Whole
            : scriptProblems.Count(p => p.Why == "missing") == scriptFiles ? PartState.Absent : PartState.Broken;
        var overriding = Overrides(index, manifest);
        int ignored = index.Count - found.Count - overriding.Count;
        return new DataCheckReport(folder, InstallFinder.StoreOf(folder), manifest, depth, required, scripts, scriptProblems, overriding, ignored, found)
        {
            Replacing = Replacements(overriding, index, manifest),
        };
    }

    /// <summary>
    /// Returns the files that would override the manifest's: an extra <c>.nob</c> at the top (1.1 mounts every one), a loose file in a top
    /// folder named like the archives' folders (<see cref="DataManifest.OverrideFolders"/>: <c>materials</c>, <c>3d</c>, …, as a texture pack
    /// installs them), or one in the loose folders Vitomir reads that the manifest doesn't name (a mod's chronicle, sound or script). The loose
    /// <c>Sounds</c> folder is both: its manifest's files are 1.1's own, and any other file in it is an override.
    /// </summary>
    public static IReadOnlyList<string> Overrides(IReadOnlyDictionary<string, string> index, DataManifest manifest)
    {
        var named = new HashSet<string>(manifest.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
        var read = new HashSet<string>(manifest.OverrideFolders.Concat(DataManifest.GameFolders).Append(DataManifest.ScriptsFolder), StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var rel in index.Keys)
        {
            if (named.Contains(rel)) continue;
            int slash = rel.IndexOf('/');
            bool over = slash < 0 ? rel.EndsWith(".nob", StringComparison.OrdinalIgnoreCase) : read.Contains(rel[..slash]);
            if (over) list.Add(rel);
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    /// <summary>
    /// Returns which of the files left out would replace one of 1.1's own (a console once reported every one as an override): a loose file
    /// whose path is that of one of 1.1's files, either the manifest's own or an entry of one of its archives found in the install (reading
    /// their directories, not their files: <see cref="NobArchive"/>), or an extra <c>.nob</c> holding one such path. Every other one only adds
    /// a file (as the SDK's loose <c>Materials</c> files do). An archive that can't be read as one adds nothing to 1.1's paths, and an extra
    /// one that can't be read is reported as an addition. The result is in <paramref name="overriding"/>'s order.
    /// </summary>
    public static IReadOnlyList<string> Replacements(IReadOnlyList<string> overriding, IReadOnlyDictionary<string, string> index, DataManifest manifest)
    {
        if (overriding.Count == 0) return [];
        var own = new HashSet<string>(manifest.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
        foreach (var f in manifest.Files)
            if (f.Path.IndexOf('/') < 0 && f.Path.EndsWith(".nob", StringComparison.OrdinalIgnoreCase) && index.TryGetValue(f.Path, out var full))
                foreach (var name in EntriesOf(full)) own.Add(name);
        var list = new List<string>();
        foreach (var o in overriding)
        {
            bool archive = o.IndexOf('/') < 0 && o.EndsWith(".nob", StringComparison.OrdinalIgnoreCase);
            if (archive ? index.TryGetValue(o, out var full) && EntriesOf(full).Any(own.Contains) : own.Contains(o)) list.Add(o);
        }
        return list;
    }

    /// <summary>Returns an archive's entry paths (with forward slashes), or none when it can't be read as one.</summary>
    static IReadOnlyList<string> EntriesOf(string archive)
    {
        try
        {
            using var nob = new NobArchive(archive);
            return [.. nob.Entries.Select(e => e.Name)];
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException) { return []; }
    }

    /// <summary>Returns every file under <paramref name="folder"/>: its path relative to it (with forward slashes) → its full path, ignoring case.</summary>
    public static Dictionary<string, string> Index(string folder)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder)) return map;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var f in Directory.EnumerateFiles(folder, "*", options))
            map.TryAdd(Path.GetRelativePath(folder, f).Replace(Path.DirectorySeparatorChar, '/'), f);
        return map;
    }

    /// <summary>Returns a file's SHA-256, reporting the progress every 64 MB.</summary>
    static string Hash(string full, ManifestFile f, IProgress<SetupProgress>? progress, string step, long before, long total, CancellationToken cancel)
    {
        using var s = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1 << 20];
        long read = 0, said = 0;
        int n;
        while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancel.ThrowIfCancellationRequested();
            sha.AppendData(buffer, 0, n);
            read += n;
            if (read - said >= 64L << 20) { said = read; progress?.Report(new(step, f.Path, before + read, total)); }
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
}
