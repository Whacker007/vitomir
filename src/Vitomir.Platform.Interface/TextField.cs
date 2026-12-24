// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: a line of text typed into a screen (the developer window's notes first, a request of the levels').
using System.Globalization;
using System.Text;
using System.Numerics;

namespace Vitomir.Platform.Interface;

/// <summary>
/// A line of text the player types (registered as <c>textfield</c>): the data's <see cref="Field"/> in a dark cell, its end shown
/// when it is longer than the cell. A click on it, or Enter or Space while it has the focus, begins the typing
/// (<see cref="Screen.BeginTyping"/>): what is typed is added to the field, Backspace takes off the last letter, Enter ends the typing
/// and fires its action (the file's <c>action</c> and <c>arg</c>; the field holds what was typed), Escape ends it and puts the field
/// back as it was, and Tab, an arrow up or down, or a click elsewhere ends it and keeps what was typed. While it is typed in, a caret
/// stands after the words. The host turns its typing on while <see cref="ScreenService.Typing"/> holds.
/// </summary>
public sealed class TextField : Worked
{
    /// <summary>The name of the data value it shows, and that what is typed is written to.</summary>
    public string Field { get; set; } = "";

    /// <summary>What it shows, dimmed, while it is empty and not being typed in (the data's names in braces filled in).</summary>
    public string Placeholder { get; set; } = "";

    public TextStyle Style { get; set; } = Theme.Styles["value"];

    /// <summary>
    /// The name of a data flag that begins the typing in the field when it is set true (<c>typeOn</c>; Vitomir's own: the developer window opened
    /// for a note), once: the screen sets it false again. Empty for none.
    /// </summary>
    public string TypeOn { get; set; } = "";

    /// <summary>The most letters it holds (a typed line past it is cut there).</summary>
    public int MaxLength { get; set; } = DefaultMaxLength;

    /// <summary>The most letters a field holds unless its file says (<c>max</c>).</summary>
    public const int DefaultMaxLength = 400;

    /// <summary>Its text now.</summary>
    public string Text => Scope.Text(Field);

    protected override Vector2 MeasureContent(Vector2 room) => new(float.IsInfinity(room.X) ? 600f : room.X, Style.Em * 1.6f);

    public override void Activate(Screen screen) => screen.BeginTyping(this);

    public override void Draw(Painter p)
    {
        bool typing = p.Screen.Typing == this, chosen = typing || p.Focused(this) || p.Hovered(this);
        p.Solid(Rect, Theme.Colours["cell"]);
        p.Edge(Rect, typing ? 2f : 1f, Theme.Colours[typing ? "chosenEdge" : chosen ? "buttonEdge" : "cellEdge"]);
        const float pad = 10f;
        var inner = new UiRect(Rect.X + pad, Rect.Y, MathF.Max(0f, Rect.Width - 2 * pad), Rect.Height);
        string text = Text;
        p.PushClip(inner);
        if (text.Length == 0 && !typing) p.Text(Scope.Fill(Placeholder), Style, inner, TextAlign.Start, Theme.Colours["muted"]);
        else
        {
            float width = Letters.Measure(Style.Lettering, text, Style.Em);
            float caret = typing ? 6f : 0f;
            // Text longer than the cell shows its end (where one types), its start cut off at the left.
            var box = width + caret > inner.Width ? inner with { X = inner.Right - width - caret, Width = width + caret } : inner;
            p.Text(text, Style, box, TextAlign.Start, typing ? Theme.Colours["bright"] : null);
            if (typing) p.Solid(new UiRect(box.X + width + 2f, Rect.Y + Rect.Height * 0.2f, 2f, Rect.Height * 0.6f), Theme.Colours["chosenEdge"]);
        }
        p.PopClip();
    }

    /// <summary>
    /// Returns <paramref name="text"/> with <paramref name="typed"/> added, as a field takes it: line breaks and other control characters
    /// left out, and the whole cut at <paramref name="max"/> letters (by text element, so a letter is never cut in two).
    /// </summary>
    public static string Add(string text, string typed, int max)
    {
        var kept = new StringBuilder(text);
        foreach (var r in typed.EnumerateRunes())
            if (!Rune.IsControl(r)) kept.Append(r.ToString());
        var s = kept.ToString();
        var info = new StringInfo(s);
        return info.LengthInTextElements <= max ? s : info.SubstringByTextElements(0, Math.Max(0, max));
    }

    /// <summary>Returns <paramref name="text"/> less its last letter (a whole text element).</summary>
    public static string LessOne(string text)
    {
        var info = new StringInfo(text);
        return info.LengthInTextElements <= 1 ? "" : info.SubstringByTextElements(0, info.LengthInTextElements - 1);
    }
}
