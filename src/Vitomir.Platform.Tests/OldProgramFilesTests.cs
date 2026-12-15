// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Security.Cryptography;
using System.Text;
using Vitomir.Platform.Setup;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The files earlier releases left in the Vitomir folder (<see cref="OldProgramFiles"/>), on a folder of the test's own laid out as a
/// package is (the programs in <c>bin</c>, its list beside them, the earlier releases' lists in <c>bin\releases</c>): only a file an
/// earlier list names with its SHA-256 and this version's list does not name is found and removed, with the folders it leaves empty;
/// everything else stays.
/// </summary>
public sealed class OldProgramFilesTests : IDisposable
{
    readonly string top = Directory.CreateTempSubdirectory("vitomir-oldfiles-").FullName;
    string Bin => Path.Combine(top, "bin");

    public void Dispose()
    {
        try { Directory.Delete(top, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static string Sha(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    void Put(string path, string text)
    {
        string full = Path.Combine(top, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    static string List(params (string Path, string Text)[] files) => string.Concat(files.Select(f => $"{Sha(f.Text)}  {f.Path}\n"));

    /// <summary>This version's files (some there), and two earlier releases' lists.</summary>
    void Lay()
    {
        Put("bin/files.sha256", List(("vitomir-launcher.exe", "launcher 2"), ("bin/Vitomir.Engine.dll", "engine 2"), ("bin/Shared.dll", "shared"),
                                     ("bin/Modules/Classic/module.json", "classic 2"), ("bin/Current.dll", "current 2"), ("bin/releases/1.0.0.sha256", "")));
        Put("bin/releases/1.0.0.sha256", List(("vitomir-launcher.exe", "launcher 1"), ("bin/Vitomir.Engine.dll", "engine 1"), ("bin/Shared.dll", "shared"),
                                              ("bin/Gone.dll", "gone 1"), ("bin/Changed.dll", "as shipped"), ("bin/Modules/Classic/Data/rules.cfg", "rules 1"),
                                              ("bin/current.dll", "current 1"), ("vitomir.ini", "an ini"), ("UserData/Saves/a.sav", "a save"),
                                              ("Data/Saves/b.sav", "b save")));
        Put("bin/releases/1.2.0.sha256", List(("vitomir-launcher.exe", "launcher 1.2"), ("bin/Gone.dll", "gone 1.2"), ("bin/Modules/Classic/Data/rules.cfg", "rules 1")));
        Put("vitomir-launcher.exe", "launcher 2");
        Put("bin/Vitomir.Engine.dll", "engine 2");
        Put("bin/Shared.dll", "shared");
        Put("bin/Modules/Classic/module.json", "classic 2");
        Put("bin/current.dll", "current 1");                       // this version's Current.dll, by a name in another case: this version's
        Put("bin/Gone.dll", "gone 1.2");                           // 1.2.0's, which this version dropped
        Put("bin/Changed.dll", "changed by the player");           // named, but not as shipped
        Put("bin/Modules/Classic/Data/rules.cfg", "rules 1");      // as both shipped it
        Put("bin/Mine.txt", "the player's own");                   // no list names it
        Put("vitomir.ini", "an ini");                              // an old list naming it changes nothing
        Put("UserData/Saves/a.sav", "a save");                     // the portable user folder: never looked in
        Put("Data/Saves/b.sav", "b save");                         // the user folder in use, inside: never looked in
        Put("Vitomir/vitomir-launcher.exe", "launcher 1");         // 1.0.0 unzipped one folder too deep
        Put("Vitomir/bin/Gone.dll", "gone 1");
    }

    [Fact]
    public void Only_files_an_earlier_list_names_with_their_SHA_256_and_this_versions_does_not_are_found_and_removed_with_the_folders_they_empty()
    {
        Lay();
        Assert.Null(OldProgramFiles.Why(Bin));
        var plan = OldProgramFiles.Find(Bin, Path.Combine(top, "Data"), out string? refused);
        Assert.Null(refused);
        Assert.NotNull(plan);
        Assert.Equal(["1.0.0", "1.2.0"], plan.Releases);
        Assert.Equal(["bin/Gone.dll", "bin/Modules/Classic/Data/rules.cfg", "Vitomir/bin/Gone.dll", "Vitomir/vitomir-launcher.exe"], plan.Files.Select(f => f.Path));
        Assert.Equal(["1.2.0"], plan.Files[0].Releases);
        Assert.Equal(["1.0.0", "1.2.0"], plan.Files[1].Releases);
        Assert.Equal(plan.Files.Sum(f => f.Bytes), plan.Bytes);

        var said = new List<string>();
        var report = OldProgramFiles.Remove(plan, said.Add);
        Assert.Equal(4, report.Removed);
        Assert.Empty(report.Kept);
        Assert.Equal(3, report.Folders);                           // Data, then Vitomir\bin and Vitomir; Classic keeps its module.json
        Assert.StartsWith("Removed 4 files and 3 folders no longer needed (", report.Line, StringComparison.Ordinal);
        Assert.EndsWith(" MB).", report.Line, StringComparison.Ordinal);
        Assert.Contains(said, s => s.StartsWith("removed bin/Gone.dll", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(Bin, "Gone.dll")));
        Assert.False(Directory.Exists(Path.Combine(Bin, "Modules", "Classic", "Data")));
        Assert.False(Directory.Exists(Path.Combine(top, "Vitomir")));
        foreach (var kept in new[] { "vitomir-launcher.exe", "bin/Vitomir.Engine.dll", "bin/Shared.dll", "bin/current.dll", "bin/Changed.dll", "bin/Mine.txt",
                                     "vitomir.ini", "UserData/Saves/a.sav", "Data/Saves/b.sav", "bin/Modules/Classic/module.json", "bin/files.sha256", "bin/releases/1.0.0.sha256" })
            Assert.True(File.Exists(Path.Combine(top, kept.Replace('/', Path.DirectorySeparatorChar))), $"{kept} was removed");

        var again = OldProgramFiles.Find(Bin, Path.Combine(top, "Data"), out _);
        Assert.Empty(again!.Files);                                // nothing left to find
    }

    [Fact]
    public void A_file_changed_after_it_was_found_is_kept_and_one_gone_is_passed_over()
    {
        Lay();
        var plan = OldProgramFiles.Find(Bin, Path.Combine(top, "Data"), out _)!;
        Put("bin/Gone.dll", "written since");
        File.Delete(Path.Combine(top, "Vitomir", "bin", "Gone.dll"));
        var report = OldProgramFiles.Remove(plan);
        Assert.Equal(2, report.Removed);
        var (path, why) = Assert.Single(report.Kept);
        Assert.Equal("bin/Gone.dll", path);
        Assert.Equal("it was changed after it was found", why);
        Assert.EndsWith(" 1 file could not be removed.", report.Line, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(Bin, "Gone.dll")));
    }

    [Fact]
    public void A_file_behind_a_link_is_never_looked_at()
    {
        Lay();
        string outside = Directory.CreateTempSubdirectory("vitomir-oldfiles-outside-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(outside, "Linked.dll"), "linked 1");
            Put("bin/releases/1.2.0.sha256", List(("bin/Link/Linked.dll", "linked 1")));
            try { Directory.CreateSymbolicLink(Path.Combine(Bin, "Link"), outside); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Assert.Skip("no symbolic links here: " + e.Message); }
            var plan = OldProgramFiles.Find(Bin, null, out _)!;
            Assert.DoesNotContain(plan.Files, f => f.Path.Contains("Link", StringComparison.Ordinal));
            OldProgramFiles.Remove(plan);
            Assert.True(File.Exists(Path.Combine(outside, "Linked.dll")));
        }
        finally { Directory.Delete(outside, recursive: true); }
    }

    [Fact]
    public void A_build_without_the_lists_or_with_a_list_that_is_not_one_finds_nothing_and_says_why()
    {
        Directory.CreateDirectory(Bin);
        Assert.Contains("no list of its own files", OldProgramFiles.Why(Bin), StringComparison.Ordinal);
        Assert.Null(OldProgramFiles.Find(Bin, null, out string? refused));
        Assert.Contains("no list of its own files", refused, StringComparison.Ordinal);
        Put("bin/files.sha256", List(("bin/A.dll", "a")));
        Assert.Equal("this Vitomir carries no list of an earlier release's files", OldProgramFiles.Why(Bin));

        Lay();
        foreach (var bad in new[] { "../outside.dll", "/bin/x.dll", "bin//x.dll", "bin/./x.dll", "bin\\x.dll", "bin/a:b.dll" })
        {
            Put("bin/releases/1.2.0.sha256", List(("bin/Gone.dll", "gone 1.2"), (bad, "x")));
            Assert.Null(OldProgramFiles.Find(Bin, null, out refused));
            Assert.Equal("1.2.0.sha256, line 2, is not a SHA-256 and a path in the Vitomir folder", refused);
        }
        Put("bin/releases/1.2.0.sha256", "not a list\n");
        Assert.Null(OldProgramFiles.Find(Bin, null, out refused));
        Assert.Equal("1.2.0.sha256, line 1, is not a SHA-256 and a path in the Vitomir folder", refused);
        Put("bin/releases/1.2.0.sha256", "\n");
        Assert.Null(OldProgramFiles.Find(Bin, null, out refused));
        Assert.Equal("1.2.0.sha256 lists no file", refused);
        Assert.True(File.Exists(Path.Combine(Bin, "Gone.dll")));   // nothing removed by a refused look
    }

    [Fact]
    public void A_list_is_read_as_sha256sum_writes_it_in_either_mode_and_with_Windows_line_ends()
    {
        string list = Path.Combine(top, "list.sha256");
        File.WriteAllText(list, $"{Sha("a").ToUpperInvariant()}  bin/A.dll\r\n{Sha("b")} *bin/B b.dll\r\n\r\n");
        var entries = OldProgramFiles.Read(list, out string? refused);
        Assert.Null(refused);
        Assert.Equal([("bin/A.dll", Sha("a")), ("bin/B b.dll", Sha("b"))], entries);
    }
}
