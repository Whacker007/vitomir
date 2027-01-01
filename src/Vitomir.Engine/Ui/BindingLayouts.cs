// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Saved bindings (Vitomir's own; GitHub #21, a player's ask, Whacker007 2026-12-30): "one bind format and file type for keyboard,
// and one for controllers. People should be able to save as many layouts as they want."
using System.Globalization;
using System.Text;
using Vitomir.Engine.Diagnostics;

namespace Vitomir.Engine.Ui;

/// <summary>
/// One set of saved bindings (Vitomir's own): a keyboard's (its keys and mouse buttons, whether the keyboard has a number pad, and
/// the keyboards it was made with) or a controller's (its buttons, sticks, triggers and hats, with the controller's settings and the
/// controllers it was made with, so another can be matched to it), under the name the player gave it.
/// </summary>
public sealed record BindingLayout(string Name, bool Controller, DateTime Saved, IReadOnlyDictionary<KeyCommand, IReadOnlyList<KeyChord>> Bindings,
                                   ControllerSettings? Settings = null, IReadOnlyList<ControllerRecord>? Devices = null, string Path = "",
                                   bool? NumberPad = null, IReadOnlyList<string>? Keyboards = null)
{
    /// <summary>What the list says of it: its name, and the controller it was made with or the day it was saved.</summary>
    public string Line =>
        Devices is { Count: > 0 } d ? $"{Name}   ({string.Join(", ", d.Select(r => r.Name.Length > 0 ? r.Name : ControllerDevices.FamilyName(r.Family)))})"
                                    : $"{Name}   ({Saved.ToString("d MMM yyyy", CultureInfo.InvariantCulture)})";
}

/// <summary>
/// Saved bindings as files (Vitomir's own): <c>.vkeys</c> for a keyboard's, <c>.vpad</c> for a controller's, plain text in the
/// Classic game's own <c>Layouts</c> folder, as many as the player keeps. A file holds a <c>[layout]</c> section (its kind, its name,
/// when it was saved), for a controller <c>[devices]</c> (the controllers it was made with, as <c>vitomir.ini</c> keeps them) and
/// <c>[controller]</c> (the controller's settings), for a keyboard <c>[devices]</c>' <c>keyboards</c> line (the keyboards it was made
/// with) and <c>[keyboard]</c>'s <c>numberpad</c>, and <c>[bindings]</c>: every command with that device's bindings, in the ini's own
/// names (<c>stop = Pad B, Pad LS Down</c>), an empty one for a command with none. Loading puts a command's bindings for that device in
/// place of the ones it has; a command the file does not name keeps its own (a set saved before the command came), a name the game
/// does not know is passed over and said. A file may be copied from one player to another.
/// </summary>
public static class BindingLayouts
{
    public const string KeyboardExtension = ".vkeys", ControllerExtension = ".vpad";

    /// <summary>The folder they are kept in: <c>Layouts</c> in the Classic game's own folder, beside <c>vitomir.ini</c>.</summary>
    public static string DefaultFolder => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Diag.UserSettingsPath) ?? ".", "Layouts");

    /// <summary>The extension of a kind's files.</summary>
    public static string Extension(bool controller) => controller ? ControllerExtension : KeyboardExtension;

    /// <summary>A name made fit for a file's: what Windows refuses taken out, trimmed, never empty.</summary>
    public static string FileName(string name)
    {
        var bad = new HashSet<char>(System.IO.Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']));
        string clean = new string(name.Where(c => !bad.Contains(c) && !char.IsControl(c)).ToArray()).Trim().TrimEnd('.');
        return clean.Length == 0 ? "bindings" : clean;
    }

    /// <summary>The set <paramref name="keys"/> make for one device now, named.</summary>
    public static BindingLayout From(string name, bool controller, KeyBindings keys, ControllerSettings? settings = null,
                                     IReadOnlyList<ControllerRecord>? devices = null, DateTime? when = null,
                                     bool? numberPad = null, IReadOnlyList<string>? keyboards = null) =>
        new(name, controller, when ?? DateTime.Now,
            KeyBindings.All.ToDictionary(i => i.Command, i => (IReadOnlyList<KeyChord>)keys.Chords(i.Command, controller).ToList()),
            controller ? settings : null, controller ? devices : null, "", controller ? null : numberPad ?? true, controller ? null : keyboards ?? []);

    /// <summary>The file's text.</summary>
    public static string Text(BindingLayout layout)
    {
        var w = new StringBuilder();
        string kind = layout.Controller ? "controller" : "keyboard";
        w.AppendLine($"# Vitomir {kind} bindings, saved from Options > keybinds. Copy this file into another player's Layouts folder to share it.");
        w.AppendLine("[layout]");
        w.AppendLine($"kind = {kind}");
        w.AppendLine($"name = {layout.Name}");
        w.AppendLine($"saved = {layout.Saved.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}");
        if (layout.Controller)
        {
            w.AppendLine();
            w.AppendLine("[devices]");
            foreach (var r in layout.Devices ?? []) w.AppendLine($"{r.Key} = {r.Value}");
            w.AppendLine();
            w.AppendLine("[controller]");
            foreach (var (key, value) in (layout.Settings ?? new ControllerSettings()).Values()) w.AppendLine($"{key} = {value}");
        }
        else
        {
            w.AppendLine();
            w.AppendLine("[devices]");
            w.AppendLine($"keyboards = {string.Join(" | ", layout.Keyboards ?? [])}".TrimEnd());
            w.AppendLine();
            w.AppendLine("[keyboard]");
            w.AppendLine($"numberpad = {(layout.NumberPad ?? true ? "on" : "off")}");
        }
        w.AppendLine();
        w.AppendLine("[bindings]");
        foreach (var info in KeyBindings.All)
        {
            var chords = layout.Bindings.TryGetValue(info.Command, out var c) ? c : [];
            w.AppendLine($"{info.Id} = {string.Join(", ", chords)}".TrimEnd());
        }
        return w.ToString();
    }

    /// <summary>Writes a set into <paramref name="folder"/> under its name (made fit for a file's), replacing one of that name. Returns its path.</summary>
    public static string Write(string folder, BindingLayout layout)
    {
        Directory.CreateDirectory(folder);
        string path = System.IO.Path.Combine(folder, FileName(layout.Name) + Extension(layout.Controller));
        File.WriteAllText(path, Text(layout), new UTF8Encoding(false));
        return path;
    }

    /// <summary>The path a set of this name and kind would have in <paramref name="folder"/>.</summary>
    public static string PathOf(string folder, string name, bool controller) =>
        System.IO.Path.Combine(folder, FileName(name) + Extension(controller));

    /// <summary>A set read from its file's text; what does not read is said in <paramref name="problems"/> and passed over.</summary>
    public static BindingLayout? Parse(string text, string path = "", List<string>? problems = null)
    {
        var ini = IniFile.Parse(text);
        string? kind = ini["layout.kind"]?.Trim().ToLowerInvariant();
        if (kind is not ("keyboard" or "controller")) { problems?.Add($"{path}: [layout] kind is not keyboard or controller"); return null; }
        bool controller = kind == "controller";
        string name = ini["layout.name"]?.Trim() is { Length: > 0 } n ? n : System.IO.Path.GetFileNameWithoutExtension(path);
        DateTime saved = DateTime.TryParseExact(ini["layout.saved"]?.Trim(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                                                DateTimeStyles.None, out var s) ? s : File.Exists(path) ? File.GetLastWriteTime(path) : default;
        var bindings = new Dictionary<KeyCommand, IReadOnlyList<KeyChord>>();
        foreach (var info in KeyBindings.All)
        {
            if (ini[$"bindings.{info.Id}"] is not { } line) continue;
            var chords = new List<KeyChord>();
            foreach (var part in line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (KeyChord.Parse(part) is not { } chord) { problems?.Add($"{path}: {info.Id} = {part}: not a key or a control the game knows"); continue; }
                if (chord.IsControl != controller) { problems?.Add($"{path}: {info.Id} = {part}: a {(chord.IsControl ? "controller's" : "keyboard's")} in a {kind}'s set"); continue; }
                chords.Add(chord);
            }
            bindings[info.Command] = chords;
        }
        ControllerSettings? settings = controller ? new ControllerSettings().Over(ini, m => problems?.Add($"{path}: {m}")) : null;
        IReadOnlyList<ControllerRecord>? devices = controller
            ? [.. new[] { "gamepad" }.Concat(Enumerable.Range(1, 32).Select(i => $"joystick{i}"))
                .Select(k => ini[$"devices.{k}"] is { Length: > 0 } v ? ControllerRecord.Parse(k, v) : null).OfType<ControllerRecord>()]
            : null;
        bool? numberPad = controller ? null : new KeyboardSettings().Over(ini, m => problems?.Add($"{path}: {m}")).NumberPad;
        IReadOnlyList<string>? keyboards = controller ? null : KeyboardDevices.Names(ini["devices.keyboards"] ?? "");
        return new(name, controller, saved, bindings, settings, devices, path, numberPad, keyboards);
    }

    /// <summary>A set read from its file, or null (and said) when it cannot be read.</summary>
    public static BindingLayout? Read(string path, List<string>? problems = null)
    {
        try { return Parse(File.ReadAllText(path), path, problems); }
        catch (IOException e) { problems?.Add($"{path}: {e.Message}"); return null; }
        catch (UnauthorizedAccessException e) { problems?.Add($"{path}: {e.Message}"); return null; }
    }

    /// <summary>The sets of one kind kept in <paramref name="folder"/>, by name.</summary>
    public static List<BindingLayout> List(string folder, bool controller, List<string>? problems = null)
    {
        if (!Directory.Exists(folder)) return [];
        return [.. Directory.EnumerateFiles(folder, "*" + Extension(controller))
            .Select(p => Read(p, problems)).OfType<BindingLayout>().Where(l => l.Controller == controller)
            .OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// A set put into <paramref name="keys"/>: each command it names has that device's bindings replaced by the set's, its other
    /// device's left as they are; a command it does not name is left as it is.
    /// </summary>
    public static void Apply(BindingLayout layout, KeyBindings keys)
    {
        foreach (var (command, chords) in layout.Bindings)
            keys.Set(command, [.. keys.Chords(command, !layout.Controller), .. chords]);
    }
}
