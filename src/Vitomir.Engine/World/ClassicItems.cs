// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's inventories said in the platform's (Vitomir's own).
using Vitomir.Engine.Rpg;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// The Classic game's inventories said in the platform's (Vitomir's own; <see cref="Inventories"/>): every character a container of
/// 1.1's shape (<see cref="Shape"/>: the nine worn slots, the quick strip, the pack and the haven's vault, and a list for an item
/// listed with no place 1.1 names), each item it lists in that container, in 1.1's one order (the list the scripts walk, new items on
/// its front), at the area its slot mask names and the cell it says. The state stays the game's own (each character's
/// <see cref="Rpg.Inventory"/>, each item's <see cref="Item.Location"/> and <see cref="Item.Cell"/>), where 1.1's rules read and write
/// it; the model says what it comes to, at the end of every step of the place (<see cref="PlatformWorld.MirrorItems"/>), so the other
/// modules and services see the game's items as they are. Another module reads them there and does not change them: the game's
/// rules refuse every put into one of its containers (<see cref="Rules"/>). An item on the cursor is held, not listed, so loose.
/// </summary>
public static class ClassicItems
{
    /// <summary>The shape every character is: its areas in <see cref="Areas"/>' order.</summary>
    public const string ShapeName = "classic:character";

    /// <summary>The slot mask of each area (<see cref="Slot"/>), in the shape's order; the last, 0, is the list of items 1.1 names no place for.</summary>
    public static readonly int[] Areas =
    [
        Slot.Head, Slot.Neck, Slot.Body, Slot.RightWeapon, Slot.LeftWeapon, Slot.RightArm, Slot.LeftArm, Slot.RightHand, Slot.LeftHand,
        Slot.QuickUse, Slot.Inventory, Slot.Vault, Slot.None,
    ];

    /// <summary>1.1's character: the nine worn slots (the paperdoll), the quick strip, the pack, the haven's vault, and the unplaced.</summary>
    public static readonly ContainerShape Shape = new(ShapeName,
        new ContainerArea("head", AreaKind.Slot), new ContainerArea("neck", AreaKind.Slot), new ContainerArea("body", AreaKind.Slot),
        new ContainerArea("rightWeapon", AreaKind.Slot), new ContainerArea("leftWeapon", AreaKind.Slot),
        new ContainerArea("rightArm", AreaKind.Slot), new ContainerArea("leftArm", AreaKind.Slot),
        new ContainerArea("rightHand", AreaKind.Slot), new ContainerArea("leftHand", AreaKind.Slot),
        new ContainerArea("quick", AreaKind.Grid, Slot.Size(Slot.QuickUse).Width, Slot.Size(Slot.QuickUse).Height),
        new ContainerArea("pack", AreaKind.Grid, Slot.Size(Slot.Inventory).Width, Slot.Size(Slot.Inventory).Height),
        new ContainerArea("vault", AreaKind.Grid, Slot.Size(Slot.Vault).Width, Slot.Size(Slot.Vault).Height),
        new ContainerArea("unplaced", AreaKind.List));

    /// <summary>The area a slot mask names: its index in <see cref="Areas"/>, the unplaced list for any other value.</summary>
    public static int AreaOf(int location)
    {
        for (int i = 0; i < Areas.Length - 1; i++)
            if (Areas[i] == location) return i;
        return Areas.Length - 1;
    }

    /// <summary>The word an item's kind is said as: <c>classic:</c> and its template's name.</summary>
    public static string KindOf(Item item) => "classic:" + (item.Name.Length > 0 ? item.Name : "item");

    /// <summary>
    /// The game's rules as the model's (<see cref="IContainerRules"/>): an item covers its icon's cells (<see cref="Item.IconCells"/>);
    /// nothing is put into a character by another module (the game's inventories are its own rules', said here, not changed here); a
    /// new item joins the front of the order, as 1.1 pushes it.
    /// </summary>
    public sealed class Rules(PlatformWorld world) : ContainerRules
    {
        /// <inheritdoc/>
        public override Footprint Footprint(Inventories inventories, EntityId item) =>
            world.ThingOf(item)?.Item is { } it ? new Footprint(it.IconCells.Across, it.IconCells.Down) : Platform.Core.Footprint.One;

        /// <inheritdoc/>
        public override bool Fits(Inventories inventories, EntityId item, EntityId container, int area, int x, int y) =>
            inventories.ShapeOf(container) is not { Name: ShapeName };

        /// <inheritdoc/>
        public override bool AtFront(Inventories inventories, EntityId item, EntityId container) => true;
    }

    /// <summary>What was said of a character last: its container and each item it listed, with its place.</summary>
    internal sealed class Said
    {
        public EntityId Container = EntityId.None;
        public readonly List<(Item Item, EntityId Entity, int Location, (int X, int Y) Cell, int Count)> Items = [];
    }
}
