// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A controller's inputs by name (Vitomir's own; GitHub #21): what the key page shows and the ini holds.
using System.Globalization;
using System.Text.RegularExpressions;
using Vitomir.Platform.Modules;

namespace Vitomir.Engine.Ui;

/// <summary>
/// The names of a controller's inputs (Vitomir's own; GitHub #21), the long one the ini holds and the short one the key page's
/// cell shows. A gamepad's: <c>Pad A</c>, <c>Pad B</c>, <c>Pad X</c>, <c>Pad Y</c> (the face buttons by where an Xbox pad has
/// those letters: A the bottom one), <c>Pad LB</c>, <c>Pad RB</c>, <c>Pad LT</c>, <c>Pad RT</c>, <c>Pad Back</c>,
/// <c>Pad Start</c>, <c>Pad Guide</c>, <c>Pad L3</c> and <c>Pad R3</c> (the sticks pressed), <c>Pad Up</c> and the d-pad's other
/// three, <c>Pad LS Up</c> and the left stick's other three ways, the same for <c>Pad RS</c>, and the extras (<c>Pad Misc</c>,
/// the paddles <c>Pad P1</c> to <c>Pad P4</c>, <c>Pad Touchpad</c>). A joystick's, by its number: <c>Joy 1 Button 3</c>,
/// <c>Joy 1 Axis 2+</c> and <c>Joy 1 Axis 2-</c>, <c>Joy 1 Hat 1 Up</c>, all counted from 1.
/// </summary>
public static class ControlNames
{
    static readonly (int Code, string Name)[] Buttons =
    [
        (LoopControl.South, "A"), (LoopControl.East, "B"), (LoopControl.West, "X"), (LoopControl.North, "Y"),
        (LoopControl.Back, "Back"), (LoopControl.Guide, "Guide"), (LoopControl.Start, "Start"), (LoopControl.LeftStick, "L3"),
        (LoopControl.RightStick, "R3"), (LoopControl.LeftShoulder, "LB"), (LoopControl.RightShoulder, "RB"),
        (LoopControl.DpadUp, "Up"), (LoopControl.DpadDown, "Down"), (LoopControl.DpadLeft, "Left"), (LoopControl.DpadRight, "Right"),
        (LoopControl.Misc1, "Misc"), (LoopControl.RightPaddle1, "P1"), (LoopControl.LeftPaddle1, "P2"), (LoopControl.RightPaddle2, "P3"),
        (LoopControl.LeftPaddle2, "P4"), (LoopControl.Touchpad, "Touchpad"),
    ];

    /// <summary>A gamepad's ways an axis is pushed: its number, which way (1 negative, 2 positive), the name.</summary>
    static readonly (int Code, int Which, string Name)[] Ways =
    [
        (LoopControl.LeftX, 1, "LS Left"), (LoopControl.LeftX, 2, "LS Right"), (LoopControl.LeftY, 1, "LS Up"), (LoopControl.LeftY, 2, "LS Down"),
        (LoopControl.RightX, 1, "RS Left"), (LoopControl.RightX, 2, "RS Right"), (LoopControl.RightY, 1, "RS Up"), (LoopControl.RightY, 2, "RS Down"),
        (LoopControl.LeftTrigger, 2, "LT"), (LoopControl.RightTrigger, 2, "RT"),
    ];

    static readonly string[] HatWays = ["Up", "Right", "Down", "Left"];

    /// <summary>The input of a gamepad's button.</summary>
    public static KeyChord Pad(int button) => KeyChord.Control(button);

    /// <summary>The input of a gamepad's axis pushed one way (<paramref name="positive"/>: right, down, a trigger pulled).</summary>
    public static KeyChord PadWay(int axis, bool positive) => KeyChord.Control(axis, positive ? 2 : 1);

    /// <summary>
    /// The buttons' names a kind of gamepad has printed on it, where they differ from the Xbox pad's the ini names them by
    /// (Vitomir's own; as SDL labels them, <c>SDL_GetGamepadButtonLabelForType</c>): PlayStation's shapes, L1 and R1, and its
    /// Select, Share or Create and Start or Options by the pad's age; Nintendo's letters, which sit where the Xbox pad's other
    /// letters do (its B is the bottom button), L and R, ZL and ZR, minus and plus; the GameCube's A at the bottom, B to the left,
    /// X to the right and Z on the right shoulder. Shown on the key page and in notices only; the ini keeps the place, so bindings
    /// carry from one kind of pad to another.
    /// </summary>
    static readonly Dictionary<string, (int Code, string Name)[]> Printed = new()
    {
        ["ps3"] =
        [
            (LoopControl.South, "Cross"), (LoopControl.East, "Circle"), (LoopControl.West, "Square"), (LoopControl.North, "Triangle"),
            (LoopControl.LeftShoulder, "L1"), (LoopControl.RightShoulder, "R1"), (LoopControl.Guide, "PS"), (LoopControl.Back, "Select"),
            (LoopControl.Start, "Start"),
        ],
        ["ps4"] =
        [
            (LoopControl.South, "Cross"), (LoopControl.East, "Circle"), (LoopControl.West, "Square"), (LoopControl.North, "Triangle"),
            (LoopControl.LeftShoulder, "L1"), (LoopControl.RightShoulder, "R1"), (LoopControl.Guide, "PS"), (LoopControl.Back, "Share"),
            (LoopControl.Start, "Options"),
        ],
        ["ps5"] =
        [
            (LoopControl.South, "Cross"), (LoopControl.East, "Circle"), (LoopControl.West, "Square"), (LoopControl.North, "Triangle"),
            (LoopControl.LeftShoulder, "L1"), (LoopControl.RightShoulder, "R1"), (LoopControl.Guide, "PS"), (LoopControl.Back, "Create"),
            (LoopControl.Start, "Options"), (LoopControl.Misc1, "Mute"),
        ],
        ["nintendo"] =
        [
            (LoopControl.South, "B"), (LoopControl.East, "A"), (LoopControl.West, "Y"), (LoopControl.North, "X"),
            (LoopControl.LeftShoulder, "L"), (LoopControl.RightShoulder, "R"), (LoopControl.Guide, "Home"), (LoopControl.Back, "Minus"),
            (LoopControl.Start, "Plus"), (LoopControl.Misc1, "Capture"),
        ],
        ["gamecube"] =
        [
            (LoopControl.South, "A"), (LoopControl.East, "X"), (LoopControl.West, "B"), (LoopControl.North, "Y"),
            (LoopControl.RightShoulder, "Z"), (LoopControl.Start, "Start"),
        ],
    };

    /// <summary>The triggers' printed names for a kind of pad.</summary>
    static readonly Dictionary<string, (string Left, string Right)> PrintedTriggers = new()
    {
        ["ps3"] = ("L2", "R2"),
        ["ps4"] = ("L2", "R2"),
        ["ps5"] = ("L2", "R2"),
        ["nintendo"] = ("ZL", "ZR"),
        ["gamecube"] = ("L", "R"),
    };

    /// <summary>Which printed names a kind of gamepad (<see cref="LoopControllerFamily"/>) has: ps3, ps4, ps5, nintendo, gamecube, or the Xbox pad's (null).</summary>
    public static string? PrintedSet(string? family) => family switch
    {
        LoopControllerFamily.PlayStation3 => "ps3",
        LoopControllerFamily.PlayStation4 => "ps4",
        LoopControllerFamily.PlayStation5 => "ps5",
        LoopControllerFamily.SwitchPro or LoopControllerFamily.JoyConPair or LoopControllerFamily.JoyConLeft
            or LoopControllerFamily.JoyConRight => "nintendo",
        LoopControllerFamily.GameCube => "gamecube",
        _ => null,
    };

    /// <summary>
    /// Which kind of pad a family is, for whether a controller plugged in is the kind the bindings were made with (Vitomir's own):
    /// an Xbox 360 pad and an Xbox One or Series pad are one kind, the PlayStations' are another, Nintendo's a third, the GameCube's
    /// its own; a pad SDL knows only as standard, or a Steam controller, is laid out and lettered as the Xbox pad.
    /// </summary>
    public static string Kind(string? family) => family switch
    {
        LoopControllerFamily.PlayStation3 or LoopControllerFamily.PlayStation4 or LoopControllerFamily.PlayStation5 => "playstation",
        LoopControllerFamily.SwitchPro or LoopControllerFamily.JoyConPair or LoopControllerFamily.JoyConLeft
            or LoopControllerFamily.JoyConRight => "nintendo",
        LoopControllerFamily.GameCube => "gamecube",
        LoopControllerFamily.Joystick => "joystick",
        _ => "xbox",
    };

    /// <summary>
    /// A controller input's name; <paramref name="brief"/> for a cell (a stick's way without <c>Pad</c>, a joystick's as <c>J1 B3</c>);
    /// <paramref name="family"/> names a gamepad's buttons as that kind of pad has them printed (<see cref="Printed"/>), and with none
    /// it is the ini's name.
    /// </summary>
    public static string Format(KeyChord chord, bool brief = false, string? family = null)
    {
        int code = chord.ControlCode, which = chord.ControlWhich;
        int joystick = LoopControl.JoystickOf(code);
        string? set = PrintedSet(family);
        if (joystick == 0)
        {
            if (set is not null && code < LoopControl.AxisBase && Array.Find(Printed[set], b => b.Code == code).Name is { } printed)
                return $"Pad {printed}";
            if (set is not null && code is LoopControl.LeftTrigger or LoopControl.RightTrigger && which == 2)
                return $"Pad {(code == LoopControl.LeftTrigger ? PrintedTriggers[set].Left : PrintedTriggers[set].Right)}";
            if (code < LoopControl.AxisBase)
                return Array.Find(Buttons, b => b.Code == code).Name is { } button ? $"Pad {button}" : $"Pad {code + 1}";
            var way = Array.Find(Ways, w => w.Code == code && w.Which == which).Name;
            if (way is null) return $"Pad Axis {code - LoopControl.AxisBase + 1}{(which == 1 ? "-" : "+")}";
            return brief && way.Contains(' ') ? way : $"Pad {way}";
        }
        int own = code - joystick * LoopControl.JoystickSpan;
        string n = joystick.ToString(CultureInfo.InvariantCulture);
        if (own >= LoopControl.JoystickHats)
        {
            int hat = own - LoopControl.JoystickHats + 1;
            return brief ? $"J{n} H{hat} {HatWays[which]}" : $"Joy {n} Hat {hat} {HatWays[which]}";
        }
        if (own >= LoopControl.JoystickAxes)
        {
            int axis = own - LoopControl.JoystickAxes + 1;
            string sign = which == 1 ? "-" : "+";
            return brief ? $"J{n} A{axis}{sign}" : $"Joy {n} Axis {axis}{sign}";
        }
        return brief ? $"J{n} B{own + 1}" : $"Joy {n} Button {own + 1}";
    }

    static readonly Regex JoystickName = new(@"^(?:joy\s*|j)(\d+)\s*(?:(?:button\s*|b)(\d+)|(?:axis\s*|a)(\d+)\s*([+-])|(?:hat\s*|h)(\d+)\s+(up|right|down|left))$",
                                             RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The input a controller's name stands for (the long name or the short, ignoring case), or null.</summary>
    public static int? Input(string name)
    {
        name = name.Trim();
        string rest = name.StartsWith("Pad ", StringComparison.OrdinalIgnoreCase) ? name[4..].Trim() : name;
        bool pad = rest.Length != name.Length;
        if (pad)
        {
            foreach (var (code, n) in Buttons)
                if (n.Equals(rest, StringComparison.OrdinalIgnoreCase)) return KeyChord.Control(code).Input;
            // A PlayStation pad's printed names read too (none of them is another button's name); Nintendo's letters would be.
            foreach (var (code, n) in Printed["ps3"].Concat(Printed["ps4"]).Concat(Printed["ps5"]))
                if (n.Equals(rest, StringComparison.OrdinalIgnoreCase)) return KeyChord.Control(code).Input;
            if (rest.Equals("L2", StringComparison.OrdinalIgnoreCase)) return KeyChord.Control(LoopControl.LeftTrigger, 2).Input;
            if (rest.Equals("R2", StringComparison.OrdinalIgnoreCase)) return KeyChord.Control(LoopControl.RightTrigger, 2).Input;
        }
        // A stick's way is the gamepad's with or without "Pad"; a trigger only with it (LT alone could be a key's someday).
        foreach (var (code, which, n) in Ways)
            if (n.Equals(rest, StringComparison.OrdinalIgnoreCase) && (pad || n.Contains(' '))) return KeyChord.Control(code, which).Input;
        if (JoystickName.Match(name) is not { Success: true } m) return null;
        int joystick = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (joystick is < 1 or > 32) return null;
        if (m.Groups[2].Success && int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) is >= 1 and <= 0x800 and var button)
            return KeyChord.Control(LoopControl.JoystickButton(joystick, button - 1)).Input;
        if (m.Groups[3].Success && int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) is >= 1 and <= 0x400 and var axis)
            return KeyChord.Control(LoopControl.JoystickAxis(joystick, axis - 1), m.Groups[4].Value == "-" ? 1 : 2).Input;
        if (m.Groups[5].Success && int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture) is >= 1 and <= 0x400 and var hat)
            return KeyChord.Control(LoopControl.JoystickHat(joystick, hat - 1),
                                    Array.FindIndex(HatWays, w => w.Equals(m.Groups[6].Value, StringComparison.OrdinalIgnoreCase))).Input;
        return null;
    }
}
