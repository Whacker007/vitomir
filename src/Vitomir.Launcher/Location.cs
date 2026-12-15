// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Where the launcher runs from: it checks its own folder at its start, and says plainly what is wrong and what to do (a package is
// meant to be unzipped into a folder of the player's own, not under Program Files).
using System.Text.RegularExpressions;

namespace Vitomir.Launcher;

/// <summary>What is wrong with the folder the launcher runs from.</summary>
public enum LocationKind
{
    /// <summary>Under <c>Program Files</c> or <c>Program Files (x86)</c> (found by the known folders' paths, not their names).</summary>
    ProgramFiles,
    /// <summary>Inside a zip being browsed: Windows' (or a zip program's) temporary copy under the temporary folder, or the zip's own shell path.</summary>
    InsideZip,
    /// <summary>A folder it can't write to (a test file couldn't be created and deleted there).</summary>
    NotWritable,
    /// <summary>The folder doesn't exist (a developer's <c>--location</c> naming one that isn't there); nothing is written to it.</summary>
    Missing,
}

/// <summary>One thing wrong with the folder, in words.</summary>
public sealed record LocationProblem(LocationKind Kind, string Words);

/// <summary>
/// The machine's own folders the check compares against: the program files' known folders (<c>FOLDERID_ProgramFiles</c>,
/// <c>FOLDERID_ProgramFilesX86</c>, through .NET's <see cref="Environment.SpecialFolder"/>), and the temporary folders (the user's
/// <c>%TEMP%</c>, <c>%TMP%</c>, <c>%LOCALAPPDATA%\Temp</c>, .NET's <see cref="Path.GetTempPath"/>). A test gives its own.
/// </summary>
public sealed record LocationPlaces(IReadOnlyList<string> ProgramFiles, IReadOnlyList<string> Temp)
{
    /// <summary>Returns this machine's folders.</summary>
    public static LocationPlaces ThisMachine()
    {
        static IEnumerable<string> Some(params string?[] all) => all.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!);
        var programs = Some(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                            Environment.GetEnvironmentVariable("ProgramW6432"));
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var temp = Some(Path.GetTempPath(), Environment.GetEnvironmentVariable("TEMP"), Environment.GetEnvironmentVariable("TMP"),
                        local.Length > 0 ? Path.Combine(local, "Temp") : null);
        return new([.. programs.Distinct(StringComparer.OrdinalIgnoreCase)], [.. temp.Distinct(StringComparer.OrdinalIgnoreCase)]);
    }
}

/// <summary>
/// Checks the folder the launcher runs from. At its start, the launcher checks its own folder (<see cref="AppContext.BaseDirectory"/>)
/// for the three places Vitomir can't work from, and says each plainly with what to do (<see cref="Advice"/>):
/// <list type="bullet">
/// <item><b>under Program Files</b> (either one), found by the known folders' paths, so that a Windows in another language, or one
/// whose program files are on another drive, is caught too. Windows lets no program write there without asking, and although Vitomir
/// keeps its user data apart, a package is meant to sit in a folder of the player's own;</item>
/// <item><b>inside a zip being browsed</b>: a program started from a zip that Explorer shows as a folder runs from a temporary copy
/// Windows makes under the temporary folder (<c>%TEMP%\Temp1_&lt;zip&gt;.zip\</c>), or 7-Zip (<c>%TEMP%\7zO&lt;hex&gt;\</c>) or WinRAR
/// (<c>%TEMP%\Rar$EXa&lt;n&gt;.&lt;n&gt;\</c>) do the same, with only some of its files and gone when the zip is closed; and the
/// zip's own shell path (<c>...\Vitomir.zip\VitomirPlatform\bin</c>, with a segment that is a <c>.zip</c> file), when it can be
/// told, is caught too;</item>
/// <item><b>a folder it can't write to</b>: a test file is created and deleted there (<see cref="WriteTest"/>).</item>
/// </list>
/// Nothing is refused: the launcher shows what it found, and the player can carry on. The check is pure apart from the write test,
/// which is passed in.
/// </summary>
public static class Location
{
    /// <summary>What to do, shown with every problem.</summary>
    public const string Advice = @"Unzip Vitomir's zip into a folder of your own, such as C:\Games\Vitomir, and start vitomir-launcher.exe from there.";

    /// <summary>A folder that Windows, 7-Zip or WinRAR makes (under the temporary folder) for a program started from inside a zip.</summary>
    static readonly Regex ZipTemp = new(@"^(Temp\d+_.+\.zip|7zO[0-9A-Fa-f]+|Rar\$[A-Za-z]{2,4}\d+(\.\d+)?|wz[0-9A-Fa-f]{2,})$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Checks <paramref name="folder"/> and returns what is wrong with it (nothing when all is well). <paramref name="writeTest"/> returns
    /// null when a file could be created and deleted in a folder, or else the reason (<see cref="WriteTest"/>); <paramref name="isFile"/>
    /// says whether a path is a file (for the zip's shell path), <see cref="File.Exists"/> by default.
    /// </summary>
    public static IReadOnlyList<LocationProblem> Check(string folder, LocationPlaces places, Func<string, string?> writeTest, Func<string, bool>? isFile = null)
    {
        isFile ??= File.Exists;
        string full = Norm(folder);
        var problems = new List<LocationProblem>();
        if (places.ProgramFiles.Select(Norm).FirstOrDefault(p => p.Length > 0 && Under(full, p)) is { } programs)
            problems.Add(new(LocationKind.ProgramFiles,
                $"Vitomir is in Program Files ({programs}), where it cannot write."));
        string? zip = null;
        foreach (var temp in places.Temp.Select(Norm).Where(t => t.Length > 0))
        {
            if (!Under(full, temp)) continue;
            var rest = Path.GetRelativePath(temp, full).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            if (rest.FirstOrDefault(s => ZipTemp.IsMatch(s)) is { } made) { zip = $"a temporary copy of a zip ({Path.Combine(temp, made)})"; break; }
        }
        if (zip is null)
        {
            // The zip's own shell path: a segment of the folder's path that is a .zip file.
            string at = "";
            foreach (var part in full.Split(Path.DirectorySeparatorChar))
            {
                at = at.Length == 0 ? (part.Length == 0 ? Path.DirectorySeparatorChar.ToString() : part + Path.DirectorySeparatorChar) : Path.Combine(at, part);
                if (part.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && isFile(at)) { zip = $"the zip {at}"; break; }
            }
        }
        if (zip is not null)
            problems.Add(new(LocationKind.InsideZip,
                $"Vitomir is running from inside its zip ({zip}), which does not work."));
        if (!Directory.Exists(full))
            problems.Add(new(LocationKind.Missing, $"Folder not found: {full} - nothing was written."));
        else if (zip is null && writeTest(full) is { } why)
            problems.Add(new(LocationKind.NotWritable,
                $"Vitomir cannot write in its folder {full} ({why}). It needs a folder of your own that it can write in."));
        return problems;
    }

    /// <summary>
    /// The write test: creates a file of its own in <paramref name="folder"/> (<c>.vitomir-write-test-&lt;guid&gt;.tmp</c>, always new,
    /// never an existing one), writes a byte, and deletes it again. Returns null when that worked, or else what failed.
    /// </summary>
    public static string? WriteTest(string folder)
    {
        string path = Path.Combine(folder, $".vitomir-write-test-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) f.WriteByte(0);
            File.Delete(path);
            return File.Exists(path) ? "a test file could be made there but not deleted" : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception again) when (again is IOException or UnauthorizedAccessException) { }
            return e is UnauthorizedAccessException ? "it is not allowed to" : e.Message;
        }
    }

    /// <summary>Returns the check's words: each problem, then <see cref="Advice"/>; nothing when all is well.</summary>
    public static IReadOnlyList<string> Words(IReadOnlyList<LocationProblem> problems) =>
        problems.Count == 0 ? []
        // Inside a zip, a missing temporary folder follows from the zip itself, so it is reported once. [N3]
        : [.. problems.Where(p => !(p.Kind == LocationKind.Missing && problems.Any(q => q.Kind == LocationKind.InsideZip))).Select(p => p.Words), Advice];

    static string Norm(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try { return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return ""; }
    }

    static bool Under(string path, string folder) =>
        path.Equals(folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder.EndsWith(Path.DirectorySeparatorChar) ? folder : folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
