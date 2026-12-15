// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ai;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The game keeps one clock, in whole milliseconds, however long it has run (GitHub #13). The world's clock was a
/// float of seconds, added to every frame, and the AI's a count of milliseconds: hours into a game a float cannot hold a
/// frame's few milliseconds (at an hour its step is a quarter of a millisecond, at twenty hours eight), so the world's
/// clock ran fast or slow by whole seconds a minute — or stood still — while the AI's kept time. A hold the AI set
/// (an attack's reload, on its clock) then lay seconds in the world's future, and the player's orders and the pack,
/// which read the world's, were refused until it caught up: companions frozen after a fight.
/// </summary>
public class OneClockTests
{
    [Theory]
    [InlineData(0, 60)]
    [InlineData(3_600_000, 144)]
    [InlineData(32_400_000, 60)]
    [InlineData(72_000_000, 165)]
    [InlineData(144_000_000, 144)]
    public void The_world_and_the_AI_keep_the_same_time_hours_into_a_game(int startMs, int fps)
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_OTDY", things: false, sky: false, scene: "OTDY_4_1");
        var minds = place.Awaken(new AiClasses(files));
        var sim = new Simulation(place);
        sim.ResumeAt(startMs);
        float step = 1f / fps;
        for (int i = 0; i < fps * 60; i++)
        {
            sim.Step(step);
            Assert.Equal(sim.Milliseconds, minds.Now);
        }
        Assert.Equal(sim.Milliseconds, place.Milliseconds);
        Assert.InRange(sim.Milliseconds - startMs, 59_990, 60_010);                  // a minute played is a minute
    }

    /// <summary>
    /// A frame of so many milliseconds counts them all: a step comes as a float of seconds, which holds 33 ms as
    /// 32.9999998, so the clock takes it to the nanosecond before it counts the whole milliseconds (it read 32, 65, 98
    /// for the harness's 33-millisecond frames, a millisecond late for good). And a float of seconds resumed is the
    /// nearest millisecond.
    /// </summary>
    [Theory]
    [InlineData(33, 3, 99)]
    [InlineData(50, 24, 1_200)]
    [InlineData(16, 1_000, 16_000)]
    [InlineData(7, 9_000, 63_000)]
    public void A_step_of_whole_milliseconds_is_counted_whole(int ms, int frames, int clock)
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_OTDY", things: false, sky: false, scene: "OTDY_4_1");
        place.Awaken(new AiClasses(files));
        var sim = new Simulation(place);
        for (int i = 0; i < frames; i++) sim.Step(ms / 1000f);
        Assert.Equal(clock, sim.Milliseconds);
        sim.Resume(1.2f);                                                              // 1.2f is 1.19999993
        Assert.Equal(1_200, sim.Milliseconds);
    }
}
