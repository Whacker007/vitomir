// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// Lasting names, places and their timers: the world services every shared service is built on. A timer belongs to the place
/// it was set in and is run only by that place's step, in its scope — the rule a host stepping several places at once needs
/// (a timer set in one place and run by another's step was dropped, and left a cutscene with no end).
/// </summary>
public sealed class PlacesAndIdsTests
{
    static (World World, PersistentIds Ids) WorldWithIds()
    {
        var b = new WorldBuilder(7);
        var ids = new PersistentIds(b.Peek);
        b.Service(ids);
        return (b.Build(), ids);
    }

    [Fact]
    public void A_space_has_the_same_number_on_every_run_and_its_numbers_are_never_given_twice()
    {
        var (world, ids) = WorldWithIds();
        uint party = ids.Space("tactical:party");
        Assert.Equal(PersistentId.SpaceOf("tactical:party"), party);
        Assert.Equal(party, ids.Space("tactical:party"));
        Assert.Equal("tactical:party", ids.NameOf(party));

        var a = world.Create();
        var b = world.Create();
        var idA = ids.Assign(a, party);
        var idB = ids.Assign(b, party);
        Assert.Equal((party, 1u), (idA.Space, idA.Number));
        Assert.Equal(2u, idB.Number);
        Assert.Equal(a, ids.Find(idA));
        Assert.Equal(idB, ids.Of(b));
        Assert.Throws<InvalidOperationException>(() => ids.Assign(a, party));      // one id an entity

        world.Destroy(a);
        world.Step();
        Assert.True(ids.Find(idA).IsNone);                                             // gone with its entity
        var c = world.Create();                                                        // the slot again, a new generation
        Assert.True(ids.Of(c).IsNone);
        Assert.Equal(3u, ids.Assign(c, party).Number);                                 // 1 is never given again
    }

    [Fact]
    public void An_id_from_a_save_binds_again_and_the_space_counts_on_past_it()
    {
        var (world, ids) = WorldWithIds();
        uint things = ids.Space("classic:place:monastery");
        var e = world.Create();
        ids.Bind(e, new PersistentId(things, 40));
        Assert.Equal(e, ids.Find(new PersistentId(things, 40)));
        Assert.Equal(41u, ids.Assign(world.Create(), things).Number);
        Assert.Throws<InvalidOperationException>(() => ids.Bind(world.Create(), new PersistentId(things, 40)));   // held
        Assert.Throws<InvalidOperationException>(() => ids.Bind(world.Create(), new PersistentId(12345, 1)));      // no such space
        Assert.Equal(new PersistentId(things, 40), PersistentId.FromPacked(new PersistentId(things, 40).Packed));
    }

    [Fact]
    public void A_released_name_can_be_bound_again_to_another_entity_and_its_number_is_never_given_again()
    {
        var (world, ids) = WorldWithIds();
        uint things = ids.Space("classic");
        var a = world.Create();
        var b = world.Create();
        var five = new PersistentId(things, 5);
        ids.Bind(a, five);
        Assert.Throws<InvalidOperationException>(() => ids.Bind(b, five));            // held by a
        Assert.True(ids.Release(a));
        Assert.False(ids.Release(a));                                                  // it holds none now
        Assert.True(ids.Find(five).IsNone);
        Assert.True(ids.Of(a).IsNone);
        ids.Bind(b, five);                                                             // the name passes to b
        Assert.Equal(b, ids.Find(five));
        ids.Bind(a, new PersistentId(things, 9));                                      // and a may be named again
        Assert.Equal(new PersistentId(things, 9), ids.Of(a));
        Assert.Equal(10u, ids.Assign(world.Create(), things).Number);                  // the numbers bound stay used
        ids.Release(b);
        world.Destroy(b);
        world.Step();
        Assert.True(ids.Find(five).IsNone);
    }

    [Fact]
    public void Two_runs_that_name_the_same_things_digest_the_same_and_a_different_name_does_not()
    {
        ulong Run(string space)
        {
            var (world, ids) = WorldWithIds();
            uint s = ids.Space(space);
            for (int i = 0; i < 5; i++) ids.Assign(world.Create(), s);
            world.Step();
            return world.Digest();
        }
        Assert.Equal(Run("tactical:board"), Run("tactical:board"));
        Assert.NotEqual(Run("tactical:board"), Run("tactical:other"));
    }

    [Fact]
    public void A_scope_restores_the_place_before_it_and_unknown_places_are_refused()
    {
        var places = new PlaceScopes();
        var crypt = places.Place("crypt");
        var nave = places.Place("nave");
        Assert.Equal(places.Default, places.Current);
        using (places.Enter(crypt))
        {
            Assert.Equal(crypt, places.Current);
            using (places.Enter(nave)) Assert.Equal(nave, places.Current);
            Assert.Equal(crypt, places.Current);
        }
        Assert.Equal(places.Default, places.Current);
        Assert.Equal("nave", places.NameOf(nave));
        Assert.Throws<InvalidOperationException>(() => places.Enter(new PlaceId(5)));
        Assert.Equal(PlaceId.Space, crypt.Persistent.Space);
    }

    sealed record Fired(PlaceId Place, PlaceId CurrentWhenRun, long Tick, long Data);

    static (World World, PlaceScopes Places, Timers Timers, List<Fired> Log) WorldWithTimers()
    {
        var b = new WorldBuilder(3);
        var places = new PlaceScopes();
        var timers = new Timers(b.Peek, places);
        b.Service(places).Service(timers);
        var log = new List<Fired>();
        timers.On("note", (w, t) => log.Add(new Fired(t.Place, places.Current, w.Tick, t.Data)));
        timers.On("again", (w, t) => timers.Set("note", 0, t.Data + 1));               // set inside a step: same place
        return (b.Build(), places, timers, log);
    }

    [Fact]
    public void A_timer_runs_only_in_the_step_of_the_place_it_was_set_in_and_in_that_place_s_scope()
    {
        var (world, places, timers, log) = WorldWithTimers();
        var host = places.Place("host:convent");
        var left = places.Place("host:monastery");

        using (places.Enter(left)) timers.Set("note", 2, 7);                          // set while the left place is current
        for (int i = 0; i < 3; i++) world.Step();

        Assert.Equal(0, timers.Step(host));                                            // another place's step never runs it
        Assert.Empty(log);
        Assert.Single(timers.Waiting(left));

        Assert.Equal(1, timers.Step(left));
        Assert.Equal([new Fired(left, left, 3, 7)], log);                             // run in its own place's scope
        Assert.Equal(places.Default, places.Current);                                 // and the scope given back
        Assert.Empty(timers.Waiting(left));
    }

    [Fact]
    public void Timers_run_in_due_order_a_timer_set_in_a_step_belongs_to_that_place_and_one_not_due_waits()
    {
        var (world, places, timers, log) = WorldWithTimers();
        var p = places.Place("p");
        using (places.Enter(p))
        {
            timers.Set("note", 5, 50);
            timers.Set("again", 1, 10);
            timers.Set("note", 1, 20);
        }
        world.Step(); world.Step();
        Assert.Equal(3, timers.Step(p));                                               // again (sets note 11), note 20, note 11
        Assert.Equal([10 + 1, 20], log.Select(f => f.Data).Order().ToArray());
        Assert.All(log, f => Assert.Equal(p, f.Place));
        Assert.Single(timers.Waiting(p));                                              // the one due at 5 waits
        Assert.Throws<InvalidOperationException>(() => timers.Set("no-such-kind", 0)); // nothing would run it
    }

    [Fact]
    public void Two_worlds_with_the_same_timers_digest_the_same_and_a_cancelled_timer_is_gone()
    {
        ulong Run(bool cancel)
        {
            var (world, places, timers, _) = WorldWithTimers();
            var p = places.Place("p");
            PlaceTimer t;
            using (places.Enter(p)) { t = timers.Set("note", 4, 1); timers.Set("note", 9, 2); }
            if (cancel) Assert.True(timers.Cancel(t.Id));
            world.Step();
            return world.Digest();
        }
        Assert.Equal(Run(false), Run(false));
        Assert.NotEqual(Run(false), Run(true));
    }

    [Fact]
    public void Timers_on_a_place_s_clock_are_taken_soonest_first_by_the_module_s_tie_rule_and_only_their_place_s()
    {
        var b = new WorldBuilder(3);
        var places = new PlaceScopes();
        var timers = new Timers(b.Peek, places);
        b.Service(places).Service(timers);
        var world = b.Build();
        var hall = places.Place("hall");
        var crypt = places.Place("crypt");
        using (places.Enter(hall))
        {
            timers.SetAt("script", 2.5, new TimerArgs(7, 1, 0.25));
            timers.SetAt("script", 1.0, new TimerArgs(7, 2));
            timers.SetAt("script", 2.5, new TimerArgs(9, 3));                     // due with the first, set after it
        }
        using (places.Enter(crypt)) timers.SetAt("script", 0.5, new TimerArgs(4, 4));
        Assert.Equal([1L, 2L, 3L], timers.Clocked(hall).Select(t => t.Args.Id));   // the order set
        Assert.Equal(3, timers.ClockedCount(hall));

        Assert.False(timers.TakeDue(hall, 0.9, newestFirst: true, out _));        // none due yet (the crypt's is not the hall's)
        Assert.True(timers.TakeDue(hall, 3.0, newestFirst: true, out var first));
        Assert.Equal(2L, first.Args.Id);                                          // the soonest
        Assert.True(timers.TakeDue(hall, 3.0, newestFirst: true, out var second));
        Assert.Equal(3L, second.Args.Id);                                         // of a tie, the newest set
        Assert.Equal(0.25, timers.Clocked(hall)[0].Args.A);

        // Kept and put back exactly, and digested the same.
        var kept = ((IKeptState)timers).Keep();
        var b2 = new WorldBuilder(3);
        var places2 = new PlaceScopes();
        var timers2 = new Timers(b2.Peek, places2);
        b2.Service(places2).Service(timers2);
        var world2 = b2.Build();
        places2.Place("hall"); places2.Place("crypt");
        ((IKeptState)timers2).Restore(kept);
        Assert.Equal(world.Digest(), world2.Digest());
        Assert.True(timers2.TakeDue(crypt, 0.5, newestFirst: false, out var crypts));
        Assert.Equal(4L, crypts.Args.Id);

        // Oldest first is the other rule; and a module takes back what it picks.
        using (places.Enter(hall)) timers.SetAt("script", 2.5, new TimerArgs(9, 5));
        Assert.Equal(1, timers.CancelWhere(hall, t => t.Args.Owner == 9));
        Assert.True(timers.TakeDue(hall, 9, newestFirst: false, out var oldest));
        Assert.Equal(1L, oldest.Args.Id);
        Assert.Equal(0, timers.ClockedCount(hall));
    }

    [Fact]
    public void A_world_that_registers_none_of_these_digests_as_before()
    {
        // The services are a module's to register; a world without them (the reimagined campaign's today) is unchanged.
        static ulong Plain() { var w = new WorldBuilder(11).Build(); w.Step(); return w.Digest(); }
        Assert.Equal(Plain(), Plain());
        var b = new WorldBuilder(11);
        Assert.False(b.Peek.TryService<PersistentIds>(out _));
        Assert.False(b.Peek.TryService<PlaceScopes>(out _));
        Assert.False(b.Peek.TryService<Timers>(out _));
    }
}
