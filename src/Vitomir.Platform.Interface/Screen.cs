// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Interface;

/// <summary>
/// A screen in use: its tree of pieces bound to its data, laid out for the picture's size and the player's interface scale,
/// drawn into a <see cref="DrawList"/>, and operated with the pointer and the keyboard. The pointer is tested against the same
/// rectangles the screen was drawn from. The keyboard focus moves through the pieces that can be operated (Up and Down to the
/// nearest one above or below, Tab and Shift+Tab in order); Enter activates the focused piece, and Escape fires the screen's
/// <see cref="Back"/> action. The actions the pieces request collect in <see cref="Actions"/> for the host. A layout depends
/// only on the size, the scale, the file and the data.
/// </summary>
public sealed class Screen
{
    readonly List<Piece> worked = [], pointed = [];
    readonly List<UiAction> actions = [];
    Vector2 pointer = new(float.NegativeInfinity);
    bool pointerDown;
    // A press on a drag handle: where it was, and the row's list and index; a drag once the pointer has moved far enough.
    Vector2 pressAt;
    (ListPiece List, int Index)? pressRow;
    // The focus to put on a row moved by a key or a drop, at the next layout (its list, its index, the focused piece's place in the row).
    (ListPiece List, int Index, int Within)? follow;

    /// <summary>How far the pointer must move, pressed on a drag handle, before the row is dragged (pixels).</summary>
    public const float DragStartPixels = 5f;

    /// <summary>The row being dragged, or null (<see cref="DragState"/>); the drop line is drawn where it would land.</summary>
    public DragState? Drag { get; private set; }

    /// <summary>The drop line's color while a row is dragged (a look sets its own).</summary>
    public Rgba DropLineColour { get; set; } = Theme.Colours["gold"];

    internal Screen(string name, ScreenData data)
    {
        Name = name;
        Data = data;
    }

    public string Name { get; }
    public string Title { get; internal set; } = "";
    /// <summary>The file's own note about the screen, or empty.</summary>
    public string Note { get; internal set; } = "";

    /// <summary>The look it is built and drawn in (<c>"theme"</c> in its file; the game's unless it names another, <see cref="Theme"/>).</summary>
    public ThemeSet Look { get; set; } = Theme.Game;

    /// <summary>Whether it takes the pointer and the keys while it is open (its file's <c>"modal"</c>). A screen that doesn't only displays.</summary>
    public bool Modal { get; internal set; }

    /// <summary>Whether the world waits while it is open (its file's <c>"pauses"</c>).</summary>
    public bool Pauses { get; internal set; }

    /// <summary>The layer it is drawn in (its file's <c>"layer"</c>). Unless the file says otherwise, a modal screen is in <see cref="ScreenLayer.Modal"/> and any other in <see cref="ScreenLayer.Game"/>.</summary>
    public ScreenLayer Layer { get; internal set; }
    public ScreenData Data { get; }
    public Piece Root { get; internal set; } = new Nothing();
    /// <summary>The action Escape fires, or null when Escape does nothing here.</summary>
    public string? Back { get; internal set; }
    /// <summary>The color laid over the picture behind the screen (a theme color's name or <c>#rrggbbaa</c>).</summary>
    public string Veil { get; internal set; } = "none";

    /// <summary>The look its pieces are drawn in (<see cref="ISkin"/>), or null for the theme's.</summary>
    public ISkin? Skin { get; set; }

    /// <summary>
    /// Whether the focus should be shown where a look marks it separately from the pointer's hover (the launcher's focus rings):
    /// true once a key has moved or activated the focus, and false again when the pointer moves or presses. The theme's own looks
    /// don't read it.
    /// </summary>
    public bool FocusShown { get; set; }

    /// <summary>Where the pointer is, in units (negative infinity before it has moved over the screen).</summary>
    public Vector2 Pointer => pointer;

    public UiMetrics Metrics { get; private set; }

    /// <summary>
    /// Whether the pointer has anything to operate here: a piece that takes the pointer, or a screen not laid out yet. The screens'
    /// service passes the pointer over a screen with none (the HUD, a board that only displays), so the screen under it keeps the
    /// pointer.
    /// </summary>
    public bool TakesPointer => !laidOut || pointed.Count > 0;
    bool laidOut;

    /// <summary>Counts the input the screen has taken (the pointer, the wheel, a key, a focus change); what it shows may have changed with it.</summary>
    public int Touches { get; private set; }
    public Piece? Focus { get; private set; }
    public Piece? Hover { get; private set; }
    public Piece? PressedPiece { get; private set; }

    /// <summary>The scrolling area whose scroll bar the pointer holds, and how far below the thumb's top it was grabbed (units), or null.</summary>
    (Scroll Area, float Grip)? barHeld;

    /// <summary>What the pieces have asked for since the host last took them.</summary>
    public IReadOnlyList<UiAction> Actions => actions;

    /// <summary>Returns the requested actions, oldest first, and empties the list.</summary>
    public List<UiAction> TakeActions()
    {
        var taken = new List<UiAction>(actions);
        actions.Clear();
        return taken;
    }

    internal void Fire(UiAction a) => actions.Add(a);

    /// <summary>Returns a color by its theme name or as <c>#rrggbb[aa]</c>; transparent for an empty or unknown one.</summary>
    public static Rgba Colour(string? name) =>
        string.IsNullOrEmpty(name) ? default : Theme.Colours.TryGetValue(name, out var c) ? c : Rgba.Parse(name) ?? default;

    // ---- layout and drawing ----

    /// <summary>Binds the pieces to the data again (a list grows or shrinks with its items) and lays the screen out on <paramref name="metrics"/>.</summary>
    public void Layout(UiMetrics metrics)
    {
        laidOut = true;
        Metrics = metrics;
        Root.Parent = null;
        Root.Bind(Data, this);
        Root.Measure(new Vector2(metrics.Width, metrics.Height));
        Root.Arrange(new UiRect(0f, 0f, metrics.Width, metrics.Height));
        worked.Clear();
        pointed.Clear();
        foreach (var p in Root.Walk())
            if (p.Interactive && p.Shown && Visible(p))
            {
                pointed.Add(p);
                if (p.FocusStop) worked.Add(p);
            }
        if (follow is { } f)
        {
            // A row moved by a key or a drop: the focus goes with it, to the same piece of the row at its new place.
            follow = null;
            if (f.Index >= 0 && f.Index < f.List.Children.Count && f.List.Children[f.Index].Walk().ElementAtOrDefault(f.Within) is { } moved && worked.Contains(moved))
                Focus = moved;
        }
        if (OpenList is not null && !worked.Contains(OpenList)) CloseList();
        if (Typing is not null && !worked.Contains(Typing)) { Typing = null; typedWas = ""; }
        // A field whose data asks for its typing to begin (TextField.TypeOn), once.
        foreach (var p in worked)
            if (p is TextField { TypeOn.Length: > 0 } t && t.Scope.Flag(t.TypeOn))
            {
                t.Scope.Set(t.TypeOn, false);
                BeginTyping(t);
            }
        if (Focus is not null && !worked.Contains(Focus)) Focus = null;
        if (Hover is not null && !pointed.Contains(Hover)) Hover = null;
        if (PressedPiece is not null && !pointed.Contains(PressedPiece)) { PressedPiece = null; Drag = null; pressRow = null; }
        Focus ??= worked.Count > 0 ? worked[0] : null;
    }

    /// <summary>Returns whether every piece above <paramref name="p"/> is shown.</summary>
    static bool Visible(Piece p)
    {
        for (var a = p.Parent; a is not null; a = a.Parent) if (!a.Shown) return false;
        return true;
    }

    /// <summary>Draws the screen into <paramref name="list"/> (begun at the metrics' size): the veil first, then the pieces from back to front.</summary>
    public void Draw(DrawList list)
    {
        using var look = Theme.Use(Look);   // its colours and styles, the look it was built in
        list.Begin(Metrics.PixelWidth, Metrics.PixelHeight);
        var p = new Painter(list, Metrics, this);
        list.Solid(new PixelRect(0, 0, Metrics.PixelWidth, Metrics.PixelHeight), Colour(Veil));
        if (Root.Shown) Root.Paint(p);
        if (Drag is { } d) DrawDrop(p, d);
        if (OpenList is { } open) open.DrawList(p, ListRect, ListLit);
    }

    /// <summary>
    /// Draws the drag's marks over the screen: the dragged row washed out, and the drop line (4 units high, the list's width) where
    /// the row would land, both inside the list's scrolling area.
    /// </summary>
    void DrawDrop(Painter p, DragState d)
    {
        Scroll? area = null;
        for (var a = d.List.Parent; a is not null && area is null; a = a.Parent) area = a as Scroll;
        if (area is not null) p.PushClip(area.Rect);
        if (d.From >= 0 && d.From < d.List.Children.Count)
            p.Solid(d.List.Children[d.From].Rect, DropLineColour with { A = 0.12f });
        var r = d.List.Rect;
        p.Solid(new UiRect(r.X, d.LineY - 2f, r.Width, 4f), DropLineColour);
        if (area is not null) p.PopClip();
    }

    /// <summary>Returns the first piece with <paramref name="id"/>, or null.</summary>
    public Piece? Find(string id)
    {
        foreach (var p in Root.Walk()) if (p.Id == id) return p;
        return null;
    }

    /// <summary>The pieces the focus can stop at, in order.</summary>
    public IReadOnlyList<Piece> Worked => worked;

    // ---- the pointer ----

    /// <summary>Returns the piece the pointer operates at (<paramref name="px"/>, <paramref name="py"/>) in the picture's pixels, seen through every scrolling area above it, or null.</summary>
    public Piece? HitTest(float px, float py)
    {
        float u = Metrics.Pixel;
        if (u <= 0f) return null;
        if (OpenList is { } open && (open.Rect.Contains(px / u, py / u) || ListRect.Contains(px / u, py / u))) return open;
        return Hit(Root, px / u, py / u);
    }

    static Piece? Hit(Piece p, float x, float y)
    {
        if (!p.Shown) return null;
        if (p is Scroll && !p.Rect.Contains(x, y)) return null;
        for (int i = p.Children.Count - 1; i >= 0; i--)
            if (Hit(p.Children[i], x, y) is { } found) return found;
        return p.Interactive && p.Rect.Contains(x, y) ? p : null;
    }

    /// <summary>Returns the innermost scrolling area at a point (units), or null.</summary>
    static Scroll? FindIn(Piece p, float x, float y)
    {
        if (!p.Shown) return null;
        if (p is Scroll && !p.Rect.Contains(x, y)) return null;
        for (int i = p.Children.Count - 1; i >= 0; i--)
            if (FindIn(p.Children[i], x, y) is { } s) return s;
        return p is Scroll s2 && s2.Rect.Contains(x, y) ? s2 : null;
    }

    // ---- a text field typed in ----

    /// <summary>The text field being typed in (<see cref="TextField"/>), or null. While there is one it has the keys and the typed text.</summary>
    public TextField? Typing { get; private set; }

    string typedWas = "";

    /// <summary>Begins typing in <paramref name="field"/> (its activation): it takes the focus and the keys, what it held kept for Escape.</summary>
    public void BeginTyping(TextField field)
    {
        if (Typing == field) return;
        if (Typing is not null) EndTyping();
        Typing = field;
        Focus = field;
        typedWas = field.Text;
        Touches++;
    }

    /// <summary>Adds <paramref name="text"/> (typed text, as the host's text events give it) to the field being typed in; nothing without one.</summary>
    public void Type(string text)
    {
        if (Typing is not { } field || text.Length == 0) return;
        field.Scope.Set(field.Field, TextField.Add(field.Text, text, field.MaxLength));
        Touches++;
    }

    /// <summary>
    /// Ends the typing: <paramref name="commit"/> fires the field's action (Enter), <paramref name="putBack"/> puts back what it held when
    /// the typing began (Escape); with neither, what was typed is kept and nothing is fired (Tab, a click elsewhere).
    /// </summary>
    public void EndTyping(bool commit = false, bool putBack = false)
    {
        if (Typing is not { } field) return;
        Typing = null;
        if (putBack) field.Scope.Set(field.Field, typedWas);
        typedWas = "";
        if (commit && !string.IsNullOrEmpty(field.Action)) Fire(new UiAction(field.Action, field.Scope.Fill(field.Argument), field.Scope, field));
    }

    // ---- a drop-down list's open list ----

    /// <summary>
    /// The drop-down list whose options are open over the screen, or null (<see cref="Dropdown"/>). While it is open it has the
    /// pointer and the keys: a click on an option chooses it, and a click anywhere else or Escape closes the list.
    /// </summary>
    public Dropdown? OpenList { get; private set; }

    /// <summary>The open list's highlighted row (by the pointer or the keys), or −1.</summary>
    public int ListLit { get; private set; } = -1;

    /// <summary>The open list's place, in units.</summary>
    public UiRect ListRect => OpenList?.ListRect(Metrics.Height) ?? default;

    /// <summary>The row a press in the open list began on: −2 on the drop-down's own box, −1 outside the list.</summary>
    int listPress = -1;

    /// <summary>Opens <paramref name="d"/>'s options over the screen with its chosen option highlighted, or closes them when they are already open.</summary>
    public void Drop(Dropdown d)
    {
        if (OpenList == d) { CloseList(); return; }
        OpenList = d;
        Focus = d;
        ListLit = d.Chosen;
    }

    /// <summary>Closes the open list without choosing anything.</summary>
    public void CloseList()
    {
        OpenList = null;
        ListLit = -1;
        listPress = -1;
    }

    /// <summary>Returns the open list's row at the pointer, −2 on the drop-down's own box, or −1 elsewhere.</summary>
    int ListRowAtPointer()
    {
        if (OpenList is not { } d) return -1;
        if (d.Rect.Contains(pointer.X, pointer.Y)) return -2;
        return d.RowAt(ListRect, pointer.X, pointer.Y);
    }

    /// <summary>Moves the pointer to (<paramref name="px"/>, <paramref name="py"/>) in the picture's pixels: the piece under it is hovered and takes the focus, and a pressed slider follows.</summary>
    public void PointerMove(float px, float py)
    {
        Touches++;
        float u = Metrics.Pixel;
        if (u <= 0f) return;
        var was = pointer;
        pointer = new Vector2(px / u, py / u);
        if (pointer != was) FocusShown = false;
        if (OpenList is { } open)
        {
            // While a list is open it has the pointer: the row under the pointer is highlighted, and nothing under the list is hovered.
            int onRow = ListRowAtPointer();
            if (onRow >= 0) ListLit = onRow;
            Hover = onRow == -2 || onRow >= 0 ? open : null;
            return;
        }
        if (pointerDown && barHeld is { } bar)
        {
            bar.Area.ThumbTo(pointer.Y - bar.Grip);
            Relayout();
            return;
        }
        Hover = HitTest(px, py);
        if (pointerDown && pressRow is { } row && PressedPiece is DragHandle handle)
        {
            if (Drag is null && Vector2.Distance(pointer, pressAt) * u < DragStartPixels) return;
            Drag = DropAt(row.List, handle, row.Index, pointer.Y);
            return;
        }
        if (pointerDown && PressedPiece is not null) PressedPiece.PointerDrag(this, pointer.X);
        else if (Hover is not null && Hover.FocusStop) Focus = Hover;
    }

    /// <summary>
    /// Returns where a row of <paramref name="list"/> dragged from <paramref name="from"/> lands with the pointer at <paramref name="y"/>
    /// (units): the gap between the rows nearest the pointer (before the first row whose middle is below it), and the index the row
    /// then has.
    /// </summary>
    static DragState DropAt(ListPiece list, DragHandle handle, int from, float y)
    {
        var rows = list.Children;
        int slot = 0;
        while (slot < rows.Count && y > rows[slot].Rect.Y + rows[slot].Rect.Height * 0.5f) slot++;
        float line = rows.Count == 0 ? list.Rect.Y
            : slot == 0 ? rows[0].Rect.Y - list.Gap * 0.5f
            : slot == rows.Count ? rows[^1].Rect.Bottom + list.Gap * 0.5f
            : (rows[slot - 1].Rect.Bottom + rows[slot].Rect.Y) * 0.5f;
        int to = slot > from ? slot - 1 : slot;
        return new DragState(list, handle, from, to, line);
    }

    /// <summary>Returns the reordering list <paramref name="p"/> is in and the index of its row, or null.</summary>
    static (ListPiece List, int Index, Piece Row)? RowOf(Piece p)
    {
        for (var a = p; a.Parent is not null; a = a.Parent)
            if (a.Parent is ListPiece { Reorder: not null } list)
                return (list, list.Children.IndexOf(a), a);
        return null;
    }

    /// <summary>Moves a reordering list's row from <paramref name="from"/> to <paramref name="to"/>: fires the list's action and has the focus follow the row.</summary>
    void Reordered(ListPiece list, int from, int to, int within)
    {
        if (from == to || from < 0 || from >= list.Children.Count || to < 0 || to >= list.Children.Count) return;
        var row = list.Children[from];
        Fire(new UiAction(list.Reorder!, $"{from} {to}", row.Scope, row));
        follow = (list, to, within);
    }

    /// <summary>Handles the pointer's button going down (only the first, the left button, operates pieces).</summary>
    public void PointerDown()
    {
        Touches++;
        pointerDown = true;
        FocusShown = false;
        if (Typing is not null && Hover != Typing) EndTyping();   // a click elsewhere: what was typed is kept
        if (OpenList is not null)
        {
            // A press with the list open: on a row, kept for the release; on the drop-down's box, closes it on the release; anywhere
            // else, closes it now and works nothing under it.
            listPress = ListRowAtPointer();
            PressedPiece = null;
            if (listPress == -1) CloseList();
            return;
        }
        PressedPiece = Hover;
        Drag = null;
        pressRow = null;
        barHeld = null;
        // The bar of a scrolling area: its thumb held where it was taken, or, beside it, the thumb brought under the pointer and held.
        if (FindIn(Root, pointer.X, pointer.Y) is { } area && area.OnBar(pointer.X, pointer.Y))
        {
            var thumb = area.Thumb;
            if (pointer.Y < thumb.Y || pointer.Y > thumb.Bottom)
            {
                area.ThumbTo(pointer.Y - thumb.Height * 0.5f);
                Relayout();
            }
            barHeld = (area, pointer.Y - area.Thumb.Y);
            PressedPiece = null;
            return;
        }
        if (Hover is null) return;
        if (Hover is DragHandle && RowOf(Hover) is { } row)
        {
            pressAt = pointer;
            pressRow = (row.List, row.Index);
            return;
        }
        if (Hover.FocusStop) Focus = Hover;
        Hover.PointerDown(this, pointer.X);
    }

    /// <summary>Handles the pointer's button coming up: a press and a release on the same piece is a click.</summary>
    public void PointerUp()
    {
        Touches++;
        pointerDown = false;
        barHeld = null;
        if (OpenList is { } open)
        {
            // The release with the list open: on the row the press began on, that option chosen and the list closed; on the box the
            // press began on, the list closed.
            int onRow = ListRowAtPointer();
            if (listPress >= 0 && onRow == listPress) { CloseList(); open.Pick(this, onRow); }
            else if (listPress == -2 && onRow == -2) CloseList();
            listPress = -1;
            return;
        }
        var pressed = PressedPiece;
        PressedPiece = null;
        pressRow = null;
        if (Drag is { } d)
        {
            // A drop: the row moved to where the line is; the focus goes with it, to its first piece the keyboard stops at.
            Drag = null;
            var row = d.List.Children[d.From];
            int within = row.Walk().Select((piece, i) => (piece, i)).FirstOrDefault(x => x.piece.FocusStop && x.piece.Shown).i;
            Reordered(d.List, d.From, d.To, within);
            return;
        }
        if (pressed is not null && pressed == Hover && pressed.ClicksOnRelease) pressed.Activate(this);
    }

    /// <summary>Handles the wheel turning (<paramref name="notches"/>, positive for up): the scrolling area under the pointer moves.</summary>
    public void Wheel(float notches)
    {
        Touches++;
        if (OpenList is { } open)
        {
            // The wheel over an open list moves its lit row.
            int n = open.Current.Length;
            if (n > 0) ListLit = Math.Clamp((ListLit < 0 ? open.Chosen : ListLit) - Math.Sign(notches), 0, n - 1);
            return;
        }
        var s = FindIn(Root, pointer.X, pointer.Y) ?? FirstScroll();
        if (s is null) return;
        s.Offset = Math.Clamp(s.Offset - notches * s.Step, 0f, s.MaxOffset);
        Relayout();
    }

    Scroll? FirstScroll()
    {
        foreach (var p in Root.Walk()) if (p is Scroll s && p.Shown) return s;
        return null;
    }

    void Relayout()
    {
        if (Metrics.PixelHeight > 0) Layout(Metrics);
        if (!float.IsNegativeInfinity(pointer.X)) Hover = HitTest(pointer.X * Metrics.Pixel, pointer.Y * Metrics.Pixel);
    }

    // ---- the keyboard ----

    /// <summary>
    /// Handles a key. Up and Down move the focus to the nearest piece above or below. Left and Right adjust a slider or a toggle
    /// (otherwise they move across), and all four arrows step through a radio group while one of its radios has the focus. Tab and
    /// Shift+Tab go in order, stopping once at a radio group (at its selected radio). Space activates the focused piece. Enter
    /// activates the focused piece, or the screen's default button when the focus is on a checkbox, a radio or nothing. Escape
    /// activates the screen's cancel button, or else fires <see cref="Back"/>. Alt+Up and Alt+Down move the row of a reordering
    /// list the focus is in (<see cref="ListPiece.Reorder"/>).
    /// </summary>
    public void Key(UiKey key)
    {
        Touches++;
        if (key != UiKey.Escape) FocusShown = true;
        if (OpenList is { } open)
        {
            // While a list is open it has the keys: Up and Down move its highlighted row, Enter and Space choose it, and Escape and Tab close the list.
            int n = open.Current.Length;
            switch (key)
            {
                case UiKey.Up or UiKey.Left: if (n > 0) ListLit = Math.Max(0, (ListLit < 0 ? open.Chosen : ListLit) - 1); return;
                case UiKey.Down or UiKey.Right: if (n > 0) ListLit = Math.Min(n - 1, (ListLit < 0 ? open.Chosen : ListLit) + 1); return;
                case UiKey.Enter or UiKey.Space:
                    int lit = ListLit;
                    CloseList();
                    open.Pick(this, lit);
                    return;
                case UiKey.Escape or UiKey.Tab or UiKey.BackTab: CloseList(); return;
                default: return;
            }
        }
        if (Typing is { } field)
        {
            // While a text field is typed in it has the keys: Backspace takes off a letter, Enter ends it and fires its action, Escape ends it
            // as it was, and Tab or an arrow up or down ends it and moves the focus on as ever; the rest (Space and the letters come as
            // typed text) do nothing.
            switch (key)
            {
                case UiKey.Backspace: field.Scope.Set(field.Field, TextField.LessOne(field.Text)); return;
                case UiKey.Enter: EndTyping(commit: true); return;
                case UiKey.Escape: EndTyping(putBack: true); return;
                case UiKey.Tab or UiKey.BackTab or UiKey.Up or UiKey.Down: EndTyping(); break;
                default: return;
            }
        }
        switch (key)
        {
            case UiKey.Escape:
                if (Shown<Button>(b => b.IsCancel) is { } cancel) { cancel.Activate(this); return; }
                if (!string.IsNullOrEmpty(Back)) Fire(new UiAction(Back, "", Data, null));
                return;
            case UiKey.Enter:
                if (Focus is Choice or null && Shown<Button>(b => b.IsDefault) is { } chosen) { chosen.Activate(this); return; }
                Focus?.Activate(this);
                return;
            case UiKey.Space:
                Focus?.Activate(this);
                return;
            case UiKey.Tab: MoveInOrder(+1); return;
            case UiKey.BackTab: MoveInOrder(-1); return;
            case UiKey.Up:
                if (Focus is Radio up && StepRadio(up, -1)) return;
                MoveToward(0, -1);
                return;
            case UiKey.Down:
                if (Focus is Radio down && StepRadio(down, +1)) return;
                MoveToward(0, +1);
                return;
            case UiKey.Left:
                if (Focus?.Nudge(this, -1) != true) MoveToward(-1, 0);
                return;
            case UiKey.Right:
                if (Focus?.Nudge(this, +1) != true) MoveToward(+1, 0);
                return;
            case UiKey.AltUp or UiKey.AltDown:
                // Alt+Up and Alt+Down on a piece of a reordering list's row move the row one place up or down, and the focus goes with it.
                if (Focus is not null && RowOf(Focus) is { } row)
                {
                    int within = row.Row.Walk().TakeWhile(p => p != Focus).Count();
                    Reordered(row.List, row.Index, row.Index + (key == UiKey.AltUp ? -1 : 1), within);
                }
                return;
        }
    }

    /// <summary>Returns the first operable piece of a kind that matches <paramref name="which"/> (a shown, enabled default or cancel button), or null.</summary>
    T? Shown<T>(Func<T, bool> which) where T : Piece
    {
        foreach (var p in worked) if (p is T t && which(t)) return t;
        return null;
    }

    /// <summary>Returns the radios of <paramref name="group"/> that can be operated now, in the file's order.</summary>
    public IReadOnlyList<Radio> GroupOf(string group) => [.. worked.OfType<Radio>().Where(r => r.Group == group)];

    /// <summary>
    /// Handles the arrow keys in a radio group: moves the focus to the next (+1) or the previous (−1) radio of
    /// <paramref name="from"/>'s group, wrapping around at its ends, and selects that radio. Returns false when the group has no
    /// other radio to go to.
    /// </summary>
    public bool StepRadio(Radio from, int direction)
    {
        Touches++;
        var group = GroupOf(from.Group);
        int at = -1;
        for (int i = 0; i < group.Count; i++) if (ReferenceEquals(group[i], from)) at = i;
        if (at < 0 || group.Count < 2) return false;
        var next = group[((at + direction) % group.Count + group.Count) % group.Count];
        SetFocus(next);
        next.Select(this);
        return true;
    }

    /// <summary>Returns whether Tab stops at <paramref name="p"/>: every operable piece except a radio that isn't its group's selected one (the first when none is).</summary>
    bool TabStop(Piece p)
    {
        if (p is not Radio r) return true;
        var group = GroupOf(r.Group);
        var stop = group.FirstOrDefault(g => g.Checked) ?? group.FirstOrDefault();
        return ReferenceEquals(stop, r);
    }

    /// <summary>Gives the focus to <paramref name="p"/> (it must be one of <see cref="Worked"/>), scrolling it into sight.</summary>
    public void SetFocus(Piece? p)
    {
        Touches++;
        Focus = p;
        if (p is not null) Reveal(p);
    }

    void MoveInOrder(int step)
    {
        if (worked.Count == 0) return;
        int at = Focus is null ? -1 : worked.IndexOf(Focus);
        // From the focus, go around the order to the next piece Tab stops at (a radio group once); with no piece but the focus, it stays.
        string? leaving = Focus is Radio r ? r.Group : null;
        for (int k = 1; k <= worked.Count; k++)
        {
            int i = at < 0 ? (step > 0 ? k - 1 : worked.Count - k) : ((at + step * k) % worked.Count + worked.Count) % worked.Count;
            var p = worked[i];
            if (p is Radio g && g.Group == leaving) continue;
            if (!TabStop(p)) continue;
            SetFocus(p);
            return;
        }
    }

    /// <summary>Moves the focus to the nearest operable piece in a direction (the least distance along it, then across it); with none there, nothing moves, and Up and Down then go in order.</summary>
    void MoveToward(int dx, int dy)
    {
        if (Focus is null) { MoveInOrder(+1); return; }
        var from = Focus.Rect;
        var c = new Vector2(from.X + from.Width * 0.5f, from.Y + from.Height * 0.5f);
        Piece? best = null;
        float bestScore = float.PositiveInfinity;
        foreach (var p in worked)
        {
            if (p == Focus) continue;
            var r = p.Rect;
            var pc = new Vector2(r.X + r.Width * 0.5f, r.Y + r.Height * 0.5f);
            float along = dx != 0 ? (pc.X - c.X) * dx : (pc.Y - c.Y) * dy;
            if (along <= 1f) continue;
            // The distance across: how far apart the two pieces are the other way, or nothing when they overlap that way.
            float across = dx != 0
                ? MathF.Max(0f, MathF.Max(r.Y - from.Bottom, from.Y - r.Bottom))
                : MathF.Max(0f, MathF.Max(r.X - from.Right, from.X - r.Right));
            float centreAcross = dx != 0 ? MathF.Abs(pc.Y - c.Y) : MathF.Abs(pc.X - c.X);
            float score = along + across * 4f + centreAcross * 0.25f;
            if (score < bestScore) { bestScore = score; best = p; }
        }
        if (best is not null) SetFocus(best);
        else if (dy != 0) MoveInOrder(dy);
    }

    /// <summary>Scrolls the area <paramref name="p"/> is in so that it is seen whole — its list's whole row when it is in one.</summary>
    void Reveal(Piece p)
    {
        var shown = p.Rect;
        for (var a = p.Parent; a is not null; a = a.Parent)
        {
            if (a.Parent is ListPiece) shown = a.Rect;
            if (a is Scroll s)
            {
                float before = s.Offset;
                s.Reveal(shown);
                if (s.Offset != before) Relayout();
                return;
            }
        }
    }
}

/// <summary>
/// The layers the screens open are drawn in, bottom to top, each a stack of its own (the shape most games' interfaces take):
/// <see cref="Game"/> for what goes with play (the HUD's kin, a board, the Classic game's whole interface), <see cref="Menu"/> for
/// menus and pages over play, <see cref="Modal"/> for what must be answered before anything else (a question, a notice). A screen
/// opened later in a lower layer is still drawn under every screen of a higher one, and the input goes to the top modal screen.
/// </summary>
public enum ScreenLayer
{
    Game,
    Menu,
    Modal,
}
