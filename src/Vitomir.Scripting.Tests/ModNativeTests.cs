// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.World;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// The natives no shipped script calls and the mods do (1.2.0; Age of Redemption calls each): the world's list walked, a
/// thing's type, the size of its body, what it rides, a character held and one sent to pick something up, a projectile's own
/// fields, and a script's floating text. What is pinned is each native's answer and what it did, as 1.1's does it.
/// </summary>
[Collection("scripts")]
public class ModNativeTests(Scripts s)
{
    static float Flt(object? o) => ((java.lang.Float)o!).floatValue();

    [Fact]
    public void The_world_is_walked_newest_first_and_a_thing_removed_on_the_way_does_not_end_the_walk()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var order = m.Where.ListOrder;
        var me = s.Runtime!.NewThingRef("CodexThing", m.Christof.Guid);
        Assert.Equal(order[0].Guid, Place.Int(Place.Call(s, "CodexThing.FirstInWorld", me)));

        // Each thing's next is the one older than it, to the oldest, whose next is 0.
        var walked = new List<int>();
        for (int g = Place.Int(Place.Call(s, "CodexThing.FirstInWorld", me)); g != 0;
             g = Place.Int(Place.Call(s, "CodexThing.NextInWorld", s.Runtime.NewThingRef("CodexThing", g))))
            walked.Add(g);
        Assert.Equal(order.Select(t => t.Guid), walked);
        // And back: the oldest's previous is the one after it, the newest's is 0.
        Assert.Equal(order[^2].Guid, Place.Int(Place.Call(s, "CodexThing.PrevInWorld", s.Runtime.NewThingRef("CodexThing", order[^1].Guid))));
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexThing.PrevInWorld", s.Runtime.NewThingRef("CodexThing", order[0].Guid))));

        // A thing removed as the walk stands on it: 1.1's stays linked until the frame ends, so the walk goes on to the next.
        var third = order[2];
        Assert.Equal(third.Guid, Place.Int(Place.Call(s, "CodexThing.NextInWorld", s.Runtime.NewThingRef("CodexThing", order[1].Guid))));
        Assert.True(m.Where.Remove(third));
        Assert.Equal(order[3].Guid, Place.Int(Place.Call(s, "CodexThing.NextInWorld", s.Runtime.NewThingRef("CodexThing", third.Guid))));

        // A thing in no world (carried) has no list: 0.
        var tome = m.Where.Spawn("TomeCelerity", m.Christof)!;
        Assert.True(Place.Bln(Place.Call(s, "CodexActor.AddToActorInventory", s.Runtime.NewThingRef("CodexActor", m.Christof.Guid), tome.Guid)));
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexThing.FirstInWorld", s.Runtime.NewThingRef("CodexThing", tome.Guid))));
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexThing.NextInWorld", s.Runtime.NewThingRef("CodexThing", tome.Guid))));
    }

    [Fact]
    public void The_current_world_object_starts_the_same_walk_and_a_world_not_loaded_has_nothing()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var order = m.Where.ListOrder;
        // A pack's script makes its world object with 1.1's number for the current world (GitHub #23) and walks from its head.
        var world = s.Runtime!.NewThingRef("CodexWorld", CodexScenes.WorldCurrent);
        int head = Place.Int(Place.Call(s, "CodexWorld.GetFirstThing", world));
        Assert.Equal(order[0].Guid, head);
        var walked = new List<int>();
        for (int g = head; g != 0; g = Place.Int(Place.Call(s, "CodexThing.NextInWorld", s.Runtime.NewThingRef("CodexThing", g))))
            walked.Add(g);
        Assert.Equal(order.Select(t => t.Guid), walked);
        // A world by a number that is not a loaded one answers 0.
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexWorld.GetFirstThing", s.Runtime.NewThingRef("CodexWorld", 999))));
    }

    [Fact]
    public void A_things_type_and_body_are_read_and_its_body_resized_but_never_below_nothing()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var me = s.Runtime!.NewThingRef("CodexThing", m.Christof.Guid);
        var prop = m.Where.Things.First(t => t.Type == ThingType.Prop);
        Assert.Equal(7, Place.Int(Place.Call(s, "CodexThing.GetThingType", me)));
        Assert.Equal(2, Place.Int(Place.Call(s, "CodexThing.GetThingType", s.Runtime.NewThingRef("CodexThing", prop.Guid))));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetThingType", s.Runtime.NewThingRef("CodexThing", 999_999))));

        float radius = m.Christof.Radius, height = m.Christof.Height;
        Assert.Equal(radius, Flt(Place.Call(s, "CodexThing.GetCollideRadius", me)));
        Assert.Equal(height, Flt(Place.Call(s, "CodexThing.GetCollideHeight", me)));
        Assert.Equal(radius, Flt(Place.Call(s, "CodexThing.SetCollideRadius", me, 5f)));
        Assert.Equal(5f, m.Christof.Radius);
        Assert.Equal(height, Flt(Place.Call(s, "CodexThing.SetCollideHeight", me, 12f)));
        Assert.Equal(12f, m.Christof.Height);
        // Below nothing is refused: −1, and the body as it was. No thing: −1.
        Assert.Equal(-1f, Flt(Place.Call(s, "CodexThing.SetCollideRadius", me, -1f)));
        Assert.Equal(5f, m.Christof.Radius);
        Assert.Equal(-1f, Flt(Place.Call(s, "CodexThing.GetCollideHeight", s.Runtime.NewThingRef("CodexThing", 999_999))));
    }

    [Fact]
    public void What_a_thing_rides_is_its_parents_GUID()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var torch = m.Where.Spawn("TomeCelerity", m.Christof)!;
        var it = s.Runtime!.NewThingRef("CodexThing", torch.Guid);
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexThing.GetAttachedToThing", it)));
        Assert.True(Attachments.Attach(m.Christof, torch, -1, Vector3.Zero, Matrix4x4.Identity, 0));
        Assert.Equal(m.Christof.Guid, Place.Int(Place.Call(s, "CodexThing.GetAttachedToThing", it)));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetAttachedToThing", s.Runtime.NewThingRef("CodexThing", 999_999))));
    }

    [Fact]
    public void A_held_character_says_so_and_a_character_is_sent_to_pick_up_an_item_but_not_a_prop()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var me = m.Christof.Actor!;
        var self = s.Runtime!.NewThingRef("CodexActor", m.Christof.Guid);
        Assert.False(Place.Bln(Place.Call(s, "CodexActor.IsActorRestrained", self)));
        me.Flags2 |= Actor.Flag2.Restrained;
        Assert.True(Place.Bln(Place.Call(s, "CodexActor.IsActorRestrained", self)));
        me.Flags2 &= ~Actor.Flag2.Restrained;

        // A sword at his feet: the take order is taken (4), and it is in his hands or his pack at once.
        var sword = m.Where.Spawn("broadSword", m.Christof)!;
        me.BusyUntil = 0;
        Assert.True(Place.Bln(Place.Call(s, "CodexActor.ActorActionPickup", self, sword.Guid, 0)));
        m.Run(0.5f);
        Assert.False(sword.InWorld);
        Assert.Same(m.Christof, sword.Owner ?? sword.Holder);
        // A prop is not an item, weapon or armor.
        var prop = m.Where.Things.First(t => t.Type == ThingType.Prop);
        Assert.False(Place.Bln(Place.Call(s, "CodexActor.ActorActionPickup", self, prop.Guid, 0)));
    }

    [Fact]
    public void A_projectiles_flags_damage_type_and_owner_are_its_own_and_nothing_elses()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var shot = Projectiles.Fire(m.Where, m.Christof, "proj_fireball", m.Christof.Position + new Vector3(0, 0, 50),
                                    Projectiles.Facing(Vector3.UnitX), m.Christof.Guid)!;
        var p = s.Runtime!.NewThingRef("CodexProjectile", shot.Guid);
        Assert.Equal(m.Christof.Guid, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileOwner", p)));
        Assert.Equal(m.Christof.Guid, Place.Int(Place.Call(s, "CodexProjectile.SetProjectileOwner", p, 1234)));
        Assert.Equal(1234, shot.SpawnedBy);

        Assert.Equal((int)shot.ProjectileFlags, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileFlags", p)));
        uint flags = shot.ProjectileFlags;
        Assert.Equal((int)flags, Place.Int(Place.Call(s, "CodexProjectile.SetProjectileFlags", p, 0x4000)));
        Assert.Equal(flags | 0x4000, shot.ProjectileFlags);
        Assert.Equal((int)(flags | 0x4000), Place.Int(Place.Call(s, "CodexProjectile.ClearProjectileFlags", p, 0x4000)));
        Assert.Equal(flags & ~0x4000u, shot.ProjectileFlags);

        Assert.Equal(shot.ProjectileDamage, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileDamage", p)));
        int type = (int)shot.ProjectileDamageType;
        Assert.Equal(type, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileDamageType", p)));
        Assert.Equal(type, Place.Int(Place.Call(s, "CodexProjectile.SetProjectileDamageType", p, 3)));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexProjectile.SetProjectileDamageType", p, 10)));    // 0 to 9 only
        Assert.Equal(3u, shot.ProjectileDamageType);

        // On anything that is not a projectile: 0, and −1 for the damage type.
        var me = s.Runtime.NewThingRef("CodexProjectile", m.Christof.Guid);
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileOwner", me)));
        Assert.Equal(0, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileFlags", me)));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexProjectile.GetProjectileDamageType", me)));
    }

    [Fact]
    public void A_floating_text_is_cut_to_31_characters_and_looked_up_in_the_string_tables()
    {
        using var m = Place.Enter(s, "P1_MON1");
        var got = new List<FloatTextCall>();
        bool cleared = false;
        m.Scenes.FloatText = got.Add;
        m.Scenes.ClearFloatTexts = () => cleared = true;
        Place.Call(s, "Codex.DisplayFloatText", null, 7, "Enemies will respawn here in:", 0, 0, 10, 1000, 0, 0, 450);
        Place.Call(s, "Codex.DisplayFloatText", null, 7, "Blood Distinction: Aristocratic Ventrue", 10, 0, 10, 1000, 0, 0, 170);
        Place.Call(s, "Codex.DisplayFloatText", null, 7, "GEN_DOORLOCKED", 0, 0, 0, 1000, 0, 0, 0);
        Assert.Equal(new FloatTextCall(7, "Enemies will respawn here in:", 0, 0, 10, 1000, 0, 0, 450), got[0]);
        Assert.Equal("Blood Distinction: Aristocratic", got[1].Text);
        Assert.Equal(m.Scenes.Nls!("GEN_DOORLOCKED"), got[2].Text);
        Assert.NotEqual("GEN_DOORLOCKED", got[2].Text);
        Place.Call(s, "Codex.ClearAllFloatTexts", null, 7);
        Assert.True(cleared);
    }

    [Fact]
    public void A_things_location_number_is_its_worlds_and_minus_one_for_no_thing_or_none_in_a_world()
    {
        using var m = Place.Enter(s, "P1_MON1");
        int here = m.Scenes.Chronicle!.Current;
        Assert.True(here >= 0);
        Assert.Equal(here, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime!.NewThingRef("CodexThing", m.Christof.Guid))));
        // A GUID nothing answers to: −1 — Age of Redemption's Teutonic base asks so of the corpse it made, to make it again.
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime.NewThingRef("CodexThing", 0))));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime.NewThingRef("CodexThing", 999_999))));
        // A thing in no world (carried): −1.
        var tome = m.Where.Spawn("TomeCelerity", m.Christof)!;
        Assert.True(Place.Bln(Place.Call(s, "CodexActor.AddToActorInventory", s.Runtime.NewThingRef("CodexActor", m.Christof.Guid), tome.Guid)));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime.NewThingRef("CodexThing", tome.Guid))));
    }
}
