// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Host.Tests;

/// <summary>The program's log file: two runs started in the same second each get a file of their own, neither refused nor overwritten.</summary>
public sealed class HostLogTests
{
    [Fact]
    public void Two_runs_in_the_same_second_each_get_their_own_log_file()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-logs-").FullName;
        try
        {
            using var first = HostLog.Fresh(folder, "platform-20261205-201818", out var a);
            using var second = HostLog.Fresh(folder, "platform-20261205-201818", out var b);
            using var third = HostLog.Fresh(folder, "platform-20261205-201818", out var c);
            Assert.Equal(["platform-20261205-201818.log", "platform-20261205-201818-2.log", "platform-20261205-201818-3.log"],
                new[] { a, b, c }.Select(Path.GetFileName));
            first.WriteLine("the first run's line");
            second.WriteLine("the second's");
            first.Dispose(); second.Dispose();
            Assert.Equal("the first run's line", File.ReadAllText(a).Trim());
            Assert.Equal("the second's", File.ReadAllText(b).Trim());
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
