// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The graphics test (<c>--graphics-test</c>, Q327's): each step's rows drawn in turn, each let settle and then measured, the frames
/// summed up a step, and the report saying what each means for play.
/// </summary>
public sealed class GraphicsTestTests
{
    [Fact]
    public void Each_step_is_drawn_in_turn_settled_then_measured_and_the_report_says_each()
    {
        var drawn = new List<GraphicsChoice>();
        var test = new GraphicsTest(drawn.Add, settleSeconds: 1, measureSeconds: 2);
        const long Frame = 20_000_000;   // 20 ms a frame: 50 a second
        test.Frame(5_000_000_000);       // a place loading: not steady yet
        for (int i = 0; i < 100; i++) test.Frame(Frame);
        Assert.False(test.Begun);        // 2 s steady, not yet 3
        Assert.Empty(drawn);
        test.Frame(400_000_000);         // a slow frame starts the count again
        for (int i = 0; i < 149; i++) test.Frame(Frame);
        Assert.False(test.Begun);
        test.Frame(Frame);               // 3 s steady: the first step's rows
        Assert.True(test.Begun);
        Assert.Single(drawn);
        bool ended = false;
        int frames = 0;
        while (!ended && frames < 100_000) { ended = test.Frame(Frame); frames++; }
        Assert.True(ended);
        Assert.True(test.Done);
        Assert.Equal(GraphicsTest.Steps.Select(s => s.Rows), drawn);    // each step's rows, once, in order
        Assert.Equal(GraphicsTest.Steps.Length, test.Results.Count);
        foreach (var r in test.Results)
        {
            Assert.InRange(r.Frames, 99, 101);                           // 2 s of 20 ms frames, after 1 s let settle
            Assert.Equal(20, r.MeanMs, 3);
            Assert.Equal("keeps 30 frames per second", GraphicsTest.Verdict(r));
        }
        Assert.False(test.Frame(Frame));                                 // over: nothing more
        var report = test.Report("vtmr", "a machine");
        Assert.Contains("multisampling 4x", report);
        Assert.Contains("keeps 30 frames per second", report);
        Assert.DoesNotContain("(touched)", report);
    }

    [Fact]
    public void A_step_with_a_key_pressed_is_marked_touched_and_each_step_is_said_as_it_begins()
    {
        var test = new GraphicsTest(_ => { }, settleSeconds: 0.1, measureSeconds: 0.2);
        var begun = new List<int>();
        test.StepBegun += (i, _) => begun.Add(i);
        test.Frame(3_000_000_000);
        for (int i = 0; i < 1000 && !test.Done; i++) test.Frame(20_000_000, touched: i == 172);   // steady at 150 frames, 15 a step
        Assert.Equal(Enumerable.Range(0, GraphicsTest.Steps.Length), begun);
        Assert.True(test.Touched(1));
        Assert.False(test.Touched(0));
        Assert.Contains("(touched)", test.Report("vtmr", "a machine"));
    }

    [Fact]
    public void A_step_s_frames_are_summed_up_by_their_mean_middle_95th_and_worst()
    {
        var step = GraphicsTest.Steps[0];
        var ms = Enumerable.Range(1, 100).Select(i => (double)i).ToList();
        var r = GraphicsTest.Measured(step, ms);
        Assert.Equal((100, 50.5, 50.0, 95.0, 100.0), (r.Frames, r.MeanMs, r.MedianMs, r.P95Ms, r.WorstMs));
        Assert.Equal("chugs", GraphicsTest.Verdict(r));
        Assert.Equal("keeps 60 frames per second", GraphicsTest.Verdict(GraphicsTest.Measured(step, [16.6, 16.7, 16.8])));
        Assert.Equal("no frames", GraphicsTest.Verdict(GraphicsTest.Measured(step, [])));
    }
}
