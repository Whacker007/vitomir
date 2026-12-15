// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What 1.1's frame controller asks of its host: the Classic game's own view of the program's services.
using Vitomir.Platform.Audio;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir;

/// <summary>
/// What 1.1's frame controller asks of its host, the Classic game's own since 2.0 (it was the platform renderer's
/// contract, which the program's host implemented). Every service in it is the API's, offered at the services door (Q275 (a)):
/// the window (<see cref="IWindow"/>), the clock (<see cref="IHostClock"/>), the keyboard (<see cref="IKeyboard"/>), the pointer
/// (<see cref="IPointer"/>), the clipboard (<see cref="IClipboard"/>), the developer's (<see cref="IDeveloperHost"/>), the 1.1
/// look's opening (<see cref="IClassicLooks"/>) and the speakers (<see cref="ISpeakers"/>); <see cref="DoorHost"/> makes one of
/// them. What is the game's own is kept here too: the runs' state across them (the next run, the menu's notice, the count, the
/// text field's keyboard).
/// </summary>
public unsafe interface IClassicHost : IWindow, IHostClock, IKeyboard, IPointer, IClipboard, IDeveloperHost
{
    // ---- the runs (the game's own state across them) --------------------------------------------------
    /// <summary>The next run's arguments: set, the program goes on to that run when this one ends (a new game, a
    /// load, the main menu); left null, it ends with this one.</summary>
    string[]? NextRun { get; set; }
    /// <summary>A message the next run's main menu shows (a load that failed).</summary>
    string? MenuNotice { get; set; }
    /// <summary>The runs before this one (the opening films play only in the first); the program's loop of runs counts them.</summary>
    int Runs { get; set; }
    /// <summary>Whether the keyboard's text is on for a field of the menus (kept across the runs).</summary>
    bool Typing { get; set; }

    // ---- the GPU and the picture -------------------------------------------------------------------------
    /// <summary>The 1.1 look, its GPU made by the first run that asks and kept by the rest (the module never draws).</summary>
    IClassicLook OpenGpu(LookAsk ask);
    /// <summary>The process's exit code when the look stopped a run (<see cref="IWindow.Stopped"/>).</summary>
    const int StoppedExitCode = 3;
    /// <summary>The GPU's driver's name, or "?" before there is one.</summary>
    string GpuDriver { get; }
    /// <summary>The picture's size, which is the window's when there are no bars; false (and nothing written) with no window.</summary>
    bool PictureSize(int* w, int* h);

    // ---- the input ---------------------------------------------------------------------------------------
    /// <summary>
    /// The input's live side: what the binding layer asks of the window (the keys and buttons held, the modifiers, the picture's
    /// size, the clipboard). Its events are the program's to gather: the frame is handed them, and reads them there.
    /// </summary>
    IInputHost Input { get; }

    // ---- the sound device --------------------------------------------------------------------------------
    /// <summary>The platform's audio output with the program's device behind it, at the source's format.</summary>
    AudioOutput Speakers(AudioFormat format);
}

/// <summary>
/// The live input (the Classic game's view of the program's keyboard, pointer, window and clipboard): what the tape reads
/// when it records or runs with no tape, and what the binding layer asks of the window, in the platform's neutral terms. A
/// replay reads none of the input from here, only whether its window was closed, and puts its window to the recorded sizes through
/// it.
/// </summary>
public interface IInputHost
{
    /// <summary>The next event the game is to hear, its pointer in the picture's pixels; false when there are no more now.</summary>
    bool Poll(out LoopInput e);
    /// <summary>A replay's turn: the events thrown away; true when the player closed the window among them.</summary>
    bool Closed();
    /// <summary>The mouse buttons held (a bit each, <see cref="LoopButton.Mask"/>) and the pointer's place on the picture.</summary>
    uint Buttons(out float x, out float y);
    /// <summary>The modifiers held, as the keyboard has them; set, the keyboard is told.</summary>
    LoopMods Mods { get; set; }
    /// <summary>The keys held, by position (<see cref="LoopScancode"/>).</summary>
    ReadOnlySpan<bool> Keyboard();
    /// <summary>Every key the keyboard holds let go (a focus change).</summary>
    void ResetKeyboard();
    /// <summary>Whether a text field has the keyboard's text (the text input on in the window).</summary>
    bool TextInputActive { get; }
    /// <summary>The window and full screen swapped (Alt+Enter).</summary>
    void ToggleFullScreen();
    /// <summary>Whether there is a window (none headless, or before the first is made).</summary>
    bool HasWindow { get; }
    /// <summary>The picture's size (the window's, when there are no bars), or 0 by 0 with no window.</summary>
    (int Width, int Height) PictureSize();
    /// <summary>A replay's window put to the size its recording's was; said when it will not go.</summary>
    void Resize(int width, int height);
    /// <summary>The system's clipboard text, or null (Ctrl+V in the in-game text lines).</summary>
    string? Clipboard();
    /// <summary>Text put on the system's clipboard (Ctrl+C in the in-game text lines).</summary>
    void SetClipboard(string text);
}

/// <summary>
/// The host made from the services door: each of <see cref="IClassicHost"/>'s services the one the program offers, and the
/// runs' state kept here for the process. The program's host (the platform's) offers them all; a developer's only under
/// <c>--developer</c> (none: the harness's asks answer nothing).
/// </summary>
public sealed unsafe class DoorHost(IWindow window, IHostClock clock, IKeyboard keyboard, IPointer pointer, IClipboard clipboard,
                                    IClassicLooks looks, ISpeakers speakers, IDeveloperHost? developer = null) : IClassicHost, IInputHost
{
    public string[]? NextRun { get; set; }
    public string? MenuNotice { get; set; }
    public int Runs { get; set; }
    public bool Typing { get; set; }

    public IClassicLook OpenGpu(LookAsk ask) => looks.Open(ask);
    public string GpuDriver => looks.Driver;

    public bool PictureSize(int* w, int* h)
    {
        if (!window.HasWindow) return false;
        (*w, *h) = window.PictureSize();
        return true;
    }

    public IInputHost Input => this;
    public AudioOutput Speakers(AudioFormat format) => speakers.Speakers(format);

    // ---- the window --------------------------------------------------------------------------------------
    public bool OpenWindow(string title, WindowAsk ask) => window.OpenWindow(title, ask);
    public string? Stopped => window.Stopped;
    public bool HasWindow => window.HasWindow;
    public (int Width, int Height) PictureSize() => window.PictureSize();
    public (int Width, int Height)? WorldSize() => window.WorldSize();
    public void Title(string title) => window.Title(title);
    public IWindowModes? Modes => window.Modes;
    public Vitomir.Platform.Windowing.IWindowSettings? WindowSettings => window.WindowSettings;
    public void ToggleFullScreen() => window.ToggleFullScreen();
    public void Resize(int width, int height) => window.Resize(width, height);
    public void KeepFrame() => window.KeepFrame();
    public void KeepPlace() => window.KeepPlace();
    public void KeepOnTop() => window.KeepOnTop();
    public void Close() => window.Close();
    public void Heard(in LoopInput e) => window.Heard(e);

    // ---- the clock ---------------------------------------------------------------------------------------
    public ulong Now() => clock.Now();
    public ulong Ticks() => clock.Ticks();

    // ---- the keyboard ------------------------------------------------------------------------------------
    public bool KeyDown(int scancode) => keyboard.KeyDown(scancode);
    public ReadOnlySpan<bool> Keyboard() => keyboard.Keyboard();
    public void ResetKeyboard() => keyboard.ResetKeyboard();
    public LoopMods Mods { get => keyboard.Mods; set => keyboard.Mods = value; }
    public bool TextInputActive => keyboard.TextInputActive;
    public void TextInput(bool on) => keyboard.TextInput(on);
    public void SystemKeys(bool winKey, bool altTab) => keyboard.SystemKeys(winKey, altTab);

    // ---- the pointer -------------------------------------------------------------------------------------
    public uint Buttons(out float x, out float y) => pointer.Buttons(out x, out y);
    public void ShowCursor(bool shown) => pointer.ShowCursor(shown);
    public void RelativeMouse(bool on) => pointer.RelativeMouse(on);
    public void Warp(float x, float y) => pointer.Warp(x, y);
    public void ConfineMouse(bool on) => pointer.ConfineMouse(on);

    // ---- the clipboard -----------------------------------------------------------------------------------
    public string? Clipboard() => clipboard.Clipboard();
    public void SetClipboard(string text) => clipboard.SetClipboard(text);

    // ---- the developer's ---------------------------------------------------------------------------------
    public IScriptedInput? Script(string? steps, string? typed, ScriptKeys keys) => developer?.Script(steps, typed, keys);
    public string? TextConsole(bool ownWindow, string? title = null) => developer?.TextConsole(ownWindow, title);
    public bool TextConsoleClosed => developer?.TextConsoleClosed ?? false;
    public string? LogWindow(string game, bool? on = true) => developer?.LogWindow(game, on);
    public void KeepPictures() => developer?.KeepPictures();
    public byte[]? LastPicture(out int width, out int height)
    {
        width = height = 0;
        return developer?.LastPicture(out width, out height);
    }

    // ---- the input's live side (the frame's events are the program's, handed in: none are polled here) ---------
    bool IInputHost.Poll(out LoopInput e) { e = default; return false; }
    bool IInputHost.Closed() => false;
}
