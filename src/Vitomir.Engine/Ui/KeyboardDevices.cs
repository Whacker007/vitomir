// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Diagnostics;

namespace Vitomir.Engine.Ui;

/// <summary>
/// A keyboard's settings (Vitomir's own), <c>vitomir.ini</c>'s <c>[keyboard]</c>, set on the key page's <i>A Keyboard</i> rows:
/// <b>whether the keyboard has a number pad</b> (<c>numberpad</c>, on by default), which the system cannot tell, so a binding on
/// a number pad key shows red when the player says there is none; and <b>whether the game says when a keyboard the key bindings
/// were not made with is plugged in</b> (<c>warn</c>, on by default). The keyboards the bindings were made with are its
/// <c>seen</c> line (<see cref="KeyboardDevices"/>).
/// </summary>
public sealed record KeyboardSettings(bool NumberPad = true, bool Warn = true)
{
    /// <summary>The ini's section.</summary>
    public const string Section = "keyboard";

    /// <summary>The settings in force: the player's, or the defaults.</summary>
    public static KeyboardSettings Current { get; set; } = new();

    /// <summary>A <c>[keyboard]</c> section over these settings; a value that does not read is said and the setting kept.</summary>
    public KeyboardSettings Over(IniFile ini, Action<string>? complain = null)
    {
        bool Switch(string key, bool now)
        {
            if (ini[$"{Section}.{key}"] is not { } text) return now;
            switch (text.Trim().ToLowerInvariant())
            {
                case "1" or "on" or "yes" or "true": return true;
                case "0" or "off" or "no" or "false": return false;
                default: complain?.Invoke($"[keyboard] {key} = {text}: on or off; {(now ? "on" : "off")} kept"); return now;
            }
        }
        return this with { NumberPad = Switch("numberpad", NumberPad), Warn = Switch("warn", Warn) };
    }

    /// <summary>The player's settings: the defaults, then the player's own <c>vitomir.ini</c> (or <paramref name="userPath"/>).</summary>
    public static KeyboardSettings Parse(string? userPath = null, Action<string>? complain = null)
    {
        string path = userPath ?? Diag.UserSettingsPath;
        return File.Exists(path) ? new KeyboardSettings().Over(IniFile.Read(path), complain) : new KeyboardSettings();
    }

    /// <summary>What goes into <c>[keyboard]</c> (the <c>seen</c> line is <see cref="KeyboardDevices"/>').</summary>
    public IEnumerable<KeyValuePair<string, string>> Values() =>
        [new("numberpad", NumberPad ? "on" : "off"), new("warn", Warn ? "on" : "off")];

    /// <summary>Writes <see cref="Values"/> into the player's own <c>vitomir.ini</c> (or <paramref name="path"/>).</summary>
    public void Save(string? path = null) => SettingsFile.Set(path ?? Diag.UserSettingsPath, Section, Values());
}

/// <summary>
/// The keyboards plugged in and the ones the key bindings were made with (Vitomir's own). The system names the keyboards plugged
/// in, but not which keys each has, so a keyboard without a number pad cannot be found out: the player says so on the key page
/// (<see cref="KeyboardSettings.NumberPad"/>). What can be known is told: a keyboard plugged in that the bindings were not made
/// with (Whacker007, 2026-12-30: an alert at the start), and number pad bindings on a keyboard said to have none, shown red on the
/// key page. Either is said once a run, and neither with <see cref="KeyboardSettings.Warn"/> off.
/// </summary>
public static class KeyboardDevices
{
    /// <summary>The keyboards plugged in by name, each name once, as the host last said (<see cref="Refresh"/>).</summary>
    public static IReadOnlyList<string> Connected { get; private set; } = [];

    /// <summary>The keyboards the bindings were made with, by name (<c>[keyboard]</c>'s <c>seen</c>).</summary>
    public static IReadOnlyList<string> Seen { get; set; } = [];

    /// <summary>What has been said, so a notice is given once.</summary>
    static readonly HashSet<string> told = [];

    /// <summary>Asks the host which keyboards are plugged in now (<see cref="PlatformDoor.Keyboards"/>). True when that changed.</summary>
    public static bool Refresh() => PlatformDoor.Keyboards is { } host && Set(host.Keyboards().Select(k => k.Name));

    /// <summary>Takes <paramref name="names"/> as the keyboards plugged in (a test's, or the host's). True when that changed.</summary>
    public static bool Set(IEnumerable<string> names)
    {
        var now = Tidy(names);
        bool changed = !now.SequenceEqual(Connected, StringComparer.OrdinalIgnoreCase);
        Connected = now;
        return changed;
    }

    /// <summary>Forgets what was said, the keyboards plugged in and the ones seen (a test's fresh start).</summary>
    public static void Reset()
    {
        Connected = [];
        Seen = [];
        told.Clear();
    }

    /// <summary>Names trimmed, the empty dropped, each once (a keyboard's parts may share one), in order.</summary>
    static List<string> Tidy(IEnumerable<string> names) =>
        [.. names.Select(n => n.Replace('|', '/').Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                 .Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The names in a line of them, as <c>seen</c> and a saved set keep them (<c>A | B</c>).</summary>
    public static IReadOnlyList<string> Names(string line) => Tidy(line.Split('|'));

    /// <summary>The keyboards plugged in that the bindings were not made with.</summary>
    public static IReadOnlyList<string> Unseen => [.. Connected.Where(n => !Seen.Contains(n, StringComparer.OrdinalIgnoreCase))];

    /// <summary>Whether a key is on the number pad: its digits, its point, its four signs, its Enter and Num Lock.</summary>
    public static bool OnNumberPad(int key) =>
        key is KeyNames.NumLock or KeyNames.KeypadDivide or KeyNames.KeypadMultiply or KeyNames.KeypadMinus or KeyNames.KeypadPlus
            or KeyNames.KeypadEnter or KeyNames.KeypadPeriod || (key >= KeyNames.Keypad(1) && key <= KeyNames.Keypad(0));

    /// <summary>
    /// Why a key binding cannot be pressed on the keyboard as the player has it (<paramref name="numberPad"/>; the settings in force
    /// with none given), or null: a number pad key with none.
    /// </summary>
    public static string? Missing(KeyChord chord, bool? numberPad = null) =>
        !(numberPad ?? KeyboardSettings.Current.NumberPad) && !chord.IsControl && chord.Input < KeyChord.MouseBase && OnNumberPad(chord.Input)
            ? $"{chord}: no number pad - the Number Pad row is set to No."
            : null;

    /// <summary>
    /// What to tell the player about the keyboards and <paramref name="bindings"/>, each said once: a keyboard plugged in that the
    /// bindings were not made with (never before any is recorded), and the commands left on number pad keys the keyboard lacks.
    /// Nothing with <see cref="KeyboardSettings.Warn"/> off.
    /// </summary>
    public static IReadOnlyList<string> Notices(KeyBindings bindings)
    {
        var said = new List<string>();
        if (!KeyboardSettings.Current.Warn) return said;
        if (Seen.Count > 0 && Unseen is { Count: > 0 } fresh && told.Add("unseen " + string.Join("|", fresh)))
            said.Add($"A keyboard your key bindings were not made with is plugged in: {Listed(fresh)}. If it lacks keys you have bound, "
                   + "such as a number pad, check your key bindings in Options > keybinds, where the Number Pad row says whether it has one.");
        var missing = KeyBindings.All.Where(c => bindings[c.Command].Any(k => Missing(k) is not null)).Select(c => c.Name).ToList();
        if (missing.Count > 0 && told.Add("pad " + string.Join(",", missing)))
            said.Add($"Your key bindings put {Listed(missing)} on number pad keys, and your keyboard has none. Those bindings show in red in Options > keybinds.");
        return said;
    }

    static string Listed(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} and {names[1]}",
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };

    /// <summary>The keyboards in <paramref name="ini"/>'s <c>[keyboard]</c> <c>seen</c> line.</summary>
    public static IReadOnlyList<string> Read(IniFile ini) => ini[$"{KeyboardSettings.Section}.seen"] is { } line ? Names(line) : [];

    /// <summary>
    /// The keyboards the bindings are made with once the key page's OK is pressed: those seen before and those plugged in now (a
    /// keyboard the player has bound with, once, is not told of again).
    /// </summary>
    public static IReadOnlyList<string> SeenWithConnected() => Tidy(Seen.Concat(Connected));

    /// <summary>Writes <paramref name="names"/> as <c>[keyboard]</c>'s <c>seen</c> line of <paramref name="path"/>.</summary>
    public static void Save(string path, IReadOnlyList<string> names)
    {
        if (names.Count > 0) SettingsFile.Set(path, KeyboardSettings.Section, [new("seen", string.Join(" | ", names))]);
    }

    /// <summary>
    /// With no keyboard recorded (the key page's OK never pressed), the ones plugged in when the game starts stand for the ones the
    /// bindings are made with, for this run only: one plugged in later is told of. Nothing is written, as a test's or a harness's
    /// run must leave the player's settings as they were; OK on the key page records them. True when it took them.
    /// </summary>
    public static bool Baseline()
    {
        if (Seen.Count > 0 || Connected.Count == 0) return false;
        Seen = Connected;
        return true;
    }
}
