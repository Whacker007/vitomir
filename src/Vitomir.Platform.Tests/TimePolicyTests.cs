// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The game's time as a policy: whole ticks (the platform's default and the reimagined campaign's), one step a frame (the Classic
/// game's), and rounds that pause (a tactical game's). What a step does never depends on real time, only how many steps there
/// are, so a recording of each step's input replays the same under any policy.
/// </summary>
public sealed class TimePolicyTests
{
    /// <summary>Frame times like a real run's: steady, uneven, a long stall (bounded as the program bounds it), tiny frames.</summary>
    static double[] Frames(int seed, int count)
    {
        var r = new Random(seed);
        var f = new double[count];
        for (int i = 0; i < count; i++)
        {
            double t = r.Next(10) switch { 0 => r.NextDouble() * 0.5, 1 => 0.0005, _ => 1 / 144.0 + r.NextDouble() * 0.01 };
            f[i] = Math.Min(t, 0.25);
        }
        return f;
    }

    [Fact]
    public void Fixed_time_counts_ticks_and_the_part_between_exactly_as_the_program_s_own_loop_did()
    {
        // The program's loop before the time policy, as it was written: an accumulator of the bounded frame time, a tick for
        // each 1/120 s, zeroed while a menu is open, the remainder over a tick for drawing between.
        var policy = new FixedTime();
        double accumulator = 0;
        var frames = Frames(5, 4000);
        for (int i = 0; i < frames.Length; i++)
        {
            bool menu = i % 700 is > 600 and < 640;
            accumulator += frames[i]; policy.Elapse(frames[i]);
            if (menu) { accumulator = 0; policy.Hold(); }
            int old = 0;
            while (accumulator >= World.TickSeconds) { old++; accumulator -= World.TickSeconds; }
            int now = 0;
            while (policy.TakeTick()) now++;
            Assert.Equal(old, now);
            Assert.Equal((float)(accumulator / World.TickSeconds), policy.Between);
        }
    }

    [Fact]
    public void Frame_time_takes_one_step_a_frame_by_the_frame_s_own_time()
    {
        var policy = new FrameTime();
        Assert.False(policy.TakeTick());
        policy.Elapse(0.033);
        Assert.True(policy.TakeTick());
        Assert.False(policy.TakeTick());
        Assert.Equal(0.033, policy.FrameSeconds);
        policy.Elapse(0.5);
        policy.Hold();
        Assert.False(policy.TakeTick());
        Assert.Equal(2, policy.Frames);
        Assert.Equal(0f, policy.Between);
    }

    [Fact]
    public void A_world_s_seconds_are_whole_ticks_under_fixed_time_and_the_frames_own_times_under_frame_time()
    {
        var fixedWorld = new WorldBuilder(1).Build();
        for (int i = 0; i < 90; i++) fixedWorld.Step();
        Assert.Equal(0.75, fixedWorld.Seconds);                                         // 90 ticks of 1/120 s

        var policy = new FrameTime();
        var world = new WorldBuilder(1).UseTime(policy).Build();
        double[] frames = [0.016, 0.25, 0.0005, 1.0];
        double sum = 0;
        foreach (double f in frames)
        {
            policy.Elapse(f);
            while (policy.TakeTick()) world.Step();
            sum += f;
        }
        policy.Elapse(0.5);
        policy.Hold();                                                                  // held: no step, so no time
        Assert.False(policy.TakeTick());
        Assert.Equal(4, world.Tick);
        Assert.Equal(sum, world.Seconds);
        Assert.Equal(sum, policy.Seconds);

        // Kept and put back with the rest of the policy's state.
        var kept = ((IKeptState)policy).Keep();
        var again = new FrameTime();
        ((IKeptState)again).Restore(kept);
        Assert.Equal(sum, again.Seconds);
        kept.AsObject().Remove("seconds");                                              // a save from before the policy kept it
        ((IKeptState)again).Restore(kept);
        Assert.Equal(0, again.Seconds);
    }

    [Fact]
    public void Rounds_end_on_their_tick_the_clock_pauses_at_a_round_s_end_and_time_paused_is_dropped()
    {
        var policy = new RoundsTime(roundTicks: 60) { PauseAtRoundEnd = true };   // half a second a round
        var ended = new List<long>();
        policy.RoundEnded += ended.Add;
        int taken = 0;
        policy.Elapse(1.0);                                 // two rounds' worth of time
        while (policy.TakeTick()) taken++;
        Assert.Equal(60, taken);                            // it stops at the first round's end
        Assert.Equal([1L], ended);
        Assert.True(policy.Paused);
        policy.Elapse(10.0);                                // paused: dropped
        Assert.False(policy.TakeTick());
        policy.Resume();
        policy.Elapse(0.26);                                // 31 ticks and a fifth (a tick is the float 1/120, a hair over)
        while (policy.TakeTick()) taken++;
        Assert.Equal(91, taken);
        Assert.Equal(31, policy.TickInRound);
        Assert.Equal(1, policy.Round);

        policy.Pause();                                     // the player's pause
        Assert.Equal(0f, policy.Between);
        policy.Elapse(1.0);
        Assert.False(policy.TakeTick());
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoundsTime(0));
    }

    struct Count { public long Total; public Count() { Total = 0; } }

    sealed class Feed { public int Value; }

    static (World World, Feed Feed, EntityId Thing) Counting(ITimePolicy? time)
    {
        var b = new WorldBuilder(9).Component<Count>();
        var feed = new Feed();
        b.Service(feed);
        if (time is not null) b.UseTime(time);
        b.System(Phase.Act, 0, "count", w => { foreach (ref var c in w.Store<Count>().Data) c.Total += w.Service<Feed>().Value; });
        var world = b.Build();
        var thing = world.Create();
        world.Set(thing, new Count());
        return (world, feed, thing);
    }

    [Fact]
    public void A_game_in_rounds_recorded_tick_by_tick_replays_to_the_same_digests_and_rounds_without_its_clock()
    {
        // Played: real frame times, the player pausing now and then, the clock stopping at each round's end and resumed.
        var rounds = new RoundsTime(roundTicks: 24) { PauseAtRoundEnd = true };
        var (played, feed, _) = Counting(rounds);
        Assert.Same(rounds, played.Time);
        var inputs = new List<int>();
        var digests = new List<ulong>();
        var roundEnds = new List<long>();
        rounds.RoundEnded += _ => roundEnds.Add(played.Tick + 1);   // raised as the round's last tick is taken, before it is stepped
        var r = new Random(17);
        foreach (var frame in Frames(23, 3000))
        {
            if (r.Next(50) == 0) { if (rounds.Paused) rounds.Resume(); else rounds.Pause(); }
            if (rounds.Paused && r.Next(5) == 0) rounds.Resume();
            rounds.Elapse(frame);
            while (rounds.TakeTick())
            {
                feed.Value = r.Next(-3, 4);
                inputs.Add(feed.Value);
                played.Step();
                digests.Add(played.Digest());
            }
        }
        Assert.True(inputs.Count > 500, $"only {inputs.Count} ticks were played");
        Assert.True(roundEnds.Count > 10);
        Assert.All(roundEnds, t => Assert.Equal(0, t % 24));

        // Replayed: each tick's recorded input, stepped with no clock at all.
        var (replayed, again, _) = Counting(null);
        Assert.IsType<FixedTime>(replayed.Time);
        for (int i = 0; i < inputs.Count; i++)
        {
            again.Value = inputs[i];
            replayed.Step();
            Assert.Equal(digests[i], replayed.Digest());
        }
    }
}
