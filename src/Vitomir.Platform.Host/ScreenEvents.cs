// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Platform.Control;
using Vitomir.Platform.Interface;
using static SDL.SDL3;

namespace Vitomir.Platform.Host;

/// <summary>
/// Passes the window's events to one of the interface framework's screens (the program's menus, a module's screens): the pointer in
/// the picture's pixels, the left button, the wheel, and the keys a screen handles. It also decides which screen takes an event, and
/// draws the HUD and the modules' screens as one list.
/// </summary>
public static class ScreenEvents
{
    /// <summary>
    /// Gives <paramref name="e"/> to <paramref name="screen"/>; <paramref name="toPicture"/> turns the window's coordinates into the
    /// picture's pixels. Returns true when the event was a key press that no screen handles (the caller may handle it itself).
    /// </summary>
    public static bool Take(Screen screen, in SDL_Event e, Func<float, float, (float X, float Y)> toPicture)
    {
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
            {
                var (x, y) = toPicture(e.motion.x, e.motion.y);
                screen.PointerMove(x, y);
                break;
            }
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when e.button.button == BindingNames.SdlLeft:
            {
                var (x, y) = toPicture(e.button.x, e.button.y);
                screen.PointerMove(x, y);
                screen.PointerDown();
                break;
            }
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP when e.button.button == BindingNames.SdlLeft:
                screen.PointerUp();
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
            {
                float turn = e.wheel.direction == SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED ? -e.wheel.y : e.wheel.y;
                if (turn != 0f) screen.Wheel(turn);
                break;
            }
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                screen.Type(Typed(e));   // to a text field being typed in (ours)
                break;
            case SDL_EventType.SDL_EVENT_KEY_DOWN:
                if (Key(e.key.scancode, (e.key.mod & SDL_Keymod.SDL_KMOD_SHIFT) != 0) is { } key)
                {
                    // A held key repeats to move the focus along, but never to back out or to trigger a piece again.
                    if (!e.key.repeat || key is not (UiKey.Escape or UiKey.Enter)) screen.Key(key);
                }
                else return true;
                break;
        }
        return false;
    }

    /// <summary>
    /// Returns what goes over play: the HUD's list (or none), then every screen the modules have open, bottom to top, in one list for the
    /// renderer; null when there is neither.
    /// </summary>
    public static DrawList? Over(DrawList into, DrawList? hud, ScreenService? screens, int width, int height, float scale)
    {
        if (screens is null || screens.Opened.Count == 0 || width <= 0 || height <= 0) return hud;
        into.Begin(width, height);
        if (hud is not null) into.Append(hud);
        foreach (var list in screens.Draw(new UiMetrics(width, height, scale))) into.Append(list);
        return into;
    }

    /// <summary>
    /// Returns the screen a window event goes to, or null for the game's own input. Every event except the window's own goes to the top
    /// modal screen. With the pointer free and no modal screen, the pointer's moves go to the top screen as well as the game (for its
    /// hover), and a press or a wheel turn over one of its interactive pieces (or the release of a press it took) goes to it alone.
    /// </summary>
    public static Screen? Target(ScreenService? screens, bool pointerFree, in SDL_Event e)
    {
        if (screens?.Input is not { } top || IsWindow(e)) return null;
        if (top.Modal) return top;
        if (!pointerFree || !IsPointer(e)) return null;
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                return top;       // its hover (the game's cursor moves too)
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                return top.PressedPiece is not null ? top : null;
            default:
                return top.Hover is not null ? top : null;
        }
    }

    /// <summary>Returns whether an event is one of the window's own (quit, close, focus lost), which go to the game's input whatever is open.</summary>
    public static bool IsWindow(in SDL_Event e) => (SDL_EventType)e.type is SDL_EventType.SDL_EVENT_QUIT
        or SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED or SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST;

    /// <summary>Returns whether <paramref name="e"/> is a pointer event (a move, the left button, the wheel).</summary>
    public static bool IsPointer(in SDL_Event e) => (SDL_EventType)e.type switch
    {
        SDL_EventType.SDL_EVENT_MOUSE_MOTION or SDL_EventType.SDL_EVENT_MOUSE_WHEEL => true,
        SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP => e.button.button == BindingNames.SdlLeft,
        _ => false,
    };

    /// <summary>The text an SDL text event carries.</summary>
    static unsafe string Typed(in SDL_Event e) => SDL3.PtrToStringUTF8(e.text.text, false) ?? "";

    /// <summary>Returns the screen key an SDL key maps to, if any.</summary>
    public static UiKey? Key(SDL_Scancode code, bool shift) => code switch
    {
        SDL_Scancode.SDL_SCANCODE_UP => UiKey.Up,
        SDL_Scancode.SDL_SCANCODE_DOWN => UiKey.Down,
        SDL_Scancode.SDL_SCANCODE_LEFT => UiKey.Left,
        SDL_Scancode.SDL_SCANCODE_RIGHT => UiKey.Right,
        SDL_Scancode.SDL_SCANCODE_TAB => shift ? UiKey.BackTab : UiKey.Tab,
        SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_KP_ENTER => UiKey.Enter,
        SDL_Scancode.SDL_SCANCODE_ESCAPE => UiKey.Escape,
        SDL_Scancode.SDL_SCANCODE_BACKSPACE => UiKey.Backspace,
        _ => null,
    };
}
