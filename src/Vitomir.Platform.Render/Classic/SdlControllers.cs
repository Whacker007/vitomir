// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The controllers plugged in (Vitomir's own; GitHub #21): SDL's gamepads and joysticks opened as they come, and each joystick's number.
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Classic;

/// <summary>
/// The controllers SDL reports (Vitomir's own; GitHub #21): each gamepad opened when it is plugged in, so its buttons and axes
/// come as events, and each joystick SDL has no gamepad layout for opened with a number of its own, from 1, the lowest free one,
/// so a stick unplugged and plugged back keeps its number while no other has come between. Nothing is mapped here: what a
/// control does is the game's bindings'. A controller SDL knows as a gamepad sends both gamepad and joystick events; only the
/// gamepad's are kept (<see cref="JoystickNumber"/> is 0 for it).
/// </summary>
public static unsafe class SdlControllers
{
    static readonly Dictionary<SDL_JoystickID, nint> gamepads = [];
    static readonly Dictionary<SDL_JoystickID, (int Number, nint Handle)> joysticks = [];

    /// <summary>Whether SDL's gamepad side is up: started once, after the video (<see cref="Start"/>).</summary>
    public static bool Started { get; private set; }

    /// <summary>Starts SDL's gamepads and joysticks; a failure is said and leaves the game without them.</summary>
    public static void Start()
    {
        if (Started) return;
        Started = SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        if (!Started) Console.WriteLine($"controllers: SDL's gamepads could not start ({SDL_GetError()}); the keyboard and mouse only");
    }

    /// <summary>How many controllers are open now.</summary>
    public static int Count => gamepads.Count + joysticks.Count;

    /// <summary>A gamepad plugged in: opened. Returns false when it could not be.</summary>
    public static bool AddGamepad(SDL_JoystickID which)
    {
        if (gamepads.ContainsKey(which)) return true;
        var pad = SDL_OpenGamepad(which);
        if (pad == null)
        {
            Console.WriteLine($"controllers: a gamepad could not be opened ({SDL_GetError()})");
            return false;
        }
        gamepads[which] = (nint)pad;
        Console.WriteLine($"controllers: gamepad \"{SDL_GetGamepadName(pad) ?? "unnamed"}\" plugged in ({gamepads.Count} now)");
        return true;
    }

    /// <summary>A gamepad taken away: closed. Returns whether it was one of ours.</summary>
    public static bool RemoveGamepad(SDL_JoystickID which)
    {
        if (!gamepads.Remove(which, out var pad)) return false;
        SDL_CloseGamepad((SDL_Gamepad*)pad);
        Console.WriteLine($"controllers: a gamepad taken away ({gamepads.Count} left)");
        return true;
    }

    /// <summary>A joystick plugged in that is not a gamepad: opened with the lowest free number. Returns it, or 0.</summary>
    public static int AddJoystick(SDL_JoystickID which)
    {
        if (SDL_IsGamepad(which)) return 0;
        if (joysticks.TryGetValue(which, out var known)) return known.Number;
        var stick = SDL_OpenJoystick(which);
        if (stick == null)
        {
            Console.WriteLine($"controllers: a joystick could not be opened ({SDL_GetError()})");
            return 0;
        }
        int number = 1;
        while (joysticks.Values.Any(j => j.Number == number)) number++;
        joysticks[which] = (number, (nint)stick);
        Console.WriteLine($"controllers: joystick {number} \"{SDL_GetJoystickName(stick) ?? "unnamed"}\" plugged in");
        return number;
    }

    /// <summary>A joystick taken away: closed. Returns its number, or 0 when it was not one of ours.</summary>
    public static int RemoveJoystick(SDL_JoystickID which)
    {
        if (!joysticks.Remove(which, out var stick)) return 0;
        SDL_CloseJoystick((SDL_Joystick*)stick.Handle);
        Console.WriteLine($"controllers: joystick {stick.Number} taken away");
        return stick.Number;
    }

    /// <summary>A joystick event's joystick number (from 1), or 0 when it is a gamepad's or one not opened.</summary>
    public static int JoystickNumber(SDL_JoystickID which) => joysticks.TryGetValue(which, out var j) ? j.Number : 0;

    /// <summary>A stick's or trigger's value from SDL's numbers to −1..1.</summary>
    public static float Axis(short value) => Math.Clamp(value / 32767f, -1f, 1f);

    /// <summary>What each controller plugged in is (platform API 2.17.0): the gamepads, then the joysticks by their numbers.</summary>
    /// <summary>The keyboards SDL lists now (<c>SDL_GetKeyboards</c>), each with its name; none before the video is up.</summary>
    public static IReadOnlyList<Vitomir.Platform.Modules.LoopKeyboard> Keyboards()
    {
        var made = new List<Vitomir.Platform.Modules.LoopKeyboard>();
        using var ids = SDL_GetKeyboards();
        if (ids is null) return made;
        for (int i = 0; i < ids.Count; i++)
            made.Add(new() { Id = (uint)ids[i], Name = SDL_GetKeyboardNameForID(ids[i]) ?? "" });
        return made;
    }

    public static IReadOnlyList<Vitomir.Platform.Modules.LoopController> Controllers()
    {
        var list = new List<Vitomir.Platform.Modules.LoopController>();
        foreach (var pad in gamepads.Values) list.Add(Gamepad((SDL_Gamepad*)pad));
        foreach (var (number, handle) in joysticks.Values.OrderBy(j => j.Number)) list.Add(Joystick(number, (SDL_Joystick*)handle));
        return list;
    }

    /// <summary>A gamepad as the game is told of it: its kind, the standard buttons and axes it reports, its make.</summary>
    static Vitomir.Platform.Modules.LoopController Gamepad(SDL_Gamepad* pad)
    {
        var inputs = new List<int>();
        for (int b = 0; b < (int)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_COUNT; b++)
            if (SDL_GamepadHasButton(pad, (SDL_GamepadButton)b)) inputs.Add(b);
        for (int a = 0; a < (int)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT; a++)
            if (SDL_GamepadHasAxis(pad, (SDL_GamepadAxis)a)) inputs.Add(Vitomir.Platform.Modules.LoopControl.AxisBase + a);
        var stick = SDL_GetGamepadJoystick(pad);
        return new()
        {
            Joystick = 0,
            Name = SDL_GetGamepadName(pad) ?? "",
            Family = Family(SDL_GetGamepadType(pad)),
            Guid = stick == null ? "" : Hex(SDL_GetJoystickGUID(stick)),
            Vendor = SDL_GetGamepadVendor(pad),
            Product = SDL_GetGamepadProduct(pad),
            Buttons = stick == null ? 0 : SDL_GetNumJoystickButtons(stick),
            Axes = stick == null ? 0 : SDL_GetNumJoystickAxes(stick),
            Hats = stick == null ? 0 : SDL_GetNumJoystickHats(stick),
            Inputs = inputs,
        };
    }

    /// <summary>A joystick as the game is told of it: its number, its every button, axis and hat, its make.</summary>
    static Vitomir.Platform.Modules.LoopController Joystick(int number, SDL_Joystick* stick)
    {
        int buttons = Math.Max(0, SDL_GetNumJoystickButtons(stick)), axes = Math.Max(0, SDL_GetNumJoystickAxes(stick)),
            hats = Math.Max(0, SDL_GetNumJoystickHats(stick));
        var inputs = new List<int>();
        for (int b = 0; b < buttons; b++) inputs.Add(Vitomir.Platform.Modules.LoopControl.JoystickButton(number, b));
        for (int a = 0; a < axes; a++) inputs.Add(Vitomir.Platform.Modules.LoopControl.JoystickAxis(number, a));
        for (int h = 0; h < hats; h++) inputs.Add(Vitomir.Platform.Modules.LoopControl.JoystickHat(number, h));
        return new()
        {
            Joystick = number,
            Name = SDL_GetJoystickName(stick) ?? "",
            Family = Vitomir.Platform.Modules.LoopControllerFamily.Joystick,
            Guid = Hex(SDL_GetJoystickGUID(stick)),
            Vendor = SDL_GetJoystickVendor(stick),
            Product = SDL_GetJoystickProduct(stick),
            Buttons = buttons,
            Axes = axes,
            Hats = hats,
            Inputs = inputs,
        };
    }

    /// <summary>SDL's gamepad type as <see cref="Vitomir.Platform.Modules.LoopControllerFamily"/> names it.</summary>
    static string Family(SDL_GamepadType type) => type switch
    {
        SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOX360 => Vitomir.Platform.Modules.LoopControllerFamily.Xbox360,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOXONE => Vitomir.Platform.Modules.LoopControllerFamily.XboxOne,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_PS3 => Vitomir.Platform.Modules.LoopControllerFamily.PlayStation3,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_PS4 => Vitomir.Platform.Modules.LoopControllerFamily.PlayStation4,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5 => Vitomir.Platform.Modules.LoopControllerFamily.PlayStation5,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_PRO => Vitomir.Platform.Modules.LoopControllerFamily.SwitchPro,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_LEFT => Vitomir.Platform.Modules.LoopControllerFamily.JoyConLeft,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_RIGHT => Vitomir.Platform.Modules.LoopControllerFamily.JoyConRight,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_PAIR => Vitomir.Platform.Modules.LoopControllerFamily.JoyConPair,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_GAMECUBE => Vitomir.Platform.Modules.LoopControllerFamily.GameCube,
        SDL_GamepadType.SDL_GAMEPAD_TYPE_STEAM => Vitomir.Platform.Modules.LoopControllerFamily.Steam,
        _ => Vitomir.Platform.Modules.LoopControllerFamily.Standard,
    };

    /// <summary>SDL's identity of a make and model as 32 hexadecimal digits.</summary>
    static string Hex(SDL_GUID guid)
    {
        var bytes = new byte[16];
        for (int i = 0; i < 16; i++) bytes[i] = guid.data[i];
        return Convert.ToHexStringLower(bytes);
    }
}
