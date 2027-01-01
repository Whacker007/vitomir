// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Host;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Render.Windowing;

namespace Vitomir.Platform.Host.Tests;

/// <summary>The start's loading phase (<see cref="LoadingPhase"/>): the game built on a worker while the window draws the loading screen.</summary>
public class LoadingPhaseTests
{
    /// <summary>A stand-in window: what was asked of it, in order, on which thread, and the events it hands its frames.</summary>
    sealed class StandIn : ILoadingWindow
    {
        public readonly List<string> Asked = [];
        public readonly List<float> Bars = [];
        public readonly List<int> Threads = [];
        public readonly Queue<LoopInput> Events = new();
        public int HeardCount;
        public Exception? OpenFails;
        readonly object gate = new();
        /// <summary>Set once three pictures are drawn, and once every queued event is heard: what a stand-in build waits for, so the
        /// tests hang on the order of things, not on how soon a busy machine gives the program's thread its turn.</summary>
        public readonly ManualResetEventSlim ThreePictures = new(false), AllHeard = new(false);
        int heardOf;

        void Note(string what) { lock (gate) { Asked.Add(what); Threads.Add(Environment.CurrentManagedThreadId); } }

        public void OpenWindow() { Note("window"); if (OpenFails is not null) throw OpenFails; }
        public void OpenLook() => Note("look");
        public void PrepareLevel() => Note("level");
        public void OpenSpeakers() => Note("speakers");
        public void Picture(float reached) { Note("picture"); lock (gate) { Bars.Add(reached); if (Bars.Count >= 3) ThreePictures.Set(); } }
        public void Heard(in LoopInput e) { HeardCount++; if (HeardCount >= heardOf) AllHeard.Set(); }
        /// <summary>Queues events for the frames to bring, and how many the build waits to be heard.</summary>
        public void Queue(params LoopInput[] events) { foreach (var e in events) Events.Enqueue(e); heardOf = events.Length; }

        public void Frames(Func<HostTick, long> frame)
        {
            Note("frames");
            for (long i = 1; ; i++)
            {
                var input = Events.Count > 0 ? new List<LoopInput> { Events.Dequeue() } : new List<LoopInput>();
                if (frame(new HostTick(i, i * 16_000_000L, 16_000_000L, input)) < 0) return;
                if (i > 10_000) throw new InvalidOperationException("the frames never ended");
            }
        }
    }

    [Fact]
    public void The_game_is_built_on_a_worker_while_the_program_s_thread_opens_the_window_makes_the_level_ready_and_draws_the_loading_screen()
    {
        var window = new StandIn();
        var progress = new LoadingProgress();
        int here = Environment.CurrentManagedThreadId;
        var outcome = LoadingPhase.Run(window, progress, () =>
        {
            Thread.Sleep(50);
            progress.Step("the content", 0.5f);
            Assert.True(window.ThreePictures.Wait(TimeSpan.FromSeconds(30)), "the loading screen drew no three pictures");
            return Environment.CurrentManagedThreadId;
        });
        Assert.NotEqual(here, outcome.Built);
        Assert.Equal(outcome.Built, outcome.BuildThread);
        Assert.All(window.Threads, t => Assert.Equal(here, t));   // the window only ever from the program's thread
        Assert.Equal(["window", "look", "picture", "level", "speakers", "frames"], window.Asked.Distinct().ToArray());
        Assert.True(outcome.Pictures >= 3, $"{outcome.Pictures} pictures");
        Assert.False(outcome.CloseAsked);
        for (int i = 1; i < window.Bars.Count; i++) Assert.True(window.Bars[i] >= window.Bars[i - 1], "the bar went back");
        Assert.Equal(1f, progress.Reached, 3);   // the build done and the level ready: the bar is full
        Assert.Contains("the content at", progress.BuildWords());
    }

    [Fact]
    public void A_build_that_fails_is_thrown_as_itself_once_the_worker_has_ended()
    {
        var window = new StandIn();
        var e = Assert.Throws<InvalidDataException>(() =>
            LoadingPhase.Run<int>(window, new LoadingProgress(), () => { Thread.Sleep(80); throw new InvalidDataException("the level's start is missing"); }));
        Assert.Equal("the level's start is missing", e.Message);
        Assert.Contains("window", window.Asked);
    }

    [Fact]
    public void A_window_that_fails_to_open_waits_for_the_build_and_is_thrown_as_itself()
    {
        var window = new StandIn { OpenFails = new InvalidOperationException("no GPU") };
        bool ended = false;
        var e = Assert.Throws<InvalidOperationException>(() =>
            LoadingPhase.Run(window, new LoadingProgress(), () => { Thread.Sleep(120); ended = true; return 1; }));
        Assert.Equal("no GPU", e.Message);
        Assert.True(ended, "the build was left running");
    }

    [Fact]
    public void A_window_closed_while_loading_is_told_and_its_events_are_heard()
    {
        var window = new StandIn();
        window.Queue(new LoopInput(LoopInputKind.Moved), new LoopInput(LoopInputKind.CloseRequested));
        var outcome = LoadingPhase.Run(window, new LoadingProgress(), () => { window.AllHeard.Wait(TimeSpan.FromSeconds(30)); return 1; });
        Assert.True(outcome.CloseAsked);
        Assert.Equal(2, window.HeardCount);
    }

    [Fact]
    public void A_game_started_again_keeps_its_last_picture_and_its_window_still_answers()
    {
        var window = new StandIn();
        window.Queue(new LoopInput(LoopInputKind.Moved));
        var outcome = LoadingPhase.Run(window, new LoadingProgress(), () => { window.AllHeard.Wait(TimeSpan.FromSeconds(30)); return 1; }, pictures: false);
        Assert.Equal(0, outcome.Pictures);
        Assert.DoesNotContain("picture", window.Asked);
        Assert.Contains("frames", window.Asked);
        Assert.Equal(1, window.HeardCount);
    }

    [Fact]
    public void The_bar_fills_by_its_shares_and_never_goes_back()
    {
        var progress = new LoadingProgress();
        Assert.Equal(0f, progress.Reached);
        progress.ModulesLoaded();
        Assert.Equal(LoadingProgress.ModulesShare, progress.Reached, 4);
        progress.Step("the people", 0.6f);
        float at = progress.Reached;
        Assert.Equal(LoadingProgress.ModulesShare + 0.6f * LoadingProgress.GameShare, at, 4);
        progress.Step("a step said late", 0.2f);   // lower than said before: the bar stays
        Assert.Equal(at, progress.Reached, 4);
        progress.Step("out of range", float.NaN);
        Assert.Equal(at, progress.Reached, 4);
        progress.LevelReady();
        progress.Built();
        Assert.Equal(1f, progress.Reached, 4);
        progress.Step("after the build", 0f);   // ignored
        Assert.DoesNotContain("after the build", progress.BuildWords());
    }

    [Fact]
    public void The_loading_screen_is_a_small_bar_low_in_the_middle_filled_to_how_far_the_loading_has_come()
    {
        var list = new DrawList();
        LoadingScreen.Lay(list, 2560, 1440, 0.5f);
        Assert.Equal(2, list.Count);
        var (track, filled) = LoadingScreen.Bar(2560, 1440, 0.5f);
        Assert.Equal(640, track.Width);
        Assert.Equal((2560 - 640) / 2, track.X);
        Assert.Equal(6, track.Height);
        Assert.InRange(track.Y, 1290, 1300);
        Assert.Equal(320, filled.Width);
        Assert.Equal(0, LoadingScreen.Bar(2560, 1440, -1f).Filled.Width);
        Assert.Equal(640, LoadingScreen.Bar(2560, 1440, 7f).Filled.Width);
        Assert.Equal(3, LoadingScreen.Bar(320, 200, 0f).Track.Height);   // three pixels at the least
        LoadingScreen.Lay(list, 0, 0, 1f);
        Assert.Equal(0, list.Count);
    }
}
