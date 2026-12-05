// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **`framerate 1`** (GitHub #2), as 1.1 counts it: every frame counted until more than a second has passed since the last line,
/// then the line — the frames counted × 1000 over the milliseconds since, the frame that posts it not counted — in 1.1's format;
/// off, nothing counted and no line.
/// </summary>
public class FrameRateLineTests
{
    static readonly (int, int, int, int) Scene = (848, 3, 10, 823);

    [Fact]
    public void A_line_a_second_counting_the_frames_before_it_in_1_1_s_format()
    {
        var line = new FrameRateLine();
        line.Start(0);
        for (ulong ms = 10; ms <= 2000; ms += 10)
            Assert.Null(line.Frame(ms, () => Scene));                       // off: nothing counted
        line.On = true;
        Assert.Equal("FPS: 0.00 Srf: 848 Sct: 3 Thg: 10 MshFaces: 823 Par: 0", line.Frame(2010, () => Scene));   // what was counted before, over the time since
        for (ulong ms = 2020; ms <= 3010; ms += 10)
            Assert.Null(line.Frame(ms, () => throw new InvalidOperationException("counted only for a line")));
        // 100 frames counted in the 1,010 ms to 3,020 ms; this frame posts the line and is not one of them.
        Assert.Equal("FPS: 99.01 Srf: 848 Sct: 3 Thg: 10 MshFaces: 823 Par: 0", line.Frame(3020, () => Scene));
        Assert.Equal("FPS: 144.50 Srf: 1 Sct: 2 Thg: 3 MshFaces: 4 Par: 0", FrameRateLine.Line(144.5f, 1, 2, 3, 4));
    }
}
