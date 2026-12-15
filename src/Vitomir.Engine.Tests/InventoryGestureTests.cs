// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Reflection;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Formats;

namespace Vitomir.Engine.Tests;

/// <summary>
/// Random gestures on a pack, and the pack after each (GitHub #16, where items lay over each other and went
/// missing). Two characters, Christof steered and Wilhem beside him; a fixed run of random gestures through the game's
/// own paths: a pick-up's cascade (steered or not), a click on a cell of any of the pane's grids (lift, drop, swap,
/// wear), the repack, the quick equip from the pack and the quick unequip into it, the cursor's item put away, and the
/// portrait's hand-over to Wilhem. After every one: no two items in a pack share a cell, none lies off its grid, none is
/// listed in no container, and no item is in both characters' lists or in one's list and the other's hand. What this
/// found is fixed, each with its own test besides (<see cref="StowTests"/>, <see cref="EquipmentTests"/>): a refused
/// hand-over left the item in the companion's list; an equip with nowhere for what it took off left that at the pack's
/// (0, 0); and, about once in three thousand runs, 1.1's own repack left an item in no container (the repair
/// <c>repackkeeps</c>).
/// </summary>
public class InventoryGestureTests
{
    static readonly (ItemType Type, int Size, string Name)[] Kinds =
    [
        (ItemType.Weapon, 5, "sword"), (ItemType.Weapon, 2, "spear"), (ItemType.Weapon, 1, "dagger"), (ItemType.Weapon, 4, "smg"),
        (ItemType.Weapon, 7, "launcher"), (ItemType.Rings, 0, "ring"), (ItemType.Armor, 5, "armor"), (ItemType.Shield, 4, "shield"),
        (ItemType.Headgear, 4, "helm"), (ItemType.Handwear, 1, "bracer"), (ItemType.General, 0, "potion"), (ItemType.General, 0, "gem"),
        (ItemType.Neckwear, 0, "amulet"), (ItemType.Ammo, 2, "arrows"),
    ];

    [Fact]
    public void Random_gestures_leave_every_item_in_one_place_of_one_pack()
    {
        string nui = (string)typeof(InventoryHandsTests).GetField("Nui", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        using var files = Install.Open();
        var effects = new EffectDefinitions(files);
        for (int seed = 0; seed < 200; seed++)
        {
            var rng = new Random(seed);
            var (thing, me) = Who("Christof", 1);
            var (wilThing, wil) = Who("Wilhem", 2);
            var pane = new InventoryPane(NuiPane.Parse(nui, "inventoryPane.nui")) { Subject = me };
            var hands = new InventoryHands(pane, thing, effects) { Rules = new Qol() };
            var grids = pane.Grids().ToList();
            var log = new List<string>();
            int made = 0;
            for (int step = 0; step < 300; step++)
            {
                string? did = null;
                switch (rng.Next(10))
                {
                    case 0:
                    case 1:
                    {
                        var k = Kinds[rng.Next(Kinds.Length)];
                        var item = new Item { Name = $"{k.Name}{made++}", Type = k.Type, IconSize = k.Size, Flags = ItemFlags.Identified };
                        bool steering = rng.Next(2) == 0;
                        if (steering && me.Held is not null) break;
                        var r = Stow.Put(thing, item, steering);
                        did = $"pick up {item.Name}{item.IconCells}, steering {steering}: {r}";
                        break;
                    }
                    case 2:
                    case 3:
                    {
                        var g = grids[rng.Next(grids.Count)];
                        int cx = rng.Next(Math.Max(1, g.Across)), cy = rng.Next(Math.Max(1, g.Down));
                        did = $"click {g.Element} {cx},{cy}: {hands.ClickIn(g, cx, cy).Say}";
                        break;
                    }
                    case 4:
                        Stow.Repack(me);
                        did = "repack";
                        break;
                    case 5:
                    {
                        var pack = me.Inventory.Items.Where(i => i.Location == Slot.Inventory && i.Slots != Slot.None).ToList();
                        if (pack.Count == 0) break;
                        var it = pack[rng.Next(pack.Count)];
                        did = $"quick equip {it.Name}: {Equipment.Equip(thing, it, Slot.None, effects, 0)}";
                        break;
                    }
                    case 6:
                    {
                        var worn = me.Inventory.Items.Where(i => (i.Location & Slot.Worn) != 0).ToList();
                        if (worn.Count == 0) break;
                        var it = worn[rng.Next(worn.Count)];
                        if (Stow.FreeCell(me, it, Slot.Inventory) is null) break;      // the quick unequip asks for room first
                        Equipment.Unequip(thing, it, effects);
                        Stow.Place(me, it, Slot.Inventory);
                        did = $"quick unequip {it.Name}";
                        break;
                    }
                    case 7:
                    {
                        if (me.Held is not { } held) break;                            // the cursor's item put away (a cast's)
                        Ground.ClearHand(thing);
                        var r = Stow.Put(thing, held, steering: false);
                        if (r == StowResult.Refused) Ground.Hand(thing, held);
                        did = $"put away {held.Name}: {r}";
                        break;
                    }
                    default:
                    {
                        if (me.Held is not { } held) break;                            // the portrait's hand-over (StatusBar)
                        Ground.ClearHand(thing);
                        var r = Stow.Put(wilThing, held, steering: false);
                        if (r == StowResult.Refused) Ground.Hand(thing, held);
                        did = $"hand {held.Name} to Wilhem: {r}";
                        break;
                    }
                }
                if (did is null) continue;
                log.Add(did);
                string? wrong = Wrong(me) ?? Wrong(wil) ?? Shared(me, wil) ?? Shared(wil, me);
                Assert.True(wrong is null, $"seed {seed}, step {step}: {wrong}, after:\n  {string.Join("\n  ", log.TakeLast(6))}");
            }
        }
    }

    static (WorldThing, Actor) Who(string name, int guid)
    {
        var actor = new Actor { Type = ActorType.Human, Name = name };
        actor.Health = actor.MaxHealth = 100;
        return (new WorldThing { Index = guid - 1, Guid = guid, Scene = new NsdThing(), Template = name.ToLowerInvariant(), Type = ThingType.Player, Actor = actor }, actor);
    }

    static string? Wrong(Actor actor)
    {
        foreach (var grid in new[] { Slot.Inventory, Slot.QuickUse })
        {
            var (width, height) = Slot.Size(grid);
            var lying = actor.Inventory.Items.Where(i => i.Location == grid && !i.Destroyed).ToList();
            for (int a = 0; a < lying.Count; a++)
            {
                var (p, (pa, pd)) = (lying[a], lying[a].IconCells);
                if (p.Cell.X < 0 || p.Cell.Y < 0 || p.Cell.X + pa > width || p.Cell.Y + pd > height) return $"{actor.Name}'s {p.Name} off its grid at {p.Cell}";
                for (int b = a + 1; b < lying.Count; b++)
                {
                    var (q, (qa, qd)) = (lying[b], lying[b].IconCells);
                    if (p.Cell.X < q.Cell.X + qa && q.Cell.X < p.Cell.X + pa && p.Cell.Y < q.Cell.Y + qd && q.Cell.Y < p.Cell.Y + pd)
                        return $"{actor.Name}'s {p.Name}{p.IconCells} at {p.Cell} over {q.Name}{q.IconCells} at {q.Cell}";
                }
            }
        }
        return actor.Inventory.Items.FirstOrDefault(i => i.Location == Slot.None && !i.Destroyed) is { } lost
            ? $"{actor.Name}'s {lost.Name} listed in no container" : null;
    }

    static string? Shared(Actor one, Actor other)
    {
        foreach (var item in one.Inventory.Items)
            if (other.Inventory.Items.Contains(item) || ReferenceEquals(other.Held, item)) return $"{item.Name} with both {one.Name} and {other.Name}";
        return null;
    }
}
