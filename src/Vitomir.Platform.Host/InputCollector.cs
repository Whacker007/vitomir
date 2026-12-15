// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using SDL;
using Vitomir.Platform.Control;
using Vitomir.Platform.Modules;
using static SDL.SDL3;

namespace Vitomir.Platform.Host;

/// <summary>
/// Turns the window's events into the simulation's actions: keys and mouse buttons, through the player's bindings, into held
/// <see cref="Buttons"/> and a move, and the mouse's motion into a look. A frame may hold several ticks or none; the look gathered over
/// a frame goes to the first tick it steps, so nothing is lost or counted twice, and the recording holds exactly what each tick was
/// given. The pointer is kept as its place on the picture (<see cref="SetPicture"/>), with the picture's shape. While the pointer is
/// free (<see cref="PointerFree"/>), a source bound to <see cref="BindingTable.PointerClick"/> triggers only the click, and while it is
/// captured, only its other action, so the click and the attack on Mouse Left never mix.
/// </summary>
public sealed unsafe class InputCollector
{
    /// <summary>Stealth's toggle (a press).</summary>
    public const string StealthAction = PlatformSettings.StealthAction;

    readonly Action<string>? say;

    /// <summary>The actions the bindings make from the input (the platform's; what a game on the one loop asks for at the door).</summary>
    public ActionInput Actions { get; }

    /// <summary>
    /// Whether the pointer is free (the cursor shows and the view holds still): a source bound to <see cref="BindingTable.PointerClick"/>
    /// then triggers only the click; while captured, only its other action.
    /// </summary>
    public bool PointerFree { get => Actions.PointerFree; set => Actions.PointerFree = value; }

    /// <summary>Whether the orbit camera may be swung (in third person, with the pointer captured, no menu open, and no fly view).</summary>
    public bool OrbitAllowed { get => Actions.OrbitAllowed; set => Actions.OrbitAllowed = value; }

    /// <summary>Whether the fly view is on: the mouse turns it and nothing else.</summary>
    public bool Flying { get => Actions.Flying; set => Actions.Flying = value; }

    /// <summary>Whether the orbit camera's key is held now.</summary>
    public bool OrbitHeld => Actions.OrbitHeld;

    /// <summary>Returns the orbit camera's swing, and the wheel turns no binding took, since they were last taken.</summary>
    public (Vector2 Look, float Wheel) TakeOrbit() => Actions.TakeOrbit();

    /// <summary>The pointer's place on the picture, 0 to 1.</summary>
    public Vector2 Pointer => Actions.Pointer;

    /// <summary>Sets the picture's place in the window (in window coordinates) and its shape.</summary>
    public void SetPicture(float x, float y, float width, float height, float pictureAspect) => Actions.SetPicture(x, y, width, height, pictureAspect);

    public void CentrePointer() => Actions.CentrePointer();

    public InputCollector(PlatformSettings settings, Action<string>? say = null)
    {
        this.say = say;
        Actions = new ActionInput(SdlKeys.Table(settings.Bindings), settings.MouseSensitivity, settings.InvertY, PlatformSettings.OrbitAction);
        Apply(settings);
    }

    /// <summary>Applies the player's bindings and the mouse settings from <paramref name="settings"/>, logs them, and releases everything.</summary>
    public BindingTable Apply(PlatformSettings settings)
    {
        var table = SdlKeys.Table(settings.Bindings);
        foreach (var problem in table.Problems) say?.Invoke($"bindings: {problem}");
        // Names every action, with an unbound one as "none" (the toggled actions are unbound by default).
        say?.Invoke("bindings: " + SdlKeys.Describe(table, settings.Bindings.Keys));
        // Every key that triggers more than one action, with all of them.
        if (SdlKeys.DescribeShared(table) is { Length: > 0 } shared) say?.Invoke("bindings: keys shared: " + shared);
        Actions.Apply(table, settings.MouseSensitivity, settings.InvertY);
        return table;
    }

    public BindingTable Table => Actions.Table;

    /// <summary>Releases everything (a menu opened, or the bindings changed).</summary>
    public void ReleaseAll() => Actions.ReleaseAll();

    /// <summary>Returns the binding source an event presses, or null (for a repeat, a release or a motion).</summary>
    public static InputSource? SourceOf(in SDL_Event e) => (SDL_EventType)e.type switch
    {
        SDL_EventType.SDL_EVENT_KEY_DOWN when !e.key.repeat => InputSource.Key((int)e.key.scancode),
        SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN => InputSource.Mouse(e.button.button),
        SDL_EventType.SDL_EVENT_MOUSE_WHEEL when WheelTurn(e) != 0f => InputSource.Wheel(WheelTurn(e) > 0f ? 1 : -1),
        _ => null,
    };

    static float WheelTurn(in SDL_Event e) => e.wheel.direction == SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED ? -e.wheel.y : e.wheel.y;

    /// <summary>Returns whether a host-level action (menu, screenshot) went down during this frame's events.</summary>
    public bool Pressed(string action) => Actions.Pressed(action);

    public bool QuitAsked => Actions.QuitAsked;

    /// <summary>Begins a frame: the presses of the last one are forgotten.</summary>
    public void BeginFrame() => Actions.BeginFrame();

    /// <summary>
    /// Takes one of the window's events, made neutral (the wheel's turn as the player sees it, with a flipped wheel turned back), for the
    /// actions. <paramref name="looking"/>: the pointer is captured and its motion looks around.
    /// </summary>
    public void Take(in SDL_Event e, bool looking, int windowWidth, int windowHeight)
    {
        if (Vitomir.Platform.Render.Classic.SdlEvents.From(e) is not { } neutral) return;
        if (neutral.Kind == LoopInputKind.Wheel) neutral = neutral with { DY = WheelTurn(e) };
        Actions.Take(neutral, looking, windowWidth, windowHeight);
    }
}
