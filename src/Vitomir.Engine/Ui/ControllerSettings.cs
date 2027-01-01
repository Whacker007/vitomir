// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A controller's own settings (Vitomir's own; GitHub #21): vitomir.ini's [controller], set on the key page.
using System.Globalization;
using Vitomir.Engine.Diagnostics;

namespace Vitomir.Engine.Ui;

/// <summary>
/// A controller's settings (Vitomir's own; GitHub #21), <c>vitomir.ini</c>'s <c>[controller]</c>, set on the key page's last rows:
/// <b>which stick moves the pointer</b> (<c>pointer = none</c>, <c>left</c> or <c>right</c>; none by default, as nothing on a
/// controller is anything until the player says so), <b>how fast</b> (<c>pointerspeed</c>, a part of the picture's height a
/// second at a full push: slow, normal or fast on the page), <b>which stick turns and tilts the camera</b> (<c>camera</c>) and how
/// fast (<c>cameraspeed</c>, a part of the keys' own 180° a second at a full push), whether the tilt and the turn go the other way
/// (<c>inverttilt</c>, <c>invertturn</c>), <b>which stick walks the character</b> (<c>move</c>; past <c>runpush</c> of its way, ini
/// only, the character runs, with <c>analog</c> on), <b>whether how far a stick is pushed sets the speed</b> (<c>analog</c>: off, the
/// default, a stick past its dead zone turns the camera at its full speed and walks; on, the further the faster, and pushed far it
/// runs), <b>how long a button is held for its long press</b> (<c>holdtime</c>, seconds: short, normal or long on the page; a shorter press is a tap),
/// <b>the sticks' dead zone</b> (<c>deadzone</c>, how far a stick is pushed before it counts: small,
/// medium or large on the page) and <b>the triggers' pull</b> (<c>trigger</c>, ini only). A stick does one of the three jobs: given
/// one, it leaves the others (<see cref="WithStick"/>).
/// </summary>
public sealed record ControllerSettings(string PointerStick = "none", float PointerSpeed = 1f, float DeadZone = 0.35f, float Trigger = 0.5f,
                                        string CameraStick = "none", float CameraSpeed = 1f, bool InvertTilt = false, bool InvertTurn = false,
                                        string MoveStick = "none", float RunPush = 0.75f, bool Analog = false, float HoldTime = 0.5f)
{
    /// <summary>The three jobs a stick can be given, as the ini's keys name them.</summary>
    public static readonly string[] Jobs = ["pointer", "camera", "move"];

    /// <summary>The stick a job has.</summary>
    public string StickOf(string job) => job switch { "pointer" => PointerStick, "camera" => CameraStick, "move" => MoveStick, _ => "none" };

    /// <summary>A job given <paramref name="stick"/>; the other jobs that had it are given none, so a stick does one thing.</summary>
    public ControllerSettings WithStick(string job, string stick)
    {
        var s = this;
        if (stick != "none")
        {
            if (job != "pointer" && s.PointerStick == stick) s = s with { PointerStick = "none" };
            if (job != "camera" && s.CameraStick == stick) s = s with { CameraStick = "none" };
            if (job != "move" && s.MoveStick == stick) s = s with { MoveStick = "none" };
        }
        return job switch
        {
            "pointer" => s with { PointerStick = stick },
            "camera" => s with { CameraStick = stick },
            "move" => s with { MoveStick = stick },
            _ => s,
        };
    }

    /// <summary>The ini's section.</summary>
    public const string Section = "controller";

    /// <summary>The settings in force: the player's, or the defaults.</summary>
    public static ControllerSettings Current { get; set; } = new();

    /// <summary>The sticks the pointer can be moved by, in the page's order.</summary>
    public static readonly string[] Sticks = ["none", "left", "right"];

    /// <summary>The page's pointer speeds, dead zones and long-press times: a word for each, and its number.</summary>
    public static readonly (string Name, float Value)[] Speeds = [("slow", 0.5f), ("normal", 1f), ("fast", 2f)],
                                                      Zones = [("small", 0.2f), ("medium", 0.35f), ("large", 0.5f)],
                                                      HoldTimes = [("short", 0.35f), ("normal", 0.5f), ("long", 0.8f)];

    /// <summary>The word the page shows for a number: the nearest of the page's, or the number itself.</summary>
    public static string Word((string Name, float Value)[] choices, float value) =>
        choices.FirstOrDefault(c => MathF.Abs(c.Value - value) < 0.001f).Name ?? value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The next of the page's choices after a number (the first after one that is none of them).</summary>
    public static float Next((string Name, float Value)[] choices, float value)
    {
        int at = Array.FindIndex(choices, c => MathF.Abs(c.Value - value) < 0.001f);
        return choices[(at + 1) % choices.Length].Value;
    }

    /// <summary>A <c>[controller]</c> section over these settings; a value that does not read is said and the setting kept.</summary>
    public ControllerSettings Over(IniFile ini, Action<string>? complain = null)
    {
        var s = this;
        foreach (string job in Jobs)
        {
            if (ini[$"{Section}.{job}"] is not { } stick) continue;
            string word = stick.Trim().ToLowerInvariant();
            if (Sticks.Contains(word)) s = s.WithStick(job, word);
            else complain?.Invoke($"[controller] {job} = {stick}: none, left or right; {s.StickOf(job)} kept");
        }
        bool Switch(string key, bool now)
        {
            if (ini[$"{Section}.{key}"] is not { } text) return now;
            switch (text.Trim().ToLowerInvariant())
            {
                case "1" or "on" or "yes" or "true": return true;
                case "0" or "off" or "no" or "false": return false;
                default: complain?.Invoke($"[controller] {key} = {text}: on or off; {(now ? "on" : "off")} kept"); return now;
            }
        }
        s = s with { InvertTilt = Switch("inverttilt", s.InvertTilt), InvertTurn = Switch("invertturn", s.InvertTurn), Analog = Switch("analog", s.Analog) };
        float Number(string key, float now, float lo, float hi)
        {
            if (ini[$"{Section}.{key}"] is not { } text) return now;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v >= lo && v <= hi) return v;
            complain?.Invoke($"[controller] {key} = {text}: not a number from {lo} to {hi}; {now} kept");
            return now;
        }
        return s with
        {
            PointerSpeed = Number("pointerspeed", s.PointerSpeed, 0.1f, 5f),
            DeadZone = Number("deadzone", s.DeadZone, 0.05f, 0.9f),
            Trigger = Number("trigger", s.Trigger, 0.05f, 0.95f),
            CameraSpeed = Number("cameraspeed", s.CameraSpeed, 0.1f, 5f),
            RunPush = Number("runpush", s.RunPush, 0.1f, 1f),
            HoldTime = Number("holdtime", s.HoldTime, 0.2f, 2f),
        };
    }

    /// <summary>The player's settings: the defaults, then the player's own <c>vitomir.ini</c> (or <paramref name="userPath"/>).</summary>
    public static ControllerSettings Parse(string? userPath = null, Action<string>? complain = null)
    {
        string path = userPath ?? Diag.UserSettingsPath;
        return File.Exists(path) ? new ControllerSettings().Over(IniFile.Read(path), complain) : new ControllerSettings();
    }

    /// <summary>What goes into <c>[controller]</c>.</summary>
    public IEnumerable<KeyValuePair<string, string>> Values() =>
    [
        new("pointer", PointerStick),
        new("pointerspeed", PointerSpeed.ToString("0.##", CultureInfo.InvariantCulture)),
        new("deadzone", DeadZone.ToString("0.##", CultureInfo.InvariantCulture)),
        new("trigger", Trigger.ToString("0.##", CultureInfo.InvariantCulture)),
        new("camera", CameraStick),
        new("cameraspeed", CameraSpeed.ToString("0.##", CultureInfo.InvariantCulture)),
        new("inverttilt", InvertTilt ? "on" : "off"),
        new("invertturn", InvertTurn ? "on" : "off"),
        new("move", MoveStick),
        new("runpush", RunPush.ToString("0.##", CultureInfo.InvariantCulture)),
        new("analog", Analog ? "on" : "off"),
        new("holdtime", HoldTime.ToString("0.##", CultureInfo.InvariantCulture)),
    ];

    /// <summary>Writes <see cref="Values"/> into the player's own <c>vitomir.ini</c> (or <paramref name="path"/>).</summary>
    public void Save(string? path = null) => SettingsFile.Set(path ?? Diag.UserSettingsPath, Section, Values());
}
