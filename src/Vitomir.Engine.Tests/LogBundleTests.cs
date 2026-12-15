// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using Vitomir.Engine.Net;

namespace Vitomir.Engine.Tests;

public sealed class LogBundleTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "vitomir-bundle-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void The_bundle_holds_each_log_and_each_archived_run_s_logs_as_files_and_says_whether_they_were_redacted()
    {
        string logs = Path.Combine(root, "classic", "Logs");
        Directory.CreateDirectory(Path.Combine(logs, "Archive"));
        File.WriteAllText(Path.Combine(logs, "vitomir.log"), "net: joined");
        File.WriteAllText(Path.Combine(logs, "net-trace.log"), "trace");
        for (int i = 1; i <= 3; i++)
        {
            string zipPath = Path.Combine(logs, "Archive", $"Vitomir_2026120{i}-0100.zip");
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            using (var w = new StreamWriter(zip.CreateEntry("vitomir.log").Open()))
                w.Write($"run {i}");
            File.SetLastWriteTimeUtc(zipPath, new DateTime(2026, 12, i, 0, 0, 0, DateTimeKind.Utc));
        }
        var (path, files) = LogBundle.Make(Path.Combine(root, "classic"), [logs], null, new DateTime(2026, 12, 14, 2, 50, 0));
        using var made = ZipFile.OpenRead(path);
        var names = made.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["classic/Archive/Vitomir_20261202-0100/vitomir.log", "classic/Archive/Vitomir_20261203-0100/vitomir.log",
                      "classic/net-trace.log", "classic/vitomir.log", "identity.txt"], names);           // the two newest runs
        Assert.Equal(5, files);
        Assert.Equal("run 3", new StreamReader(made.GetEntry("classic/Archive/Vitomir_20261203-0100/vitomir.log")!.Open()).ReadToEnd());
        string identity = new StreamReader(made.GetEntry("identity.txt")!.Open()).ReadToEnd();
        Assert.True(identity.Contains("removed from every file:", StringComparison.Ordinal) || identity.Contains("not redacted", StringComparison.Ordinal));
    }
}
