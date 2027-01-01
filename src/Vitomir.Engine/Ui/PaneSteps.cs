// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats;

namespace Vitomir.Engine.Ui;

/// <summary>
/// A step through the game's own panes (Vitomir's own; a controller's d-pad, <see cref="KeyCommand.MenuUp"/> and the rest): what can
/// be clicked on a pane, from its <c>.nui</c> controls, and the nearest of it that way, as <see cref="MenuSteps"/> does for the
/// menus. The game gathers the panes that are up (the inventory, a vault, the character's sheet, the disciplines, the quests, a
/// shop, a document, the status bar beside them), puts each target in window pixels, and puts the pointer on the one chosen; what
/// is bound to Act then clicks it as the mouse's button would.
/// </summary>
public static class PaneSteps
{
    /// <summary>
    /// What can be clicked on <paramref name="pane"/>, in its own space (the pane's place and the control's, counting up): a
    /// button's, a check box's, a discipline slot's and a worn item's middle; every cell of an item grid; both ends of a scroll
    /// bar, where a click pages. <paramref name="include"/> leaves out what is not on show.
    /// </summary>
    public static IEnumerable<(float X, float Y)> Targets(NuiPane pane, Func<NuiElement, bool>? include = null)
    {
        float ox = pane.Pos.Length > 0 ? pane.Pos[0] : 0, oy = pane.Pos.Length > 1 ? pane.Pos[1] : 0;
        foreach (var e in pane.Elements)
        {
            if (e.Size is not [var w, var h, ..] || w <= 0 || h <= 0 || e.Pos.Length < 2) continue;
            if (include is not null && !include(e)) continue;
            float x = ox + e.Pos[0], y = oy + e.Pos[1];
            switch (e.Type)
            {
                case "button" or "checkbox" or "disciplineslot" or "weargrid":
                    yield return (x + w / 2f, y + h / 2f);
                    break;
                case "icongrid":
                    int across = Math.Max(1, w / InventoryPane.CellWidth), down = Math.Max(1, h / InventoryPane.CellHeight);
                    for (int i = 0; i < across; i++)
                        for (int j = 0; j < down; j++)
                            yield return (x + (i + 0.5f) * InventoryPane.CellWidth, y + (j + 0.5f) * InventoryPane.CellHeight);
                    break;
                case "scrollbar":
                    float inset = Math.Min(6f, h / 4f);
                    yield return (x + w / 2f, y + h - inset);
                    yield return (x + w / 2f, y + inset);
                    break;
            }
        }
    }

    /// <summary>
    /// The nearest of <paramref name="targets"/> the way <paramref name="dx"/>, <paramref name="dy"/> (one of them ±1, in the targets'
    /// own space) from (<paramref name="x"/>, <paramref name="y"/>), or null when there is none that way: nearer in line counts for
    /// more than nearer aside, and nothing more than half again as far aside as ahead (<see cref="MenuSteps.Next"/>'s rule).
    /// </summary>
    public static (float X, float Y)? Next(IEnumerable<(float X, float Y)> targets, float x, float y, int dx, int dy, float near = 2f)
    {
        (float X, float Y)? best = null;
        float bestScore = float.MaxValue;
        foreach (var t in targets)
        {
            float vx = t.X - x, vy = t.Y - y;
            float along = vx * dx + vy * dy, aside = MathF.Abs(vx * dy - vy * dx);
            if (along <= near || aside > along * 1.5f) continue;
            float score = along + 2f * aside;
            if (score < bestScore) (best, bestScore) = (t, score);
        }
        return best;
    }
}
