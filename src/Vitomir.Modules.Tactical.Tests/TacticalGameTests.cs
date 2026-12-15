// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// The tactical module's games, played headless as a program plays a game: each shown frame's time handed to the world's
/// time policy, and the world stepped once for each tick it gives. What a player does is an input at a tick (steps queued, a
/// rest, the clock started again), so a game's inputs are its recording, and a recording plays back the same whatever the
/// frames' times.
/// </summary>
public sealed class TacticalGameTests
{
    /// <summary>What a player did, and at which of the world's ticks.</summary>
    sealed record Input(long Tick, string Kind, int Token = 0, Step[]? Steps = null, int Rounds = 0);

    /// <summary>A game of the module: the world it registered, its board and its clock, and the digest after each round.</summary>
    sealed class Game
    {
        readonly List<Input> inputs;
        int next;

        public Game(IEnumerable<Input>? inputs = null, bool pauseOnSighting = false)
        {
            var module = new TacticalModule();
            module.Configure(new ModuleConfigContext { Assets = TacticalModuleTests.Files });
            var builder = new WorldBuilder(7);
            module.Register(builder);
            World = builder.Build();
            Board = module.Board!;
            Time = module.Time!;
            Board.PauseOnSighting = pauseOnSighting;
            // Two sides of three, at the board's two ends.
            Tokens =
            [
                Board.Put(1, 1, side: 0, initiative: 5), Board.Put(3, 1, 0, 3), Board.Put(5, 1, 0, 1),
                Board.Put(1, 14, side: 1, initiative: 4), Board.Put(3, 14, 1, 2), Board.Put(5, 14, 1, 6),
            ];
            this.inputs = [.. (inputs ?? []).OrderBy(i => i.Tick)];
        }

        public World World { get; }
        public Board Board { get; }
        public RoundsTime Time { get; }
        public PersistentId[] Tokens { get; }
        public List<ulong> RoundDigests { get; } = [];

        /// <summary>The inputs given so far, with their ticks: the game's recording.</summary>
        public List<Input> Recorded { get; } = [];

        /// <summary>Gives an input now (at the world's tick) and records it.</summary>
        public void Give(Input input)
        {
            var at = input with { Tick = World.Tick };
            Apply(at);
            Recorded.Add(at);
        }

        /// <summary>One shown frame of <paramref name="seconds"/>.</summary>
        public void Frame(double seconds)
        {
            Time.Elapse(seconds);
            while (true)
            {
                ApplyDue();
                if (!Time.TakeTick()) break;
                var before = Board.Rounds;
                World.Step();
                Assert.Equal(Time.Round, Board.Rounds);   // the board's rounds and the clock's agree, tick for tick
                if (Board.Rounds != before) RoundDigests.Add(World.Digest());
            }
            ApplyDue();
        }

        public void PlayTo(long rounds, Func<int, double> frameSeconds, int maxFrames = 100_000)
        {
            for (int f = 0; Board.Rounds < rounds; f++)
            {
                Assert.True(f < maxFrames, $"the game stopped at round {Board.Rounds} (paused: {Time.Paused})");
                Frame(frameSeconds(f));
            }
        }

        void ApplyDue()
        {
            while (next < inputs.Count && inputs[next].Tick <= World.Tick)
            {
                Assert.Equal(inputs[next].Tick, World.Tick);   // a recording's input lands on its own tick
                Apply(inputs[next++]);
            }
        }

        void Apply(Input i)
        {
            switch (i.Kind)
            {
                case "give": Board.Give(Tokens[i.Token], i.Steps!); break;
                case "rest": Board.Rest(Tokens[i.Token], i.Rounds); break;
                case "resume": Time.Resume(); break;
                default: throw new InvalidOperationException(i.Kind);
            }
        }
    }

    static readonly Step[] Marching = [Step.North, Step.North, Step.North, Step.East, Step.North, Step.North, Step.West, Step.North];
    static readonly Step[] Retreating = [Step.South, Step.South, Step.West, Step.South, Step.Wait, Step.South, Step.East, Step.South];

    /// <summary>The scripted game's opening: every token's queue, and a rest.</summary>
    static IEnumerable<Input> Opening()
    {
        for (int t = 0; t < 3; t++) yield return new Input(0, "give", t, Marching);
        for (int t = 3; t < 6; t++) yield return new Input(0, "give", t, Retreating);
        yield return new Input(0, "rest", 4, Rounds: 2);
        // Orders given mid-game: at the start of round 11.
        yield return new Input(10 * TacticalModule.RoundTicks, "give", 0, [Step.East, Step.East, Step.North]);
        yield return new Input(10 * TacticalModule.RoundTicks, "give", 5, [Step.West, Step.South]);
    }

    static double Even(int frame) => 1.0 / 60;

    /// <summary>Frames of exactly one tick, so a game stops on the tick a round ends.</summary>
    static double OneTick(int frame) => World.TickSeconds;

    /// <summary>Frames of uneven length, the same sequence every time: a game shown on a stuttering machine.</summary>
    static double Uneven(int frame) => (frame % 7) switch { 0 => 0.031, 1 => 0.004, 2 => 0.017, 3 => 0.0, 4 => 0.052, 5 => 0.009, _ => 0.013 };

    [Fact]
    public void A_scripted_game_of_twenty_rounds_played_twice_gives_the_same_digest_at_every_round()
    {
        var a = new Game(Opening());
        var b = new Game(Opening());
        a.PlayTo(20, Even);
        b.PlayTo(20, Even);
        Assert.Equal(20, a.RoundDigests.Count);
        Assert.Equal(a.RoundDigests, b.RoundDigests);
        Assert.Equal(20, a.World.Tick / TacticalModule.RoundTicks);   // the twentieth round's last tick, or a tick into the next
        Assert.Equal(a.RoundDigests.Count, a.RoundDigests.Distinct().Count());   // every round changed the game

        // The steps were taken: the first token marched up its queue to (1, 7), then took the mid-game orders: east to (2, 7),
        // east again refused (the second token stands at (3, 7)), and north.
        Assert.Equal((2, 8), (a.Board.Of(a.Tokens[0]).X, a.Board.Of(a.Tokens[0]).Y));
        Assert.Equal((3, 7), (a.Board.Of(a.Tokens[1]).X, a.Board.Of(a.Tokens[1]).Y));
        Assert.Empty(a.Board.Queued(a.Tokens[0]));
        // The rested token took its eight steps after its two rounds' rest, and is where they lead.
        Assert.Empty(a.Board.Queued(a.Tokens[4]));
        Assert.Equal((3, 9), (a.Board.Of(a.Tokens[4]).X, a.Board.Of(a.Tokens[4]).Y));
    }

    [Fact]
    public void The_same_recording_played_with_frames_of_other_lengths_gives_the_same_digests()
    {
        var even = new Game(Opening());
        var uneven = new Game(Opening());
        even.PlayTo(20, Even);
        uneven.PlayTo(20, Uneven);
        Assert.Equal(even.RoundDigests, uneven.RoundDigests);
    }

    [Fact]
    public void A_sighting_stops_the_clock_at_the_round_s_end_no_tick_passes_while_it_is_stopped_and_the_game_replays_with_its_pause()
    {
        var live = new Game(Opening(), pauseOnSighting: true);
        live.PlayTo(30, f =>
        {
            if (!live.Time.Paused) return 1.0 / 60;
            // Stopped: a second of frames goes by with nothing taken, then the player starts the clock again.
            long tick = live.World.Tick, round = live.Board.Rounds;
            for (int i = 0; i < 60; i++) live.Frame(1.0 / 60);
            Assert.Equal(tick, live.World.Tick);
            Assert.Equal(round, live.Board.Rounds);
            Assert.Equal(0, tick % TacticalModule.RoundTicks);   // stopped on a round's boundary
            live.Give(new Input(0, "resume"));
            return 1.0 / 60;
        });
        Assert.NotEmpty(live.Board.Sightings);
        var pauses = live.Recorded.Count(i => i.Kind == "resume");
        Assert.True(pauses >= 1, "the game never stopped");
        Assert.Equal(live.Board.Sightings.Select(s => s.Round).Distinct().Count(), pauses);   // one stop for each round with a new sighting

        // The recording (the opening and the resumes, each at its tick) replays to the same digests on other frames.
        var replay = new Game(Opening().Concat(live.Recorded), pauseOnSighting: true);
        replay.PlayTo(30, Uneven);
        Assert.Equal(live.RoundDigests, replay.RoundDigests);
        Assert.Equal(live.Board.Sightings, replay.Board.Sightings);
    }

    [Fact]
    public void Initiative_decides_who_takes_a_contested_cell()
    {
        var g = new Game();
        // Tokens 0 (initiative 5) and 1 (initiative 3) both step into (2, 1).
        g.Board.Give(g.Tokens[0], Step.East);
        g.Board.Give(g.Tokens[1], Step.West);
        g.PlayTo(1, OneTick);
        Assert.Equal((2, 1), (g.Board.Of(g.Tokens[0]).X, g.Board.Of(g.Tokens[0]).Y));
        Assert.Equal((3, 1), (g.Board.Of(g.Tokens[1]).X, g.Board.Of(g.Tokens[1]).Y));
        // The board's edge holds too.
        g.Board.Give(g.Tokens[3], Step.West, Step.West);
        g.PlayTo(3, OneTick);
        Assert.Equal((0, 14), (g.Board.Of(g.Tokens[3]).X, g.Board.Of(g.Tokens[3]).Y));
    }

    [Fact]
    public void A_rest_is_a_timer_of_the_board_s_own_place_and_ends_on_its_round()
    {
        var g = new Game();
        g.Board.Give(g.Tokens[2], Step.North, Step.North, Step.North);
        g.Board.Rest(g.Tokens[2], 2);
        var waiting = g.World.Service<Timers>().Waiting(g.Board.Place);
        Assert.Single(waiting);
        Assert.Equal(Board.RestEnds, waiting[0].Kind);
        Assert.Equal(2 * TacticalModule.RoundTicks, waiting[0].DueTick);
        Assert.Equal(g.Board.Place, waiting[0].Place);

        g.PlayTo(2, OneTick);
        Assert.Equal(1, g.Board.Of(g.Tokens[2]).Y);   // rested through rounds 1 and 2
        Assert.True(g.Board.Of(g.Tokens[2]).Resting);
        g.PlayTo(3, OneTick);
        Assert.False(g.Board.Of(g.Tokens[2]).Resting);
        Assert.Equal(2, g.Board.Of(g.Tokens[2]).Y);   // and stepped in round 3
        Assert.Empty(g.World.Service<Timers>().Waiting(g.Board.Place));
    }

    [Fact]
    public void Tokens_have_lasting_names_in_the_board_s_space()
    {
        var g = new Game();
        var ids = g.World.Service<PersistentIds>();
        Assert.All(g.Tokens, t => Assert.Equal(PersistentId.SpaceOf(Board.Space), t.Space));
        Assert.Equal(g.Tokens.Length, g.Tokens.Select(t => t.Number).Distinct().Count());
        Assert.All(g.Tokens, t => Assert.Equal(t, ids.Of(ids.Find(t))));
        Assert.Equal(Board.Space, ids.NameOf(g.Tokens[0].Space));
        Assert.Throws<ArgumentException>(() => g.Board.Give(new PersistentId(g.Tokens[0].Space, 999), Step.North));
        Assert.Throws<InvalidOperationException>(() => g.Board.Put(1, 1, 0, 0));
    }
}
