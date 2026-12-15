// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The camera's point of interest climbs a stair rather than hopping up it (Vitomir's own; <see cref="StepEase"/>, the rule
/// <see cref="WorldCamera.SmoothSteps"/> uses). A walker's height changes by a riser (0.17 m, 12.24 units) in the tick it
/// crosses a riser's line. These pin the rule: the tick of the riser shows no jump; a run up a flight is followed as a
/// climb whose every tick rises less than a third of a riser; ground simply walked up is followed exactly; a walker who
/// stops comes to stand on the step; coming down is eased the same way; a fall or a move by a script is followed as it is.
/// (Taken from the cell levels' walker easing, which went with Classic's cooked levels.)
/// </summary>
public class StepEaseTests
{
    const float Riser = 12.24f, Tread = 24f, Tick = 1f / 60f;

    [Fact]
    public void The_tick_a_riser_is_crossed_shows_no_jump()
    {
        float lift = StepEase.Next(0f, new Vector3(0, 0, 0), new Vector3(0, 0, Riser), 0f);
        Assert.Equal(0f, Riser + lift, 4);          // shown where it was shown the tick before
    }

    [Fact]
    public void A_run_up_a_flight_is_shown_as_a_climb()
    {
        // Christof runs 300 units a second up twelve steps: his true height goes up a riser at a time
        float lift = 0f, shownBefore = 0f, worst = 0f;
        var at = new Vector3(0, 0, 0);
        for (int tick = 0; tick < 60; tick++)
        {
            float x = at.X + 300f * Tick;
            var to = new Vector3(x, 0, MathF.Min(MathF.Floor(x / Tread), 12f) * Riser);
            lift = StepEase.Next(lift, at, to, Tick);
            float shown = to.Z + lift;
            worst = MathF.Max(worst, MathF.Abs(shown - shownBefore));
            Assert.InRange(lift, -Riser - 0.01f, 0f);       // never more than a riser behind, never ahead
            (at, shownBefore) = (to, shown);
        }
        Assert.True(worst < Riser / 3f, $"the shown height rose {worst:0.00} units in one tick");
        Assert.Equal(12f * Riser, at.Z, 3);
    }

    [Fact]
    public void Ground_a_walker_walks_up_is_followed_exactly()
    {
        // a street rising one in three: no step in it
        float lift = 0f;
        var at = new Vector3(0, 0, 0);
        for (int tick = 0; tick < 30; tick++)
        {
            var to = at + new Vector3(5f, 0, 5f / 3f);
            lift = StepEase.Next(lift, at, to, Tick);
            Assert.Equal(0f, lift);
            at = to;
        }
    }

    [Fact]
    public void A_walker_who_stops_on_a_step_comes_to_stand_on_it()
    {
        var on = new Vector3(0, 0, Riser);
        float lift = StepEase.Next(0f, new Vector3(0, 0, 0), on, 0f);
        for (int tick = 0; tick < 16; tick++) lift = StepEase.Next(lift, on, on, Tick);      // a little over a quarter of a second
        Assert.Equal(0f, lift);
    }

    [Fact]
    public void Coming_down_is_eased_the_same_way()
    {
        float lift = StepEase.Next(0f, new Vector3(0, 0, Riser), new Vector3(0, 0, 0), 0f);
        Assert.Equal(Riser, lift, 4);               // shown still up on the step
        lift = StepEase.Next(lift, new Vector3(0, 0, 0), new Vector3(10f, 0, 0), Tick);
        Assert.Equal(Riser - 10f * StepEase.Slope - Tick * StepEase.Settle, lift, 3);
    }

    [Fact]
    public void A_fall_or_a_move_by_a_script_is_shown_as_it_is()
    {
        Assert.Equal(0f, StepEase.Next(-5f, new Vector3(0, 0, 100f), new Vector3(0, 0, 100f - StepEase.MaxStep - 1f), Tick));
        Assert.Equal(0f, StepEase.Next(-5f, new Vector3(0, 0, 0), new Vector3(StepEase.Put + 1f, 0, Riser), Tick));
    }
}
