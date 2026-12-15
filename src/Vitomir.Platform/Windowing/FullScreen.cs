// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Full screen, as 1.1 starts: the original game always assumed full screen. 1.1 runs full screen at the Display screen's video mode
// unless its command line says `-window` or `/window` (bit 0x2000 of the raster options word, which `-full` or `/full` clears again; the
// word is handed whole to rlDirect.dll's start). Everything else here is Vitomir's own: the toggle, the state kept in `vitomir.ini`, the
// desktop mode, the first start's default and the fallbacks. The part that asks SDL is
// `Vitomir.Platform.Render/Windowing/FullScreenHost.cs` (both programs' window, moved from the original program with these rules from
// `Vitomir.Engine/Ui`); everything here is rules, so that they can be tested without a display.
using System.Globalization;

namespace Vitomir.Platform.Windowing;

/// <summary>A full-screen video mode's size, in the display's own pixels.</summary>
public readonly record struct ScreenMode(int Width, int Height)
{
    public override string ToString() => $"{Width}x{Height}";
}

/// <summary>
/// What <c>vitomir.ini</c>'s <c>[window]</c> keeps about full screen (Vitomir's own): whether the game is full screen, and the mode it is
/// full screen at, with <see cref="Mode"/> null for the desktop's own size (borderless, with no change of mode).
/// </summary>
public sealed record FullScreenSetting(bool On, ScreenMode? Mode);

/// <summary>
/// How the window is made at start: put where it was left (<see cref="Restore"/>, the old <see cref="WindowPlacement"/>), its place and
/// state written as they change (<see cref="Keep"/>), and made full screen (<see cref="Full"/>) at <see cref="Mode"/> (null for the
/// desktop's size). <see cref="Why"/> names what decided it, for the console.
/// </summary>
public readonly record struct WindowStart(bool Restore, bool Keep, bool Full, ScreenMode? Mode, string Why)
{
    /// <summary>Vitomir's own: made with no title bar at this size, centered on its display (<see cref="Ui.Borderless"/>); null for the window as it always was.</summary>
    public ScreenMode? Borderless { get; init; }

    /// <summary>
    /// Whether it is a window with its title bar, whatever <c>[window] borderless</c> keeps (Vitomir's own): <c>--window</c>, or the Display
    /// screen's "Window". The place kept is used only where a window with a title bar fits (<see cref="WindowPlacement.Resolve"/>). Earlier,
    /// such a run read the key and was made borderless.
    /// </summary>
    public bool Titled { get; init; }
}

/// <summary>How far a request for full screen got: the mode asked for, the desktop instead, or not at all.</summary>
public enum FullScreenLanded
{
    /// <summary>An exclusive change of mode, as 1.1 makes (<c>SDL_SetWindowFullscreenMode</c> with a mode).</summary>
    Exclusive,
    /// <summary>Borderless at the desktop's own size (a null mode): either requested, or the display had no mode close enough.</summary>
    Desktop,
    /// <summary>SDL refused both: the window stays a window.</summary>
    Window,
}

/// <summary>
/// Full screen (1.1's, with Vitomir's own additions around it). 1.1 is full screen at its video mode unless started with <c>-window</c>
/// (<see cref="WindowBit"/>); Vitomir is too, unless the run says otherwise:
/// <list type="bullet">
/// <item><c>[window] fullscreen = on|off</c> (Vitomir's own) keeps whether it is, on when absent, and <c>fullscreenmode = WxH</c>
/// (Vitomir's own) keeps the mode (taken as the closest the display offers), or <c>desktop</c> for borderless full screen at the
/// desktop's size. <b>A first start</b> (a settings file with neither key) is borderless full screen at the desktop's own size, with no
/// change of video mode (<see cref="Default"/>). A file from before that, which keeps <c>fullscreen</c> and names no mode, means what it
/// meant then: 1600x900 (<see cref="DefaultMode"/>);</item>
/// <item>Alt+Enter (the <c>fullscreen</c> key command, Vitomir's own) toggles it anywhere and writes the new state at once; while full
/// screen, the Display screen's video mode lists the display's modes and keeps the one chosen as <c>fullscreenmode</c>;</item>
/// <item>a run given <c>--window</c> (Vitomir's own, after 1.1's <c>-window</c>) is a window with its title bar (the Display screen's
/// "Window", whatever <c>[window] borderless</c> keeps), put where it was left when a window with a title bar fits there, and writes
/// nothing; <c>--fullscreen</c> (Vitomir's own) forces full screen for the run; and a run given <c>--size</c>, a replay, and the test
/// harness's windowed runs are windows as they were, writing nothing (see <see cref="Start"/>).</item>
/// </list>
/// </summary>
public static class FullScreen
{
    /// <summary>1.1's windowed bit in the raster options word: set by <c>-window</c>/<c>/window</c>, cleared by <c>-full</c>/<c>/full</c>.</summary>
    public const uint WindowBit = 0x2000;

    /// <summary>The key that keeps whether the game is full screen (Vitomir's own), in <see cref="WindowPlacement.Section"/>.</summary>
    public const string OnKey = "fullscreen";

    /// <summary>The key that keeps the full-screen mode (Vitomir's own): <c>WxH</c>, or <see cref="DesktopWord"/>.</summary>
    public const string ModeKey = "fullscreenmode";

    /// <summary>The mode word for borderless full screen at the desktop's own size (Vitomir's own).</summary>
    public const string DesktopWord = "desktop";

    /// <summary>
    /// The four window modes, in the order the Display screen lists them (Vitomir's own): a window with its title bar; a window without one,
    /// at a size of its own in the middle of the display; borderless at the desktop's own size; and full screen at a video mode (an exclusive
    /// change of mode, as 1.1 makes).
    /// </summary>
    public static readonly string[] WindowModes = [.. global::Vitomir.Platform.Windowing.WindowModes.Names];

    /// <summary>The rows of <see cref="WindowModes"/> (the API's <see cref="global::Vitomir.Platform.Windowing.WindowModes"/>).</summary>
    public const int ModeWindow = global::Vitomir.Platform.Windowing.WindowModes.Window,
        ModeBorderlessWindow = global::Vitomir.Platform.Windowing.WindowModes.BorderlessWindow,
        ModeBorderless = global::Vitomir.Platform.Windowing.WindowModes.Borderless, ModeFull = global::Vitomir.Platform.Windowing.WindowModes.Full;

    /// <summary>The key that keeps whether a window has no title bar (Vitomir's own), in <see cref="WindowPlacement.Section"/>.</summary>
    public const string BorderlessKey = "borderless";

    /// <summary>Returns whether <c>[window] borderless</c> says the window has no title bar; off when absent.</summary>
    public static bool ReadBorderless(WindowKeys keys) =>
        keys[BorderlessKey] is { } v && !IsOff(v);

    public static void WriteBorderless(IWindowSettings settings, bool on) =>
        settings.Write([new(BorderlessKey, on ? "on" : "off")]);

    /// <summary>
    /// The key that keeps the size picked for borderless full screen (Vitomir's own: the window covers the whole desktop, and the world can be
    /// drawn at whatever resolution is needed): <c>WxH</c>, or <see cref="DesktopWord"/> for the desktop's own. The size is the one the world
    /// is drawn at, and its shape is the picture's (<see cref="Picture.RectOn"/>).
    /// </summary>
    public const string WorldSizeKey = "worldsize";

    /// <summary>Returns what <c>[window] worldsize</c> says: a size, or null for the desktop's own (when absent, <c>desktop</c>, or unreadable).</summary>
    public static ScreenMode? ReadWorldSize(WindowKeys keys) =>
        ParseMode(keys[WorldSizeKey], out var m) ? m : null;

    public static void WriteWorldSize(IWindowSettings settings, ScreenMode? size) =>
        settings.Write([new(WorldSizeKey, FormatMode(size))]);

    /// <summary>
    /// Returns the size picked for borderless full screen on a desktop of <paramref name="desk"/>, as it is kept: <paramref name="picked"/>
    /// when it is smaller than the desktop in one dimension and no larger in the other; null (the desktop's own, written <c>desktop</c>) for
    /// the desktop's size, a larger one, or none. Its shape is the picture's, and its size the world's (<see cref="Picture"/>).
    /// </summary>
    public static ScreenMode? WorldSizeOn(ScreenMode desk, ScreenMode? picked) =>
        picked is { } p && p.Width <= desk.Width && p.Height <= desk.Height && p != desk ? p : null;

    /// <summary>Returns which row a state is: a window, with or without its title bar; full screen with no mode of its own (the desktop's); or full screen at a mode.</summary>
    public static int WindowModeOf(bool full, bool hasMode, bool borderless = false) =>
        full ? (hasMode ? ModeFull : ModeBorderless) : borderless ? ModeBorderlessWindow : ModeWindow;

    /// <summary>What <c>[window]</c> keeps for a row: whether full screen, and the mode (null: the desktop's). <paramref name="last"/> is the last exclusive mode, kept for a window so that Alt+Enter goes back to it (the host keeps the mode Alt+Enter goes to instead when it knows one).</summary>
    public static FullScreenSetting SettingFor(int row, ScreenMode? last) => row switch
    {
        ModeWindow or ModeBorderlessWindow => new(false, last ?? DefaultMode),
        ModeBorderless => new(true, null),
        _ => new(true, last ?? DefaultMode),
    };

    /// <summary>The window sizes offered alongside the one in use (Vitomir's own: 1.1 lists the card's modes, as the full-screen list does).</summary>
    public static readonly ScreenMode[] WindowSizes =
    [
        new(640, 480), new(800, 600), new(1024, 768), new(1280, 720), new(1280, 1024), new(1366, 768), new(1600, 900),
        new(1920, 1080), new(2560, 1440), new(3440, 1440), new(3840, 2160),
    ];

    /// <summary>
    /// Returns the sizes a window may take on a display: the <see cref="WindowSizes"/> that fit in <paramref name="room"/> (the desktop minus
    /// the taskbar and the window's own frame for a window with a title bar, or the whole desktop for one without), plus
    /// <paramref name="current"/> whatever it is, smallest first, once each. A size the display can't show isn't offered (a laptop was once
    /// offered 1920x1080, which it doesn't support).
    /// </summary>
    public static List<ScreenMode> SizesThatFit(ScreenMode room, ScreenMode? current)
    {
        var list = WindowSizes.Where(m => m.Width <= room.Width && m.Height <= room.Height).ToList();
        if (current is { } now && !list.Contains(now)) list.Add(now);
        return [.. list.OrderBy(m => m.Width).ThenBy(m => m.Height)];
    }

    /// <summary>
    /// 1600x900 (Vitomir's own), the size of the 1.1 screenshots used for checking: the mode that a settings file from before that change
    /// means when it keeps <c>fullscreen</c> and names no mode, or names one that can't be read (it was the default until then), and the size
    /// used in place of a desktop that can't be asked. It is no longer what a first start runs at (<see cref="Default"/>).
    /// </summary>
    public static readonly ScreenMode DefaultMode = new(1600, 900);

    /// <summary>The smallest mode accepted (Vitomir's own; 1.1's own list starts at 640x480): anything smaller is read as the default.</summary>
    public const int MinWidth = 640, MinHeight = 480;

    /// <summary>
    /// A first start (Vitomir's own; full screen at the desktop's own resolution): what a settings file with neither <see cref="OnKey"/> nor
    /// <see cref="ModeKey"/> reads as, which is borderless full screen at the desktop's size, with no change of video mode. With
    /// <see cref="WorldSizeKey"/> absent too, the world is drawn at the desktop's size, so there are no bars.
    /// </summary>
    public static readonly FullScreenSetting Default = new(true, null);

    /// <summary>
    /// Returns what <paramref name="keys"/> (<c>[window]</c>) keeps: <see cref="Default"/> when it keeps neither key (a first start);
    /// otherwise <see cref="OnKey"/> read as on unless it says off (<c>off</c>, <c>0</c>, <c>no</c>, <c>false</c>), and <see cref="ModeKey"/>
    /// read by <see cref="ParseMode"/>, with <see cref="DefaultMode"/> when it is absent or can't be read, as such a file always meant.
    /// </summary>
    public static FullScreenSetting Read(WindowKeys keys)
    {
        string? on = keys[OnKey], text = keys[ModeKey];
        if (on is null && text is null) return Default;
        bool full = on is null || !IsOff(on);
        var mode = ParseMode(text, out var parsed) ? parsed : DefaultMode;
        return new FullScreenSetting(full, mode);
    }

    static bool IsOff(string value) => value.Trim().ToLowerInvariant() is "off" or "0" or "no" or "false";

    /// <summary>
    /// Parses a mode as written: <c>WxH</c> (<c>1600x900</c>, spaces allowed) for that mode, or <see cref="DesktopWord"/> for the desktop
    /// (<paramref name="mode"/> null). Returns false, with the default, for anything else, or for a mode smaller than
    /// <see cref="MinWidth"/> x <see cref="MinHeight"/>.
    /// </summary>
    public static bool ParseMode(string? text, out ScreenMode? mode)
    {
        mode = DefaultMode;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().ToLowerInvariant();
        if (t == DesktopWord) { mode = null; return true; }
        var parts = t.Split('x');
        if (parts.Length != 2
            || !int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int w)
            || !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int h)
            || w < MinWidth || h < MinHeight) return false;
        mode = new ScreenMode(w, h);
        return true;
    }

    /// <summary>Returns a mode as it is written: <c>WxH</c>, or <see cref="DesktopWord"/> for null.</summary>
    public static string FormatMode(ScreenMode? mode) => mode is { } m ? m.ToString() : DesktopWord;

    /// <summary>Returns the line written for whether the game is full screen.</summary>
    public static KeyValuePair<string, string> OnValue(bool on) => new(OnKey, on ? "on" : "off");

    /// <summary>Returns the line written for the mode.</summary>
    public static KeyValuePair<string, string> ModeValue(ScreenMode? mode) => new(ModeKey, FormatMode(mode));

    /// <summary>Saves whether the game is full screen in <paramref name="settings"/>, leaving the file's other lines as they are.</summary>
    public static void WriteOn(IWindowSettings settings, bool on) => settings.Write([OnValue(on)]);

    /// <summary>Saves the full-screen mode in <paramref name="settings"/>.</summary>
    public static void WriteMode(IWindowSettings settings, ScreenMode? mode) => settings.Write([ModeValue(mode)]);

    /// <summary>
    /// Returns how the window is made, from the run's flags and what the ini keeps:
    /// <list type="bullet">
    /// <item>a <b>replay</b> (and a replay check) is a window at its recording's size, never full screen and never kept, so that it comes
    /// out the size its recording's window was;</item>
    /// <item><paramref name="size"/> (<c>--size</c>) is a window of that size, placed by the system and not kept; with
    /// <paramref name="fullscreenFlag"/>, it is full screen at that size as a mode;</item>
    /// <item><paramref name="windowFlag"/> (<c>--window</c>, after 1.1's <c>-window</c>) is a window with its title bar
    /// (<see cref="WindowStart.Titled"/>) where it was left, not kept; it wins over <paramref name="fullscreenFlag"/>, as 1.1's bit does over
    /// the default;</item>
    /// <item>a <b>test harness</b> run (<c>--ui-click</c>, <c>--frames</c>, <c>--frame-ms</c>, <c>--shot</c>) is a window where it was left,
    /// not kept, unless <paramref name="fullscreenFlag"/> is given;</item>
    /// <item>otherwise it is where it was left and kept, full screen when <paramref name="fullscreenFlag"/> or the ini says so
    /// (<see cref="Default"/>: on), at the ini's mode.</item>
    /// </list>
    /// </summary>
    public static WindowStart Start(FullScreenSetting kept, bool replaying, ScreenMode? size, bool harness,
                                    bool windowFlag, bool fullscreenFlag)
    {
        if (replaying) return new WindowStart(false, false, false, null, "a replay is a window at its tape's size");
        if (size is { } s)
            return fullscreenFlag && !windowFlag
                ? new WindowStart(false, false, true, s, "--size with --fullscreen")
                : new WindowStart(false, false, false, null, "--size");
        if (windowFlag) return new WindowStart(true, false, false, null, "--window") { Titled = true };
        if (harness)
            return new WindowStart(true, false, fullscreenFlag, kept.Mode, fullscreenFlag ? "a harness run with --fullscreen" : "a harness run");
        if (fullscreenFlag) return new WindowStart(true, true, true, kept.Mode, "--fullscreen");
        return new WindowStart(true, true, kept.On, kept.Mode, kept.On ? "[window] fullscreen" : "[window] fullscreen = off");
    }

    /// <summary>
    /// Returns the Display screen's list while full screen: the display's modes (<paramref name="offered"/>, SDL's list, which names a size
    /// once for each refresh rate and density), once each by width and height, with <paramref name="current"/> always among them, smallest
    /// first.
    /// </summary>
    public static List<ScreenMode> ModeList(IEnumerable<ScreenMode> offered, ScreenMode current) =>
        [.. offered.Append(current).Distinct().OrderBy(m => m.Width).ThenBy(m => m.Height)];

    /// <summary>Returns what a request for full screen came to, for the console and the log.</summary>
    public static string Describe(FullScreenLanded landed, ScreenMode? asked, ScreenMode? got, string display) => landed switch
    {
        FullScreenLanded.Exclusive when asked == got => $"window: full screen at {got} on {display}",
        FullScreenLanded.Exclusive => $"window: full screen at {got} on {display} (the closest it offers to {asked})",
        FullScreenLanded.Desktop when asked is null => $"window: full screen at the desktop's size, {got} on {display}",
        FullScreenLanded.Desktop => $"window: {display} offers no mode close to {asked}; full screen at the desktop's size, {got}",
        _ => $"window: full screen was refused; a window",
    };
}
