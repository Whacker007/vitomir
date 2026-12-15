// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Core;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// The scripts' timers kept by the game's platform world (Vitomir's own): a script's `SetTimer` is a timer on the place's own clock
/// there, with the script's GUID, the id and the four floats as its arguments, to the bit; `KillTimer` takes out what it names;
/// a timer comes due on the scripts' clock and is taken; leaving the place leaves none behind in the world. The replays and the
/// story sweeps prove the order and the firing against 1.1's rules; this pins where they live.
/// </summary>
[Collection("scripts")]
public class ScriptTimersWorldTests(Scripts s)
{
    [Fact]
    public void A_script_s_timers_are_the_world_s_on_the_place_s_clock_and_go_when_taken_or_killed()
    {
        s.Ready();
        using var files = new GameFiles(GameFiles.Locate()!);
        var location = Location.Load(files, "l1_tol4");
        var scenes = new CodexScenes(s.Runtime!);
        scenes.Enter(location);
        var world = location.Guids.Platform;
        var place = world.PlaceOf(location);
        int before = world.Timers.ClockedCount(place);

        object Call(string key, params object[] args) => s.Engine.get(new object[] { key, null!, args });
        static object I(int v) => java.lang.Integer.valueOf(v);
        static object F(float v) => java.lang.Float.valueOf(v);
        const int script = 0x7ffffff0;                                       // nobody's: taken when due, run by no one
        Call("Codex.SetTimer", I(script), I(1500), I(4), F(0.1f), F(2f), F(3f), F(4f));
        Call("Codex.SetTimer", I(script), I(250), I(5), F(0f), F(0f), F(0f), F(0f));
        Call("Codex.SetTimer", I(script), I(9000), I(6), F(0f), F(0f), F(0f), F(0f));

        var mine = world.Timers.Clocked(place).Where(t => t.Args.Owner == script).ToList();
        Assert.Equal([4L, 5L, 6L], mine.Select(t => t.Args.Id));              // in the order set
        Assert.All(mine, t => Assert.Equal("classic:script", t.Kind));
        Assert.Equal((double)0.1f, mine[0].Args.A);                           // a float's value, to the bit
        Assert.Equal((double)(0f + 1500 / 1000f), mine[0].Due);

        Assert.True(((java.lang.Boolean)Call("Codex.KillTimer", I(script), I(6))).booleanValue());
        Assert.Equal(before + 2, world.Timers.ClockedCount(place));

        scenes.StepThings(0.3f);                                              // the scripts' clock to 0.3 s
        scenes.StepTimers(0.3f);
        Assert.Equal([4L], world.Timers.Clocked(place).Where(t => t.Args.Owner == script).Select(t => t.Args.Id));

        scenes.Leave();
        Assert.Equal(0, world.Timers.ClockedCount(place));                    // the place's list put aside: none left in the world
    }

    /// <summary>
    /// A place left keeps its timers in the world while the party is away, on its stopped clock: back again, they are the
    /// place's list as it was, those that came due while away dropped (1.1 throws away a timer whose thing is not in the party's
    /// place). Forgotten (its chronicle thrown away), they go.
    /// </summary>
    [Fact]
    public void A_place_left_keeps_its_timers_in_the_world_and_has_them_back_with_what_fell_due_away_dropped()
    {
        s.Ready();
        using var files = new GameFiles(GameFiles.Locate()!);
        var location = Location.Load(files, "l1_tol4");
        var scenes = new CodexScenes(s.Runtime!);
        scenes.Enter(location);
        var world = location.Guids.Platform;
        var place = world.PlaceOf(location);
        object Call(string key, params object[] args) => s.Engine.get(new object[] { key, null!, args });
        static object I(int v) => java.lang.Integer.valueOf(v);
        static object F(float v) => java.lang.Float.valueOf(v);
        const int script = 0x7ffffff0;
        Call("Codex.SetTimer", I(script), I(1000), I(1), F(0f), F(0f), F(0f), F(0f));
        Call("Codex.SetTimer", I(script), I(60000), I(2), F(0f), F(0f), F(0f), F(0f));

        scenes.Leave(0, keep: true);
        Assert.True(scenes.Waiting(location));
        Assert.Equal([1L, 2L], world.Timers.Clocked(place).Where(t => t.Args.Owner == script).Select(t => t.Args.Id));   // still the place's

        // Away five seconds on the game's clock: the 1 s timer fell due while away and goes; the 60 s one waits on.
        location.Milliseconds += 5000;
        scenes.Enter(location);
        Assert.Equal([2L], world.Timers.Clocked(place).Where(t => t.Args.Owner == script).Select(t => t.Args.Id));

        scenes.Leave(0, keep: true);
        scenes.Forget(location);
        Assert.Equal(0, world.Timers.ClockedCount(place));
    }
}
