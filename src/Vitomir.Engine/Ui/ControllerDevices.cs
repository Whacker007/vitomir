// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The controllers plugged in and the ones the bindings were made with (Vitomir's own; GitHub #21): the same kind just works, another
// is matched as it can be and the player told, and what a controller lacks is said.
using System.Globalization;
using Vitomir.Engine.Diagnostics;
using Vitomir.Platform.Modules;

namespace Vitomir.Engine.Ui;

/// <summary>
/// A controller the bindings were made with (Vitomir's own), as <c>vitomir.ini</c>'s <c>[controller]</c> and a saved controller
/// layout keep it: a gamepad's kind, or a joystick's number among the bindings', with SDL's identity of its make, its name and, for
/// a joystick, how many buttons, axes and hats it had.
/// </summary>
public sealed record ControllerRecord(int Joystick, string Family, string Guid, string Name, int Buttons = 0, int Axes = 0, int Hats = 0)
{
    /// <summary>The ini's key for it: <c>gamepad</c>, or <c>joystick1</c> and on.</summary>
    public string Key => Joystick == 0 ? "gamepad" : $"joystick{Joystick.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>The ini's value: <c>xboxone | 0300…| Xbox Series X Controller</c>, a joystick's with its counts.</summary>
    public string Value => Joystick == 0
        ? $"{Family} | {Guid} | {Name}"
        : $"{Guid} | {Buttons} buttons, {Axes} axes, {Hats} hats | {Name}";

    /// <summary>A record read from its key and value, or null when they do not read.</summary>
    public static ControllerRecord? Parse(string key, string value)
    {
        var parts = value.Split('|', 3, StringSplitOptions.TrimEntries);
        if (parts.Length != 3) return null;
        if (key.Equals("gamepad", StringComparison.OrdinalIgnoreCase)) return new(0, parts[0].ToLowerInvariant(), parts[1].ToLowerInvariant(), parts[2]);
        if (!key.StartsWith("joystick", StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(key[8..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) || number is < 1 or > 32) return null;
        int[] counts = [.. parts[1].Split(',', StringSplitOptions.TrimEntries)
            .Select(c => int.TryParse(c.Split(' ')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0)];
        return new(number, LoopControllerFamily.Joystick, parts[0].ToLowerInvariant(), parts[2],
                   counts.ElementAtOrDefault(0), counts.ElementAtOrDefault(1), counts.ElementAtOrDefault(2));
    }

    /// <summary>A plugged-in controller as a record.</summary>
    public static ControllerRecord Of(LoopController c) =>
        c.Joystick == 0 ? new(0, c.Family, c.Guid.ToLowerInvariant(), c.Name) : new(c.Joystick, c.Family, c.Guid.ToLowerInvariant(), c.Name, c.Buttons, c.Axes, c.Hats);
}

/// <summary>
/// The controllers plugged in and the ones the bindings were made with (Vitomir's own; GitHub #21). Whacker007's aim (2026-12-30): a
/// controller of the same kind as the one the bindings were made with just works; another is matched to the bindings as well as it
/// can be (a gamepad's buttons by where they are, SDL's standard layout; a joystick's by their numbers) and the player is told to
/// check them; and a binding to something the controller plugged in does not have is shown in red on the key page and said when the
/// game starts.
/// </summary>
public static class ControllerDevices
{
    /// <summary>The controllers plugged in, as the host last said (<see cref="Refresh"/>); none in a run with no window.</summary>
    public static IReadOnlyList<LoopController> Connected { get; private set; } = [];

    /// <summary>The controllers the bindings were made with (<c>[controller]</c>'s <c>gamepad</c> and <c>joystickN</c>).</summary>
    public static IReadOnlyList<ControllerRecord> Records { get; set; } = [];

    /// <summary>Each plugged-in joystick's number (the host's) to the bindings' number it plays (<see cref="Bound"/>).</summary>
    static readonly Dictionary<int, int> joystickMap = [];

    /// <summary>What has been said about each controller plugged in, so a notice is given once a controller.</summary>
    static readonly HashSet<string> told = [];

    /// <summary>Asks the host what is plugged in now (<see cref="PlatformDoor.Controllers"/>), and matches the joysticks again.</summary>
    public static void Refresh() => Set(PlatformDoor.Controllers?.Controllers() ?? []);

    /// <summary>Takes <paramref name="connected"/> as what is plugged in (a test's, or the host's), and matches the joysticks again.</summary>
    public static void Set(IReadOnlyList<LoopController> connected)
    {
        Connected = connected;
        MatchJoysticks();
    }

    /// <summary>Forgets what was said, the plugged-in controllers and the records (a test's fresh start).</summary>
    public static void Reset()
    {
        Connected = [];
        Records = [];
        joystickMap.Clear();
        told.Clear();
    }

    /// <summary>The first gamepad plugged in, or null.</summary>
    public static LoopController? Gamepad => Connected.FirstOrDefault(c => c.Joystick == 0);

    /// <summary>
    /// The kind of gamepad the key page names buttons for: the one plugged in, else the one the bindings were made with, else
    /// <see cref="LoopControllerFamily.Standard"/> (an Xbox pad's letters, which is how the ini names them).
    /// </summary>
    public static string Family => Gamepad?.Family ?? Records.FirstOrDefault(r => r.Joystick == 0)?.Family ?? LoopControllerFamily.Standard;

    /// <summary>
    /// Each plugged-in joystick matched to a number of the bindings': the one whose recorded make is its make, then whose name is
    /// its name, then the bindings' numbers left in order, then its own number. The bindings follow the joystick, not the order it
    /// was plugged in.
    /// </summary>
    static void MatchJoysticks()
    {
        joystickMap.Clear();
        var sticks = Connected.Where(c => c.Joystick > 0).OrderBy(c => c.Joystick).ToList();
        var free = Records.Where(r => r.Joystick > 0).Select(r => r.Joystick).ToHashSet();
        void Take(LoopController c, int number) { joystickMap[c.Joystick] = number; free.Remove(number); }
        foreach (var c in sticks)
            if (Records.FirstOrDefault(r => r.Joystick > 0 && free.Contains(r.Joystick) && r.Guid.Length > 0
                                       && r.Guid.Equals(c.Guid, StringComparison.OrdinalIgnoreCase)) is { } same) Take(c, same.Joystick);
        foreach (var c in sticks.Where(c => !joystickMap.ContainsKey(c.Joystick)))
            if (Records.FirstOrDefault(r => r.Joystick > 0 && free.Contains(r.Joystick)
                                       && r.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase)) is { } named) Take(c, named.Joystick);
        foreach (var c in sticks.Where(c => !joystickMap.ContainsKey(c.Joystick)))
        {
            int number = free.Count > 0 ? free.Min() : c.Joystick;
            while (joystickMap.ContainsValue(number)) number++;
            Take(c, number);
        }
    }

    /// <summary>A plugged-in controller's input as the bindings name it: a joystick's under the number it plays (<see cref="MatchJoysticks"/>).</summary>
    public static int Bound(int code)
    {
        int joystick = LoopControl.JoystickOf(code);
        if (joystick == 0 || !joystickMap.TryGetValue(joystick, out int number) || number == joystick) return code;
        return code - joystick * LoopControl.JoystickSpan + number * LoopControl.JoystickSpan;
    }

    /// <summary>The plugged-in controller playing the bindings' joystick <paramref name="number"/>, or null.</summary>
    public static LoopController? Playing(int number) =>
        joystickMap.FirstOrDefault(p => p.Value == number) is { Key: > 0 } p ? Connected.FirstOrDefault(c => c.Joystick == p.Key) : null;

    /// <summary>
    /// Why a controller's input is not on what is plugged in, or null when it is (or when nothing that could have it is plugged in,
    /// so nothing can be said): a gamepad's button or axis the gamepad does not report, a joystick's input past its counts, a
    /// gamepad's binding with only joysticks plugged in, a joystick's with no joystick to play it.
    /// </summary>
    public static string? Missing(KeyChord chord)
    {
        if (!chord.IsControl || Connected.Count == 0) return null;
        // A pair lacks what either of its two lacks; a long press, what its input does.
        if (chord.With != 0 || chord.Long) return (chord.With != 0 ? Missing(new KeyChord(chord.With)) : null) ?? Missing(chord.Plain);
        int code = chord.ControlCode, joystick = LoopControl.JoystickOf(code);
        string name = ControlNames.Format(chord, family: Family);
        if (joystick == 0)
        {
            if (Gamepad is not { } pad) return $"{name}: no gamepad is plugged in, only {Names(Connected)}, which the system does not know as a gamepad.";
            return pad.Inputs.Contains(code) ? null : $"{name}: the {Label(pad)} has no such {(code < LoopControl.AxisBase ? "button" : "stick or trigger")}.";
        }
        if (Playing(joystick) is not { } stick)
            return Connected.Any(c => c.Joystick > 0) ? null : $"{name}: no joystick is plugged in to play joystick {joystick}, only {Names(Connected)}.";
        int own = code - joystick * LoopControl.JoystickSpan;
        int at = own >= LoopControl.JoystickHats ? own - LoopControl.JoystickHats : own >= LoopControl.JoystickAxes ? own - LoopControl.JoystickAxes : own;
        int count = own >= LoopControl.JoystickHats ? stick.Hats : own >= LoopControl.JoystickAxes ? stick.Axes : stick.Buttons;
        string what = own >= LoopControl.JoystickHats ? "hat" : own >= LoopControl.JoystickAxes ? "axis" : "button";
        return at < count ? null : $"{name}: the {Label(stick)} has {count} {what}{(count == 1 ? "" : what == "axis" ? "es" : "s")}, so no {what} {at + 1}.";
    }

    /// <summary>A controller as the notices name it: its name, or its kind when it has none.</summary>
    public static string Label(LoopController c) => c.Name.Length > 0 ? c.Name : c.Joystick == 0 ? $"{FamilyName(c.Family)} gamepad" : $"joystick {c.Joystick}";

    static string Names(IEnumerable<LoopController> list) => string.Join(" and ", list.Select(Label));

    /// <summary>A gamepad's kind in words (<c>Xbox One</c>, <c>PlayStation 5</c>).</summary>
    public static string FamilyName(string family) => family switch
    {
        LoopControllerFamily.Xbox360 => "Xbox 360",
        LoopControllerFamily.XboxOne => "Xbox One",
        LoopControllerFamily.PlayStation3 => "PlayStation 3",
        LoopControllerFamily.PlayStation4 => "PlayStation 4",
        LoopControllerFamily.PlayStation5 => "PlayStation 5",
        LoopControllerFamily.SwitchPro => "Switch Pro",
        LoopControllerFamily.JoyConLeft => "left Joy-Con",
        LoopControllerFamily.JoyConRight => "right Joy-Con",
        LoopControllerFamily.JoyConPair => "Joy-Con pair",
        LoopControllerFamily.GameCube => "GameCube",
        LoopControllerFamily.Steam => "Steam",
        LoopControllerFamily.Joystick => "joystick",
        _ => "standard",
    };

    /// <summary>
    /// What to tell the player about the controllers plugged in and <paramref name="bindings"/> (each said once a controller, so a
    /// notice already given returns nothing): a controller of another kind than the one the bindings were made with, matched by
    /// where its buttons are or by their numbers; and each command left with a binding the controllers plugged in lack.
    /// </summary>
    public static IReadOnlyList<string> Notices(KeyBindings bindings)
    {
        var said = new List<string>();
        var controls = KeyBindings.All.SelectMany(c => bindings[c.Command].Where(k => k.IsControl).Select(k => (c, k))).ToList();
        if (controls.Count == 0) return said;
        // A gamepad of the same kind just works, and is not remarked on (an Xbox 360 pad for an Xbox One pad, a PlayStation 4's for a 5's;
        // ControlNames.Kind); another kind is matched by where its buttons are.
        if (Gamepad is { } pad && controls.Any(x => LoopControl.JoystickOf(x.k.ControlCode) == 0)
            && Records.FirstOrDefault(r => r.Joystick == 0) is { } made && ControlNames.Kind(made.Family) != ControlNames.Kind(pad.Family)
            && told.Add($"kind {pad.Guid} {made.Guid}"))
            said.Add($"Your controller bindings were made with the {made.Name} ({FamilyName(made.Family)}); the {Label(pad)} ({FamilyName(pad.Family)}) is plugged in. " +
                     "Its buttons were matched to your bindings by where they are on the pad. Check your controller bindings in Options > keybinds.");
        foreach (var rec in Records.Where(r => r.Joystick > 0))
            if (Playing(rec.Joystick) is { } stick && !Same(rec, stick) && told.Add($"stick {stick.Guid} {rec.Guid} {rec.Joystick}"))
                said.Add($"Your bindings for joystick {rec.Joystick} were made with the {rec.Name}; the {Label(stick)} is in its place now, with its buttons, " +
                         "axes and hats matched by number. Check your controller bindings in Options > keybinds.");
        var missing = controls.Where(x => Missing(x.k) is not null).Select(x => x.c.Name).Distinct().ToList();
        if (missing.Count > 0 && told.Add("missing " + string.Join(",", missing) + string.Join(",", Connected.Select(c => c.Guid))))
            said.Add($"The controller plugged in lacks something bound to {Listed(missing)}. Those bindings show in red in Options > keybinds.");
        return said;
    }

    /// <summary>Whether a record and a plugged-in controller are the same make, or (with no make recorded) the same name: a joystick is the same only so.</summary>
    static bool Same(ControllerRecord r, LoopController c) =>
        r.Guid.Length > 0 ? r.Guid.Equals(c.Guid, StringComparison.OrdinalIgnoreCase) : r.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase);

    static string Listed(List<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} and {names[1]}",
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };

    /// <summary>
    /// The records <paramref name="bindings"/> are made with now: the gamepad plugged in when any binding is a gamepad's, and each
    /// joystick playing a number the bindings use; a binding's controller not plugged in keeps the record it had.
    /// </summary>
    public static IReadOnlyList<ControllerRecord> RecordsFor(KeyBindings bindings, IReadOnlyList<ControllerRecord>? otherwise = null)
    {
        var codes = KeyBindings.All.SelectMany(c => bindings[c.Command]).Where(k => k.IsControl)
                               .SelectMany(k => k.With != 0 ? new[] { k.ControlCode, new KeyChord(k.With).ControlCode } : [k.ControlCode]).ToList();
        var kept = new List<ControllerRecord>();
        var had = otherwise ?? Records;                       // a loaded set's, when the page has one, else the bindings' own
        if (codes.Any(c => LoopControl.JoystickOf(c) == 0))
            kept.Add(Gamepad is { } pad ? ControllerRecord.Of(pad) : had.FirstOrDefault(r => r.Joystick == 0) ?? new(0, LoopControllerFamily.Standard, "", ""));
        foreach (int number in codes.Select(LoopControl.JoystickOf).Where(n => n > 0).Distinct().Order())
        {
            if (Playing(number) is { } stick) kept.Add(ControllerRecord.Of(stick) with { Joystick = number });
            else if (had.FirstOrDefault(r => r.Joystick == number) is { } before) kept.Add(before);
        }
        return kept.Where(r => r.Guid.Length > 0 || r.Name.Length > 0).ToList();
    }

    /// <summary>
    /// Writes <paramref name="records"/> into <c>[controller]</c> of <paramref name="path"/>, and empties the keys of those in
    /// <paramref name="was"/> no longer among them (an empty one reads as none).
    /// </summary>
    public static void Save(string path, IReadOnlyList<ControllerRecord> records, IReadOnlyList<ControllerRecord> was)
    {
        var values = records.Select(r => new KeyValuePair<string, string>(r.Key, r.Value)).ToList();
        foreach (var gone in was.Where(w => records.All(r => r.Key != w.Key))) values.Add(new(gone.Key, ""));
        if (values.Count > 0) SettingsFile.Set(path, ControllerSettings.Section, values);
    }

    /// <summary>The records in <paramref name="ini"/>'s <c>[controller]</c>.</summary>
    public static IReadOnlyList<ControllerRecord> Read(IniFile ini) =>
        [.. new[] { "gamepad" }.Concat(Enumerable.Range(1, 32).Select(n => $"joystick{n}"))
            .Select(k => ini[$"{ControllerSettings.Section}.{k}"] is { } v ? ControllerRecord.Parse(k, v) : null)
            .OfType<ControllerRecord>()];
}
