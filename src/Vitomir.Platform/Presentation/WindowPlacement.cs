// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The borderless window, for the platform: the arithmetic and the rules of the centered window, kept here (not in the program) so that
// they are tested without a display.
using System.Globalization;

namespace Vitomir.Platform.Presentation;

/// <summary>A rectangle of the desktop in the system's window coordinates: its corner and its size.</summary>
public readonly record struct DisplayRect(int X, int Y, int Width, int Height)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height} at {X},{Y}");
}

/// <summary>
/// <b>The centered window (Vitomir's own; from the earlier program, moved into the platform).</b> A desktop may be one wide display
/// (several screens that the system presents as one, 7680x1440) with the taskbar at one side; the game is then wanted at 2560x1440,
/// windowed and centered on the display, whatever the taskbar's place and width, and on top of the rest. So the window has no title bar,
/// its inside is the size asked for, and it stands at the center of the display's <b>whole</b> bounds (SDL's <c>SDL_GetDisplayBounds</c>,
/// including the taskbar's part, not its usable bounds), exactly over the middle screen, and it is kept above every other window, the
/// taskbar included, while it has the input focus (<see cref="OnTop"/>). The part that asks SDL is the program's
/// (<c>Vitomir.Platform.Host.WindowKeeper</c>).
/// </summary>
public static class WindowPlacement
{
    /// <summary>
    /// Returns a window <paramref name="width"/> by <paramref name="height"/> at the center of <paramref name="bounds"/>, the display's whole
    /// bounds; a size larger than the display in either dimension is cut to the display's. On 7680x1440, a 2560x1440 window is at 2560,0.
    /// </summary>
    public static DisplayRect Centre(DisplayRect bounds, int width, int height)
    {
        int w = Math.Min(width, bounds.Width), h = Math.Min(height, bounds.Height);
        return new DisplayRect(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
    }

    /// <summary>
    /// Returns whether a window with no title bar is kept above every other window, the taskbar included, given whether it has the input
    /// focus: on top while it has it, and not when it doesn't, so that another program brought forward with Alt+Tab isn't covered by the game.
    /// </summary>
    public static bool OnTop(bool focused) => focused;

    /// <summary>Returns the log's line for a centered window that was made: where it went, and why it is smaller than asked when the display is.</summary>
    public static string Describe(int width, int height, DisplayRect placed, DisplayRect display, string displayName)
    {
        string on = displayName.Length > 0 ? $" on {displayName}" : "";
        string where = string.Create(CultureInfo.InvariantCulture, $"at {placed.X},{placed.Y}{on} ({display.Width}x{display.Height} at {display.X},{display.Y})");
        return (placed.Width, placed.Height) == (width, height)
            ? $"window: centred, no title bar, {width}x{height} {where}"
            : $"window: centred, no title bar, {placed.Width}x{placed.Height} {where}, the display being smaller than the {width}x{height} asked";
    }
}
