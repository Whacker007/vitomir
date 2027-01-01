// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The host services a game asks for through the services door.
using Vitomir.Platform.Modules;
using Vitomir.Platform.Windowing;

namespace Vitomir.Platform.Hosting;

/// <summary>What a run asks of the window: the switches that shape it.</summary>
/// <param name="Headless">no window at all (a still)</param>
/// <param name="Width">the picture's width</param>
/// <param name="Height">the picture's height</param>
/// <param name="SizeGiven">whether <c>--size</c> set the size</param>
/// <param name="Windowed"><c>--window</c></param>
/// <param name="FullScreen"><c>--fullscreen</c></param>
/// <param name="Harness">a harness run (<c>--ui-click</c>, <c>--frames</c>, <c>--frame-ms</c>, <c>--shot</c>)</param>
/// <param name="Borderless">the value of <c>--borderless</c></param>
/// <remarks>
/// The window code belongs to the host (the platform's renderer) in both programs. What the window used to ask of the game
/// itself (the tape, the settings file, the log), the game now passes here.
/// </remarks>
[Preview]
public readonly record struct WindowAsk(bool Headless, int Width, int Height, bool SizeGiven, bool Windowed, bool FullScreen, bool Harness, string? Borderless)
{
    /// <summary>True when the run replays a tape: the window is a plain one at the tape's size, never kept and never full screen.</summary>
    public bool Replaying { get; init; }
    /// <summary>True for a replay nobody watches (a check, or <c>--replay-fast</c>): drawn at the recording's size and shown small.</summary>
    public bool Unwatched { get; init; }
    /// <summary><c>--replay-full</c>: an unwatched replay shown at its own size.</summary>
    public bool ReplayFull { get; init; }
    /// <summary><c>--replay-slot</c>: where this replay's window sits among several unwatched replays (<c>--replay-folder</c>).</summary>
    public int ReplaySlot { get; init; }
    /// <summary>Where the window saves its state between starts (<c>[window]</c>); null to save nothing.</summary>
    public IWindowSettings? Settings { get; init; }
    /// <summary>The game's log, for the window's messages (they also go to the console).</summary>
    public Action<string>? Log { get; init; }
}

/// <summary>
/// A harness's scripted input (<c>--ui-click</c>, <c>--ui-type</c>, <c>--menu-steps</c>). The steps are pushed into the host's own
/// input queue, one per frame from <c>ScriptedInput.FirstFrame</c>, so they take the same path as a player's input. Implemented by
/// the platform's SDL host (<c>Vitomir.Platform.Render.Windowing.ScriptedInput</c>) for both programs.
/// </summary>
[Preview]
public interface IScriptedInput
{
    /// <summary>Finds where a step's <c>@template</c> is on the picture; returns null while it is not on screen.</summary>
    Func<string, (float X, float Y)?>? Aim { get; set; }
    /// <summary>Writes the picture for a <c>shot:</c> step to the named file.</summary>
    Action<string>? Shoot { get; set; }
    /// <summary>Whether more steps are still to come.</summary>
    bool Pending { get; }
    /// <summary>Pushes this frame's step.</summary>
    void Pump(int frame);
}

/// <summary>
/// A key as a harness step names it: the input (a key position, <see cref="LoopScancode"/>, or <see cref="ScriptKeys.MouseBase"/>
/// plus a mouse button number) and the modifiers held with it, one bit each (<see cref="Shift"/>, <see cref="Ctrl"/>,
/// <see cref="Alt"/>, the same bits as the key page).
/// </summary>
[Preview]
public readonly record struct ScriptKey(int Input, int Mods)
{
    public const int Shift = 1, Ctrl = 2, Alt = 4;
}

/// <summary>
/// What a harness's scripted input needs from the game's keys. (The scripted input moved from the old program to the platform's
/// SDL host, which names no engine type.) It covers reading a key name the way the key page reads it, the base above which an input
/// is a mouse button, the US keycode for a key position, the keys the harness holds (the binding layer reads these as held, since
/// SDL's own state doesn't see a pushed key), and a key's name for the log.
/// </summary>
[Preview]
public sealed class ScriptKeys
{
    /// <summary>Reads a key or button name (<c>Ctrl+V</c>, <c>Keypad 4</c>, <c>Middle Click</c>); returns null when it names none.</summary>
    public required Func<string, ScriptKey?> Parse { get; init; }
    /// <summary>An input above this value is a mouse button (the input minus this value is the button number).</summary>
    public required int MouseBase { get; init; }
    /// <summary>Returns the US layout's keycode for a key position.</summary>
    public required Func<int, int> UsKey { get; init; }
    /// <summary>The keys and buttons the harness is holding down now.</summary>
    public required ISet<int> Held { get; init; }
    /// <summary>Returns a key's name as the log writes it.</summary>
    public required Func<ScriptKey, string> Name { get; init; }
}

/// <summary>
/// The window's modes and sizes, for the Display page of the Options screen (which <c>OptionsHost</c> used to ask of the old
/// program's window directly). The rows are the original interface's (<c>FullScreen.WindowModes</c>: window, borderless window,
/// borderless full screen, full screen); a mode is a width and a height.
/// </summary>
[Preview]
public interface IWindowModes
{
    /// <summary>Returns the row in use.</summary>
    int Mode();
    /// <summary>Returns the sizes a row offers.</summary>
    IReadOnlyList<(int Width, int Height)> ModesFor(int row);
    /// <summary>Returns the size a row would use now.</summary>
    (int Width, int Height) CurrentFor(int row);
    /// <summary>Applies a row and its size to the window (OK on the Display page).</summary>
    bool SetDisplay(int row, int width, int height);
    /// <summary>Whether the window is full screen.</summary>
    bool IsFull { get; }
    /// <summary>Returns the full-screen mode in use.</summary>
    (int Width, int Height) Current();
    /// <summary>Returns the desktop's own size, when known.</summary>
    (int Width, int Height)? Desktop();
    /// <summary>Returns the display's own modes while full screen; null when they aren't available.</summary>
    IReadOnlyList<(int Width, int Height)>? FullModes();
    /// <summary>Changes the full-screen mode.</summary>
    bool SetFullMode(int width, int height);
    /// <summary>Returns the window's current size.</summary>
    (int Width, int Height) WindowSize();
    /// <summary>Resizes the window (a window mode chosen on the Display screen) and writes it to the log.</summary>
    bool SetWindowSize(int width, int height);
}

/// <summary>
/// The host's clock (a host service, through the services door): the wall clock that frame times use, for anything a game
/// measures as it happens (a run or a scene restarted, how long a movie was shown).
/// </summary>
[Preview]
public interface IHostClock
{
    /// <summary>The wall clock, in nanoseconds.</summary>
    ulong Now();

    /// <summary>The wall clock, in milliseconds.</summary>
    ulong Ticks();
}

/// <summary>The keyboard (a host service): keys held, modifiers, the system's text input and system keys.</summary>
[Preview]
public interface IKeyboard
{
    /// <summary>Returns whether a key (<see cref="LoopScancode"/>) is held now, read straight from the system (never from a tape).</summary>
    bool KeyDown(int scancode);

    /// <summary>Returns every key's state by scancode, as the window last saw it.</summary>
    ReadOnlySpan<bool> Keyboard();

    /// <summary>Releases every key as far as the window knows (after a focus loss, or when a movie ends).</summary>
    void ResetKeyboard();

    /// <summary>The modifiers held, as the window last saw them.</summary>
    LoopMods Mods { get; set; }

    /// <summary>Whether the system's text input is on in the window.</summary>
    bool TextInputActive { get; }

    /// <summary>Turns the system's text input on or off in the window.</summary>
    void TextInput(bool on);

    /// <summary>Sets which system keys are held back while the window has focus, and whether Alt+Tab is let through.</summary>
    void SystemKeys(bool winKey, bool altTab);

    /// <summary>A key's name as the player's system names it (<see cref="LoopScancode"/>), for showing a binding.</summary>
    [Preview]
    string KeyName(int scancode) => $"key {scancode}";
}

/// <summary>The pointer (a host service): its buttons and position, showing or hiding it, relative mode, moving it, keeping it in the window.</summary>
[Preview]
public interface IPointer
{
    /// <summary>Returns the buttons held (<see cref="LoopButton.Mask"/>) and where the pointer is on the picture.</summary>
    uint Buttons(out float x, out float y);

    /// <summary>Shows or hides the system pointer.</summary>
    void ShowCursor(bool shown);

    /// <summary>Holds the pointer in the window with relative motion, or releases it.</summary>
    void RelativeMouse(bool on);

    /// <summary>Moves the pointer to a point on the picture.</summary>
    void Warp(float x, float y);

    /// <summary>Keeps the pointer inside the window, or releases it.</summary>
    void ConfineMouse(bool on);
}

/// <summary>
/// The controllers plugged in (a host service, platform API 2.17.0): what each is (<see cref="LoopController"/>), so a game can
/// tell one from another and know which inputs it has. Asked when a controller comes or goes (<see cref="LoopInputKind.ControlAdded"/>).
/// </summary>
[Preview]
public interface IControllers
{
    /// <summary>The controllers plugged in now: the gamepads, then the joysticks by their numbers.</summary>
    IReadOnlyList<LoopController> Controllers();
}

/// <summary>
/// The keyboards plugged in (a host service, platform API 2.17.0): their names (<see cref="LoopKeyboard"/>), so a game can tell when
/// one it has not seen comes. Cheap to ask; a game asks now and then, as the system sends no word of a keyboard coming in every case.
/// </summary>
[Preview]
public interface IKeyboards
{
    /// <summary>The keyboards plugged in now, as the system lists them (empty where it lists none).</summary>
    IReadOnlyList<LoopKeyboard> Keyboards();
}

/// <summary>The clipboard (a host service): the system's text clipboard.</summary>
[Preview]
public interface IClipboard
{
    /// <summary>Returns the clipboard's text, or null.</summary>
    string? Clipboard();

    /// <summary>Puts text on the clipboard.</summary>
    void SetClipboard(string text);
}

/// <summary>
/// The window (a host service): created by the first run that asks for it and reused by the rest. It covers the picture size, the
/// title, the modes and sizes for an options screen, what the window saves between starts, and its own behavior (frame, position,
/// staying on top).
/// </summary>
[Preview]
public interface IWindow
{
    /// <summary>Creates the window on the first ask (later runs reuse it) and sets its title. Returns false when headless (no window).</summary>
    bool OpenWindow(string title, WindowAsk ask);

    /// <summary>Why the host stopped the run, or null. The game's loop ends when this is set.</summary>
    string? Stopped { get; }

    /// <summary>Whether there is a window (there is none when headless, or before it is created).</summary>
    bool HasWindow { get; }

    /// <summary>Returns the picture size, which is the window size when there are no bars.</summary>
    (int Width, int Height) PictureSize();

    /// <summary>Returns the size the world is drawn at this frame when it differs from the picture's own (in borderless full screen).</summary>
    (int Width, int Height)? WorldSize();

    /// <summary>Sets the window's title.</summary>
    void Title(string title);

    /// <summary>The window's modes and sizes for an options screen; null when there is no window.</summary>
    IWindowModes? Modes { get; }

    /// <summary>Where the window saves its state between starts when the host does it; null when the game saves it itself.</summary>
    IWindowSettings? WindowSettings { get; }

    /// <summary>Switches full screen on or off, as the player's key asks.</summary>
    void ToggleFullScreen();

    /// <summary>Resizes the window.</summary>
    void Resize(int width, int height);

    /// <summary>Keeps the window's own frame (the grip, and a dragged size restored).</summary>
    void KeepFrame();

    /// <summary>Saves the window's position once it stops moving.</summary>
    void KeepPlace();

    /// <summary>Keeps a borderless window on top while it has focus.</summary>
    void KeepOnTop();

    /// <summary>Called at the end of the program: saves the window's position and closes it.</summary>
    void Close();

    /// <summary>
    /// Called when the game receives <paramref name="e"/> (including a window move or resize): the window updates its saved
    /// position and size from it, in step with the game.
    /// </summary>
    void Heard(in LoopInput e) { }

    /// <summary>Whether the window's grip shows this frame (<see cref="Windowing.WindowGrip"/>: a window with no title bar, the pointer near its top).</summary>
    bool GripShown => false;

    /// <summary>Whether the pointer is over the grip. The grip is then drawn brighter and the game's own cursor is hidden (the system pointer shows there).</summary>
    bool GripOver => false;
}

/// <summary>
/// The developer's host (a host service for developer runs, given only with <c>--developer</c> or a harness switch): a harness's
/// scripted input, a text console, the log window, and every frame's picture kept so it can be read back.
/// </summary>
[Preview]
public interface IDeveloperHost
{
    /// <summary>Returns a harness's scripted input, pushed into the host's input queue one frame at a time with its keys named by <paramref name="keys"/>; null for none.</summary>
    IScriptedInput? Script(string? steps, string? typed, ScriptKeys keys);

    /// <summary>Returns a line typed at the text console (its own window, or the terminal), or null when none is waiting.</summary>
    string? TextConsole(bool ownWindow, string? title = null) => null;

    /// <summary>Whether the text console's own window was closed.</summary>
    bool TextConsoleClosed => false;

    /// <summary>Opens or closes the log window for <paramref name="game"/> (null leaves it as it is); returns why, when it can't.</summary>
    string? LogWindow(string game, bool? on = true) => null;

    /// <summary>Keeps every frame's picture where it can be read back (for a frame dump).</summary>
    void KeepPictures() { }

    /// <summary>Returns the picture as last shown, RGBA at its own size, or null when none is available.</summary>
    byte[]? LastPicture(out int width, out int height) { width = height = 0; return null; }
}

/// <summary>What a game asks of the GPU when it opens the 1.1 look (<see cref="IClassicLooks.Open"/>).</summary>
/// <param name="Driver">the GPU driver named with <c>--gpu</c>, or null for the platform's choice</param>
/// <param name="Debug">turns on the driver's validation (<c>--gpu-debug</c>, with the log on)</param>
/// <param name="NoVsync">doesn't wait for the screen (<c>--no-vsync</c>, or the player's VSync off)</param>
/// <param name="Unwatched">a replay nobody watches, drawn as fast as the machine can: the word for its log line, or null</param>
[Preview]
public readonly record struct LookAsk(string? Driver, bool Debug, bool NoVsync, string? Unwatched = null);

/// <summary>
/// Opens the 1.1 look (through the services door): the GPU is created by the first run that asks and reused by the rest,
/// as the 1.1 look a game draws through (<see cref="Presentation.Classic.IClassicLook"/>).
/// </summary>
[Preview]
public interface IClassicLooks
{
    /// <summary>Returns the look, created with the GPU on the first ask and the same one after.</summary>
    Presentation.Classic.IClassicLook Open(LookAsk ask);
    /// <summary>The GPU driver's name, or "?" before there is one.</summary>
    string Driver { get; }
}

/// <summary>
/// How the platform renderer poses the people's skins: everyone every frame, or by distance (those near every frame, those further
/// every <see cref="MidEvery"/>th or <see cref="FarEvery"/>th frame, and those out of view not at all when <see cref="Cull"/> is set).
/// </summary>
[Preview]
public sealed record PeopleSkinningAsk(bool EveryFrame = false, bool Cull = true, float NearMetres = 12f, float FarMetres = 30f, int MidEvery = 2, int FarEvery = 4);

/// <summary>
/// The program's Advanced Graphical Settings page (through the services door). A game
/// that draws its own interface (the Classic game, with the original's) opens it over that interface, where the original opened its
/// Advanced display screen. The page belongs to the program (its rows, the program's settings, each change shown immediately, OK
/// keeping them) and is drawn like the other screens over the game (<see cref="Interface.IScreensOver"/>).
/// </summary>
[Preview]
public interface IGraphicsPage
{
    /// <summary>Opens the page over the game's interface. Returns false when it can't be opened now (and nothing opens).</summary>
    bool Open();
    /// <summary>Whether it is open.</summary>
    bool IsOpen { get; }
}

/// <summary>
/// The graphics rows a game applies itself (2.0's advanced graphics page; through the services door): rows that change the game's
/// own numbers rather than the picture, read every frame so the page's preview shows immediately. Presentation only: a game keeps
/// them out of its rules, recordings and saves.
/// </summary>
[Preview]
public interface IGraphicsRows
{
    /// <summary>
    /// How far the world is drawn, as a multiple of the game's own distance (1 is the game's own; 1.5 to 4 when asked). The far clip
    /// and the start and end of the distance fog move out together.
    /// </summary>
    float DrawDistance { get; }
}

/// <summary>What a game asks of the GPU when it opens the modern look (<see cref="IModernLooks.Open"/>).</summary>
/// <param name="Driver">the GPU driver named, or null for the platform's choice</param>
/// <param name="Quality">the graphics quality preset (low, medium, high, ultra), or null for the renderer's own choice</param>
/// <param name="VSync">whether the picture waits for the screen</param>
/// <param name="PictureWidth">the picture's width (0 for the window's own)</param>
/// <param name="PictureHeight">the picture's height (0 for the window's own)</param>
/// <param name="Look">the time-of-day look (<c>morning</c>, <c>dusk</c>, …), or null for the default</param>
/// <param name="CharacterTextureLimit">the largest side a character texture is uploaded at (1024, 2048, 4096; 0 for the default)</param>
/// <param name="Skinning">how the people's skins are posed (null for the renderer's default)</param>
[Preview]
public sealed record ModernLookAsk(string? Driver = null, string? Quality = null, bool VSync = true, int PictureWidth = 0, int PictureHeight = 0,
                                   string? Look = null, int CharacterTextureLimit = 0, PeopleSkinningAsk? Skinning = null);

/// <summary>
/// Opens the modern look (through the services door): the platform renderer, created on the host's window by
/// the first game that asks (or, with no window, drawing into a target at the run's size) and reused after. A window draws one look:
/// the modern look can't be opened once the 1.1 look has been (<see cref="IClassicLooks"/>), and the reverse.
/// </summary>
[Preview]
public interface IModernLooks
{
    /// <summary>Returns the look, created on the first ask and the same one after.</summary>
    Presentation.IModernLook Open(ModernLookAsk ask);
}

/// <summary>The sound device (through the services door): the program's speakers, opened at a game's format.</summary>
[Preview]
public interface ISpeakers
{
    /// <summary>Returns an output at <paramref name="format"/> (a muted or headless run's output goes nowhere: <see cref="Audio.AudioOutput.Live"/> is false).</summary>
    Audio.AudioOutput Speakers(Audio.AudioFormat format);
}
