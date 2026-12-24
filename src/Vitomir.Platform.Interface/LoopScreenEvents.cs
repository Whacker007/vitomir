// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Interface;

/// <summary>
/// Passes a game loop's input events (<see cref="LoopInput"/>, the platform's own terms) to the modules' screens, by the same rules
/// as the program's window events (the host's <c>ScreenEvents</c>), for a loop that handles its own input (the Classic game's).
/// The pointer is already in the picture's pixels.
/// </summary>
public static class LoopScreenEvents
{
    /// <summary>
    /// Returns the screen <paramref name="e"/> goes to, or null for the game's own input. Every event except the window's goes to the
    /// top modal screen. With the pointer free and no modal screen, pointer moves go to the top screen as well as to the game (for its
    /// hover), and a press or a wheel turn over one of its operable pieces (or the release of a press it took) goes to it alone.
    /// </summary>
    public static Screen? Target(ScreenService? screens, bool pointerFree, in LoopInput e)
    {
        if (screens?.Input is not { } top || IsWindow(e)) return null;
        if (top.Modal) return top;
        if (!pointerFree || !IsPointer(e)) return null;
        return e.Kind switch
        {
            LoopInputKind.PointerMove => top,
            LoopInputKind.ButtonUp => top.PressedPiece is not null ? top : null,
            _ => top.Hover is not null ? top : null,
        };
    }

    /// <summary>
    /// Gives <paramref name="e"/> to <paramref name="screen"/>: the pointer's position and the left button, the wheel, and the keys a
    /// screen responds to. Returns true when the event was a key press that no screen uses (the caller may handle it itself).
    /// </summary>
    public static bool Take(Screen screen, in LoopInput e)
    {
        switch (e.Kind)
        {
            case LoopInputKind.PointerMove:
                screen.PointerMove(e.X, e.Y);
                break;
            case LoopInputKind.ButtonDown when e.Code == LoopButton.Left:
                screen.PointerMove(e.X, e.Y);
                screen.PointerDown();
                break;
            case LoopInputKind.ButtonUp when e.Code == LoopButton.Left:
                screen.PointerUp();
                break;
            case LoopInputKind.Wheel:
                if (e.DY != 0f) screen.Wheel(e.DY);
                break;
            case LoopInputKind.Text:
                screen.Type(e.Text);   // to the text field being typed in, if any (Vitomir's own)
                break;
            case LoopInputKind.KeyDown:
                if (Key(e) is { } key)
                {
                    // A held key repeats only to move the focus along, never to back out or to activate a piece again.
                    if (!e.Repeat || key is not (UiKey.Escape or UiKey.Enter)) screen.Key(key);
                }
                else return true;
                break;
        }
        return false;
    }

    /// <summary>Returns whether <paramref name="e"/> is one of the window's own events (a quit request, the focus, the size, the position, the pointer entering or leaving), which go to the game whatever is open.</summary>
    public static bool IsWindow(in LoopInput e) => e.Kind is LoopInputKind.Quit or LoopInputKind.FocusGained or LoopInputKind.FocusLost
        or LoopInputKind.Resized or LoopInputKind.PointerEnter or LoopInputKind.PointerLeave || (int)e.Kind > (int)LoopInputKind.PointerLeave;

    /// <summary>Returns whether <paramref name="e"/> is the pointer's (a move, the left button, the wheel).</summary>
    public static bool IsPointer(in LoopInput e) => e.Kind switch
    {
        LoopInputKind.PointerMove or LoopInputKind.Wheel => true,
        LoopInputKind.ButtonDown or LoopInputKind.ButtonUp => e.Code == LoopButton.Left,
        _ => false,
    };

    /// <summary>Returns the screen key that a loop's key corresponds to, if any.</summary>
    public static UiKey? Key(in LoopInput e) => e.Code switch
    {
        LoopScancode.Up => UiKey.Up,
        LoopScancode.Down => UiKey.Down,
        LoopScancode.Left => UiKey.Left,
        LoopScancode.Right => UiKey.Right,
        LoopScancode.Tab => (e.Mods & (LoopMods.LeftShift | LoopMods.RightShift)) != 0 ? UiKey.BackTab : UiKey.Tab,
        LoopScancode.Return or LoopScancode.KeypadEnter => UiKey.Enter,
        LoopScancode.Escape => UiKey.Escape,
        LoopScancode.Backspace => UiKey.Backspace,
        _ => null,
    };
}
