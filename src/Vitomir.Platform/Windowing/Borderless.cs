// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A window with no title bar at a chosen size, in the middle of its display (Vitomir's own; 1.1 has nothing like it, since its window is
// its video mode). A wide desktop can be one 7680x1440 desktop (three screens that Windows sees as a single display) with the taskbar at
// the far right, and the game can run windowed and centered at 2560x1440 with no title bar, whatever the taskbar's position, and on top
// of the taskbar. The part that asks SDL is `Vitomir.Platform.Render/Windowing/BorderlessHost.cs`; everything here is rules and
// arithmetic, so it is tested without a display.

namespace Vitomir.Platform.Windowing;

/// <summary>A display as SDL reports it for a borderless window: its name, its <b>whole</b> bounds (<c>SDL_GetDisplayBounds</c>, including the taskbar's part), and whether it is the primary one.</summary>
public sealed record DisplayBounds(string Name, DisplayRect Bounds, bool Primary);

/// <summary>
/// The borderless window (Vitomir's own). With <c>[window] borderless = 2560x1440</c> in the player's <c>vitomir.ini</c> (a setting of the
/// machine), or <c>--borderless 2560x1440</c> for one run, the window is made with no decorations, its inside exactly that size, at the
/// center of its display's whole bounds, so that the taskbar's position doesn't move it. When the setting is absent or <c>off</c>, the
/// window is as it always was (<see cref="FullScreen.Start"/>). What decides, first to last (<see cref="Start"/>):
/// <list type="number">
/// <item>a replay is a window at its recording's size, whatever else is said;</item>
/// <item><c>--borderless WxH</c> is borderless at that size, over <c>--fullscreen</c>, <c>--window</c> and <c>--size</c> on the same
/// command line; <c>--borderless off</c> is the window as it always was, ignoring the ini's key for the run;</item>
/// <item><c>--size</c>, <c>--window</c> or <c>--fullscreen</c> on the command line: as they always were, ignoring the ini's key for the
/// run;</item>
/// <item><c>[window] borderless = WxH</c>: borderless, for an ordinary run and a test harness run alike, and over <c>[window] fullscreen</c>
/// (which is on when absent);</item>
/// <item>a first start — nothing kept of how the window is made (<see cref="NothingKept"/>), not a test harness run — on a desktop of
/// several screens side by side, wider than <see cref="SeveralScreens"/>:1 (NVIDIA Surround, AMD Eyefinity, which show the system one
/// display): borderless at one screen's size in its middle (<see cref="OneScreen"/>: 2560x1440 on 7680x1440), so that the first start
/// draws one screen's pixels, not three. Unlike the setting's window, such a run keeps what the player chooses from it (the Display
/// screen or page, Alt+Enter), and from then on that is how the window is made; until then, only its place is written, so each start is
/// the same;</item>
/// <item>otherwise, as it always was.</item>
/// </list>
/// A borderless window's place is worked out at each start; for the key's and the flag's window it is never written, and nothing else in
/// <c>[window]</c> is written by such a run either, so the kept window and full-screen state are still there when the key is taken out
/// again. The first start's guard alone is a kept run, as the first start it stands in for.
/// </summary>
public static class Borderless
{
    /// <summary>The key in <see cref="WindowPlacement.Section"/> (Vitomir's own): <c>WxH</c>, or <see cref="OffWord"/>.</summary>
    public const string Key = "borderless";

    /// <summary>The word for no borderless window (Vitomir's own); <c>0</c>, <c>no</c> and <c>false</c> are read the same way.</summary>
    public const string OffWord = "off";

    /// <summary>
    /// Parses a borderless size as written: <c>WxH</c> (read as <see cref="FullScreen.ParseMode"/> reads a mode, at least
    /// <see cref="FullScreen.MinWidth"/> x <see cref="FullScreen.MinHeight"/>) for that size, or <see cref="OffWord"/> for none
    /// (<paramref name="size"/> null). Returns false for anything else.
    /// </summary>
    public static bool Parse(string? text, out ScreenMode? size)
    {
        size = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (text.Trim().ToLowerInvariant() is OffWord or "0" or "no" or "false") return true;
        if (text.Trim().Equals(FullScreen.DesktopWord, StringComparison.OrdinalIgnoreCase)) return false;   // a size, not the desktop's
        if (!FullScreen.ParseMode(text, out var mode) || mode is null) return false;
        size = mode;
        return true;
    }

    /// <summary>Returns what <paramref name="keys"/>' <c>[window] borderless</c> keeps: the size, or null when absent, off or unreadable.</summary>
    public static ScreenMode? Read(WindowKeys keys) => Parse(keys[Key], out var size) ? size : null;

    /// <summary>Returns the name of the display the window was last kept on (<c>[window] display</c>), or null.</summary>
    public static string? KeptDisplay(WindowKeys keys) =>
        keys["display"] is { } name && !string.IsNullOrWhiteSpace(name) ? name.Trim() : null;

    /// <summary>
    /// Returns how the window is made: <paramref name="asToday"/> (what <see cref="FullScreen.Start"/> decided), or borderless at a size
    /// (<see cref="WindowStart.Borderless"/>), not restored, not kept, and not full screen. <paramref name="flag"/> is <c>--borderless</c>'s
    /// value as given (null when not given; one that can't be read counts as not given), and <paramref name="kept"/> is the ini's
    /// (<see cref="Read"/>). The order is the class's.
    /// </summary>
    public static WindowStart Start(WindowStart asToday, ScreenMode? kept, string? flag, bool replaying,
                                    bool sizeFlag, bool windowFlag, bool fullscreenFlag, ScreenMode? oneScreen = null)
    {
        if (replaying) return asToday;
        if (flag is not null && Parse(flag, out var asked))
            return asked is { } a ? Make(a, "--borderless") : asToday;
        if (sizeFlag || windowFlag || fullscreenFlag) return asToday;
        if (kept is { } k) return Make(k, "[window] borderless");
        // A first start's guard keeps what the player then chooses, as the first start it stands in for does.
        return oneScreen is { } one ? Make(one, "a first start on a desktop of several screens side by side: one screen's size") with { Keep = true } : asToday;
    }

    /// <summary>Wider than this many times its height, a desktop is taken to be several screens side by side: one screen is at most 32:9 (3.6).</summary>
    public const float SeveralScreens = 4f;

    /// <summary>
    /// A first start's window on a desktop of several screens side by side (Vitomir's own): a 16:9 window of the desktop's height,
    /// cut to one screen's width when that is narrower (the desktop's width over the screens it holds, counted as 16:9 ones) — 2560x1440
    /// on three 2560x1440 screens, 1920x1200 on three 1920x1200 ones, 2560x1440 on three 3440x1440 ones. Null for a desktop no wider
    /// than <see cref="SeveralScreens"/> times its height, which is one screen (or two, which can't be told from one 32:9 screen).
    /// </summary>
    public static ScreenMode? OneScreen(int width, int height)
    {
        if (height <= 0 || width <= SeveralScreens * height) return null;
        float wide = height * 16f / 9f;
        int screens = Math.Max(2, (int)MathF.Round(width / wide));
        int w = (int)MathF.Min(width / (float)screens, wide) & ~1;
        return new ScreenMode(w, height);
    }

    /// <summary>
    /// Whether <paramref name="keys"/> (<c>[window]</c>) keep nothing of how the window is made — no full screen key, no mode, no
    /// borderless size — as at a first start, or after starts in which the player chose nothing.
    /// </summary>
    public static bool NothingKept(WindowKeys keys) => keys[FullScreen.OnKey] is null && keys[FullScreen.ModeKey] is null && keys[Key] is null;

    static WindowStart Make(ScreenMode size, string why) => new(false, false, false, null, why) { Borderless = size };

    /// <summary>
    /// Returns a window of <paramref name="size"/> at the center of <paramref name="bounds"/>, the display's whole bounds; a size larger than
    /// the display in either dimension is cut to the display's. On 7680x1440, a 2560x1440 window is at 2560,0.
    /// </summary>
    public static DisplayRect Centre(DisplayRect bounds, ScreenMode size)
    {
        int w = Math.Min(size.Width, bounds.Width), h = Math.Min(size.Height, bounds.Height);
        return new DisplayRect(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
    }

    /// <summary>
    /// Returns the display a borderless window opens on: the one the window was last kept on (<paramref name="keptDisplay"/>, by name) when
    /// it is connected, or else the primary, or else the first; null when SDL reports none.
    /// </summary>
    public static DisplayBounds? Display(IReadOnlyList<DisplayBounds> displays, string? keptDisplay) =>
        (keptDisplay is null ? null : displays.FirstOrDefault(d => d.Name == keptDisplay))
        ?? displays.FirstOrDefault(d => d.Primary) ?? displays.FirstOrDefault();

    /// <summary>Returns where a borderless window of <paramref name="size"/> goes (<see cref="Display"/>, <see cref="Centre"/>), or null with no display, in which case the system places it.</summary>
    public static DisplayRect? Place(ScreenMode size, IReadOnlyList<DisplayBounds> displays, string? keptDisplay) =>
        Display(displays, keptDisplay) is { } d ? Centre(d.Bounds, size) : null;

    /// <summary>Returns the console's line for a borderless window that was made.</summary>
    public static string Describe(ScreenMode asked, DisplayRect? placed, string display, string why)
    {
        if (placed is not { } r) return $"window: borderless {asked}, placed by the system (no display reported) ({why})";
        string on = display.Length > 0 ? $" on {display}" : "";
        return (r.Width, r.Height) == (asked.Width, asked.Height)
            ? $"window: borderless {asked} at {r.X},{r.Y}{on} ({why})"
            : $"window: borderless {r.Width}x{r.Height} at {r.X},{r.Y}{on}, the display being smaller than the {asked} asked ({why})";
    }

    /// <summary>
    /// Returns whether a borderless window is kept above every other window, the taskbar included, given whether it has the input focus: on
    /// top while it has it, and not when it doesn't, so that another program brought forward with Alt+Tab isn't covered by the game.
    /// </summary>
    public static bool OnTop(bool focused) => focused;
}
