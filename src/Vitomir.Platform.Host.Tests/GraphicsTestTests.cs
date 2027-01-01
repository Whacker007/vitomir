// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The graphics test (<c>--graphics-test</c>): each step's rows drawn in turn, each let settle and then measured, the frames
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
    public void The_switch_test_takes_each_switch_the_other_way_over_the_run_s_own_says_the_frame_s_parts_and_passes_over_a_step_that_changes_nothing()
    {
        var start = new RenderSwitches(GpuSkinning: false, CameraClusters: false, FarCascadeEvery: 2, PeopleOwnIndices: true);   // a run with the CPU's skinning
        var drawn = new List<RenderSwitches>();
        int partsAsked = 0;
        var test = new GraphicsTest(GraphicsTest.SwitchSteps, s => drawn.Add((s.Switches ?? default).Over(start)),
                                    () => $"frame parts {++partsAsked}", "switch test", settleSeconds: 0.1, measureSeconds: 0.2,
                                    taken: s => GraphicsTest.ChangesSomething(s, start));
        test.Frame(3_000_000_000);
        for (int i = 0; i < 1000 && !test.Done; i++) test.Frame(20_000_000);
        Assert.True(test.Done);
        Assert.Equal(
        [
            start,
            start with { GpuSkinning = true },
            start with { CameraClusters = true },
            start with { FarCascadeEvery = 1 },
            start with { PeopleOwnIndices = false },
            start with { GpuSkinning = true, CameraClusters = true },
            start,
        ], drawn);   // the CPU's skinning, the clusters whole and the far cascades one frame in two are the run's own: passed over
        Assert.Equal(7, test.StepList.Count);
        Assert.Equal(7, test.Results.Count);
        Assert.Equal(Enumerable.Range(1, 7).Select(i => $"frame parts {i}"), test.Results.Select(r => r.Parts));
        var report = test.Report("reimagined", "a machine");
        Assert.StartsWith("Vitomir switch test, ", report);
        Assert.Contains("the people skinned by the GPU", report);
        Assert.Contains("      frame parts 2", report);
        Assert.DoesNotContain("the people skinned by the CPU", report);

        // Run with the GPU's skinning on (its environment variable): its step is the CPU's.
        var gpuRun = start with { GpuSkinning = true };
        Assert.False(GraphicsTest.ChangesSomething(GraphicsTest.SwitchSteps[1], gpuRun));
        Assert.True(GraphicsTest.ChangesSomething(GraphicsTest.SwitchSteps[2], gpuRun));
        Assert.True(GraphicsTest.ChangesSomething(GraphicsTest.SwitchSteps[0], gpuRun));
        Assert.Equal("people skinned by the GPU, camera's clusters off, far sun cascades every frame, people's indices the frame's",
                     new RenderSwitches(true, false, 1, false).Line());
    }

    [Fact]
    public void The_graphics_test_says_no_parts_and_keeps_its_name()
    {
        var test = new GraphicsTest(_ => { }, settleSeconds: 0.1, measureSeconds: 0.2);
        test.Frame(3_000_000_000);
        for (int i = 0; i < 2000 && !test.Done; i++) test.Frame(20_000_000);
        Assert.All(test.Results, r => Assert.Null(r.Parts));
        Assert.Equal(GraphicsTest.Steps.Length, test.StepList.Count);
        Assert.StartsWith("Vitomir graphics test, ", test.Report("vtmr", "a machine"));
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
