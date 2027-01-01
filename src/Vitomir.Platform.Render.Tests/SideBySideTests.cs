// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>A level's files read side by side (<see cref="SideBySide"/>) and the level a look has loaded (<see cref="PlatformRenderer.SameLevel"/>).</summary>
public class SideBySideTests
{
    [Fact]
    public void Reads_side_by_side_come_back_in_the_indices_order_whatever_order_they_ended_in()
    {
        int running = 0, most = 0;
        var made = SideBySide.Read(40, i =>
        {
            int now = Interlocked.Increment(ref running);
            InterlockedMax(ref most, now);
            Thread.Sleep(i % 2 == 0 ? 12 : 2);   // the even ones end last
            Interlocked.Decrement(ref running);
            return i * 10;
        });
        Assert.Equal(Enumerable.Range(0, 40).Select(i => i * 10), made);
        // How many ran at once is the thread pool's to say (a busy pool can give the calling thread alone); never more than the limit.
        Assert.InRange(most, 1, SideBySide.AtOnce);
    }

    [Fact]
    public void A_read_that_fails_lets_go_of_what_was_read_and_is_thrown_as_itself()
    {
        var freed = new System.Collections.Concurrent.ConcurrentBag<int>();
        var e = Assert.Throws<FileNotFoundException>(() => SideBySide.Read(30, i =>
        {
            if (i == 7) throw new FileNotFoundException("textures/missing.ktx2");
            return i;
        }, freed.Add));
        Assert.Equal("textures/missing.ktx2", e.Message);
        Assert.DoesNotContain(7, freed);
        Assert.All(freed, i => Assert.InRange(i, 0, 29));
    }

    [Fact]
    public void A_level_is_the_same_however_its_folder_is_written_and_a_ground_built_in_code_by_its_name()
    {
        string folder = Path.Combine(Path.GetTempPath(), "walk47y_gate", "eastgate.l2");
        Assert.True(PlatformRenderer.SameLevel(folder, folder + Path.DirectorySeparatorChar));
        Assert.True(PlatformRenderer.SameLevel(folder, Path.Combine(folder, "..", "eastgate.l2")));
        Assert.False(PlatformRenderer.SameLevel(folder, Path.Combine(Path.GetTempPath(), "walk47x_gate", "eastgate.l2")));
        Assert.False(PlatformRenderer.SameLevel(null, folder));
        string ground = Vitomir.Platform.Space.BuiltInGround.Range;
        Assert.True(PlatformRenderer.SameLevel(ground, ground));
        Assert.False(PlatformRenderer.SameLevel(ground, folder));
    }

    static void InterlockedMax(ref int at, int value)
    {
        int seen;
        while ((seen = Volatile.Read(ref at)) < value && Interlocked.CompareExchange(ref at, value, seen) != seen) { }
    }
}
