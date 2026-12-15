// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ai;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Tests;

/// <summary>
/// Every thing an entity (Vitomir's own; the first move of Classic's world onto the platform's): a thing is an entity of the game's
/// platform world while a loaded place's GUID table holds it, carried or not, and its lasting name is its GUID; the world's
/// time is the game's clock. The replays check the same every frame (<c>world-check</c>); these pin each way in and out.
/// </summary>
public class PlatformWorldTests
{
    const string Rat = "petRat";

    static Location Open(GameFiles files, ThingGuids? guids = null) =>
        Location.Load(files, "P1_OTDY", things: true, sky: false, scene: "OTDY_4_1", player: "Christof", guids: guids);

    static void Agrees(PlatformWorld world, params Location[] loaded)
    {
        var report = world.Check(loaded);
        Assert.True(report.Agrees, string.Join("\n", report.Problems));
    }

    [Fact]
    public void Every_thing_of_a_place_is_an_entity_named_by_its_GUID()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        Agrees(world, place);
        var held = place.GuidEntries.Select(e => e.Value).ToList();
        Assert.NotEmpty(held);
        Assert.Equal(held.Count, world.Things);
        Assert.Equal(held.Count, world.World.EntityCount);
        foreach (var thing in held)
        {
            Assert.True(world.World.Alive(thing.Entity));
            Assert.Same(thing, world.ThingOf(thing.Entity));
            Assert.Equal(world.NameOf(thing.Guid), world.Ids.Of(thing.Entity));
        }
        var christof = place.Player!.Thing;
        Assert.Equal(christof.Entity, world.Ids.Find(new PersistentId(PersistentId.SpaceOf("classic"), (uint)christof.Guid)));
        Assert.Equal(held.Count, place.GuidEntries.Select(e => e.Value.Entity).Distinct().Count());   // one each
    }

    [Fact]
    public void A_thing_made_is_an_entity_at_once_one_carried_keeps_it_and_one_deleted_loses_it_at_the_next_step()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);
        var christof = place.Player!.Thing;

        var rat = place.Spawn(Rat, christof)!;
        Assert.True(world.World.Alive(rat.Entity));                                   // at once, before any step
        var ratEntity = rat.Entity;
        Agrees(world, place);
        Assert.Equal(ratEntity, world.Ids.Find(world.NameOf(rat.Guid)));

        // Out of the world (picked up, carried) is still the game's: the table keeps it, and so does the world.
        Assert.True(place.Withdraw(rat));
        sim.Step(0.05f);
        Assert.Equal(ratEntity, rat.Entity);
        Assert.True(world.World.Alive(ratEntity));
        Agrees(world, place);

        // Put down again (taken out of the table and entered): the same entity.
        place.PlaceNear(rat, christof, 0f, 0xb);
        sim.Step(0.05f);
        Assert.Equal(ratEntity, rat.Entity);
        Agrees(world, place);

        // Deleted: its name at once, its entity at the world's next step.
        int guid = rat.Guid;
        Assert.True(place.Remove(rat));
        Agrees(world, place);                                                         // settled: no entity counted for it
        Assert.True(rat.Entity.IsNone);
        Assert.True(world.Ids.Find(world.NameOf(guid)).IsNone);
        sim.Step(0.05f);
        Assert.False(world.World.Alive(ratEntity));
        Agrees(world, place);
    }

    [Fact]
    public void A_thing_given_another_GUID_keeps_its_entity_and_takes_the_new_name()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var rat = place.Spawn(Rat, place.Player!.Thing)!;
        var entity = rat.Entity;
        int old = rat.Guid;
        int fresh = place.Guids.Fresh(g => place.Thing(g) is not null);
        Assert.True(place.Rekey(rat, fresh));
        Agrees(world, place);
        Assert.Equal(entity, rat.Entity);
        Assert.Equal(world.NameOf(fresh), world.Ids.Of(entity));
        Assert.True(world.Ids.Find(world.NameOf(old)).IsNone);
    }

    [Fact]
    public void A_journey_s_traveller_stays_one_entity_with_its_name_and_its_carried_things_too_the_body_left_behind_a_new_one()
    {
        using var files = Install.Open();
        var from = Open(files);
        var guids = from.Guids;
        var world = guids.Platform;
        var leader = from.Player!.Thing;
        var to = Location.Load(files, "P1_OLDT", things: true, sky: false, player: null, guids: guids);
        Assert.Same(world, to.Guids.Platform);                                        // one game, one world

        // Something carried, so its crossing is seen too.
        var rat = from.Spawn(Rat, leader)!;
        Assert.True(from.Withdraw(rat));
        var item = new Rpg.Item { Name = Rat, Thing = rat };
        leader.Actor!.Inventory.Add(item);
        var traveller = leader.Entity;
        var carried = rat.Entity;

        // A body made under the same GUID and nothing more: the name stays with the entity that has it, still one of the GUID's.
        world.Settle();                                                               // as each step of play does
        Assert.Equal(traveller, world.Ids.Find(world.NameOf(leader.Guid)));
        Assert.True(from.Withdraw(leader));
        var arrived = to.Make(leader.Template, leader.Guid)!;
        Assert.Equal(leader.Guid, arrived.Guid);
        var report = world.Check([from, to]);
        Assert.True(report.Agrees, string.Join("\n", report.Problems));
        Assert.True(report.Shared >= 1);
        Assert.Equal(traveller, world.Ids.Find(world.NameOf(leader.Guid)));

        // The journey's carry: the new body takes the traveler's entity and name, the body left behind a new entity, no name;
        // the carried rat's new body is the rat's entity too. Each body keeps its own placement.
        arrived.Position = new System.Numerics.Vector3(100f, 200f, 0f);
        var leftAt = leader.Position;
        Campaign.Carry(leader, arrived, to);
        Assert.Equal(traveller, arrived.Entity);
        Assert.NotEqual(traveller, leader.Entity);
        Assert.True(world.World.Alive(leader.Entity));
        Assert.Equal(world.NameOf(arrived.Guid), world.Ids.Of(traveller));
        Assert.True(world.Ids.Of(leader.Entity).IsNone);
        Assert.Same(arrived, world.ThingOf(traveller));
        Assert.Same(leader, world.ThingOf(leader.Entity));
        Assert.Equal(new System.Numerics.Vector3(100f, 200f, 0f), world.Placements.Get(traveller).Position);
        Assert.Equal(leftAt, leader.Position);
        Assert.NotSame(rat, item.Thing);
        Assert.Equal(carried, item.Thing!.Entity);
        Assert.NotEqual(carried, rat.Entity);
        new Simulation(to).Step(0.05f);                                               // settled: the names stay
        Assert.Equal(traveller, world.Ids.Find(world.NameOf(arrived.Guid)));
        Assert.Equal(carried, world.Ids.Find(world.NameOf(rat.Guid)));
        Agrees(world, from, to);

        // And back: the old body is the traveler again, the body it leaves a new entity.
        to.Withdraw(arrived);
        from.Enter(leader);
        Campaign.Carry(arrived, leader, from);
        Assert.Equal(traveller, leader.Entity);
        Assert.Equal(traveller, world.Ids.Find(world.NameOf(leader.Guid)));
        Assert.True(world.World.Alive(arrived.Entity));
        Agrees(world, from, to);

        // Left out of the places looked at, the new place's things are a fault the check names.
        Assert.Contains(world.Check([from]).Problems, p => p.Contains("no longer loaded", StringComparison.Ordinal));

        // The new place let go (its chronicle's campaign threw it away): its things leave; the name stays the traveler's.
        var gone = arrived.Entity;
        to.LetGoOfThings();
        Agrees(world, from);
        Assert.True(arrived.Entity.IsNone);
        Assert.Equal(traveller, world.Ids.Find(world.NameOf(leader.Guid)));
        new Simulation(from).Step(0.1f);                                              // past the clock the new place's step set
        Assert.False(world.World.Alive(gone));
        Agrees(world, from);

        // Another game's place is not this world's.
        var other = Open(files);
        Assert.Contains(world.Check([from, other]).Problems, p => p.Contains("another game's world", StringComparison.Ordinal));
    }

    [Fact]
    public void The_world_s_time_is_the_game_s_clock_one_step_for_each_step_that_moves_it()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);
        foreach (float seconds in new[] { 0.033f, 0.016f, 0f, 0.25f, 0.001f })
            sim.Step(seconds);
        Assert.Equal(4, world.World.Tick);                                            // the paused step took none
        Assert.Equal((double)sim.Seconds, world.World.Seconds);
        Assert.True(world.Check([place], sim.Seconds).Agrees);
        var beside = new Simulation(place);                                           // a second simulation behind the clock
        beside.Step(0.01f);
        Assert.Equal(4, world.World.Tick);                                            // adds nothing
        Assert.Contains(world.Check([place], 99f).Problems, p => p.Contains("is not the game's clock", StringComparison.Ordinal));
    }

    [Fact]
    public void Where_a_thing_is_lives_in_its_entity_s_placement_and_comes_back_to_the_thing_when_its_entity_goes()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);
        var christof = place.Player!.Thing;

        // Every thing of the place reads its placement from the store, the same numbers it reads as properties.
        foreach (var thing in place.GuidEntries.Select(e => e.Value))
        {
            ref var p = ref world.Placements.Get(thing.Entity);
            Assert.Equal(thing.Position, p.Position);
            Assert.Equal(thing.Orientation, p.Orientation);
            Assert.Equal(thing.Sector, p.Sector);
        }

        // Written through the thing, it is the store that changes; written in the store, the thing reads it.
        var rat = place.Spawn(Rat, christof)!;
        var at = rat.Position + new System.Numerics.Vector3(3f, -2f, 0.5f);
        rat.Position = at;
        rat.Orientation = new(0f, 0f, 45f);
        Assert.Equal(at, world.Placements.Get(rat.Entity).Position);
        Assert.Equal(45f, world.Placements.Get(rat.Entity).Orientation.Z);
        world.Placements.Get(rat.Entity).Sector = 7;
        Assert.Equal(7, rat.Sector);

        // Deleted: its entity goes and the thing keeps where it was, itself.
        var entity = rat.Entity;
        Assert.True(place.Remove(rat));
        Agrees(world, place);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal(at, rat.Position);
        Assert.Equal(7, rat.Sector);
        rat.Position = default;                                                       // its own now, not the store's
        sim.Step(0.05f);
        Assert.False(world.World.Alive(entity));
        Assert.Equal(world.Things, world.Placements.Count);
        Agrees(world, place);
    }

    [Fact]
    public void A_thing_s_flags_and_how_it_moves_live_in_its_entity_s_components_and_come_back_to_it_when_its_entity_goes()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);

        // Every thing of the place reads its flags and physics from the stores, the same numbers it reads as properties.
        foreach (var thing in place.GuidEntries.Select(e => e.Value))
        {
            Assert.Equal(thing.Flags, world.Stores.Flags.Get(thing.Entity).Flags);
            ref var m = ref world.Stores.Physics.Get(thing.Entity);
            Assert.Equal((thing.MoveType, thing.PhysicsFlags, thing.Velocity, thing.RotVelocity), (m.MoveType, m.PhysicsFlags, m.Velocity, m.RotVelocity));
            Assert.Equal((thing.Gravity, thing.Restitution, thing.AppliedDeltaV), (m.Gravity, m.Restitution, m.AppliedDeltaV));
            Assert.Equal((thing.LastImpactSpeed, thing.Audible), (m.LastImpactSpeed, m.Audible));
        }

        // Written through the thing, it is the store that changes; written in the store, the thing reads it.
        var rat = place.Spawn(Rat, place.Player!.Thing)!;
        rat.Flags |= WorldThing.Flag.Secret;
        rat.MoveType = WorldThing.MovePhysics;
        rat.Velocity = new System.Numerics.Vector3(1f, 2f, 3f);
        rat.Gravity = 150f;
        Assert.NotEqual(0u, world.Stores.Flags.Get(rat.Entity).Flags & WorldThing.Flag.Secret);
        Assert.Equal(WorldThing.MovePhysics, world.Stores.Physics.Get(rat.Entity).MoveType);
        Assert.Equal(new System.Numerics.Vector3(1f, 2f, 3f), world.Stores.Physics.Get(rat.Entity).Velocity);
        world.Stores.Physics.Get(rat.Entity).Restitution = 0.5f;
        Assert.Equal(0.5f, rat.Restitution);

        // Deleted: its entity goes and the thing keeps them itself.
        Assert.True(place.Remove(rat));
        Agrees(world, place);
        Assert.True(rat.Entity.IsNone);
        Assert.True(rat.Has(WorldThing.Flag.Secret));
        Assert.Equal((150f, 0.5f), (rat.Gravity, rat.Restitution));
        Assert.Equal(new System.Numerics.Vector3(1f, 2f, 3f), rat.Velocity);
        sim.Step(0.05f);
        Assert.Equal(world.Things, world.Stores.Flags.Count);
        Assert.Equal(world.Things, world.Stores.Physics.Count);
        Agrees(world, place);
    }

    [Fact]
    public void A_thing_s_body_lives_in_its_entity_s_shape_and_comes_back_to_it_when_its_entity_goes()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);

        // Every thing of the place reads its body from the store, the same numbers it reads as properties.
        foreach (var thing in place.GuidEntries.Select(e => e.Value))
        {
            ref var b = ref world.Stores.Shape.Get(thing.Entity);
            Assert.Equal((thing.Radius, thing.Height, thing.BodySizeSet, thing.Collide), (b.Radius, b.Height, b.BodySizeSet, b.Collide));
            Assert.Equal((thing.BoxMin, thing.BoxMax), (b.BoxMin, b.BoxMax));
        }

        // A script's resize, written through the thing, is the store's; the store's is the thing's.
        var rat = place.Spawn(Rat, place.Player!.Thing)!;
        rat.Radius = 31f;
        rat.BodySizeSet = true;
        Assert.Equal((31f, true), (world.Stores.Shape.Get(rat.Entity).Radius, world.Stores.Shape.Get(rat.Entity).BodySizeSet));
        world.Stores.Shape.Get(rat.Entity).Height = 44f;
        Assert.Equal(44f, rat.Height);

        // Deleted: its entity goes and the thing keeps its body itself.
        Assert.True(place.Remove(rat));
        Agrees(world, place);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal((31f, 44f, true), (rat.Radius, rat.Height, rat.BodySizeSet));
        sim.Step(0.05f);
        Assert.Equal(world.Things, world.Stores.Shape.Count);
        Agrees(world, place);
    }

    [Fact]
    public void A_thing_s_model_and_how_it_is_drawn_live_in_its_entity_s_look_and_come_back_to_it_when_its_entity_goes()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);

        // Every thing of the place reads its model and render state from the store, the same as it reads them as properties.
        foreach (var thing in place.GuidEntries.Select(e => e.Value))
        {
            ref var l = ref world.Stores.Look.Get(thing.Entity);
            Assert.Equal((thing.Model, thing.MotionSet), (world.Names.Text(l.Model), world.Names.Text(l.MotionSet)));
            Assert.Equal((thing.ModelFlags, thing.RenderFlags), (l.ModelFlags, l.RenderFlags));
        }

        // A script's model, motion set and render flag, written through the thing, are the store's; the store's are the thing's.
        var rat = place.Spawn(Rat, place.Player!.Thing)!;
        string model = rat.Model;
        rat.MotionSet = "test_motions";
        rat.RenderFlags |= 0x2u;                                                   // DON'T RENDER
        ref var look = ref world.Stores.Look.Get(rat.Entity);
        Assert.Equal(("test_motions", 0x2u), (world.Names.Text(look.MotionSet), look.RenderFlags & 0x2u));
        Assert.True(rat.ModelHidden);
        world.Stores.Look.Get(rat.Entity).ModelFlags = 0x4u;
        Assert.Equal(0x4u, rat.ModelFlags);
        Assert.Equal(world.Names.Of(model), world.Stores.Look.Get(rat.Entity).Model);   // one word, one number

        // Deleted: its entity goes and the thing keeps its look itself.
        Assert.True(place.Remove(rat));
        Agrees(world, place);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal((model, "test_motions", 0x4u), (rat.Model, rat.MotionSet, rat.ModelFlags));
        Assert.True(rat.ModelHidden);
        sim.Step(0.05f);
        Assert.Equal(world.Things, world.Stores.Look.Count);
        Agrees(world, place);
    }

    [Fact]
    public void Where_a_thing_came_from_its_kind_s_words_its_sound_and_its_regions_live_in_its_entity_and_come_back_to_it()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var sim = new Simulation(place);

        // Every thing of the place reads them from the stores, the same as it reads them as properties.
        foreach (var thing in place.GuidEntries.Select(e => e.Value))
        {
            var e = thing.Entity;
            ref var o = ref world.Stores.Origin.Get(e);
            Assert.Equal((thing.SpawnedBy, thing.MadeByEffect, thing.PropOwner, thing.ExpireAt), (o.SpawnedBy, o.MadeByEffect, o.PropOwner, o.ExpireAt));
            ref var w = ref world.Stores.Words.Get(e);
            Assert.Equal((thing.State, thing.RegionFlags, thing.ContainerHealth), (w.State, w.RegionFlags, w.ContainerHealth));
            Assert.Equal((thing.ProjectileFlags, thing.ProjectileDamageType, thing.ProjectileDamage, thing.ProjectileRange),
                         (w.ProjectileFlags, w.ProjectileDamageType, w.ProjectileDamage, w.ProjectileRange));
            ref var u = ref world.Stores.Sound.Get(e);
            Assert.Equal((thing.Foley, thing.SoundType, thing.MouthBusyUntil, thing.MouthChannel, thing.MovingSound, thing.Walking),
                         (world.Names.Text(u.Foley), u.SoundType, u.MouthBusyUntil, u.MouthChannel, u.MovingSound, u.Walking));
            Assert.Equal(thing.InRegions, world.Placements.Get(e).InRegions);
        }

        // Written through the thing, they are the store's; written in the store, the thing's.
        var rat = place.Spawn(Rat, place.Player!.Thing)!;
        rat.SpawnedBy = 77;
        rat.ExpireAt = 123_456;
        rat.State = 0x5u;
        rat.ProjectileRange = 640f;
        rat.Foley = "enemyHopper.nag";
        rat.MouthChannel = 9;
        rat.InRegions = 0x3u;
        var r = rat.Entity;
        Assert.Equal((77, 123_456), (world.Stores.Origin.Get(r).SpawnedBy, world.Stores.Origin.Get(r).ExpireAt));
        Assert.Equal((0x5u, 640f), (world.Stores.Words.Get(r).State, world.Stores.Words.Get(r).ProjectileRange));
        Assert.Equal(("enemyHopper.nag", 9), (world.Names.Text(world.Stores.Sound.Get(r).Foley), world.Stores.Sound.Get(r).MouthChannel));
        Assert.Equal(0x3u, world.Placements.Get(r).InRegions);
        world.Stores.Sound.Get(r).Walking = true;
        world.Stores.Origin.Get(r).PropOwner = 12;
        Assert.True(rat.Walking);
        Assert.Equal(12, rat.PropOwner);

        // Deleted: its entity goes and the thing keeps them itself.
        Assert.True(place.Remove(rat));
        sim.Step(0.05f);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal((77, 123_456, 12, 0x5u, 640f), (rat.SpawnedBy, rat.ExpireAt, rat.PropOwner, rat.State, rat.ProjectileRange));
        Assert.Equal(("enemyHopper.nag", 9, true, 0x3u), (rat.Foley, rat.MouthChannel, rat.Walking, rat.InRegions));
        foreach (var count in new[] { world.Stores.Origin.Count, world.Stores.Words.Count, world.Stores.Sound.Count })
            Assert.Equal(world.Things, count);
        Agrees(world, place);
    }

    [Fact]
    public void What_rides_what_lives_in_the_world_by_entity_and_a_journey_leaves_each_ride_on_the_body_it_named()
    {
        using var files = Install.Open();
        var from = Open(files);
        var guids = from.Guids;
        var world = guids.Platform;
        var rides = world.Stores.Ride;
        var leader = from.Player!.Thing;

        // Two riders on the leader: the later first on its list, a chain through the riders' own records.
        var first = from.Spawn(Rat, leader)!;
        var second = from.Spawn(Rat, leader)!;
        Assert.True(Attachments.Attach(leader, first, -1, new System.Numerics.Vector3(0, 0, 10), System.Numerics.Matrix4x4.Identity, 0x2000));
        Assert.True(Attachments.Attach(leader, second, -1, System.Numerics.Vector3.Zero, System.Numerics.Matrix4x4.Identity, 1));
        Assert.Equal([second, first], leader.Attachments.Select(a => a.Child));
        Assert.Same(leader, first.AttachedTo);
        Assert.Equal(second.Entity, rides.Get(leader.Entity).First);
        Assert.Equal((first.Entity, leader.Entity, leader.Entity), (rides.Get(second.Entity).Next, rides.Get(second.Entity).ListedBy, rides.Get(second.Entity).Parent));
        Assert.Equal((0x2000u, -1), (leader.Attachments[1].Flags, leader.Attachments[1].Bone));
        Assert.False(Attachments.Attach(from.Player.Thing, first, -1, System.Numerics.Vector3.Zero, System.Numerics.Matrix4x4.Identity, 1));
        Agrees(world, from);

        // Let go: off the list, riding nothing, and gone, as it was attached with the auto-remove flag; the other still there.
        Assert.True(Attachments.Detach(leader, second));
        Assert.Null(second.AttachedTo);
        Assert.True(second.Removed);
        Assert.Equal([first], leader.Attachments.Select(a => a.Child));
        Assert.True(rides.Get(second.Entity).ListedBy.IsNone);
        Agrees(world, from);

        // A journey: the new body takes the traveler's entity, the body left behind a new one; the rat riding the body left
        // behind still rides that body, its pointer turned to the new entity, and the new body has no riders.
        var to = Location.Load(files, "P1_OLDT", things: true, sky: false, player: null, guids: guids);
        world.Settle();
        Assert.True(from.Withdraw(leader));
        var arrived = to.Make(leader.Template, leader.Guid)!;
        Campaign.Carry(leader, arrived, to);
        Assert.Same(leader, first.AttachedTo);
        Assert.Equal([first], leader.Attachments.Select(a => a.Child));
        Assert.Empty(arrived.Attachments);
        Assert.Equal(leader.Entity, rides.Get(first.Entity).Parent);
        Assert.Equal(first.Entity, rides.Get(leader.Entity).First);
        Agrees(world, from, to);

        // The other let go and deleted: the entities go at the next step, and the list is empty.
        Assert.True(Attachments.Detach(leader, first));
        Assert.True(from.Remove(first));
        new Simulation(to).Step(0.05f);
        Assert.Empty(leader.Attachments);
        Assert.True(first.Entity.IsNone);
        Assert.Equal(world.Things, rides.Count);
        Agrees(world, from, to);
    }

    [Fact]
    public void The_scripts_holds_on_a_thing_live_in_the_world_one_entity_each_and_a_journey_leaves_them_on_the_body_held()
    {
        using var files = Install.Open();
        var from = Open(files);
        var guids = from.Guids;
        var world = guids.Platform;
        var holds = world.Stores.Holds;
        var leader = from.Player!.Thing;
        int before = holds.Count;

        // Two scripts hold him, the newest first; a script taking him again only changes its capture's id.
        leader.TakeHold(701, 1);
        leader.TakeHold(702, 2);
        leader.TakeHold(701, 3);
        Assert.Equal([new WorldThing.Capture(702, 2), new WorldThing.Capture(701, 3)], leader.Captures);
        Assert.Equal(2, leader.Captures.Count);
        Assert.Equal(before + 2, holds.Count);
        var newest = world.Stores.Lists.Get(leader.Entity).FirstHold;
        Assert.Equal((leader.Entity, 702, 2), (holds.Get(newest).Owner, holds.Get(newest).Script, holds.Get(newest).Id));
        Assert.Equal((701, 3), (holds.Get(holds.Get(newest).Next).Script, holds.Get(holds.Get(newest).Next).Id));
        Agrees(world, from);

        // One let go: its record at once, its entity at the world's next step; the world agrees meanwhile.
        Assert.Equal(1, leader.Captures.RemoveAll(c => c.Script == 702));
        Assert.Equal([new WorldThing.Capture(701, 3)], leader.Captures);
        Assert.Equal(before + 1, holds.Count);
        Agrees(world, from);

        // A thing deleted: its entity goes at the next step and its holds come back to it, the records let go.
        var rat = from.Spawn(Rat, leader)!;
        rat.TakeHold(703, 7);
        Assert.Equal(before + 2, holds.Count);
        Assert.True(from.Remove(rat));
        new Simulation(from).Step(0.05f);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal([new WorldThing.Capture(703, 7)], rat.Captures);
        Assert.Equal(before + 1, holds.Count);
        Agrees(world, from);

        // A journey: the holds stay on the body held, the one left behind, as before; the new body has none.
        var to = Location.Load(files, "P1_OLDT", things: true, sky: false, player: null, guids: guids);
        world.Settle();
        Assert.True(from.Withdraw(leader));
        var arrived = to.Make(leader.Template, leader.Guid)!;
        Campaign.Carry(leader, arrived, to);
        Assert.Equal([new WorldThing.Capture(701, 3)], leader.Captures);
        Assert.Empty(arrived.Captures);
        Assert.Equal(leader.Entity, holds.Get(world.Stores.Lists.Get(leader.Entity).FirstHold).Owner);
        Agrees(world, from, to);

        // Every hold let go (its thing deleted): none left.
        leader.Captures.Clear();
        Assert.Empty(leader.Captures);
        Assert.Equal(before, holds.Count);
        Agrees(world, from, to);
    }

    [Fact]
    public void A_thing_s_effects_live_in_the_world_one_entity_each_in_their_order_and_a_journey_takes_them_to_the_new_body()
    {
        using var files = Install.Open();
        var effects = new EffectDefinitions(files);
        var from = Location.Load(files, "P1_MON1", things: true, sky: false, player: "Christof");
        from.Awaken(new AiClasses(files), 1, effects);
        var guids = from.Guids;
        var world = guids.Platform;
        var stores = world.Stores;
        var christof = from.Player!.Thing;
        Assert.NotEmpty(christof.Effects.All);                                   // born with his own
        Agrees(world, from);
        Records(christof);

        // One applied goes at the end of his list and of the world's chain; one removed is spent until the next tick reaps it.
        int had = christof.Effects.All.Count;
        var mana = EffectRuntime.Apply(christof, "ef_increasemanaot", 0)!;
        Assert.Same(mana, christof.Effects.All[^1]);
        Assert.Equal(mana.Record, stores.Lists.Get(christof.Entity).LastEffect);
        Assert.Equal((christof.Entity, mana.Guid, mana.Value), (stores.Effects.Get(mana.Record).Owner, stores.Effects.Get(mana.Record).Guid, stores.Effects.Get(mana.Record).Value));
        Assert.Equal("ef_increasemanaot", stores.Names.Text(stores.Effects.Get(mana.Record).Definition));
        mana.Until = 12345;                                                       // written through to its record
        Assert.Equal(12345, stores.Effects.Get(mana.Record).Until);
        Agrees(world, from);
        Records(christof);
        EffectRuntime.Remove(christof, "ef_decreasefrenzy");
        new Simulation(from).Step(0.05f);
        Assert.Null(christof.Effects.Find("ef_decreasefrenzy"));
        Assert.Equal(had, christof.Effects.All.Count);
        Agrees(world, from);
        Records(christof);
        string[] Live(WorldThing who) => [.. who.Effects.All.Where(e => !e.Spent).Select(e => e.Name)];
        var carried = Live(christof);

        // A journey: the new body takes the traveler's entity and his effects, in their order; the body left behind none.
        var to = Location.Load(files, "P1_OLDT", things: true, sky: false, player: null, guids: guids);
        world.Settle();
        Assert.True(from.Withdraw(christof));
        var arrived = to.Make(christof.Template, christof.Guid)!;
        Campaign.Carry(christof, arrived, to);
        Assert.Equal(carried, Live(arrived));
        Assert.Empty(christof.Effects.All);
        Assert.Equal(12345, arrived.Effects.Find("ef_increasemanaot")!.Until);
        Agrees(world, from, to);
        Records(arrived);

        // The new body's effects back with it when its entity goes, and into the world again with the next one: here the
        // journey back's crossing (each body's effects taken back and handed over again), so the records are made anew.
        var before = arrived.Effects.All.Select(e => e.Record).ToArray();
        world.Cross(arrived, christof);
        Assert.Equal(carried, Live(arrived));
        Assert.DoesNotContain(arrived.Effects.All, e => before.Contains(e.Record));
        Agrees(world, from, to);
        Records(arrived);

        void Records(WorldThing who)
        {
            var at = stores.Lists.Get(who.Entity).FirstEffect;
            foreach (var e in who.Effects.All)
            {
                Assert.Equal(at, e.Record);
                Assert.Equal(who.Entity, stores.Effects.Get(at).Owner);
                at = stores.Effects.Get(at).Next;
            }
            Assert.True(at.IsNone);
        }
    }

    [Fact]
    public void A_thing_s_track_lives_in_its_entity_and_a_move_under_way_comes_back_to_it_when_its_entity_goes()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var tracks = world.Stores.Track;

        // Every thing reads its frame, tracker angles and move from the store, as it reads them as properties.
        foreach (var thing in place.GuidEntries.Select(e => e.Value))
        {
            ref var k = ref tracks.Get(thing.Entity);
            Assert.Equal((thing.Frame, thing.TrackerAnglesSet, thing.Moving), (k.Frame, k.TrackerSet ? k.TrackerAngles : null, k.Moving));
        }

        // A thing given two keyframes and the track's move kind (as a script's AllocateFrames and SetMoveType do), sent to the
        // second: the move is the store's, and goes on in it.
        var door = place.Spawn(Rat, place.Player!.Thing)!;
        door.Keyframes = [new Vitomir.Formats.NsdKeyframe(door.Orientation, door.Position),
                          new Vitomir.Formats.NsdKeyframe(door.Orientation, door.Position + new System.Numerics.Vector3(100f, 0f, 0f))];
        door.MoveType = WorldThing.MoveTrack;
        Assert.True(door.MoveToFrame(1, 10f));
        Assert.True(door.Moving);
        ref var track = ref tracks.Get(door.Entity);
        Assert.True(track.Moving);
        Assert.Equal((1, door.Keyframes[1].Position), (track.MoveFrame, track.ToPosition));
        var sim = new Simulation(place);
        Assert.Equal(-1, door.Advance(0.05f));                                  // a frame of the move (the scripts' host steps it in play)
        Assert.Equal(0.05f, tracks.Get(door.Entity).Elapsed);                    // its time kept in the store
        Assert.Equal(tracks.Get(door.Entity).Elapsed, door.Motion!.Elapsed);
        door.Frame = 0.5f;
        door.TrackerAngles = new System.Numerics.Vector3(0f, 0f, 30f);
        Assert.Equal((0.5f, true), (tracks.Get(door.Entity).Frame, tracks.Get(door.Entity).TrackerSet));

        // Its entity gone with the move still under way: the thing keeps the move, its time, its frame and its angles.
        var elapsed = door.Motion!.Elapsed;
        Assert.True(place.Remove(door));
        sim.Step(0.05f);
        Assert.True(door.Entity.IsNone);
        Assert.Equal((elapsed, 1, 0.5f), (door.Motion!.Elapsed, door.Motion.Frame, door.Frame));
        Assert.Equal(new System.Numerics.Vector3(0f, 0f, 30f), door.TrackerAnglesSet);
        Assert.Equal(world.Things, tracks.Count);
        Agrees(world, place);
    }

    [Fact]
    public void A_thing_s_model_state_lives_in_its_entity_and_a_shape_change_shelves_it_and_gives_it_back()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var fx = world.Stores.Fx;
        var christof = place.Player!.Thing;

        // Only a thing whose model has been asked for its state has one in the store.
        Assert.Equal(place.GuidEntries.Count(e => e.Value.Fx is not null), fx.Count);

        // Christof faded part way, a ramp on, and a shell pulsing: each number the store's.
        var model = christof.Model3D;
        model.SetAlpha(0.5f, 0f);
        model.SetAlpha(0.25f, 1000f);
        model.SetShell("fortitude", ModelFx.ShellPulse, 0f, 1f, 2f);
        ref var d = ref fx.Get(christof.Entity);
        Assert.Equal((0.5f, 0.25f, true), (d.Alpha, d.AlphaTarget, d.AlphaRamping));
        Assert.True(d.HasShell);
        Assert.Equal("fortitude", world.Names.Text(d.Shell));
        model.Tick(0.1f);
        Assert.Equal(model.Alpha, fx.Get(christof.Entity).Alpha);
        Assert.Equal(model.ShellAlpha, fx.Get(christof.Entity).ShellAlpha);
        Agrees(world, place);

        // A wolf's shape: the old model's state shelved with it, so his entity has none until a new one is asked for.
        float alpha = model.Alpha, shell = model.ShellAlpha;
        Assert.True(ShapeShift.Shift(christof, "wolf_Grey", 0));
        Assert.Null(christof.Fx);
        Assert.False(fx.Has(christof.Entity));
        Agrees(world, place);
        christof.Model3D.SetScale(2f, -1f);                                     // the wolf's own model, drawn bigger
        Assert.Equal(new System.Numerics.Vector3(2f), fx.Get(christof.Entity).Scale);
        Agrees(world, place);

        // The shape ended: the shelved state is his entity's again, as it was.
        Assert.True(ShapeShift.End(christof));
        Assert.Same(model, christof.Fx);
        Assert.Equal((alpha, shell, "fortitude"), (fx.Get(christof.Entity).Alpha, fx.Get(christof.Entity).ShellAlpha, model.Shell));
        Assert.Equal(System.Numerics.Vector3.One, model.Scale);
        Agrees(world, place);

        // A rat faded out and deleted: it keeps its numbers itself.
        var rat = place.Spawn(Rat, christof)!;
        rat.Model3D.SetAlpha(0f, 500f);
        rat.Fx!.Tick(0.1f);
        float ratAlpha = rat.Fx.Alpha;
        Assert.True(fx.Has(rat.Entity));
        var sim = new Simulation(place);
        Assert.True(place.Remove(rat));
        sim.Step(0.05f);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal((ratAlpha, true), (rat.Fx.Alpha, rat.Fx.AlphaRamping));
        Assert.Equal(place.GuidEntries.Count(e => e.Value.Fx is not null), fx.Count);
        Agrees(world, place);
    }

    [Fact]
    public void A_thing_s_description_its_finish_and_its_want_of_a_surface_live_in_its_entity()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var christof = place.Player!.Thing;

        // A rat made at run time: finished, and standing on no surface until something looks for it.
        var rat = place.Spawn(Rat, christof)!;
        Assert.True(rat.Finalized);
        Assert.True(rat.Unsurfaced);
        Assert.True(world.Stores.Origin.Get(rat.Entity).Finalized);
        Assert.True(world.Stores.Physics.Get(rat.Entity).Unsurfaced);

        // Each read and written through the store.
        rat.DescriptionId = "RAT_STRANGE";
        Assert.Equal("RAT_STRANGE", world.Names.Text(world.Stores.Look.Get(rat.Entity).Description));
        world.Stores.Look.Get(rat.Entity).Description = world.Names.Of("RAT_TAME");
        Assert.Equal("RAT_TAME", rat.DescriptionId);
        rat.Unsurfaced = false;
        Assert.False(world.Stores.Physics.Get(rat.Entity).Unsurfaced);
        Agrees(world, place);

        // Deleted, it keeps them itself.
        var sim = new Simulation(place);
        Assert.True(place.Remove(rat));
        sim.Step(0.05f);
        Assert.True(rat.Entity.IsNone);
        Assert.Equal(("RAT_TAME", true, false), (rat.DescriptionId, rat.Finalized, rat.Unsurfaced));
        Agrees(world, place);
    }
}
