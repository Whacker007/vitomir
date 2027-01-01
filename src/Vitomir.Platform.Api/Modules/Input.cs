// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The neutral input: the window's events as a game reads them, moved into the API with the host's services.

namespace Vitomir.Platform.Modules;

/// <summary>
/// The kind of a neutral input event (platform API 1.3.0): the window's events a game reads, including the pointer entering and
/// leaving it. The numbers of the first eleven never change, because they are written on tapes.
/// </summary>
[Preview]
public enum LoopInputKind
{
    KeyDown,
    KeyUp,
    /// <summary>Text typed (<see cref="LoopInput.Text"/>), apart from the keys that made it.</summary>
    Text,
    PointerMove,
    ButtonDown,
    ButtonUp,
    Wheel,
    FocusGained,
    FocusLost,
    /// <summary>The picture's size changed (<see cref="LoopInput.X"/> by <see cref="LoopInput.Y"/>).</summary>
    Resized,
    /// <summary>The player asked the program to end (the last window closed, or the system's own request).</summary>
    Quit,
    /// <summary>The pointer came onto the window.</summary>
    PointerEnter,
    /// <summary>The pointer left the window.</summary>
    PointerLeave,
    /// <summary>The window was moved (<see cref="LoopInput.X"/>, <see cref="LoopInput.Y"/>: its new position).</summary>
    Moved,
    /// <summary>The window was minimized.</summary>
    Minimized,
    /// <summary>The window was maximized.</summary>
    Maximized,
    /// <summary>The window was restored from minimized or maximized.</summary>
    Restored,
    /// <summary>The window moved to another display.</summary>
    DisplayChanged,
    /// <summary>The player asked this window to close (its close box).</summary>
    CloseRequested,
    /// <summary>A controller's button went down (platform API 2.17.0): <see cref="LoopInput.Code"/> its number (<see cref="LoopControl"/>).</summary>
    ControlDown,
    /// <summary>A controller's button came up (platform API 2.17.0).</summary>
    ControlUp,
    /// <summary>
    /// A controller's axis moved (platform API 2.17.0): <see cref="LoopInput.Code"/> the axis (<see cref="LoopControl"/>) and
    /// <see cref="LoopInput.X"/> where it is now, −1 to 1 (a trigger 0 to 1); for a joystick's hat, the directions it holds now,
    /// <see cref="LoopControl.HatUp"/> and its fellows' bits.
    /// </summary>
    ControlAxis,
    /// <summary>A controller was plugged in (platform API 2.17.0): <see cref="LoopInput.Code"/> 0 for a gamepad, a joystick's number (from 1) for one SDL has no layout for.</summary>
    ControlAdded,
    /// <summary>A controller was taken away (platform API 2.17.0), <see cref="LoopInput.Code"/> as for <see cref="ControlAdded"/>: whatever of it was held is let go.</summary>
    ControlRemoved,
}

/// <summary>
/// The modifier keys held with a key (platform API 1.3.0): one bit each, with left and right kept separate, plus the lock keys'
/// states. The bits are the same as SDL 3's (<c>SDL_Keymod</c>), so a host on SDL converts nothing and its tapes read the same;
/// no SDL type is named.
/// </summary>
[Flags]
[Preview]
public enum LoopMods : ushort
{
    None = 0,
    LeftShift = 0x0001,
    RightShift = 0x0002,
    /// <summary>The fifth level's shift (some layouts).</summary>
    Level5 = 0x0004,
    LeftCtrl = 0x0040,
    RightCtrl = 0x0080,
    LeftAlt = 0x0100,
    RightAlt = 0x0200,
    LeftGui = 0x0400,
    RightGui = 0x0800,
    /// <summary>Num Lock on.</summary>
    Num = 0x1000,
    /// <summary>Caps Lock on.</summary>
    Caps = 0x2000,
    /// <summary>AltGr's mode key.</summary>
    Mode = 0x4000,
    /// <summary>Scroll Lock on.</summary>
    Scroll = 0x8000,
    Shift = LeftShift | RightShift,
    Ctrl = LeftCtrl | RightCtrl,
    Alt = LeftAlt | RightAlt,
    Gui = LeftGui | RightGui,
}

/// <summary>
/// A key's position (platform API 1.3.0): the <see cref="LoopInput.Code"/> of a key event, which is the key's USB HID usage
/// number whatever the player's layout (SDL calls these scan codes; <c>InputSource.Key</c> uses them too). Only the keys a game
/// names are listed; any other key is still its usage number.
/// </summary>
[Preview]
public static class LoopScancode
{
    public const int A = 4, B = 5, C = 6, D = 7, E = 8, F = 9, G = 10, H = 11, I = 12, J = 13, K = 14, L = 15, M = 16, N = 17,
                     O = 18, P = 19, Q = 20, R = 21, S = 22, T = 23, U = 24, V = 25, W = 26, X = 27, Y = 28, Z = 29,
                     Digit1 = 30, Digit2 = 31, Digit3 = 32, Digit4 = 33, Digit5 = 34, Digit6 = 35, Digit7 = 36, Digit8 = 37,
                     Digit9 = 38, Digit0 = 39,
                     Return = 40, Escape = 41, Backspace = 42, Tab = 43, Space = 44, Minus = 45, EqualsKey = 46, LeftBracket = 47,
                     RightBracket = 48, Backslash = 49, Semicolon = 51, Apostrophe = 52, Grave = 53, Comma = 54, Period = 55,
                     Slash = 56, CapsLock = 57,
                     F1 = 58, F2 = 59, F3 = 60, F4 = 61, F5 = 62, F6 = 63, F7 = 64, F8 = 65, F9 = 66, F10 = 67, F11 = 68, F12 = 69,
                     PrintScreen = 70, ScrollLock = 71, Pause = 72, Insert = 73, Home = 74, PageUp = 75, Delete = 76, End = 77,
                     PageDown = 78, Right = 79, Left = 80, Down = 81, Up = 82, NumLock = 83,
                     KeypadEnter = 88, Keypad1 = 89, Keypad2 = 90, Keypad3 = 91, Keypad4 = 92, Keypad5 = 93, Keypad6 = 94,
                     Keypad7 = 95, Keypad8 = 96, Keypad9 = 97, Keypad0 = 98,
                     LeftCtrl = 224, LeftShift = 225, LeftAlt = 226, LeftGui = 227, RightCtrl = 228, RightShift = 229,
                     RightAlt = 230, RightGui = 231;
}

/// <summary>
/// What a key types on the player's layout (platform API 1.3.0): the <see cref="LoopInput.Key"/> of a key event. A key that types
/// a character is that character (letters in lower case); a key that types none is its position (<see cref="LoopScancode"/>) plus
/// <see cref="NoCharacter"/>. These are SDL 3's key codes, so a host on SDL converts nothing. Only the keys a game names are listed.
/// </summary>
[Preview]
public static class LoopKey
{
    /// <summary>Added to a key's position when the key types no character.</summary>
    public const int NoCharacter = 0x40000000;

    public const int Return = '\r', Escape = 0x1b, Backspace = '\b', Tab = '\t', Space = ' ', Grave = '`',
                     A = 'a', B = 'b', C = 'c', D = 'd', E = 'e', F = 'f', G = 'g', H = 'h', I = 'i', J = 'j', K = 'k', L = 'l',
                     M = 'm', N = 'n', O = 'o', P = 'p', Q = 'q', R = 'r', S = 's', T = 't', U = 'u', V = 'v', W = 'w', X = 'x',
                     Y = 'y', Z = 'z',
                     Digit0 = '0', Digit1 = '1', Digit2 = '2', Digit3 = '3', Digit4 = '4', Digit5 = '5', Digit6 = '6',
                     Digit7 = '7', Digit8 = '8', Digit9 = '9',
                     F1 = NoCharacter | LoopScancode.F1, F2 = NoCharacter | LoopScancode.F2, F3 = NoCharacter | LoopScancode.F3,
                     F4 = NoCharacter | LoopScancode.F4, F5 = NoCharacter | LoopScancode.F5, F6 = NoCharacter | LoopScancode.F6,
                     F7 = NoCharacter | LoopScancode.F7, F8 = NoCharacter | LoopScancode.F8, F9 = NoCharacter | LoopScancode.F9,
                     F10 = NoCharacter | LoopScancode.F10, F11 = NoCharacter | LoopScancode.F11, F12 = NoCharacter | LoopScancode.F12,
                     Pause = NoCharacter | LoopScancode.Pause, PageUp = NoCharacter | LoopScancode.PageUp,
                     PageDown = NoCharacter | LoopScancode.PageDown, Right = NoCharacter | LoopScancode.Right,
                     Left = NoCharacter | LoopScancode.Left, Down = NoCharacter | LoopScancode.Down, Up = NoCharacter | LoopScancode.Up,
                     KeypadEnter = NoCharacter | LoopScancode.KeypadEnter;
}

/// <summary>The mouse's buttons by the platform's numbers (<see cref="LoopInput.Code"/> of a button event).</summary>
[Preview]
public static class LoopButton
{
    public const int Left = 1, Middle = 2, Right = 3, X1 = 4, X2 = 5;

    /// <summary>A button's bit in <see cref="LoopInput.Buttons"/> and in a held-buttons mask.</summary>
    public static uint Mask(int button) => button is > 0 and <= 32 ? 1u << (button - 1) : 0u;
}

/// <summary>
/// The controllers' buttons and axes by the platform's numbers (platform API 2.17.0; <see cref="LoopInput.Code"/> of a control event).
/// A <b>gamepad</b>, one whose layout SDL knows, has its buttons and axes by standard names whichever gamepad it is, by SDL 3's own
/// numbers (<c>SDL_GamepadButton</c>; an axis <see cref="AxisBase"/> past <c>SDL_GamepadAxis</c>), and every gamepad plugged in is
/// the same one to a game. A <b>joystick</b> SDL has no layout for is told by its number among those plugged in, from 1, and its
/// buttons, axes and hats by their numbers on it.
/// </summary>
[Preview]
public static class LoopControl
{
    /// <summary>A gamepad's buttons (SDL's: the face buttons by where they are, south the Xbox A and the PlayStation cross).</summary>
    public const int South = 0, East = 1, West = 2, North = 3, Back = 4, Guide = 5, Start = 6, LeftStick = 7, RightStick = 8,
                     LeftShoulder = 9, RightShoulder = 10, DpadUp = 11, DpadDown = 12, DpadLeft = 13, DpadRight = 14, Misc1 = 15,
                     RightPaddle1 = 16, LeftPaddle1 = 17, RightPaddle2 = 18, LeftPaddle2 = 19, Touchpad = 20;

    /// <summary>The first of a gamepad's axes' numbers.</summary>
    public const int AxisBase = 0x40;

    /// <summary>A gamepad's axes: the two sticks across and down (down positive, as SDL has them), and the two triggers.</summary>
    public const int LeftX = AxisBase, LeftY = AxisBase + 1, RightX = AxisBase + 2, RightY = AxisBase + 3,
                     LeftTrigger = AxisBase + 4, RightTrigger = AxisBase + 5;

    /// <summary>How far apart two joysticks' numbers are, and where a joystick's axes and hats begin among its own.</summary>
    public const int JoystickSpan = 0x1000, JoystickAxes = 0x800, JoystickHats = 0xC00;

    /// <summary>A joystick hat's directions (SDL's bits).</summary>
    public const int HatUp = 1, HatRight = 2, HatDown = 4, HatLeft = 8;

    /// <summary>A joystick's button (<paramref name="joystick"/> from 1, <paramref name="button"/> from 0).</summary>
    public static int JoystickButton(int joystick, int button) => joystick * JoystickSpan + button;

    /// <summary>A joystick's axis.</summary>
    public static int JoystickAxis(int joystick, int axis) => joystick * JoystickSpan + JoystickAxes + axis;

    /// <summary>A joystick's hat.</summary>
    public static int JoystickHat(int joystick, int hat) => joystick * JoystickSpan + JoystickHats + hat;

    /// <summary>Which joystick a number is on (from 1), or 0 for a gamepad's.</summary>
    public static int JoystickOf(int code) => code / JoystickSpan;
}

/// <summary>
/// A controller plugged in, as the host knows it (platform API 2.17.0; <see cref="Hosting.IControllers"/>): a gamepad's kind and
/// the standard inputs it reports, or a joystick's number; its name; how many buttons, axes and hats it has; and SDL's identity of
/// its make and model, so a game can tell the same controller, or one of the same kind, from another.
/// </summary>
[Preview]
public sealed record LoopController
{
    /// <summary>A joystick's number among those plugged in (from 1, <see cref="LoopControl.JoystickOf"/>), or 0 for a gamepad.</summary>
    public int Joystick { get; init; }

    /// <summary>Its name as the system gives it (<c>Xbox Series X Controller</c>).</summary>
    public string Name { get; init; } = "";

    /// <summary>A gamepad's kind (<see cref="LoopControllerFamily"/>), or <see cref="LoopControllerFamily.Joystick"/>.</summary>
    public string Family { get; init; } = LoopControllerFamily.Joystick;

    /// <summary>SDL's identity of its make and model, 32 hexadecimal digits: the same for two controllers of one model.</summary>
    public string Guid { get; init; } = "";

    /// <summary>Its maker's and its model's USB numbers, 0 when unknown.</summary>
    public int Vendor { get; init; }

    public int Product { get; init; }

    /// <summary>How many buttons, axes and hats the device itself has (a gamepad's as its joystick reports them).</summary>
    public int Buttons { get; init; }

    public int Axes { get; init; }

    public int Hats { get; init; }

    /// <summary>
    /// The inputs it has, by <see cref="LoopControl"/>'s numbers: a gamepad's standard buttons and axes that it reports having
    /// (a pad with no paddles has none of the four); a joystick's every button, axis and hat, under its number.
    /// </summary>
    public IReadOnlyList<int> Inputs { get; init; } = [];
}

/// <summary>
/// A keyboard plugged in, as the host knows it (platform API 2.17.0; <see cref="Hosting.IKeyboards"/>): its number for this run and
/// its name as the system gives it. The system says which keyboards there are, not which keys each one has.
/// </summary>
[Preview]
public sealed record LoopKeyboard
{
    /// <summary>The system's number for it while the program runs (not kept from one run to the next).</summary>
    public uint Id { get; init; }

    /// <summary>Its name as the system gives it; two keyboards of one model, or two parts of one keyboard, may share it.</summary>
    public string Name { get; init; } = "";
}

/// <summary>A gamepad's kinds as <see cref="LoopController.Family"/> names them (platform API 2.17.0): SDL's gamepad types.</summary>
[Preview]
public static class LoopControllerFamily
{
    public const string Standard = "standard", Xbox360 = "xbox360", XboxOne = "xboxone", PlayStation3 = "ps3", PlayStation4 = "ps4", PlayStation5 = "ps5",
                        SwitchPro = "switchpro", JoyConLeft = "joyconleft", JoyConRight = "joyconright", JoyConPair = "joyconpair",
                        GameCube = "gamecube", Steam = "steam", Joystick = "joystick";
}

/// <summary>
/// One input event in the platform's own terms (platform API 1.3.0): a key by its position (<see cref="LoopScancode"/>) and what it
/// types (<see cref="LoopKey"/>) with the modifiers held (<see cref="LoopMods"/>); a mouse button by the platform's number
/// (<see cref="LoopButton"/>); the pointer's position on the picture in pixels and its relative movement (the only movement there is
/// while the pointer is held for turning the camera); the wheel's turn; text; and the window's own events (<see cref="LoopInputKind"/>).
/// </summary>
[Preview]
public readonly record struct LoopInput(LoopInputKind Kind)
{
    /// <summary>A key's position (<see cref="LoopScancode"/>) or a mouse button's number (<see cref="LoopButton"/>).</summary>
    public int Code { get; init; }

    /// <summary>What a key types on the player's layout (<see cref="LoopKey"/>).</summary>
    public int Key { get; init; }

    /// <summary>The modifiers held with a key (<see cref="LoopMods"/>).</summary>
    public LoopMods Mods { get; init; }

    /// <summary>A key held down and repeating.</summary>
    public bool Repeat { get; init; }

    /// <summary>
    /// The pointer's position (for a move, a button or the wheel), a resize's width and height, a window move's new position, or a
    /// window event's two numbers as the host reported them.
    /// </summary>
    public float X { get; init; }

    public float Y { get; init; }

    /// <summary>The pointer's movement, or the wheel's turn (up positive in <see cref="DY"/>, as the system reports it).</summary>
    public float DX { get; init; }

    public float DY { get; init; }

    /// <summary>The mouse buttons held during a move, a bit each (<see cref="LoopButton.Mask"/>).</summary>
    public uint Buttons { get; init; }

    /// <summary>The text typed, for <see cref="LoopInputKind.Text"/>.</summary>
    public string Text { get; init; } = "";

    /// <summary>When it happened, in nanoseconds on the program's clock.</summary>
    public long TimeNs { get; init; }

    /// <summary>A key event (down or up).</summary>
    public bool IsKey => Kind is LoopInputKind.KeyDown or LoopInputKind.KeyUp;

    /// <summary>A mouse button event (down or up).</summary>
    public bool IsButton => Kind is LoopInputKind.ButtonDown or LoopInputKind.ButtonUp;

    /// <summary>A controller's event: a button, an axis, or one plugged in or taken away (platform API 2.17.0).</summary>
    public bool IsControl => Kind is LoopInputKind.ControlDown or LoopInputKind.ControlUp or LoopInputKind.ControlAxis
                                  or LoopInputKind.ControlAdded or LoopInputKind.ControlRemoved;
}
