// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The orders (<see cref="Orders"/>): what a seat asks of the game, applied at the start of the next tick, before any other
/// system, in the order asked, by the module's rule for its kind (which may refuse it); each told as taken with its tick, which is
/// all a recording needs to replay the world; the orders waiting part of the digest and kept in a save; a player's machine's own
/// orders sent away instead.
/// </summary>
public sealed class OrdersTests
{
    /// <summary>The number the rules change: a component of one entity, so it is digested and kept with the world.</summary>
    public struct Count
    {
        public long Value;
    }

    /// <summary>The world's number, and what the systems and rules saw, in order (the test's own, outside the world).</summary>
    sealed class Counter(World world, EntityId holder)
    {
        public long Value { get => world.Get<Count>(holder).Value; set => world.Get<Count>(holder).Value = value; }
        public readonly List<string> Seen = [];
    }

    static (World World, Orders Orders, Counter Counter) Make(ulong seed = 1)
    {
        var builder = new WorldBuilder(seed);
        builder.Component<Count>();
        var holder = builder.Peek.Create();
        builder.Peek.Set(holder, new Count());
        var counter = new Counter(builder.Peek, holder);
        var orders = Orders.AddTo(builder);
        // A system of the input phase that would run before the orders if they were not first, and one of a later phase.
        builder.System(Phase.Input, -1, "test.input", _ => counter.Seen.Add("input"));
        builder.System(Phase.Resolve, 0, "test.resolve", _ => counter.Seen.Add("resolve"));
        orders.On("test:add", (w, o) =>
        {
            counter.Seen.Add("add " + o.Words);
            if (!long.TryParse(o.Words, System.Globalization.CultureInfo.InvariantCulture, out long n)) return "not a number";
            counter.Value += n;
            return null;
        });
        orders.On("test:double", (w, o) => { counter.Seen.Add("double"); counter.Value *= 2; return null; });
        return (builder.Build(), orders, counter);
    }

    [Fact]
    public void An_order_waits_for_the_next_tick_and_is_applied_there_first_in_the_order_asked()
    {
        var (world, orders, counter) = Make();
        var done = new List<OrderDone>();
        orders.Done += done.Add;
        world.Step();
        orders.Ask(new Order(0, "test:add", "3"));
        orders.Ask(new Order(2, "test:double", ""));
        Assert.Equal(0, counter.Value);                                                              // asked, not yet done
        Assert.Equal(2, orders.Waiting.Count);
        counter.Seen.Clear();
        world.Step();
        Assert.Equal(6, counter.Value);                                                              // (0 + 3) * 2: in the order asked
        Assert.Equal(["add 3", "double", "input", "resolve"], counter.Seen);                         // before every other system
        Assert.Empty(orders.Waiting);
        Assert.Equal([new OrderDone(1, new Order(0, "test:add", "3"), null), new OrderDone(1, new Order(2, "test:double", ""), null)], done);
    }

    [Fact]
    public void An_order_its_rule_refuses_or_of_a_kind_with_no_rule_is_told_refused_with_why()
    {
        var (world, orders, counter) = Make();
        var done = new List<OrderDone>();
        orders.Done += done.Add;
        orders.Ask(new Order(1, "test:add", "lots"));
        orders.Ask(new Order(1, "test:nothing", "x"));
        Assert.True(orders.Knows("test:add"));
        Assert.False(orders.Knows("test:nothing"));
        world.Step();
        Assert.Equal(0, counter.Value);
        Assert.Equal("not a number", done[0].Refused);
        Assert.Equal("no rule for the order test:nothing", done[1].Refused);
    }

    [Fact]
    public void An_order_asked_while_orders_are_applied_waits_for_the_tick_after()
    {
        var (world, orders, counter) = Make();
        orders.On("test:again", (w, o) => { orders.Ask(new Order(o.Seat, "test:add", "1")); return null; });
        var done = new List<OrderDone>();
        orders.Done += done.Add;
        orders.Ask(new Order(0, "test:again", ""));
        world.Step();
        Assert.Equal(0, counter.Value);
        Assert.Single(orders.Waiting);
        world.Step();
        Assert.Equal(1, counter.Value);
        Assert.Equal([0L, 1L], done.Select(d => d.Tick));
    }

    [Fact]
    public void A_world_replays_from_its_seed_and_the_orders_it_took_tick_by_tick()
    {
        var (live, liveOrders, _) = Make(seed: 9);
        var taken = new List<OrderDone>();
        liveOrders.Done += taken.Add;
        var digests = new List<ulong>();
        for (int t = 0; t < 40; t++)
        {
            if (t % 7 == 3) liveOrders.Ask(new Order(t % 3, "test:add", (t * 5).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (t % 11 == 5) liveOrders.Ask(new Order(0, "test:double", ""));
            live.Step();
            digests.Add(live.Digest());
        }
        Assert.Equal(10, taken.Count);
        // The recording: each order taken, by its tick, as a line.
        var lines = taken.Select(d => (d.Tick, Line: Orders.Line(d.Order))).ToList();

        var (replay, replayOrders, _) = Make(seed: 9);
        var again = new List<ulong>();
        for (int t = 0; t < 40; t++)
        {
            foreach (var (tick, line) in lines.Where(l => l.Tick == replay.Tick)) replayOrders.Ask(Orders.FromLine(line)!.Value);
            replay.Step();
            again.Add(replay.Digest());
        }
        Assert.Equal(digests, again);
    }

    [Fact]
    public void The_orders_waiting_are_in_the_digest_and_kept_in_a_save_with_the_world()
    {
        var (world, orders, counter) = Make();
        world.Step();
        ulong none = world.Digest();
        orders.Ask(new Order(3, "test:add", "4"));
        Assert.NotEqual(none, world.Digest());
        ulong waiting = world.Digest();
        string saved = new WorldSection(world).Save();

        var (fresh, freshOrders, freshCounter) = Make();
        new WorldSection(fresh).Load(saved, 1);
        Assert.Equal(waiting, fresh.Digest());
        Assert.Equal([new Order(3, "test:add", "4")], freshOrders.Waiting);
        fresh.Step();
        Assert.Equal(4, freshCounter.Value);
    }

    [Fact]
    public void A_machine_whose_world_is_not_the_game_s_sends_its_own_orders_away_as_its_seat()
    {
        var (world, orders, counter) = Make();
        var sent = new List<Order>();
        orders.Seat = 2;
        orders.Elsewhere = o => { sent.Add(o); return true; };
        Assert.True(orders.Ask("test:add", "5"));
        Assert.Empty(orders.Waiting);
        world.Step();
        Assert.Equal(0, counter.Value);
        Assert.Equal([new Order(2, "test:add", "5")], sent);
        // Its host's world takes it as that seat's.
        var (host, hostOrders, hostCounter) = Make();
        hostOrders.Ask(sent[0]);
        host.Step();
        Assert.Equal(5, hostCounter.Value);
        // Alone (nowhere else), asked here as seat 0.
        var (alone, aloneOrders, _) = Make();
        aloneOrders.Ask("test:double");
        Assert.Equal([new Order(0, "test:double", "")], aloneOrders.Waiting);
    }

    [Fact]
    public void An_order_s_line_reads_back_as_it_was()
    {
        foreach (var o in new[] { new Order(0, "a:b", ""), new Order(7, "tactical:give", "123 NNE."), new Order(12, "x:y", "words with spaces") })
            Assert.Equal(o, Orders.FromLine(Orders.Line(o)));
        Assert.Null(Orders.FromLine("nonsense"));
        Assert.Null(Orders.FromLine("x y"));
    }
}
