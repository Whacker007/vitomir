// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.PlayerModules;
using Xunit;

namespace Vitomir.Platform.Tests;

/// <summary>
/// <see cref="FileReplace"/> (1.0.1): a move over a file that is refused for a moment is tried again, and one refused every
/// time is let through after the last try. The refusal is made here by a folder standing where the file goes, which every
/// system refuses to have a file moved over it; the wait between tries takes it away.
/// </summary>
public class FileReplaceTests
{
    [Fact]
    public void A_move_refused_for_a_moment_is_tried_again_and_lands()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vitomir-replace-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string to = Path.Combine(dir, "modules.json"), from = to + ".writing";
            File.WriteAllText(from, "new");
            Directory.CreateDirectory(to);                       // in the way: the move is refused
            var waits = new List<int>();
            FileReplace.Move(from, to, ms => { waits.Add(ms); if (waits.Count == 2) Directory.Delete(to); });
            Assert.Equal([10, 20], waits);
            Assert.Equal("new", File.ReadAllText(to));
            Assert.False(File.Exists(from));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void A_move_refused_every_time_is_let_through_after_the_last_try()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vitomir-replace-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string to = Path.Combine(dir, "modules.json"), from = to + ".writing";
            File.WriteAllText(from, "new");
            Directory.CreateDirectory(to);
            var waits = new List<int>();
            Assert.ThrowsAny<Exception>(() => FileReplace.Move(from, to, waits.Add));
            Assert.Equal(FileReplace.Tries - 1, waits.Count);
            Assert.True(File.Exists(from));                     // nothing lost: the new contents are still beside it
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
