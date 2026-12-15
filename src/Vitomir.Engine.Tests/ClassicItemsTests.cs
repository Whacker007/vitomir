// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The Classic game's inventories said in the platform's (Vitomir's own; <see cref="ClassicItems"/>, <see cref="PlatformWorld.MirrorItems"/>):
/// a character is a container of 1.1's shape; each item it lists is placed there in the list's order (new items on the front, as 1.1
/// pushes them), at the area its slot mask names and the cell it says, its count its amount; said at the end of each step; an item
/// dropped is loose again; the story told as items are placed and taken; another module's put into a character refused by the game's
/// rules; and nothing of the game's own changes.
/// </summary>
public class ClassicItemsTests
{
    static Location Open(GameFiles files) =>
        Location.Load(files, "P1_OTDY", things: true, sky: false, scene: "OTDY_4_1", player: "Christof");

    static (WorldThing Thing, Item Item) Carried(Location place, WorldThing who, string template, int slot = Slot.Inventory)
    {
        var thing = place.Make(template)!;
        var item = thing.Item!;
        thing.Owner = who;
        who.Actor!.Inventory.Add(item);
        Stow.Place(who.Actor, item, slot);
        return (thing, item);
    }

    [Fact]
    public void A_character_s_items_are_said_in_its_container_in_1_1_s_order_at_their_areas_and_cells_and_a_drop_leaves_one_loose()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var items = world.Inventories;
        var christof = place.Player!.Thing;
        var heard = new List<string>();
        world.Story.On(Inventories.Placed, t => heard.Add($"placed {world.ThingOf(t.Subject)?.Template} {t.A} {t.B},{t.C}"));
        world.Story.On(Inventories.Taken, t => heard.Add($"taken {world.ThingOf(t.Subject)?.Template}"));
        var sim = new Simulation(place);
        foreach (var listed in christof.Actor!.Inventory.Items.ToList()) christof.Actor.Inventory.Remove(listed);   // from nothing
        sim.Step(1f / 30f);
        heard.Clear();

        var (sword, swordItem) = Carried(place, christof, "broadsword");
        var (potion, potionItem) = Carried(place, christof, "potionhealth", Slot.QuickUse);
        Assert.Null(items.Where(sword.Entity));                                              // not until the step's end
        sim.Step(1f / 30f);

        Assert.Equal(ClassicItems.ShapeName, items.ShapeOf(christof.Entity)!.Name);
        Assert.Equal([potion.Entity, sword.Entity], items.Contents(christof.Entity));         // the newest first, as 1.1's list
        var at = items.Where(sword.Entity)!.Value;
        Assert.Equal(("pack", swordItem.Cell.X, swordItem.Cell.Y), (ClassicItems.Shape.Areas[at.Area].Name, at.X, at.Y));
        Assert.Equal("quick", ClassicItems.Shape.Areas[items.Where(potion.Entity)!.Value.Area].Name);
        Assert.Equal("classic:broadsword", items.KindOf(sword.Entity));
        Assert.Equal(sword.Entity, items.At(christof.Entity, ClassicItems.AreaOf(Slot.Inventory), swordItem.Cell.X + swordItem.IconCells.Across - 1,
                                             swordItem.Cell.Y + swordItem.IconCells.Down - 1));   // its icon's cells
        Assert.Equal([$"placed potionhealth 9 {potionItem.Cell.X},{potionItem.Cell.Y}", $"placed broadsword 10 {swordItem.Cell.X},{swordItem.Cell.Y}"], heard);   // said in the list's order

        // Worn: the slot's area; the list's order kept.
        heard.Clear();
        swordItem.Location = Slot.RightWeapon;
        sim.Step(1f / 30f);
        Assert.Equal("rightWeapon", ClassicItems.Shape.Areas[items.Where(sword.Entity)!.Value.Area].Name);
        Assert.Equal([potion.Entity, sword.Entity], items.Contents(christof.Entity));
        Assert.Equal(["placed broadsword 3 0,0"], heard);
        sim.Step(1f / 30f);
        Assert.Equal(["placed broadsword 3 0,0"], heard);                                     // nothing changed, nothing said

        // Another module puts nothing into a character: the game's rules refuse it.
        var stranger = world.World.Create();
        items.MakeItem(stranger, "test:stone");
        Assert.Equal(ItemRefusal.Rules, items.Put(stranger, christof.Entity, ClassicItems.AreaOf(Slot.Inventory), 9, 3));

        // Dropped: loose again.
        heard.Clear();
        Assert.Equal(GroundResult.Dropped, Ground.Drop(place, christof, potionItem, nowMs: 0));
        sim.Step(1f / 30f);
        Assert.Null(items.Where(potion.Entity));
        Assert.Equal([sword.Entity], items.Contents(christof.Entity));
        Assert.Equal(["taken potionhealth"], heard);
        Assert.Equal(Slot.RightWeapon, swordItem.Location);                                  // the game's own, as it set it
    }

    [Fact]
    public void An_item_listed_with_no_place_1_1_names_is_said_in_the_unplaced_list_and_its_amount_is_its_count()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var christof = place.Player!.Thing;
        var sim = new Simulation(place);
        var (bolts, item) = Carried(place, christof, "potionhealth");
        item.Location = Slot.None;
        item.Amount = 7;
        sim.Step(1f / 30f);
        Assert.Equal("unplaced", ClassicItems.Shape.Areas[world.Inventories.Where(bolts.Entity)!.Value.Area].Name);
        Assert.Equal(7, world.Inventories.CountOf(bolts.Entity));
        item.Amount = 6;
        sim.Step(1f / 30f);
        Assert.Equal(6, world.Inventories.CountOf(bolts.Entity));
    }
}
