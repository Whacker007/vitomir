// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using Vitomir.Platform.Host;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>The start's first frames said once, with each frame's costliest parts (<see cref="StartupFrames"/>).</summary>
public class StartupFramesTests
{
    [Fact]
    public void The_first_frames_are_said_once_when_the_last_is_done_with_each_ones_costliest_parts()
    {
        var parts = new FramePartsLine(() => null);
        var startup = new StartupFrames(1500);
        string? line = null;
        for (int i = 0; i < StartupFrames.Count; i++)
        {
            parts.Loop.Add(ProgramLoop.TicksPart, Stopwatch.Frequency / 100);   // 10 ms of ticks a frame
            parts.Loop.Frame();
            line = startup.Frame(parts, null);
            if (i < StartupFrames.Count - 1) Assert.Null(line);
        }
        Assert.NotNull(line);
        Assert.StartsWith("start: the first frame done ", line);
        Assert.Contains("(the frames begun at 1.5 s)", line);
        Assert.Contains($"the first {StartupFrames.Count} frames", line);
        Assert.Contains("the game's ticks 10", line);
        Assert.True(startup.Done);
        Assert.Null(startup.Frame(parts, null));
    }

    [Fact]
    public void A_drawings_parts_count_only_in_a_frame_it_drew()
    {
        var parts = new FramePartsLine(() => null);
        var drawing = new FrameParts("level");
        var startup = new StartupFrames(0);
        drawing.Add(0, Stopwatch.Frequency / 20);   // the first frame draws for 50 ms
        drawing.Frame();
        string? line = null;
        for (int i = 0; i < StartupFrames.Count; i++)
        {
            parts.Loop.Frame();
            line = startup.Frame(parts, drawing);
        }
        Assert.NotNull(line);
        Assert.Contains("1: ", line);
        Assert.Equal(1, line!.Split("level 50").Length - 1);   // the first frame names it, the nine after it do not
    }

    [Fact]
    public void The_looks_own_words_for_its_opening_end_the_line_read_when_it_is_said()
    {
        var parts = new FramePartsLine(() => null);
        var startup = new StartupFrames(0);
        int asked = 0;
        string? line = null;
        for (int i = 0; i < StartupFrames.Count; i++)
        {
            parts.Loop.Frame();
            line = startup.Frame(parts, null, () => { asked++; return "the look opened in 410 ms (its GPU device 280)"; });
        }
        Assert.Equal(1, asked);   // read once, as the line is said
        Assert.EndsWith("; of the first frame's picture, the look opened in 410 ms (its GPU device 280)", line);
        var quiet = new StartupFrames(0);
        for (int i = 0; i < StartupFrames.Count; i++) { parts.Loop.Frame(); line = quiet.Frame(parts, null, () => ""); }
        Assert.DoesNotContain("of the first frame's picture", line);
    }

    [Fact]
    public void The_first_ticks_are_said_by_system_the_costliest_first()
    {
        var times = new Dictionary<string, double> { ["a.cheap"] = 0.4, ["b.first-path"] = 2100.2, ["c.perception"] = 150 };
        for (int i = 0; i < StartupFrames.SystemsNamed + 2; i++) times[$"z.{i}"] = 0.1;
        string line = StartupFrames.SystemsLine(times, 31);
        Assert.StartsWith($"start: the first {StartupFrames.Count} frames' 31 ticks by system, ms: b.first-path 2,100, c.perception 150, a.cheap 0", line);
        Assert.EndsWith($"; {times.Count} systems, 2,252 ms in all", line);
        string named = line[(line.IndexOf("ms: ", StringComparison.Ordinal) + 4)..line.LastIndexOf("; ", StringComparison.Ordinal)];
        Assert.Equal(StartupFrames.SystemsNamed, named.Split(", ").Length);
    }

    [Fact]
    public void A_frames_parts_are_its_own_not_the_seconds_sums()
    {
        var parts = new FrameParts("a");
        parts.Add(0, Stopwatch.Frequency / 100);
        parts.Frame();
        Assert.InRange(parts.LastFrame[0], 9.9, 10.1);
        parts.Add(0, Stopwatch.Frequency / 50);
        parts.Frame();
        Assert.InRange(parts.LastFrame[0], 19.9, 20.1);
        parts.Frame();
        Assert.Equal(0, parts.LastFrame[0]);
        Assert.Equal(3, parts.Ended);
    }
}
