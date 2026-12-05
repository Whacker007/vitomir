// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Windowing;

namespace Vitomir.Platform.Tests;

/// <summary>
/// **VSync and the frame limit as the window's keys** (GitHub #2): VSync on unless it says off; the limit a whole number of frames a
/// second, none for anything else, at most 1,000 (a frame is never shorter than a millisecond).
/// </summary>
public class FrameKeysTests
{
    static WindowKeys Keys(params (string Key, string Value)[] pairs) => new(pairs.Select(p => new KeyValuePair<string, string>(p.Key, p.Value)));

    [Fact]
    public void VSync_is_on_unless_it_says_off_and_the_limit_is_a_whole_number_up_to_a_thousand()
    {
        Assert.True(FrameKeys.VSyncOn(WindowKeys.None));
        Assert.True(FrameKeys.VSyncOn(Keys(("vsync", "on"))));
        Assert.True(FrameKeys.VSyncOn(Keys(("vsync", "maybe"))));
        foreach (var off in new[] { "off", "OFF", " 0 ", "false", "no" }) Assert.False(FrameKeys.VSyncOn(Keys(("vsync", off))));

        Assert.Equal(0, FrameKeys.Limit(WindowKeys.None));
        Assert.Equal(60, FrameKeys.Limit(Keys(("framelimit", " 60 "))));
        Assert.Equal(1000, FrameKeys.Limit(Keys(("framelimit", "5000"))));
        foreach (var none in new[] { "0", "-30", "sixty", "59.9", "" }) Assert.Equal(0, FrameKeys.Limit(Keys(("framelimit", none))));

        Assert.Equal(0UL, FrameKeys.FrameNs(0));
        Assert.Equal(16_666_667UL, FrameKeys.FrameNs(60));
        Assert.Equal(1_000_000UL, FrameKeys.FrameNs(FrameKeys.MaxLimit));
        Assert.Equal([0, 30, 60, 120, 144], FrameKeys.Offered);
    }
}
