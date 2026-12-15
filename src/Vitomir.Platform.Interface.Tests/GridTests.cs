// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Interface.Tests;

/// <summary>
/// A container's grid (a <c>grid</c> piece over a data list): its size from its cells, each item over its footprint, the item under
/// a cell found; an item carried by the pointer and let go over another cell fires the grid's action with the item's index and the cell
/// its corner would go to (the cell it was taken by kept under the pointer), its data the scope; let go where it was, or outside, or
/// taken from an empty cell, nothing.
/// </summary>
public sealed class GridTests
{
    const string File = """
        { "root": { "type": "column", "children": [ { "type": "row", "children": [
            { "type": "grid", "id": "pack", "items": "pack", "columns": 5, "rows": 3, "cell": 40, "move": "move" } ] } ] } }
        """;

    static (Screen Screen, GridPiece Grid) Make()
    {
        var data = new ScreenData();
        data.Add("pack").Set("name", "sword").Set("x", 0).Set("y", 0).Set("across", 1).Set("down", 3);
        data.Add("pack").Set("name", "rope").Set("x", 2).Set("y", 1).Set("across", 2).Set("down", 1);
        data.Add("pack").Set("name", "bread").Set("x", 4).Set("y", 2);
        var loader = new ScreenLoader();
        var s = loader.Parse(File, "grid", data);
        Assert.Empty(loader.Problems);
        s.Layout(new UiMetrics(1600, 1440));
        return (s, (GridPiece)s.Find("pack")!);
    }

    static void At(Screen s, GridPiece g, float cellX, float cellY) =>
        s.PointerMove((g.Rect.X + cellX * g.Cell) * s.Metrics.Pixel, (g.Rect.Y + cellY * g.Cell) * s.Metrics.Pixel);

    [Fact]
    public void A_grid_is_as_big_as_its_cells_and_finds_the_item_over_a_cell()
    {
        var (_, g) = Make();
        Assert.Equal((200f, 120f), (g.Rect.Width, g.Rect.Height));
        Assert.Equal(0, g.ItemAt(0, 2));                                              // the sword runs down the first column
        Assert.Equal(1, g.ItemAt(3, 1));                                              // the rope's second cell
        Assert.Equal(2, g.ItemAt(4, 2));
        Assert.Equal(-1, g.ItemAt(1, 1));
        Assert.Equal((1, 2), g.CellAt(new System.Numerics.Vector2(g.Rect.X + 50f, g.Rect.Y + 99f)));
        Assert.Null(g.CellAt(new System.Numerics.Vector2(g.Rect.X - 1f, g.Rect.Y)));
    }

    [Fact]
    public void An_item_carried_and_let_go_over_another_cell_asks_to_move_its_corner_there()
    {
        var (s, g) = Make();
        At(s, g, 3.5f, 1.5f);                                                         // the rope by its second cell
        s.PointerDown();
        Assert.Equal(1, g.Carried);
        At(s, g, 1.5f, 2.5f);
        var list = new DrawList();
        s.Draw(list);                                                                 // the cells it would cover outlined
        s.PointerUp();
        var a = Assert.Single(s.TakeActions());
        Assert.Equal(("move", "1 0 2", "rope"), (a.Name, a.Argument, a.Scope.Text("name")));   // its corner a cell left of the pointer
        Assert.Equal(-1, g.Carried);

        At(s, g, 0.5f, 0.5f);                                                         // let go where it was: nothing
        s.PointerDown();
        s.PointerUp();
        Assert.Empty(s.TakeActions());

        At(s, g, 1.5f, 0.5f);                                                         // an empty cell: nothing carried
        s.PointerDown();
        Assert.Equal(-1, g.Carried);
        At(s, g, 3.5f, 0.5f);
        s.PointerUp();
        Assert.Empty(s.TakeActions());

        At(s, g, 4.5f, 2.5f);                                                         // let go outside the grid: nothing
        s.PointerDown();
        At(s, g, 7f, 2.5f);
        s.PointerUp();
        Assert.Empty(s.TakeActions());
    }
}
