// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Interface;

/// <summary>
/// A grid bound to data: <see cref="Columns"/> by <see cref="Rows"/> cells of <see cref="Cell"/> units, with each item of the data's
/// list <see cref="Items"/> drawn over its footprint: its <c>x</c> and <c>y</c> (the corner cell), its <c>across</c> and <c>down</c>
/// (in cells, one when missing), and its <c>name</c> written in it. A module uses it to show a container's grid (a pack).
/// <para>The pointer picks an item up where it is pressed and drops it where it is released, over a cell of the same grid. The
/// grid's action (<see cref="Worked.Action"/>, the file's <c>move</c>) is fired with <c>"&lt;index&gt; &lt;x&gt; &lt;y&gt;"</c>
/// (the item's index in the list and the cell its corner would go to), with the item's data as its scope. Whether the item moves
/// is up to the module and its rules; the data says where it is. While an item is carried, the cells it would cover are
/// outlined.</para>
/// </summary>
public sealed class GridPiece : Worked
{
    /// <summary>The name of the data's list of items.</summary>
    public string Items { get; set; } = "";

    /// <summary>The number of cells across.</summary>
    public int Columns { get; set; } = 1;

    /// <summary>The number of cells down.</summary>
    public int Rows { get; set; } = 1;

    /// <summary>A cell's side, in units.</summary>
    public float Cell { get; set; } = 48f;

    /// <summary>The style an item's name is written in.</summary>
    public TextStyle Style { get; set; } = Theme.Styles["label"];

    int carried = -1;
    (int X, int Y) grab;

    /// <summary>The item being carried by the pointer (its index in the list), or −1.</summary>
    public int Carried => carried;

    List<ScreenData> List => Scope.Items(Items);

    static int Cells(ScreenData item, string name) => Math.Max(1, (int)item.Number(name));

    /// <summary>Returns the cells <paramref name="item"/> covers: its corner and its footprint.</summary>
    public static (int X, int Y, int Across, int Down) Footprint(ScreenData item) =>
        ((int)item.Number("x"), (int)item.Number("y"), Cells(item, "across"), Cells(item, "down"));

    protected override Vector2 MeasureContent(Vector2 room) => new(Columns * Cell, Rows * Cell);

    /// <summary>Returns the cell under <paramref name="at"/> (units), or null outside the grid.</summary>
    public (int X, int Y)? CellAt(Vector2 at)
    {
        int x = (int)MathF.Floor((at.X - Rect.X) / Cell), y = (int)MathF.Floor((at.Y - Rect.Y) / Cell);
        return x >= 0 && y >= 0 && x < Columns && y < Rows ? (x, y) : null;
    }

    /// <summary>Returns the index of the item covering (<paramref name="x"/>, <paramref name="y"/>), or −1.</summary>
    public int ItemAt(int x, int y)
    {
        var items = List;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var (ix, iy, across, down) = Footprint(items[i]);
            if (x >= ix && x < ix + across && y >= iy && y < iy + down) return i;
        }
        return -1;
    }

    UiRect Box(int x, int y, int across, int down) => new(Rect.X + x * Cell, Rect.Y + y * Cell, across * Cell, down * Cell);

    public override void Draw(Painter p)
    {
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
            {
                var r = Box(x, y, 1, 1);
                p.Solid(r, Theme.Colours["cell"]);
                p.Edge(r, 1f, Theme.Colours["cellEdge"]);
            }
        var items = List;
        for (int i = 0; i < items.Count; i++)
        {
            var (x, y, across, down) = Footprint(items[i]);
            var r = Box(x, y, across, down);
            var inner = new UiRect(r.X + 3f, r.Y + 3f, r.Width - 6f, r.Height - 6f);
            p.Solid(inner, Theme.Colours[i == carried ? "pressed" : "button"]);
            p.Edge(inner, 1.5f, Theme.Colours[i == carried ? "gold" : "buttonEdge"]);
            p.PushClip(inner);
            p.Text(items[i].Text("name"), Style, inner, TextAlign.Centre);
            p.PopClip();
        }
        if (carried >= 0 && carried < items.Count && p.Screen.PressedPiece == this && CellAt(p.Screen.Pointer) is { } over)
        {
            var (_, _, across, down) = Footprint(items[carried]);
            p.Edge(Box(over.X - grab.X, over.Y - grab.Y, across, down), 2f, Theme.Colours["gold"]);
        }
    }

    /// <summary>Picks up the item under the pointer, and notes which of its cells was grabbed.</summary>
    public override void PointerDown(Screen screen, float x)
    {
        carried = -1;
        if (CellAt(screen.Pointer) is not { } at) return;
        int i = ItemAt(at.X, at.Y);
        if (i < 0) return;
        var (ix, iy, _, _) = Footprint(List[i]);
        carried = i;
        grab = (at.X - ix, at.Y - iy);
    }

    /// <summary>Handles a release over the grid: asks for the carried item to move to where its corner now is, when that is another cell.</summary>
    public override void Activate(Screen screen)
    {
        int i = carried;
        carried = -1;
        var items = List;
        if (i < 0 || i >= items.Count || string.IsNullOrEmpty(Action) || CellAt(screen.Pointer) is not { } at) return;
        int x = at.X - grab.X, y = at.Y - grab.Y;
        var (ix, iy, _, _) = Footprint(items[i]);
        if (x == ix && y == iy) return;
        screen.Fire(new UiAction(Action, $"{i} {x} {y}", items[i], this));
    }
}
