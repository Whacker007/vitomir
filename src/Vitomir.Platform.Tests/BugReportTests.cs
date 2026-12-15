// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The bug report package (Q396–Q399): what it holds, what it removes, and how it stays under GitHub's limit.
using System.IO.Compression;
using System.Text;
using Vitomir.Platform.Reports;

namespace Vitomir.Platform.Tests;

public sealed class BugReportTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "vitomir-bugreport-" + Guid.NewGuid().ToString("N"));
    const string H = Redaction.Hidden;

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    static string P(params string[] parts) => string.Join('\\', parts);

    [Fact]
    public void The_player_s_folder_user_name_and_computer_are_removed_and_ordinary_words_stay()
    {
        string profile = P("C:", "Users", "Anna");
        var r = new Redaction(profile, "Anna", "DESKTOP-7QK2");
        Assert.Equal($"log {P("%USERPROFILE%", "AppData", "x.log")}", r.Apply($"log {P(profile, "AppData", "x.log")}"));
        Assert.Equal("models " + string.Join('/', "%USERPROFILE%", "m"), r.Apply("models " + string.Join('/', "c:", "users", "anna", "m")));   // either slash, any case
        Assert.Equal($"{P("D:", "%USERNAME%", "Games")} and %USERNAME% joined", r.Apply($"{P("D:", "Anna", "Games")} and anna joined"));
        Assert.Equal(P("C:", "Users", "Annabel", "Saves"), r.Apply(P("C:", "Users", "Annabel", "Saves")));   // another folder stays
        Assert.Equal("Annabel's game", r.Apply("Annabel's game"));
        Assert.Equal("on %COMPUTERNAME% at four", r.Apply("on desktop-7qk2 at four"));

        // A user name that is also an ordinary word is removed only as a folder in a path; a short one not at all.
        var plain = new Redaction(null, "User", null);
        Assert.Equal($"the user folder {P("D:", "%USERNAME%", "x")}", plain.Apply($"the user folder {P("D:", "User", "x")}"));
        Assert.Equal("Al and al", new Redaction(null, "Al", "PC").Apply("Al and al"));
        Assert.Equal(P("C:", "Games"), new Redaction(P("C:", ""), null, null).Apply(P("C:", "Games")));    // a drive's root is no one's
    }

    [Fact]
    public void Addresses_and_hosts_typed_to_join_are_hidden_in_every_text_and_the_loopback_stays()
    {
        var r = new Redaction(null, null, null);
        Assert.Equal($"from {H}, 127.0.0.1:4994, [::1]:4994, 0.0.0.0 and {H}",
                     r.Apply("from 203.0.113.7:4994, 127.0.0.1:4994, [::1]:4994, 0.0.0.0 and [2001:db8::5]:4994"));
        Assert.Equal("driver 31.0.101.255", r.Apply("driver 31.0.101.255", addresses: false));             // the launcher's own report
        var texts = Redaction.All(
            ["args: --join friend.example.org:4994 --load x", "connecting to Friend.Example.org", "[multiplayer]\nlastaddress=pals.example.net\n",
             "pals.example.net:4994 answered"], r);
        Assert.Equal($"args: --join {H} --load x", texts[0]);
        Assert.Equal($"connecting to {H}", texts[1]);
        Assert.Equal($"[multiplayer]\nlastaddress={H}\n", texts[2]);
        Assert.Equal($"{H}:4994 answered", texts[3]);
        Assert.True(Redaction.Kept("127.0.0.1:4994"));
        Assert.True(Redaction.Kept("::ffff:127.0.0.1"));
        Assert.False(Redaction.Kept("192.168.1.20"));
    }

    [Theory]
    [InlineData("game-20261214-010203.log", "game")]
    [InlineData("platform-20261214-010203-2.log", "platform")]
    [InlineData("vitomir-2.log", "vitomir")]
    [InlineData("net-trace.prev.log", "net-trace")]
    [InlineData("launcher.previous.log", "launcher")]
    [InlineData("graphics-test-20261214-0102.txt", "graphics-test")]
    [InlineData("2026.log", "other")]
    public void A_log_s_kind_is_its_name_without_its_date_or_number(string name, string kind) => Assert.Equal(kind, BugReportPackage.KindOf(name));

    string User => Path.Combine(root, "user");

    void Write(string path, string text, DateTime? when = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        if (when is { } w) File.SetLastWriteTimeUtc(path, w);
    }

    /// <summary>A user folder with a player's logs, archived runs, settings and saves, every text naming them.</summary>
    void MakeUserFolder(string profile)
    {
        var t0 = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        string logs = Path.Combine(User, "Logs");
        Write(Path.Combine(logs, "launcher.log"), $"launcher: the user folder {profile}/AppData/Local/Vitomir on Anna-PC", t0.AddHours(10));
        Write(Path.Combine(logs, "launcher.previous.log"), "launcher: before", t0.AddHours(9));
        for (int i = 0; i < 7; i++) Write(Path.Combine(logs, $"game-2026120{i + 1}-0100.log"), $"game {i}: Anna's run", t0.AddDays(i));
        Write(Path.Combine(logs, "platform-20261201-0100.log"), "platform", t0);
        string game = Path.Combine(User, "Modules", "classic");
        Write(Path.Combine(game, "Logs", "vitomir.log"), "args: --join friend.example.org:4994\nnet: joined 203.0.113.7:4994 from 127.0.0.1", t0.AddHours(11));
        Write(Path.Combine(game, "Logs", "net-trace.log"), "trace: friend.example.org answered", t0.AddHours(11));
        Directory.CreateDirectory(Path.Combine(game, "Logs", "Archive"));
        for (int i = 0; i < 6; i++)
        {
            string zipPath = Path.Combine(game, "Logs", "Archive", $"Vitomir_2026120{i + 1}-0100.zip");
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            using (var w = new StreamWriter(zip.CreateEntry("vitomir.log").Open()))
                w.Write($"run {i}: {profile}/Saves and Friend.Example.Org on ANNA-PC");
            File.SetLastWriteTimeUtc(zipPath, t0.AddDays(i));
        }
        Write(Path.Combine(game, "vitomir.ini"), "[multiplayer]\nlastaddress=pals.example.net:4994\ngamename=Anna's game\n");
        Write(Path.Combine(User, "settings.json"), $"{{ \"gameFolder\": \"{profile}/Games/VTMR\", \"window\": \"Centered\" }}");
        Write(Path.Combine(User, "Launcher", "settings.json"), "{ \"closeOnStart\": false }");
        Write(Path.Combine(User, "Games", "classic", "window.json"), "{ }");
        Write(Path.Combine(game, "Saves", "SP1.vsave"), "an old save", t0);
        Write(Path.Combine(game, "Saves", "SP4.vsave"), "the newest save", t0.AddDays(3));
        Write(Path.Combine(game, "AoR_Saves", "SP2.vsave"), "a mod's save", t0.AddDays(5));
    }

    static Dictionary<string, string> Read(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        return zip.Entries.ToDictionary(e => e.FullName, e => new StreamReader(e.Open()).ReadToEnd());
    }

    [Fact]
    public void A_package_holds_the_report_settings_newest_logs_and_save_with_nothing_of_the_player_s_and_is_copied_and_pruned()
    {
        string profile = Path.Combine(root, "profile");
        MakeUserFolder(profile);
        string desk = Path.Combine(root, "Desktop");
        Directory.CreateDirectory(desk);
        string folder = BugReportPackage.FolderIn(User);
        for (int i = 0; i < 11; i++) Write(Path.Combine(folder, $"{BugReportPackage.Prefix}2026110{i % 10}-00000{i}.zip"), "an old package");
        Write(Path.Combine(folder, "notes.txt"), "the player's own");
        var request = new BugReportRequest(User, $"Vitomir: 2.0.0\nUser Folder: {profile}/AppData (the default)\n", new Redaction(profile, "Anna", "Anna-PC"),
                                           new DateTime(2026, 12, 14, 2, 30, 15), "Vitomir Platform 2.0.0")
        {
            SavesFolder = Path.Combine(User, "Modules", "classic", "Saves"),
            CopyTo = desk,
        };
        var made = BugReportPackage.Make(request);

        Assert.Equal(Path.Combine(folder, "Vitomir-bug-report-20261214-023015.zip"), made.Path);
        Assert.Equal(Path.Combine(desk, "Vitomir-bug-report-20261214-023015.zip"), made.Copied);
        Assert.Equal(File.ReadAllBytes(made.Path), File.ReadAllBytes(made.Copied!));
        Assert.Empty(made.Skipped);
        Assert.Equal("Modules/classic/Saves/SP4.vsave", made.Save);
        var entries = Read(made.Path);
        Assert.Equal("the newest save", entries["Modules/classic/Saves/SP4.vsave"]);
        Assert.DoesNotContain("Modules/classic/AoR_Saves/SP2.vsave", entries.Keys);                 // the folder asked for, not the newest anywhere
        Assert.Equal($"Vitomir: 2.0.0\nUser Folder: {string.Join('/', "%USERPROFILE%", "AppData")} (the default)\n", entries["report.txt"]);
        foreach (var e in new[] { "settings.json", "Launcher/settings.json", "Games/classic/window.json", "Modules/classic/vitomir.ini",
                                  "Logs/launcher.log", "Logs/launcher.previous.log", "Logs/platform-20261201-0100.log",
                                  "Modules/classic/Logs/vitomir.log", "Modules/classic/Logs/net-trace.log", "README.txt" })
            Assert.Contains(e, entries.Keys);
        // The five newest of each kind: the game's logs 3 to 7, the archived runs 2 to 6.
        Assert.Equal([.. Enumerable.Range(3, 5).Select(d => $"Logs/game-2026120{d}-0100.log")],
                     entries.Keys.Where(k => k.StartsWith("Logs/game-", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal([.. Enumerable.Range(2, 5).Select(d => $"Modules/classic/Logs/Archive/Vitomir_2026120{d}-0100/vitomir.log")],
                     entries.Keys.Where(k => k.Contains("/Archive/", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        // Nothing of the player's in any text: the folder, the name, the computer, the address, the host typed or kept.
        foreach (var (entry, text) in entries.Where(e => !e.Key.EndsWith(".vsave", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain(profile, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("anna", text.Replace("%USERNAME%", "").Replace("%COMPUTERNAME%", ""), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("example", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("203.0.113.7", text, StringComparison.Ordinal);
        }
        Assert.Contains("from 127.0.0.1", entries["Modules/classic/Logs/vitomir.log"], StringComparison.Ordinal);
        Assert.Contains($"lastaddress={H}", entries["Modules/classic/vitomir.ini"], StringComparison.Ordinal);
        Assert.Contains("%USERNAME%'s run", entries["Logs/game-20261207-0100.log"], StringComparison.Ordinal);
        Assert.Contains("Save: Modules/classic/Saves/SP4.vsave", entries["README.txt"], StringComparison.Ordinal);
        Assert.Equal("Made 2026-12-14 02:30:15 by Vitomir Platform 2.0.0.", entries["README.txt"].Split('\n')[1].TrimEnd('\r'));   // the program named once
        Assert.Contains("%USERPROFILE%", entries["README.txt"], StringComparison.Ordinal);

        // The ten most recent packages kept, the new one among them; the player's own file left alone.
        var kept = Directory.GetFiles(folder, BugReportPackage.Prefix + "*.zip");
        Assert.Equal(10, kept.Length);
        Assert.Contains(made.Path, kept);
        Assert.True(File.Exists(Path.Combine(folder, "notes.txt")));
        Assert.Empty(Directory.GetFiles(folder, "*.part"));
    }

    [Fact]
    public void A_package_over_the_limit_skips_the_oldest_logs_says_which_and_stays_under_it()
    {
        MakeUserFolder(Path.Combine(root, "profile"));
        // Logs that hardly compress: each about 45 KB in the zip.
        var random = new Random(4);
        string Noise() { var b = new byte[45_000]; random.NextBytes(b); return Convert.ToBase64String(b); }
        for (int i = 0; i < 5; i++) Write(Path.Combine(User, "Logs", $"platform-2026121{i}-0100.log"), Noise(), new DateTime(2026, 12, 10 + i, 0, 0, 0, DateTimeKind.Utc));
        const long limit = 160 << 10;
        var made = BugReportPackage.Make(new BugReportRequest(User, "Vitomir: 2.0.0\n", new Redaction(null, null, null), new DateTime(2026, 12, 14), "2.0.0")
        {
            Limit = limit,
        });
        Assert.True(made.Bytes <= limit, $"{made.Bytes} bytes");
        Assert.NotEmpty(made.Skipped);
        var entries = Read(made.Path);
        Assert.Contains("report.txt", entries.Keys);
        Assert.Contains("Logs/platform-20261214-0100.log", entries.Keys);                              // the newest of the kind first
        Assert.Contains("Skipped - to keep the package under", entries["README.txt"], StringComparison.Ordinal);
        Assert.All(made.Skipped, s => Assert.Contains(s, entries["README.txt"], StringComparison.Ordinal));
        Assert.Contains("No save.", entries["README.txt"], StringComparison.Ordinal);
    }

    [Fact]
    public void A_log_longer_than_the_cap_keeps_its_start_and_its_end()
    {
        string path = Path.Combine(root, "long.log");
        Directory.CreateDirectory(root);
        using (var w = new StreamWriter(path, false, new UTF8Encoding(false)))
        {
            w.Write("THE START\n");
            var line = new string('x', 1023) + "\n";
            for (int i = 0; i < 17 * 1024; i++) w.Write(line);
            w.Write("THE END\n");
        }
        string text = BugReportPackage.ReadText(path);
        Assert.StartsWith("THE START", text, StringComparison.Ordinal);
        Assert.EndsWith("THE END\n", text, StringComparison.Ordinal);
        Assert.Contains("from the middle of this log not included", text, StringComparison.Ordinal);
        Assert.True(text.Length < BugReportPackage.TextCap + 200);
    }
}
