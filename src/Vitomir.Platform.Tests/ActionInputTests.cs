// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Control;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The actions the bindings make of the host's neutral input: what a game on the one loop will ask at
/// the door, read from <see cref="LoopInput"/> as the program's own input collector reads the window's events.
/// </summary>
public sealed class ActionInputTests
{
    const int W = LoopScancode.W, Up = 82, Escape = LoopScancode.Escape;

    static BindingTable Table(params (string Action, string[] Keys)[] bindings) =>
        BindingTable.Build(bindings.Select(b => KeyValuePair.Create(b.Action, b.Keys)),
                           name => name switch { "W" => W, "Up" => Up, "Mouse Left" => null, _ => null }, code => code.ToString());

    static LoopInput Key(int code, bool down = true, bool repeat = false) =>
        new(down ? LoopInputKind.KeyDown : LoopInputKind.KeyUp) { Code = code, Repeat = repeat };

    [Fact]
    public void An_action_two_keys_work_stays_down_while_either_is_and_a_tap_shorter_than_a_tick_reaches_it()
    {
        var a = new ActionInput(Table(("forward", ["W", "Up"])), 1f, false);
        a.BeginFrame();
        a.Take(Key(W), false, 0, 0);
        a.Take(Key(Up), false, 0, 0);
        a.Take(Key(W, down: false), false, 0, 0);
        Assert.True(a.Down("forward"));
        Assert.True(a.Pressed("forward"));
        a.Take(Key(Up, down: false), false, 0, 0);
        Assert.False(a.Down("forward"));
        Assert.True(a.Held("forward"));          // let go before the tick: the tick still has it
        a.EndTick();
        Assert.False(a.Held("forward"));
        a.BeginFrame();
        Assert.False(a.Pressed("forward"));
        a.Take(Key(W, repeat: true), false, 0, 0);     // a repeat presses nothing
        Assert.False(a.Held("forward"));
    }

    [Fact]
    public void Escape_unbound_opens_the_menu_and_the_focus_lost_lets_go_of_everything()
    {
        var a = new ActionInput(Table(("forward", ["W"])), 1f, false);
        a.BeginFrame();
        a.Take(Key(Escape), false, 0, 0);
        Assert.True(a.Pressed("menu"));
        a.Take(Key(W), false, 0, 0);
        a.Take(new LoopInput(LoopInputKind.FocusLost), false, 0, 0);
        Assert.False(a.Down("forward"));
        a.Take(new LoopInput(LoopInputKind.CloseRequested), false, 0, 0);
        Assert.True(a.QuitAsked);
    }

    [Fact]
    public void The_pointers_motion_looks_swings_or_turns_the_fly_view_and_its_place_is_read_on_the_picture()
    {
        var a = new ActionInput(Table(("orbitCamera", ["W"])), 0.5f, invertY: false, orbitAction: "orbitCamera");
        var move = new LoopInput(LoopInputKind.PointerMove) { DX = 4, DY = 2, X = 150, Y = 60 };
        a.Take(move, looking: true, 0, 0);
        Assert.Equal(new Vector2(-2, -1), a.TakeLook());
        Assert.Equal(Vector2.Zero, a.TakeLook());
        a.OrbitAllowed = true;
        a.Take(Key(W), false, 0, 0);
        a.Take(move, looking: true, 0, 0);
        Assert.Equal((new Vector2(-2, -1), 0f), a.TakeOrbit());
        a.Flying = true;
        a.Take(move, looking: true, 0, 0);
        a.Take(new LoopInput(LoopInputKind.Wheel) { DY = 1 }, false, 0, 0);       // no binding takes it: it zooms
        Assert.Equal((new Vector2(-2, -1), 1f), a.TakeFlyLook());
        a.SetPicture(100, 50, 200, 100, 2f);
        a.Take(move, looking: false, 400, 200);
        Assert.Equal(new Vector2(0.25f, 0.1f), a.Pointer);
        Assert.Equal(2f, a.Aspect);
    }
}
