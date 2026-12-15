// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// The tactical module's orders (the platform's <see cref="Orders"/>): steps given, a rest, an item of a pack moved, each asked
/// as an order and applied by the module's rules at the start of the next tick; a seat orders only its own side (seat 0 every side);
/// what does not read, names no token or is not the seat's is refused with why; and a game of twenty rounds replays from its seed,
/// its tokens and the orders it took, tick by tick, to the same digest at every round, however its frames fell.
/// </summary>
public sealed class TacticalOrdersTests
{
    sealed class Game
    {
        public Game()
        {
            var module = new TacticalModule();
            module.Configure(new ModuleConfigContext { Assets = TacticalModuleTests.Files });
            var builder = new WorldBuilder(7);
            module.Register(builder);
            World = builder.Build();
            Module = module;
            Board = module.Board!;
            Time = module.Time!;
            Orders = module.Orders!;
            Orders.Done += Taken.Add;
            Tokens =
            [
                Board.Put(1, 1, side: 0, initiative: 5), Board.Put(3, 1, 0, 3), Board.Put(5, 1, 0, 1),
                Board.Put(1, 14, side: 1, initiative: 4), Board.Put(3, 14, 1, 2), Board.Put(5, 14, 1, 6),
            ];
        }

        public World World { get; }
        public TacticalModule Module { get; }
        public Board Board { get; }
        public RoundsTime Time { get; }
        public Orders Orders { get; }
        public PersistentId[] Tokens { get; }
        public List<OrderDone> Taken { get; } = [];
        public List<ulong> RoundDigests { get; } = [];

        /// <summary>One shown frame; <paramref name="before"/> asks orders before each tick it is given (by the tick's number).</summary>
        public void Frame(double seconds, Action<long>? before = null)
        {
            Time.Elapse(seconds);
            while (Time.TakeTick())
            {
                before?.Invoke(World.Tick);
                long rounds = Board.Rounds;
                World.Step();
                if (Board.Rounds != rounds) RoundDigests.Add(World.Digest());
            }
        }

        public void PlayTo(long rounds, Func<int, double> frameSeconds, Action<long>? before = null)
        {
            for (int f = 0; Board.Rounds < rounds; f++)
            {
                Assert.True(f < 100_000, $"the game stopped at round {Board.Rounds}");
                Frame(frameSeconds(f), before);
            }
        }
    }

    static double Even(int frame) => 1.0 / 60;

    static double Uneven(int frame) => (frame % 7) switch { 0 => 0.031, 1 => 0.004, 2 => 0.017, 3 => 0.0, 4 => 0.052, 5 => 0.009, _ => 0.013 };

    [Fact]
    public void Steps_a_rest_and_a_move_are_orders_applied_on_the_next_tick()
    {
        var g = new Game();
        g.World.Step();
        Assert.True(g.Orders.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[0], Step.North, Step.East, Step.Wait)));
        g.Orders.Ask(TacticalModule.RestOrder, TacticalModule.RestWords(g.Tokens[3], 2));
        g.Orders.Ask(TacticalModule.MoveOrder, TacticalModule.MoveWords(g.Tokens[0], 1, 3, 2));
        Assert.Empty(g.Board.Queued(g.Tokens[0]));                                                   // asked, not yet taken
        Assert.False(g.Board.Of(g.Tokens[3]).Resting);
        g.World.Step();
        Assert.Equal([Step.North, Step.East, Step.Wait], g.Board.Queued(g.Tokens[0]));
        Assert.True(g.Board.Of(g.Tokens[3]).Resting);
        var items = g.Module.Inventories!;
        var rope = items.Contents(g.Board.Entity(g.Tokens[0]))[1];
        Assert.Equal((3, 2), (items.Where(rope)!.Value.X, items.Where(rope)!.Value.Y));
        Assert.Equal(3, g.Taken.Count);
        Assert.All(g.Taken, d => { Assert.Equal(1, d.Tick); Assert.Null(d.Refused); });
    }

    [Fact]
    public void A_seat_orders_only_its_own_side_and_what_does_not_read_is_refused_with_why()
    {
        var g = new Game();
        string words = TacticalModule.GiveWords(g.Tokens[0], Step.North);
        g.Orders.Ask(new Order(1, TacticalModule.GiveOrder, words));                                 // side 0's token, seat 1
        g.Orders.Ask(new Order(1, TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[3], Step.South)));   // its own
        g.Orders.Ask(new Order(0, TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[4], Step.South)));   // seat 0: any
        g.Orders.Ask(new Order(0, TacticalModule.GiveOrder, "99 N"));
        g.Orders.Ask(new Order(0, TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[1]) + "X"));
        g.Orders.Ask(new Order(0, TacticalModule.RestOrder, TacticalModule.RestWords(g.Tokens[1], 0)));
        g.Orders.Ask(new Order(0, TacticalModule.MoveOrder, TacticalModule.MoveWords(g.Tokens[0], 0, 1, 0)));     // the sword onto the rope
        g.Orders.Ask(new Order(0, TacticalModule.MoveOrder, "nothing"));
        g.World.Step();
        Assert.Equal(
            [
                $"the token {g.Tokens[0]} is not seat 1's to order", null, null, $"no token {PersistentId.FromPacked(99)} on the board",
                "no step \"X\"", "a rest of no rounds", nameof(ItemRefusal.Occupied), "the order does not read",
            ],
            g.Taken.Select(d => d.Refused));
        Assert.Empty(g.Board.Queued(g.Tokens[0]));
        Assert.Equal([Step.South], g.Board.Queued(g.Tokens[3]));
        Assert.Equal([Step.South], g.Board.Queued(g.Tokens[4]));
    }

    /// <summary>The orders a scripted game asks: every token's march at the start, a rest, and orders mid-game (by tick).</summary>
    static void Script(Game g, long tick)
    {
        if (tick == 0)
        {
            for (int t = 0; t < 3; t++)
                g.Orders.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[t], Step.North, Step.North, Step.North, Step.East, Step.North));
            for (int t = 3; t < 6; t++)
                g.Orders.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[t], Step.South, Step.South, Step.West, Step.South, Step.Wait));
            g.Orders.Ask(TacticalModule.RestOrder, TacticalModule.RestWords(g.Tokens[4], 2));
        }
        if (tick == 5 * TacticalModule.RoundTicks + 17)
            g.Orders.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[0], Step.East, Step.East, Step.North));
        if (tick == 9 * TacticalModule.RoundTicks + 3)
        {
            g.Orders.Ask(TacticalModule.MoveOrder, TacticalModule.MoveWords(g.Tokens[1], 2, 5, 3));
            g.Orders.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(g.Tokens[5], Step.West, Step.South));
        }
    }

    [Fact]
    public void A_game_replays_from_its_seed_its_tokens_and_the_orders_it_took_to_the_same_digest_at_every_round()
    {
        var live = new Game();
        live.PlayTo(20, Even, tick => Script(live, tick));
        Assert.Equal(20, live.RoundDigests.Count);
        Assert.Equal(10, live.Taken.Count);
        Assert.All(live.Taken, d => Assert.Null(d.Refused));
        // The recording: the orders taken, each a line at its tick.
        var recording = live.Taken.Select(d => (d.Tick, Line: Orders.Line(d.Order))).ToList();

        // Replayed on frames of other lengths, asking only what was recorded, at its tick.
        var replay = new Game();
        replay.PlayTo(20, Uneven, tick =>
        {
            foreach (var (_, line) in recording.Where(r => r.Tick == tick)) replay.Orders.Ask(Orders.FromLine(line)!.Value);
        });
        Assert.Equal(live.RoundDigests, replay.RoundDigests);
        Assert.Equal(recording, replay.Taken.Select(d => (d.Tick, Orders.Line(d.Order))).ToList());
    }
}
