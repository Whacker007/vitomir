// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The render scale's Auto (Vitomir's own; <see cref="AutoRenderScale"/>): down a step after a run of frames over the budget that the
/// GPU is the limit of, never for frames the processor is slow for, up only when the next step's pixels would still fit, never below
/// half or above the whole, and not at all in the start's frames.
/// </summary>
public sealed class AutoRenderScaleTests
{
    const double Budget = 1000.0 / 30;

    static AutoRenderScale Settled()
    {
        var auto = new AutoRenderScale(Budget);
        for (int i = 0; i < AutoRenderScale.SettleFrames; i++) Assert.False(auto.Frame(500, 480));   // the start's frames: not counted
        Assert.Equal(AutoRenderScale.Most, auto.Percent);
        return auto;
    }

    static int Run(AutoRenderScale auto, int frames, Func<int, (double Frame, double Waited)> frame)
    {
        int changes = 0;
        for (int i = 0; i < frames; i++) { var (f, w) = frame(auto.Percent); if (auto.Frame(f, w)) changes++; }
        return changes;
    }

    [Fact]
    public void A_GPU_over_its_budget_is_drawn_smaller_a_step_at_a_time_down_to_half()
    {
        var auto = Settled();
        Run(auto, AutoRenderScale.SlowFrames, _ => (50, 40));                   // 50 ms frames, 40 of them waiting for the GPU
        Assert.Equal(AutoRenderScale.Most - AutoRenderScale.Step, auto.Percent);
        Run(auto, 2000, _ => (50, 40));
        Assert.Equal(AutoRenderScale.Least, auto.Percent);                       // never below half
    }

    [Fact]
    public void Frames_the_processor_is_slow_for_and_hitches_never_lower_it()
    {
        var auto = Settled();
        Assert.Equal(0, Run(auto, 500, _ => (50, 5)));                           // 45 ms of the processor's own: fewer pixels won't help
        Assert.Equal(0, Run(auto, 500, _ => (2500, 2400)));                      // a dragged window, a load: over a second
        Assert.Equal(AutoRenderScale.Most, auto.Percent);
    }

    [Fact]
    public void It_settles_where_the_GPU_fits_and_goes_up_only_when_the_next_step_would_still_fit()
    {
        // A GPU whose time goes with the pixels: 45 ms a frame at the whole picture, 36 ms at 90 % (over the 33.3 ms budget), 29 ms at
        // 80 % (within it); it comes down to 80 % and stays there, not back and forth (90 % would not fit again).
        var auto = Settled();
        double Frame(int percent) => 45.0 * percent * percent / 10000.0;
        int changes = Run(auto, 3000, p => (Frame(p), Frame(p) - 3));
        Assert.Equal(80, auto.Percent);
        Assert.Equal(2, changes);                                                // 100 → 90 → 80, and no more

        // The scene lightens (a third of the cost): it goes back up, a step at a time, to the whole.
        Run(auto, 3000, p => (Frame(p) / 3, Frame(p) / 3 - 3));
        Assert.Equal(AutoRenderScale.Most, auto.Percent);
    }
}
