// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;
using Vitomir.Formats;

namespace Vitomir.Engine.Tests;

/// <summary>
/// <b>A d-pad's step through the game's own panes</b> (Vitomir's own): a pane's buttons, check boxes, slots and worn items by their
/// middles, an item grid by its cells and a scroll bar by its two ends; the nearest that way, and none past the edge.
/// </summary>
public class PaneStepTests
{
    const string Nui = """
        name=testpane
        pos=100,50
        element button name=ok pos=10,10 size=20,10
        element icongrid name=grid pos=40,10 size=54,64
        element scrollbar name=bar pos=0,0 size=8,40 vertical=1
        element textbox name=words pos=0,100 size=50,10
        element button name=hidden pos=200,10 size=20,10
        """;

    [Fact]
    public void A_panes_controls_are_its_targets_where_they_are_and_a_grid_is_its_cells()
    {
        var pane = NuiPane.Parse(Nui, "testpane.nui");
        var targets = PaneSteps.Targets(pane, e => e.Name != "hidden").ToList();
        Assert.Contains((120f, 65f), targets);                                            // the button's middle, with the pane's place
        Assert.Equal(4, targets.Count(t => t.X >= 140f && t.X < 194f));                    // two across, two down: 27 by 32 cells
        Assert.Contains((140f + 13.5f, 60f + 16f), targets);
        Assert.Contains((104f, 84f), targets);                                             // the bar's top end, a click there pages up
        Assert.Contains((104f, 56f), targets);
        Assert.DoesNotContain(targets, t => t.Y > 140f);                                   // a text box is nothing to click
        Assert.DoesNotContain(targets, t => t.X > 290f);                                   // what is not on show is left out
    }

    [Fact]
    public void A_step_takes_the_nearest_that_way_and_nothing_beyond_the_edge()
    {
        (float X, float Y)[] targets = [(0, 0), (10, 0), (20, 0), (10, 10), (30, 25)];
        Assert.Equal((20f, 0f), PaneSteps.Next(targets, 10, 0, 1, 0));
        Assert.Equal((10f, 10f), PaneSteps.Next(targets, 10, 0, 0, 1));
        Assert.Null(PaneSteps.Next(targets, 30, 25, 1, 0));
        Assert.Equal((10f, 10f), PaneSteps.Next(targets, 20, 0, 0, 1));                   // up: the nearer, though aside
        Assert.Equal((30f, 25f), PaneSteps.Next(targets, 30, 0, 0, 1));
        Assert.Null(PaneSteps.Next(targets, 0, 0, -1, 0));
    }
}
