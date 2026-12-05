// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **A script's floating text as 1.1 puts it up** (`Codex.DisplayFloatText`): the native passes the
/// floating text one number short, so the script's x is the pane's lines, its y where the pane stands across, its scroll
/// speed where it stands up the screen, and nothing rises. Age of Redemption's lines are written against exactly that.
/// </summary>
public class ScriptedCaptionTests
{
    static int Measure(string font, string text) => text.Length * 7;

    [Fact]
    public void Age_of_Redemptions_lines_stand_at_the_left_one_under_another_and_do_not_rise()
    {
        // `DisplayFloatText(me, "Blood Type: …", 0, 0, 10, 1000, 0, 0, 180)` and its neighbours at 200 and 170.
        var top = Captions.Scripted("Blood Attributes", 0, 0, 10, 1000, 0, 0, 200, Measure, nowMs: 5000)!;
        var next = Captions.Scripted("Blood Type: A", 0, 0, 10, 1000, 0, 0, 180, Measure, nowMs: 5000)!;
        Assert.Equal((10f, 200f), (top.X, top.Y));
        Assert.Equal((10f, 180f), (next.X, next.Y));
        Assert.Equal(0, top.Lines);
        Assert.Equal(0f, top.Rise);
        Assert.Equal(top.PenY(12), top.PenYAt(12, 5900));
        Assert.Equal("DefaultFont", top.Font);
        Assert.False(top.Over(6000));
        Assert.True(top.Over(6001));
    }

    [Fact]
    public void The_font_is_by_its_size_and_the_rest_are_the_default()
    {
        Assert.Equal("DefaultFont10", Captions.Scripted("a", 10, 0, 0, 1, 0, 0, 0, Measure, 0)!.Font);
        Assert.Equal("DefaultFont15", Captions.Scripted("a", 15, 0, 0, 1, 0, 0, 0, Measure, 0)!.Font);
        Assert.Equal("DefaultFont20", Captions.Scripted("a", 20, 0, 0, 1, 0, 0, 0, Measure, 0)!.Font);
        Assert.Equal("DefaultFont", Captions.Scripted("a", 12, 0, 0, 1, 0, 0, 0, Measure, 0)!.Font);
    }

    [Fact]
    public void The_scripts_x_is_the_panes_lines_a_negative_place_is_far_off_and_nothing_empty_goes_up()
    {
        var c = Captions.Scripted("words", 0, 2, -1, 1000, 100, 100, 50, Measure, 0)!;
        Assert.Equal(2, c.Lines);
        Assert.Equal(4294967295f, c.X);
        Assert.Equal(35f, c.Width);
        Assert.Null(Captions.Scripted("", 0, 0, 0, 1000, 0, 0, 0, Measure, 0));
        Assert.Equal(640f, Captions.Scripted(new string('w', 200), 0, 0, 0, 1000, 0, 0, 0, Measure, 0)!.Width);
    }

    [Fact]
    public void A_script_taking_every_floating_text_down_takes_the_end_text_too()
    {
        var captions = new Captions();
        var hold = new EndTextHold(captions);
        hold.Put(Captions.EndText("Christof has died!", "Press Esc to load saved game.", 120, 0));
        captions.Add(Captions.Scripted("Ammo: 4", 0, 0, 10, 1000, 0, 0, 200, Measure, 0)!);
        hold.AllDown();
        Assert.Empty(captions.Up);
        Assert.False(hold.Up);
    }
}
