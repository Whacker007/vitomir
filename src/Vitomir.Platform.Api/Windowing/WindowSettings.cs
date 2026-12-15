// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What the window remembers between starts, as the window code asks for it. The window's rules and the host's window code read and
// write `[window]` through this and know nothing about the file behind it. Under the platform's program it is the per-game
// `Games\<id>\window.json` (`GameWindowSettings`); without a host it is the player's `vitomir.ini` (the engine's
// `IniWindowSettings`), where the old program always kept it.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Windowing;

/// <summary>
/// The window's keys as the player's settings hold them at one moment: the <c>[window]</c> section's keys (<c>fullscreen</c>,
/// <c>fullscreenmode</c>, <c>worldsize</c>, <c>borderless</c>, <c>x</c>, <c>y</c>, <c>width</c>, <c>height</c>, <c>display</c>,
/// <c>maximised</c>), without the section name, matched case-insensitively, each value as the file gives it (trimmed).
/// </summary>
[Preview]
public sealed class WindowKeys
{
    readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The section of the player's settings (<c>vitomir.ini</c>) that holds the keys: <c>[window]</c>.</summary>
    public const string Section = "window";

    /// <summary>No keys at all (a first start, or a run whose settings can't be read).</summary>
    public static readonly WindowKeys None = new([]);

    /// <summary>The given keys; a later key with the same name replaces an earlier one.</summary>
    public WindowKeys(IEnumerable<KeyValuePair<string, string>> keys)
    {
        foreach (var kv in keys) values[kv.Key] = kv.Value;
    }

    /// <summary>Returns a key's value, or null when it isn't there.</summary>
    public string? this[string key] => values.TryGetValue(key, out var v) ? v : null;

    /// <summary>How many keys there are.</summary>
    public int Count => values.Count;

    /// <summary>Returns whether a value is true by INI rules, as the engine's <c>IniFile.IsTrue</c>: <c>1</c>, <c>true</c>, <c>yes</c>, <c>on</c>.</summary>
    public static bool IsTrue(string? value) =>
        value is not null && (value.Equals("1", StringComparison.Ordinal)
            || value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || value.Equals("on", StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Where the window stores its settings. <see cref="Read"/> returns <c>[window]</c> as it is now (read fresh each time, so a hand
/// edit between starts is seen), and <see cref="Write"/> changes some of its keys, leaving every other line of the settings as it
/// is. A write can throw <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>; the window code logs it and
/// continues. The game that owns the window provides it (the Classic game's <c>WindowAsk.Settings</c>), and it is up to the game to
/// refuse a replay's writes (a replay never writes 1.1's settings).
/// </summary>
[Preview]
public interface IWindowSettings
{
    /// <summary>The window's keys now.</summary>
    WindowKeys Read();

    /// <summary>Sets some of the window's keys, leaving the rest of the settings as they were.</summary>
    void Write(IEnumerable<KeyValuePair<string, string>> values);
}

/// <summary>Settings that store nothing: every read returns <see cref="WindowKeys.None"/> and every write is dropped (for a host given none).</summary>
[Preview]
public sealed class NoWindowSettings : IWindowSettings
{
    /// <summary>The single shared instance.</summary>
    public static readonly NoWindowSettings Instance = new();

    NoWindowSettings() { }

    public WindowKeys Read() => WindowKeys.None;

    public void Write(IEnumerable<KeyValuePair<string, string>> values) { }
}

/// <summary>
/// The window's four modes, in the order the options list them (in the game's device list and the platform's settings): a window
/// with a title bar; a window without one; borderless full screen at the desktop's own size; and full screen at its own video mode
/// (an exclusive mode change, as in 1.1). The host sets them (<see cref="Hosting.IWindowModes"/>); a game names them.
/// </summary>
[Preview]
public static class WindowModes
{
    /// <summary>The modes' names, in row order.</summary>
    public static readonly IReadOnlyList<string> Names = ["Window", "Borderless Window", "Borderless Full Screen", "Full Screen"];

    /// <summary>The rows of <see cref="Names"/>.</summary>
    public const int Window = 0, BorderlessWindow = 1, Borderless = 2, Full = 3;
}

/// <summary>
/// Window settings that are read but never written. A replay's window gets these, so whichever settings are behind it (a
/// <c>vitomir.ini</c> or the platform's), a replay never writes the machine's own (just as <c>vitomir.ini</c>'s writer has always
/// refused to while a tape is replaying).
/// </summary>
[Preview]
public sealed class ReadOnlyWindowSettings(IWindowSettings read) : IWindowSettings
{
    public WindowKeys Read() => read.Read();

    public void Write(IEnumerable<KeyValuePair<string, string>> values) { }
}
