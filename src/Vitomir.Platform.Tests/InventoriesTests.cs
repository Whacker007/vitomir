// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The inventories (<see cref="Inventories"/>, <see cref="ContainerShape"/>, <see cref="IContainerRules"/>): items put in a
/// container's slots, grids and lists, every refusal and its reason, a container's one order across its areas (the back by default,
/// the front when the rules say), the rules finding a place, the story told as items are taken and placed, and items placed kept
/// in the world's save and loaded as they were, to the same digest.
/// </summary>
public sealed class InventoriesTests
{
    /// <summary>A body: a head slot, a pack of four by two, and a list of what is worn on a belt.</summary>
    static readonly ContainerShape Body = new("test:body",
        new ContainerArea("head", AreaKind.Slot), new ContainerArea("pack", AreaKind.Grid, 4, 2), new ContainerArea("belt", AreaKind.List));

    const int Head = 0, Pack = 1, Belt = 2;

    static (World World, Inventories Items, Story Story, PlaceScopes Places) Make(IContainerRules? rules = null)
    {
        var places = new PlaceScopes();
        var b = new WorldBuilder(3);
        var story = new Story(places);
        var names = new NameTable();
        b.Service(places).Service(story).Service(names);
        var items = Inventories.AddTo(b, places, story, names);
        if (rules is not null) items.Rules = rules;
        items.Shape(Body);
        return (b.Build(), items, story, places);
    }

    static EntityId Item(World world, Inventories items, string kind, int count = 1)
    {
        var e = world.Create();
        items.MakeItem(e, kind, count);
        return e;
    }

    static EntityId Container(World world, Inventories items)
    {
        var e = world.Create();
        items.MakeContainer(e, Body.Name);
        return e;
    }

    /// <summary>A sword two cells across and two down; everything else one cell.</summary>
    sealed class Swords : ContainerRules
    {
        public override Footprint Footprint(Inventories inventories, EntityId item) =>
            inventories.KindOf(item) == "test:sword" ? new Footprint(2, 2) : Core.Footprint.One;

        public bool FrontFirst;

        public override bool AtFront(Inventories inventories, EntityId item, EntityId container) => FrontFirst;

        public override bool Fits(Inventories inventories, EntityId item, EntityId container, int area, int x, int y) =>
            !(area == Head && inventories.KindOf(item) == "test:sword");                      // no sword on the head
    }

    [Fact]
    public void An_item_goes_in_a_slot_a_grid_and_a_list_and_every_refusal_says_why()
    {
        var (world, items, _, _) = Make(new Swords());
        var body = Container(world, items);
        var sword = Item(world, items, "test:sword");
        var hat = Item(world, items, "test:hat");
        var coin = Item(world, items, "test:coin", 12);
        var stone = world.Create();                                                               // no item

        Assert.Equal(ItemRefusal.NotAnItem, items.Put(stone, body, Pack));
        Assert.Equal(ItemRefusal.NotAContainer, items.Put(hat, stone, Head));
        Assert.Equal(ItemRefusal.NoArea, items.Put(hat, body, 3));
        Assert.Equal(ItemRefusal.Outside, items.Put(hat, body, Head, 1, 0));
        Assert.Equal(ItemRefusal.Rules, items.Put(sword, body, Head));
        Assert.Equal(ItemRefusal.None, items.Put(hat, body, Head));
        Assert.Equal(ItemRefusal.Occupied, items.Put(coin, body, Head));

        Assert.Equal(ItemRefusal.Outside, items.Put(sword, body, Pack, 3, 0));                     // two across from the last column
        Assert.Equal(ItemRefusal.Outside, items.Put(sword, body, Pack, 0, 1));                     // two down from the last row
        Assert.Equal(ItemRefusal.None, items.Put(sword, body, Pack, 1, 0));
        Assert.Equal(ItemRefusal.Occupied, items.Put(coin, body, Pack, 2, 1));                     // under the sword
        Assert.Equal(ItemRefusal.None, items.Put(coin, body, Pack, 3, 1));
        Assert.Equal(sword, items.At(body, Pack, 2, 1));
        Assert.Equal(EntityId.None, items.At(body, Pack, 0, 0));
        Assert.Equal(ItemRefusal.None, items.Put(sword, body, Pack, 0, 0));                        // moved over its own cells
        Assert.Equal(ItemRefusal.None, items.Put(coin, body, Belt));
        Assert.Equal(ItemRefusal.Outside, items.Put(hat, body, Belt, 2, 0));

        Assert.Equal(12, items.CountOf(coin));
        Assert.Equal("test:coin", items.KindOf(coin));
        Assert.Equal(new ItemPlace { Container = body, Area = Belt, Order = 2 }, items.Where(coin));
        Assert.Equal([hat, sword, coin], items.Contents(body));                                    // the order they joined in
        Assert.Equal([coin], items.In(body, Belt));
        Assert.True(items.Take(hat));
        Assert.False(items.Take(hat));
        Assert.Null(items.Where(hat));
        Assert.Equal([sword, coin], items.Contents(body));
    }

    [Fact]
    public void A_container_is_never_put_in_itself_or_in_what_it_holds()
    {
        var (world, items, _, _) = Make();
        var satchel = Container(world, items);
        items.MakeItem(satchel, "test:satchel");                                                    // a container that is an item
        var purse = Container(world, items);
        items.MakeItem(purse, "test:purse");
        Assert.Equal(ItemRefusal.IntoItself, items.Put(satchel, satchel, Belt));
        Assert.Equal(ItemRefusal.None, items.Put(purse, satchel, Belt));
        Assert.Equal(ItemRefusal.IntoItself, items.Put(satchel, purse, Belt));
        Assert.Equal(ItemRefusal.IntoItself, items.Put(satchel, purse));
    }

    [Fact]
    public void A_new_item_joins_the_back_of_the_order_or_the_front_as_the_rules_say_and_one_moved_inside_keeps_its_place()
    {
        var rules = new Swords();
        var (world, items, _, _) = Make(rules);
        var body = Container(world, items);
        var a = Item(world, items, "test:a");
        var b = Item(world, items, "test:b");
        var c = Item(world, items, "test:c");
        items.Put(a, body, Belt);
        items.Put(b, body, Belt);
        rules.FrontFirst = true;                                                                    // 1.1's way: pushed on the front
        items.Put(c, body, Belt);
        Assert.Equal([c, a, b], items.Contents(body));
        items.Put(a, body, Pack, 2, 1);                                                             // moved inside: same place in the order
        Assert.Equal([c, a, b], items.Contents(body));
        var other = Container(world, items);
        items.Put(a, other, Belt);                                                                  // out, and into another
        Assert.Equal([c, b], items.Contents(body));
        items.Put(a, body, Belt);                                                                   // back in: new to it, so the front
        Assert.Equal([a, c, b], items.Contents(body));
    }

    [Fact]
    public void With_no_place_named_the_rules_find_the_first_free_one_and_a_full_container_refuses()
    {
        var (world, items, _, _) = Make(new Swords());
        var body = Container(world, items);
        var hat = Item(world, items, "test:hat");
        Assert.Equal(ItemRefusal.None, items.Put(hat, body));
        Assert.Equal(Head, items.Where(hat)!.Value.Area);                                           // the empty slot first
        var swords = Enumerable.Range(0, 2).Select(_ => Item(world, items, "test:sword")).ToList();
        foreach (var s in swords) Assert.Equal(ItemRefusal.None, items.Put(s, body));
        Assert.Equal((Pack, 0, 0), (items.Where(swords[0])!.Value.Area, items.Where(swords[0])!.Value.X, items.Where(swords[0])!.Value.Y));
        Assert.Equal((Pack, 2, 0), (items.Where(swords[1])!.Value.Area, items.Where(swords[1])!.Value.X, items.Where(swords[1])!.Value.Y));
        var third = Item(world, items, "test:sword");
        Assert.Equal(ItemRefusal.None, items.Put(third, body));                                     // the pack is full: the belt
        Assert.Equal(Belt, items.Where(third)!.Value.Area);

        var shape = new ContainerShape("test:pouch", new ContainerArea("inside", AreaKind.Grid, 1, 1));
        items.Shape(shape);
        var pouch = world.Create();
        items.MakeContainer(pouch, "test:pouch");
        Assert.Equal(ItemRefusal.Full, items.Put(Item(world, items, "test:sword"), pouch));
        Assert.Equal(ItemRefusal.None, items.Put(Item(world, items, "test:ring"), pouch));
        Assert.Equal(ItemRefusal.Full, items.Put(Item(world, items, "test:ring"), pouch));
    }

    [Fact]
    public void The_story_is_told_as_an_item_is_taken_and_placed_and_a_move_tells_both()
    {
        var (world, items, story, places) = Make();
        var heard = new List<string>();
        story.On(Inventories.Placed, t => heard.Add($"placed {t.Subject} in {t.Other} {t.A} {t.B},{t.C}"));
        story.On(Inventories.Taken, t => heard.Add($"taken {t.Subject} from {t.Other} {t.A}"));
        var body = Container(world, items);
        var chest = Container(world, items);
        var cup = Item(world, items, "test:cup");
        using (places.Enter(places.Place("cellar")))
        {
            items.Put(cup, body, Pack, 1, 1);
            items.Put(cup, body, Pack, 2, 1);
            items.Put(cup, chest, Belt);
            items.Take(cup);
        }
        Assert.Equal([$"placed {cup} in {body} 1 1,1", $"placed {cup} in {body} 1 2,1", $"taken {cup} from {body} 1",
                      $"placed {cup} in {chest} 2 0,0", $"taken {cup} from {chest} 2"], heard);
    }

    [Fact]
    public void A_game_with_rules_of_its_own_places_items_as_it_has_them_unchecked_and_the_story_hears_only_a_change_of_place()
    {
        var (world, items, story, _) = Make(new Swords());
        var heard = new List<string>();
        story.On(Inventories.Placed, t => heard.Add($"placed {t.Subject} {t.A} {t.B},{t.C}"));
        story.On(Inventories.Taken, t => heard.Add($"taken {t.Subject}"));
        var body = Container(world, items);
        var other = Container(world, items);
        var a = Item(world, items, "test:sword");
        var b = Item(world, items, "test:sword");
        items.Place(a, body, Pack, 0, 0, order: 5);
        items.Place(b, body, Pack, 1, 1, order: 2);                                               // over the first's cells: as said
        Assert.Equal([b, a], items.Contents(body));                                               // by the order given
        items.Place(a, body, Pack, 0, 0, order: 1);                                               // only the order: nothing told
        Assert.Equal([a, b], items.Contents(body));
        items.Place(a, other, Head, 3, 3, order: 0);                                              // a slot's cell, as said
        Assert.Equal(new ItemPlace { Container = other, Area = Head, X = 3, Y = 3, Order = 0 }, items.Where(a));
        Assert.Equal([$"placed {a} 1 0,0", $"placed {b} 1 1,1", $"taken {a}", $"placed {a} 0 3,3"], heard);
        Assert.Throws<InvalidOperationException>(() => items.Place(world.Create(), body, Pack, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => items.Place(a, body, 7, 0, 0, 0));
    }

    [Fact]
    public void A_shape_is_refused_with_no_area_a_name_twice_or_a_grid_of_no_cells()
    {
        Assert.Throws<ArgumentException>(() => new ContainerShape("test:none"));
        Assert.Throws<ArgumentException>(() => new ContainerShape("test:twice", new ContainerArea("a", AreaKind.List), new ContainerArea("a", AreaKind.Slot)));
        Assert.Throws<ArgumentException>(() => new ContainerShape("test:flat", new ContainerArea("g", AreaKind.Grid, 0, 3)));
        var (world, items, _, _) = Make();
        Assert.Throws<InvalidOperationException>(() => items.MakeContainer(world.Create(), "test:unknown"));
        Assert.Throws<ArgumentOutOfRangeException>(() => items.MakeItem(world.Create(), "test:nothing", 0));
    }

    [Fact]
    public void Items_placed_are_digested_and_kept_in_the_world_s_save_and_loaded_as_they_were()
    {
        var (world, items, _, _) = Make(new Swords());
        world.Step();
        ulong empty = world.Digest();
        var body = Container(world, items);
        var sword = Item(world, items, "test:sword");
        var arrows = Item(world, items, "test:arrow", 20);
        items.Put(sword, body, Pack, 2, 0);
        items.Put(arrows, body, Belt);
        world.Step();
        ulong full = world.Digest();
        Assert.NotEqual(empty, full);
        items.SetCount(arrows, 19);
        world.Step();
        Assert.NotEqual(full, world.Digest());                                                     // a count is part of it
        ulong now = world.Digest();
        string saved = new WorldSection(world).Save();

        var (fresh, freshItems, _, _) = Make(new Swords());
        new WorldSection(fresh).Load(saved, 1);
        Assert.Equal(now, fresh.Digest());
        Assert.Equal([sword, arrows], freshItems.Contents(body));
        Assert.Equal(19, freshItems.CountOf(arrows));
        Assert.Equal("test:sword", freshItems.KindOf(sword));
        Assert.Equal(sword, freshItems.At(body, Pack, 3, 1));
    }
}
