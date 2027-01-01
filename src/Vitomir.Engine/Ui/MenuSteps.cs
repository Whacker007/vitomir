// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The menus stepped through a way at a time (Vitomir's own; Whacker007, 2026-12-30: "moving through menu items with dpad, that's
// very useful even with the pointer control"): the pointer jumps to the nearest item that way, and Act clicks it.
namespace Vitomir.Engine.Ui;

/// <summary>
/// The menus stepped through (Vitomir's own): from where the pointer is, the nearest thing to click the way asked, among a pane's
/// buttons, checkboxes, edit fields and its lists' rows on show; nearer in line counts for more than nearer aside. A list stepped
/// up or down past its rows on show is scrolled to the next row. The pointer is then put there (<see cref="FrontEnd.PointerAt"/> and
/// the host's warp), so a step is a move and Act (a controller's, bound) clicks what it is on, as a mouse would.
/// </summary>
public static class MenuSteps
{
    /// <summary>One thing a step can land on: its control, its row (a list's, or −1), and its middle in the 640 x 480 space.</summary>
    public readonly record struct Target(string Control, int Row, float X, float Y);

    /// <summary>What can be clicked on <paramref name="pane"/> now: its shown buttons, checkboxes and edit fields, and its lists' rows on show.</summary>
    public static List<Target> Targets(MenuPane pane)
    {
        var all = new List<Target>();
        foreach (var e in pane.Nui.Elements)
        {
            if (pane.Hidden.Contains(e.Name) || e.Pos.Length < 2 || e.Size.Length < 2 || e.Size[0] <= 0 || e.Size[1] <= 0) continue;
            var (x, y) = pane.At(e);
            if (e.Type == "textlistbox" && pane.Lists.TryGetValue(e.Name, out var list))
            {
                if (list.Inert) continue;
                for (int i = 0; i < list.Rows.Count; i++)
                {
                    if (!list.Visible(i) || list.Disabled(i)) continue;
                    var row = list.Rows[i];
                    float bottom = Math.Max(0, row.Y + list.Scroll), top = Math.Min(list.Height, row.Y + list.Scroll + row.Height);
                    all.Add(new(e.Name, i, x + list.Width / 2f, y + (bottom + top) / 2f));
                }
                continue;
            }
            if (e.Type is "button" or "checkbox" or "edit" && !pane.Locked.Contains(e.Name))
                all.Add(new(e.Name, -1, x + e.Size[0] / 2f, y + e.Size[1] / 2f));
        }
        return all;
    }

    /// <summary>
    /// The nearest target the way <paramref name="dx"/>, <paramref name="dy"/> (one of them ±1; up is +1, the space counting up)
    /// from (<paramref name="x"/>, <paramref name="y"/>), or null when there is none that way. A list stepped up or down from one of
    /// its rows goes to the next row, scrolled into view.
    /// </summary>
    public static Target? Next(MenuPane pane, float x, float y, int dx, int dy)
    {
        // Inside a list: the next row, scrolled to when it is not on show.
        if (dy != 0 && pane.ControlAt(x, y) is { Type: "textlistbox" } on && pane.Lists.TryGetValue(on.Name, out var list) && !list.Inert)
        {
            var (_, bottom) = pane.At(on);
            float local = y - bottom;
            int at = -1;
            for (int i = 0; i < list.Rows.Count; i++)
            {
                float rb = list.Rows[i].Y + list.Scroll;
                if (list.Visible(i) && rb <= local && local <= rb + list.Rows[i].Height) { at = i; break; }
            }
            // Rows are laid top down with the y counting up: up is the one before.
            int next = at < 0 ? -1 : at - dy;
            while (next >= 0 && next < list.Rows.Count && list.Disabled(next)) next -= dy;
            if (at >= 0 && next >= 0 && next < list.Rows.Count)
            {
                if (!list.Visible(next))
                {
                    var row = list.Rows[next];
                    list.ScrollTo(dy < 0 ? -row.Y : list.Height - row.Height - row.Y);
                }
                var r = list.Rows[next];
                float rb = Math.Max(0, r.Y + list.Scroll), rt = Math.Min(list.Height, r.Y + list.Scroll + r.Height);
                return new(on.Name, next, pane.At(on).X + list.Width / 2f, bottom + (rb + rt) / 2f);
            }
        }
        Target? best = null;
        float bestScore = float.MaxValue;
        foreach (var t in Targets(pane))
        {
            float vx = t.X - x, vy = t.Y - y;
            float along = vx * dx + vy * dy, aside = MathF.Abs(vx * dy - vy * dx);
            if (along <= 2f || aside > along * 1.5f) continue;          // that way, within a little more than 45° of it
            float score = along + 2f * aside;
            if (score < bestScore) (best, bestScore) = (t, score);
        }
        return best;
    }
}
