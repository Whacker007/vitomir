// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>How an area of a container holds its items (<see cref="ContainerArea"/>).</summary>
public enum AreaKind
{
    /// <summary>A single item (a paperdoll's head, a belt's buckle) in its one place, whatever its footprint.</summary>
    Slot,

    /// <summary>Cells across and down (a pack of ten by four): an item covers its footprint from a corner cell, overlapping no other item.</summary>
    Grid,

    /// <summary>Any number, in the container's order (a list of what is carried, a shop's shelf).</summary>
    List,
}

/// <summary>One area of a container's shape: its name (unique in the shape), how it holds its items and, for a grid, its size in cells.</summary>
/// <param name="Name">Its name, unique in the shape.</param>
/// <param name="Kind">How it holds its items.</param>
/// <param name="Width">For a grid, its cells across (1 otherwise).</param>
/// <param name="Height">For a grid, its cells down (1 otherwise).</param>
public sealed record ContainerArea(string Name, AreaKind Kind, int Width = 1, int Height = 1);

/// <summary>
/// A container's shape: its areas, in order, under a name in the module's namespace (<c>tactical:pack</c>, <c>classic:character</c>).
/// A module registers its shapes with the inventories (<see cref="Inventories.Shape(ContainerShape)"/>), and a container names its
/// shape (<see cref="ContainerSpec"/>), so a save stores the name while the shape itself stays in the module's code.
/// </summary>
public sealed class ContainerShape
{
    readonly ContainerArea[] areas;

    /// <summary>Creates a shape from <paramref name="areas"/>; throws when there are no areas, a name is used twice, or a grid has no cells.</summary>
    public ContainerShape(string name, params ContainerArea[] areas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (areas.Length == 0) throw new ArgumentException($"the container shape \"{name}\" has no area", nameof(areas));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in areas)
        {
            if (!seen.Add(a.Name)) throw new ArgumentException($"the container shape \"{name}\" names the area \"{a.Name}\" twice", nameof(areas));
            if (a.Kind == AreaKind.Grid && (a.Width < 1 || a.Height < 1))
                throw new ArgumentException($"the grid \"{a.Name}\" of \"{name}\" has no cells ({a.Width} x {a.Height})", nameof(areas));
        }
        Name = name;
        this.areas = areas;
    }

    /// <summary>Its name, in its module's namespace.</summary>
    public string Name { get; }

    /// <summary>Its areas, in order; an item's place refers to one by its index here.</summary>
    public IReadOnlyList<ContainerArea> Areas => areas;

    /// <summary>Returns the index of the area named <paramref name="area"/>, or −1.</summary>
    public int Area(string area)
    {
        for (int i = 0; i < areas.Length; i++)
            if (string.Equals(areas[i].Name, area, StringComparison.Ordinal)) return i;
        return -1;
    }
}

/// <summary>An item: a world entity of some kind (a word from the world's names: the module's template), and how many of it there are.</summary>
[Preview]
public struct ItemStack
{
    /// <summary>Its kind, a word of the world's <see cref="NameTable"/>.</summary>
    public NameId Kind;

    /// <summary>How many there are (a stack of arrows); 1 for a single item.</summary>
    public int Count;
}

/// <summary>A container: a world entity whose shape is registered with the inventories under the word in <see cref="Shape"/>.</summary>
[Preview]
public struct ContainerSpec
{
    /// <summary>Its shape's name, a word of the world's <see cref="NameTable"/>.</summary>
    public NameId Shape;
}

/// <summary>
/// Where an item is: in a container, in one of its areas (by index in the shape), at a cell (the grid column and row of the
/// footprint's corner; 0, 0 in a slot or a list), and its position in the container's single order (lower first). An item without
/// this component is loose: in the world, or nowhere.
/// </summary>
public struct ItemPlace
{
    /// <summary>The container.</summary>
    public EntityId Container;

    /// <summary>The area's index in the container's shape.</summary>
    public int Area;

    /// <summary>The cell: a grid's column and row of the footprint's corner; 0 in a slot or a list.</summary>
    public int X, Y;

    /// <summary>Its position in the container's order, lower first, across all the container's areas as one list.</summary>
    public long Order;
}

/// <summary>How many cells an item covers in a grid, across and down.</summary>
/// <param name="Across">Cells across.</param>
/// <param name="Down">Cells down.</param>
public readonly record struct Footprint(int Across, int Down)
{
    /// <summary>One cell.</summary>
    public static Footprint One => new(1, 1);
}

/// <summary>Why a put was refused (<see cref="Inventories.Put(EntityId, EntityId, int, int, int)"/>); <see cref="None"/> when it succeeded.</summary>
public enum ItemRefusal
{
    /// <summary>It succeeded.</summary>
    None,

    /// <summary>The thing being put isn't an item (it has no <see cref="ItemStack"/>).</summary>
    NotAnItem,

    /// <summary>The destination isn't a container, or its shape isn't registered.</summary>
    NotAContainer,

    /// <summary>The container's shape has no such area.</summary>
    NoArea,

    /// <summary>The cell is outside the grid, or the footprint extends past its edge.</summary>
    Outside,

    /// <summary>Another item is in the way: the one in the slot, or one under the footprint.</summary>
    Occupied,

    /// <summary>It would go into itself, or into something it holds.</summary>
    IntoItself,

    /// <summary>The module's rules refused it (<see cref="IContainerRules.Fits"/>).</summary>
    Rules,

    /// <summary>No place was given and none was found (<see cref="IContainerRules.Find"/>): the container has no room for it.</summary>
    Full,
}

/// <summary>
/// A module's container rules (<see cref="Inventories.Rules"/>): what an item covers in a grid, whether it may go where it was put,
/// where it goes when no place is given, and where it joins a container's order. The platform first checks what is the same for
/// every game (the area exists, the cells are inside the grid and free, no container goes inside itself); these rules are asked
/// after that. <see cref="ContainerRules"/> is the default, and each part of it can be overridden.
/// </summary>
public interface IContainerRules
{
    /// <summary>Returns what <paramref name="item"/> covers in a grid.</summary>
    Footprint Footprint(Inventories inventories, EntityId item);

    /// <summary>Returns whether <paramref name="item"/> may go at (<paramref name="area"/>, <paramref name="x"/>, <paramref name="y"/>) of <paramref name="container"/>, once the platform's own checks have passed.</summary>
    bool Fits(Inventories inventories, EntityId item, EntityId container, int area, int x, int y);

    /// <summary>Finds where <paramref name="item"/> goes in <paramref name="container"/> when no place is given; returns false when there is nowhere.</summary>
    bool Find(Inventories inventories, EntityId item, EntityId container, out int area, out int x, out int y);

    /// <summary>Returns whether an item new to <paramref name="container"/> joins the front of its order (true) or the back.</summary>
    bool AtFront(Inventories inventories, EntityId item, EntityId container);
}

/// <summary>
/// The default container rules: every item covers one cell; anything goes anywhere the platform's checks allow; with no place given,
/// an item goes in the first place that will take it, area by area in the shape's order (an empty slot, a grid's first free cell
/// reading across then down, a list); a new item joins the back of the order. A module overrides what it needs.
/// </summary>
public class ContainerRules : IContainerRules
{
    /// <inheritdoc/>
    public virtual Footprint Footprint(Inventories inventories, EntityId item) => Core.Footprint.One;

    /// <inheritdoc/>
    public virtual bool Fits(Inventories inventories, EntityId item, EntityId container, int area, int x, int y) => true;

    /// <inheritdoc/>
    public virtual bool Find(Inventories inventories, EntityId item, EntityId container, out int area, out int x, out int y)
    {
        var shape = inventories.ShapeOf(container);
        for (area = 0; shape is not null && area < shape.Areas.Count; area++)
        {
            var a = shape.Areas[area];
            if (a.Kind == AreaKind.Grid)
            {
                for (y = 0; y < a.Height; y++)
                    for (x = 0; x < a.Width; x++)
                        if (inventories.Check(item, container, area, x, y) == ItemRefusal.None) return true;
            }
            else if (inventories.Check(item, container, area, 0, 0) == ItemRefusal.None)
            {
                x = y = 0;
                return true;
            }
        }
        area = x = y = 0;
        return false;
    }

    /// <inheritdoc/>
    public virtual bool AtFront(Inventories inventories, EntityId item, EntityId container) => false;
}

/// <summary>
/// The platform's inventories: items placed in containers. An item is an entity with an <see cref="ItemStack"/>; a container is an
/// entity with a <see cref="ContainerSpec"/> naming a shape the module registered (<see cref="Shape(ContainerShape)"/>), with its
/// areas (slots, grids, lists) and one order across all of them. Where each item is (<see cref="ItemPlace"/>) is a world component,
/// so it is digested and saved with the rest of the world, by entity.
/// <para>A module puts an item somewhere (<see cref="Put(EntityId, EntityId, int, int, int)"/>) or lets the rules find it a place
/// (<see cref="Put(EntityId, EntityId)"/>), takes it out (<see cref="Take"/>), and asks what a container holds, in order
/// (<see cref="Contents"/>, <see cref="In"/>, <see cref="At"/>). A put can be refused with a reason (<see cref="ItemRefusal"/>):
/// first by the platform's own checks (it is an item, the container has that area, the cells are inside the grid and free, no
/// container goes inside itself), then by the module's rules (<see cref="Rules"/>). An item moved within its container keeps its
/// position in the order; an item new to the container joins the front or the back, as the rules say.</para>
/// <para><b>The story is told immediately</b>, in the current place (<see cref="Story.Raise"/>): <see cref="Taken"/> when an item
/// leaves a container (subject: the item; other: the container; a: the area) and <see cref="Placed"/> when it is put (subject: the
/// item; other: the container; a: the area; b and c: the cell). A move from one place to another raises both, taking first.</para>
/// <para><see cref="AddTo"/> registers it with its components. Presentation is up to the module: screens over a container, as a
/// grid or a list (from the interface).</para>
/// </summary>
public sealed class Inventories
{
    /// <summary>The kind raised when an item is put in a container.</summary>
    public const string Placed = "platform:item.placed";

    /// <summary>The kind raised when an item leaves a container.</summary>
    public const string Taken = "platform:item.taken";

    readonly World world;
    readonly PlaceScopes places;
    readonly Story story;
    readonly NameTable names;
    readonly Dictionary<string, ContainerShape> shapes = new(StringComparer.Ordinal);

    Inventories(World world, PlaceScopes places, Story story, NameTable names)
    {
        this.world = world;
        this.places = places;
        this.story = story;
        this.names = names;
    }

    /// <summary>
    /// Registers the inventories and their components (<see cref="ItemStack"/>, <see cref="ContainerSpec"/>, <see cref="ItemPlace"/>)
    /// with the world of <paramref name="builder"/>, alongside its places, story and names, which the inventories need.
    /// </summary>
    public static Inventories AddTo(WorldBuilder builder, PlaceScopes places, Story story, NameTable names)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var made = new Inventories(builder.Peek, places, story, names);
        builder.Component<ItemStack>().Component<ContainerSpec>().Component<ItemPlace>().Service(made);
        return made;
    }

    /// <summary>The module's rules (<see cref="ContainerRules"/> until it sets its own).</summary>
    public IContainerRules Rules { get; set; } = new ContainerRules();

    /// <summary>Registers <paramref name="shape"/> under its name, replacing any earlier one.</summary>
    public ContainerShape Shape(ContainerShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        shapes[shape.Name] = shape;
        return shape;
    }

    /// <summary>Returns the shape registered as <paramref name="name"/>, or null.</summary>
    public ContainerShape? Shape(string name) => shapes.GetValueOrDefault(name);

    /// <summary>Returns the shape of <paramref name="container"/>, or null when it isn't a container or its shape isn't registered.</summary>
    public ContainerShape? ShapeOf(EntityId container) =>
        world.Alive(container) && world.TryStore<ContainerSpec>(out var specs) && specs.Has(container)
            ? shapes.GetValueOrDefault(names.Text(specs.Get(container).Shape))
            : null;

    /// <summary>Makes <paramref name="entity"/> an item of <paramref name="kind"/> with a count of <paramref name="count"/>; it is loose until put somewhere.</summary>
    public void MakeItem(EntityId entity, string kind, int count = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "an item is at least one");
        world.Set(entity, new ItemStack { Kind = names.Of(kind), Count = count });
    }

    /// <summary>Makes <paramref name="entity"/> a container of the shape registered as <paramref name="shape"/>.</summary>
    public void MakeContainer(EntityId entity, string shape)
    {
        if (!shapes.ContainsKey(shape)) throw new InvalidOperationException($"no container shape \"{shape}\" is registered");
        world.Set(entity, new ContainerSpec { Shape = names.Of(shape) });
    }

    /// <summary>Returns whether <paramref name="entity"/> is an item.</summary>
    public bool IsItem(EntityId entity) => world.Alive(entity) && world.Store<ItemStack>().Has(entity);

    /// <summary>Returns the kind of <paramref name="item"/> (its word), or null when it isn't an item.</summary>
    public string? KindOf(EntityId item) => IsItem(item) ? names.Text(world.Get<ItemStack>(item).Kind) : null;

    /// <summary>Returns the count of <paramref name="item"/>, or 0 when it isn't an item.</summary>
    public int CountOf(EntityId item) => IsItem(item) ? world.Get<ItemStack>(item).Count : 0;

    /// <summary>Sets the count of <paramref name="item"/> (at least one; destroying a used-up stack is up to the module).</summary>
    public void SetCount(EntityId item, int count)
    {
        if (!IsItem(item)) throw new InvalidOperationException("not an item");
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "an item is at least one");
        world.Get<ItemStack>(item).Count = count;
    }

    /// <summary>Returns where <paramref name="item"/> is, or null when it is loose (or isn't an item).</summary>
    public ItemPlace? Where(EntityId item) =>
        world.Alive(item) && world.Store<ItemPlace>().Has(item) ? world.Get<ItemPlace>(item) : null;

    /// <summary>Returns what <paramref name="container"/> holds, in its order (lower first).</summary>
    public IReadOnlyList<EntityId> Contents(EntityId container)
    {
        var store = world.Store<ItemPlace>();
        var found = new List<(long Order, EntityId Item)>();
        var placed = store.Data;
        var who = store.Entities;
        for (int i = 0; i < placed.Length; i++)
            if (placed[i].Container == container && world.Alive(who[i])) found.Add((placed[i].Order, who[i]));
        found.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Item.Index.CompareTo(b.Item.Index));
        return [.. found.Select(f => f.Item)];
    }

    /// <summary>Returns what area <paramref name="area"/> of <paramref name="container"/> holds, in the container's order.</summary>
    public IReadOnlyList<EntityId> In(EntityId container, int area) =>
        [.. Contents(container).Where(i => world.Get<ItemPlace>(i).Area == area)];

    /// <summary>Returns the item at (<paramref name="area"/>, <paramref name="x"/>, <paramref name="y"/>) of <paramref name="container"/>: the slot's item, or the one whose footprint covers the cell; none in a list.</summary>
    public EntityId At(EntityId container, int area, int x, int y)
    {
        var shape = ShapeOf(container);
        if (shape is null || area < 0 || area >= shape.Areas.Count) return EntityId.None;
        var kind = shape.Areas[area].Kind;
        if (kind == AreaKind.List) return EntityId.None;
        foreach (var item in In(container, area))
        {
            if (kind == AreaKind.Slot) return item;
            var p = world.Get<ItemPlace>(item);
            var f = Rules.Footprint(this, item);
            if (x >= p.X && x < p.X + f.Across && y >= p.Y && y < p.Y + f.Down) return item;
        }
        return EntityId.None;
    }

    /// <summary>
    /// Returns whether <paramref name="item"/> could go at (<paramref name="area"/>, <paramref name="x"/>, <paramref name="y"/>) of
    /// <paramref name="container"/> now: the platform's checks, then the rules' <see cref="IContainerRules.Fits"/>. The item's own
    /// current place counts as free, so it can be moved onto an overlapping spot.
    /// </summary>
    public ItemRefusal Check(EntityId item, EntityId container, int area, int x, int y)
    {
        if (!IsItem(item)) return ItemRefusal.NotAnItem;
        var shape = ShapeOf(container);
        if (shape is null) return ItemRefusal.NotAContainer;
        if (area < 0 || area >= shape.Areas.Count) return ItemRefusal.NoArea;
        if (Holds(item, container)) return ItemRefusal.IntoItself;
        var a = shape.Areas[area];
        switch (a.Kind)
        {
            case AreaKind.Slot:
                if (x != 0 || y != 0) return ItemRefusal.Outside;
                foreach (var other in In(container, area))
                    if (other != item) return ItemRefusal.Occupied;
                break;
            case AreaKind.Grid:
            {
                var f = Rules.Footprint(this, item);
                if (x < 0 || y < 0 || x + f.Across > a.Width || y + f.Down > a.Height) return ItemRefusal.Outside;
                foreach (var other in In(container, area))
                {
                    if (other == item) continue;
                    var p = world.Get<ItemPlace>(other);
                    var g = Rules.Footprint(this, other);
                    if (x < p.X + g.Across && p.X < x + f.Across && y < p.Y + g.Down && p.Y < y + f.Down) return ItemRefusal.Occupied;
                }
                break;
            }
            case AreaKind.List:
                if (x != 0 || y != 0) return ItemRefusal.Outside;
                break;
        }
        return Rules.Fits(this, item, container, area, x, y) ? ItemRefusal.None : ItemRefusal.Rules;
    }

    /// <summary>Returns whether <paramref name="item"/> is <paramref name="container"/> or contains it, at any depth.</summary>
    bool Holds(EntityId item, EntityId container)
    {
        var at = container;
        for (int depth = 0; depth < 64 && world.Alive(at); depth++)
        {
            if (at == item) return true;
            if (!world.Store<ItemPlace>().Has(at)) return false;
            at = world.Get<ItemPlace>(at).Container;
        }
        return false;
    }

    /// <summary>
    /// Puts <paramref name="item"/> at (<paramref name="area"/>, <paramref name="x"/>, <paramref name="y"/>) of
    /// <paramref name="container"/>, taking it from wherever it was. When it can't go there, returns the reason and changes nothing
    /// (<see cref="Check"/>).
    /// </summary>
    public ItemRefusal Put(EntityId item, EntityId container, int area, int x = 0, int y = 0)
    {
        var refused = Check(item, container, area, x, y);
        if (refused != ItemRefusal.None) return refused;
        var was = Where(item);
        long order;
        if (was is { } w && w.Container == container) order = w.Order;
        else
        {
            if (was is not null) Take(item);
            order = Next(container, Rules.AtFront(this, item, container));
        }
        world.Set(item, new ItemPlace { Container = container, Area = area, X = x, Y = y, Order = order });
        story.Raise(new Trigger(Placed, places.Current) { Subject = item, Other = container, A = area, B = x, C = y });
        return ItemRefusal.None;
    }

    /// <summary>Puts <paramref name="item"/> in <paramref name="container"/> wherever the rules find room (<see cref="IContainerRules.Find"/>); returns <see cref="ItemRefusal.Full"/> when they find none.</summary>
    public ItemRefusal Put(EntityId item, EntityId container)
    {
        if (!IsItem(item)) return ItemRefusal.NotAnItem;
        if (ShapeOf(container) is null) return ItemRefusal.NotAContainer;
        if (Holds(item, container)) return ItemRefusal.IntoItself;
        return Rules.Find(this, item, container, out int area, out int x, out int y) ? Put(item, container, area, x, y) : ItemRefusal.Full;
    }

    /// <summary>
    /// Records that <paramref name="item"/> is at (<paramref name="area"/>, <paramref name="x"/>, <paramref name="y"/>) of
    /// <paramref name="container"/>, at position <paramref name="order"/>, for a game that keeps its inventories by its own rules
    /// (the Classic game: the original game trusts what a save says, so two items can share a cell). Neither the platform's checks
    /// nor the rules are asked; the item is first removed from any other container. The story is told as by
    /// <see cref="Put(EntityId, EntityId, int, int, int)"/> when the item's container, area or cell changes (an order change alone is
    /// silent). Throws when it isn't an item, or the container or area doesn't exist.
    /// </summary>
    public void Place(EntityId item, EntityId container, int area, int x, int y, long order)
    {
        if (!IsItem(item)) throw new InvalidOperationException($"{item} is no item");
        var shape = ShapeOf(container) ?? throw new InvalidOperationException($"{container} is no container");
        if (area < 0 || area >= shape.Areas.Count) throw new ArgumentOutOfRangeException(nameof(area), $"\"{shape.Name}\" has no area {area}");
        var was = Where(item);
        if (was is { } w && w.Container != container) Take(item);
        world.Set(item, new ItemPlace { Container = container, Area = area, X = x, Y = y, Order = order });
        if (was is not { } same || same.Container != container || same.Area != area || same.X != x || same.Y != y)
            story.Raise(new Trigger(Placed, places.Current) { Subject = item, Other = container, A = area, B = x, C = y });
    }

    /// <summary>Takes <paramref name="item"/> out of its container, leaving it loose. Returns false when it wasn't in one.</summary>
    public bool Take(EntityId item)
    {
        if (Where(item) is not { } was) return false;
        world.Remove<ItemPlace>(item);
        story.Raise(new Trigger(Taken, places.Current) { Subject = item, Other = was.Container, A = was.Area });
        return true;
    }

    /// <summary>Returns the order position a new item takes in <paramref name="container"/>: before the first item, or after the last.</summary>
    long Next(EntityId container, bool front)
    {
        long low = 0, high = 0;
        bool any = false;
        var store = world.Store<ItemPlace>();
        foreach (ref readonly var p in store.Data)
        {
            if (p.Container != container) continue;
            if (!any) { low = high = p.Order; any = true; }
            else { low = Math.Min(low, p.Order); high = Math.Max(high, p.Order); }
        }
        return !any ? 0 : front ? low - 1 : high + 1;
    }
}
