// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The room a window has on the desktop, asked for while the display is in another video mode, and whether a full-screen window is kept
// above the taskbar (Vitomir's own). Both come from a run on a three-screen desktop (from the run's log).
namespace Vitomir.Platform.Windowing;

/// <summary>
/// Two rules about the desktop behind full screen (Vitomir's own).
///
/// <para><see cref="UsableOnDesktop"/>: the Display screen's Window row lists the sizes a window can have on the desktop, minus the
/// taskbar. When asked while the game is in a video mode of its own, the display's bounds and usable bounds are <i>that mode's</i>
/// (1600x900 and 1387x900 on a 7680x1440 desktop), and the row offered nothing over 1366x768, not even sizes a few steps below
/// 1600x900. Leaving the mode gives the desktop back, so the room is the desktop's own size minus the taskbar's margins, which are the
/// same thickness in either mode.</para>
///
/// <para><see cref="StaysOnTop"/>: in a video mode of its own on that desktop, the window covered its display exactly and the taskbar was
/// drawn over it all the same (the system's own rectangles in the log: the window 1600x900 at 0,0 on a 1600x900 monitor, and the taskbar
/// 213x900 at 1387,0). The taskbar is a topmost window that the change of mode moves after the game's window has come to the front. So a
/// full-screen window with a mode of its own is kept topmost while it has the keyboard, and released the moment it doesn't.</para>
/// </summary>
public static class DesktopRoom
{
    /// <summary>A margin thicker than this share of the desktop's side isn't a taskbar (Vitomir's own).</summary>
    public const int ThickestBar = 4;

    /// <summary>
    /// Returns the usable part of the display once it is in the desktop's own mode <paramref name="desk"/>, from the
    /// <paramref name="bounds"/> and <paramref name="usable"/> bounds it reports now. Already in the desktop's mode, it is
    /// <paramref name="usable"/> as it is. In another mode, it is the desktop's size minus the four margins the taskbar takes now. <b>A margin
    /// over a quarter of the desktop's side is taken as stale and left out</b>: just after a display left 1600x900, it reported 7680x540
    /// usable out of 7680x1440, with the old mode's height still in it.
    /// </summary>
    public static DisplayRect UsableOnDesktop(ScreenMode desk, DisplayRect bounds, DisplayRect usable)
    {
        int Margin(int thick, int side) => thick <= 0 || thick > side / ThickestBar ? 0 : thick;
        int left = Margin(usable.X - bounds.X, desk.Width), right = Margin(bounds.Right - usable.Right, desk.Width);
        int top = Margin(usable.Y - bounds.Y, desk.Height), bottom = Margin(bounds.Bottom - usable.Bottom, desk.Height);
        return new DisplayRect(bounds.X + left, bounds.Y + top, desk.Width - left - right, desk.Height - top - bottom);
    }

    /// <summary>
    /// Returns whether the window is kept above every other, the taskbar included: when it is full screen, at a video mode of its own, and
    /// holding the keyboard. Borderless full screen changes no mode, so nothing moves the taskbar over it, and it is left as any window is.
    /// </summary>
    public static bool StaysOnTop(bool full, bool ownMode, bool keyboard) => full && ownMode && keyboard;
}
