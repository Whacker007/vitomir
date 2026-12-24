// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Interface.Tests;

/// <summary>
/// A line of text typed into a screen (Vitomir's own; the developer window's notes): a click or Enter begins the typing, typed text and
/// Backspace change the field, Enter ends it and fires the field's action, Escape puts it back, Tab or a click elsewhere keeps it; the
/// field cuts what is typed at its length and leaves control characters out; the loop's typed text reaches it through the screens.
/// </summary>
public sealed class TextFieldTests
{
    const string Note = """
        {
          "title": "Note", "modal": true, "back": "close",
          "root": { "type": "column", "gap": 10, "children": [
            { "type": "textfield", "id": "note", "bind": "note", "placeholder": "A note for {place}", "action": "pin", "arg": "7", "max": 12, "width": 600 },
            { "type": "button", "id": "other", "text": "Other", "action": "other" }
          ] }
        }
        """;

    static Screen Laid()
    {
        var s = new ScreenLoader().Parse(Note, "note");
        s.Data.Set("note", "").Set("place", "the gate");
        s.Layout(new UiMetrics(2560, 1440));
        return s;
    }

    [Fact]
    public void A_click_begins_the_typing_and_Enter_gives_the_line_to_its_action()
    {
        var s = Laid();
        var field = (TextField)s.Find("note")!;
        Assert.Null(s.Typing);
        Fixtures.Click(s, field);
        Assert.Same(field, s.Typing);
        Assert.Same(field, s.Focus);
        Assert.Empty(s.TakeActions());                // beginning to type fires nothing
        s.Type("The ");
        s.Type("wall");
        s.Key(UiKey.Backspace);
        s.Key(UiKey.Space);                           // Space comes as typed text, not as a key, while it is typed in
        Assert.Equal("The wal", s.Data.Text("note"));
        s.Key(UiKey.Enter);
        Assert.Null(s.Typing);
        var acted = s.TakeActions().Single();
        Assert.Equal(("pin", "7"), (acted.Name, acted.Argument));
        Assert.Equal("The wal", s.Data.Text("note"));
    }

    [Fact]
    public void Escape_puts_the_line_back_and_Tab_or_a_click_elsewhere_keeps_it()
    {
        var s = Laid();
        var field = (TextField)s.Find("note")!;
        s.Data.Set("note", "kept");
        Assert.Same(field, s.Focus);                 // the first piece has the focus
        s.Key(UiKey.Enter);                           // Enter on the field begins the typing
        Assert.Same(field, s.Typing);
        s.Type(" more");
        s.Key(UiKey.Escape);                          // as it was; the screen's back is not fired
        Assert.Null(s.Typing);
        Assert.Equal("kept", s.Data.Text("note"));
        Assert.Empty(s.TakeActions());

        s.Key(UiKey.Space);                           // Space on the field begins it too
        s.Type("!");
        s.Key(UiKey.Tab);                             // kept, and the focus moves on
        Assert.Null(s.Typing);
        Assert.Equal("kept!", s.Data.Text("note"));
        Assert.Equal("other", s.Focus?.Id);

        Fixtures.Click(s, field);
        s.Type("?");
        Fixtures.Click(s, s.Find("other")!);          // a click elsewhere: kept, and the other piece works as ever
        Assert.Null(s.Typing);
        Assert.Equal("kept!?", s.Data.Text("note"));
        Assert.Equal(["other"], s.TakeActions().Select(a => a.Name));
        s.Key(UiKey.Escape);                          // no longer typing: Escape backs out
        Assert.Equal(["close"], s.TakeActions().Select(a => a.Name));
    }

    [Fact]
    public void The_field_cuts_at_its_length_by_letter_and_leaves_control_characters_out()
    {
        var s = Laid();
        Fixtures.Click(s, s.Find("note")!);
        s.Type("line\r\none\t");
        Assert.Equal("lineone", s.Data.Text("note"));
        s.Type("Švanda é👍x"); // to 12 letters: an emoji is one letter and never cut in two
        Assert.Equal("lineoneŠvand", s.Data.Text("note"));
        Assert.Equal("ab", TextField.Add("a", "b", 5));
        Assert.Equal("a👍", TextField.LessOne("a👍b"));
        Assert.Equal("a", TextField.LessOne("a👍"));
        Assert.Equal("", TextField.LessOne(""));
        Assert.Equal("", TextField.Add("", "\u0001\u0007", 5));
    }

    [Fact]
    public void Without_a_field_typed_in_text_and_Backspace_change_nothing()
    {
        var s = Laid();
        s.Type("lost");
        s.Key(UiKey.Backspace);
        Assert.Equal("", s.Data.Text("note"));
        Assert.Empty(s.TakeActions());
    }

    [Fact]
    public void The_loops_typed_text_and_Backspace_reach_the_field_through_the_screens()
    {
        var s = Laid();
        Fixtures.Click(s, s.Find("note")!);
        Assert.False(LoopScreenEvents.Take(s, new LoopInput(LoopInputKind.Text) { Text = "gate" }));
        Assert.False(LoopScreenEvents.Take(s, new LoopInput(LoopInputKind.KeyDown) { Code = LoopScancode.Backspace }));
        Assert.Equal("gat", s.Data.Text("note"));
        Assert.Equal(UiKey.Backspace, LoopScreenEvents.Key(new LoopInput(LoopInputKind.KeyDown) { Code = LoopScancode.Backspace }));
    }
}
