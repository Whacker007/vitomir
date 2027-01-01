// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Platform.Control;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Render.Windowing;
using static SDL.SDL3;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's part of a game it plays on its one loop with the modern look and the program's menus (Vitomir's own). It offers, at
/// the services door, the player's actions from their bindings (<see cref="IActions"/>) and what the program's settings and switches
/// give the game (<see cref="Hosting.PlaySetup"/>: the window, the look, the saves folder). Each frame's input goes first to the screens
/// over the game (the program's menus among them) and the rest to the actions, with the picture's place in the window; the window's
/// close ends the game. After the frame come the frame cap and the screenshot key. A headless run (<c>--headless --frames n</c>) ends
/// after its frames, and the menus' still (<see cref="MenuStill"/>) after its picture is saved.
/// </summary>
internal sealed unsafe class ProgramPlay
{
    readonly Cli cli;
    readonly PlatformSettings settings;
    readonly HostLog log;
    readonly InputCollector input;
    readonly ActionInput actions;
    Interface.IScreensOver? over;
    bool textOn;   // the window's typed text turned on for a text field
    ProgramMenus? menus;
    bool paused;
    readonly int headlessFrames;   // a headless run's frames (--frames), then its end; 0 with a window
    readonly MenuStill? still;     // the menus' still asked (--headless-screen pause|controls|graphics), or null
    int stillDrawn;                // frames drawn with the still's menu open
    long frames;
    long capNs, capNext;           // the frame cap's picture time on the host's clock, and the next picture's (0: none)
    bool capAsked;
    Windowing.GameWindowSettings? windowKept;   // the game's window file: its VSync and frame limit

    /// <summary>
    /// The program's own switches for a game it plays with its menus: the window's, the picture's, the frame cap, muted sound, streamer
    /// mode, a headless run's frames, and the menus' still's. A game that checks its own command line lets them pass
    /// (<see cref="Hosting.IProgram.IsProgramSwitch"/>).
    /// </summary>
    public static readonly string[] Switches =
    [
        "--window", "--fullscreen", "--borderless", "--size", "--centered", "--windowed", "--picture", "--frame-cap", "--no-vsync", "--gpu",
        "--quality", "--mute",
        Vitomir.Platform.Presentation.StreamerMode.Switch, "--headless", "--frames", "--frame-ms",
        MenuStill.Flag, "--seconds", "--ui-wait", "--ui-press", "--ui-focus", "--ui-scale",
    ];

    /// <summary>One of the world's ticks per frame, a hair over its length so that each frame takes exactly one: the menus' still's step.</summary>
    static readonly long TickNs = (long)Math.Ceiling((double)Core.World.TickSeconds * 1e9);

    public ProgramPlay(Cli cli, PlatformSettings settings, HostLog log)
    {
        (this.cli, this.settings, this.log) = (cli, settings, log);
        still = MenuStill.Of(cli, out _);
        headlessFrames = still is null && cli.Flag("--headless") ? Math.Max(1, cli.Int("--frames", LoopCommand.DefaultFrames)) : 0;
        if (still is not null && cli.Float("--ui-scale", 0f) is var scale && scale > 0f) settings.InterfaceScale = scale;
        input = new InputCollector(settings, log.Say);   // the player's bindings, said in the log as the program's play says them
        actions = input.Actions;
    }

    /// <summary>
    /// Returns the time a frame hands the world: the host clock's, or for the menus' still exactly one tick, so that its picture is the
    /// same on any machine (the world <c>--seconds</c> of ticks in, as for a still).
    /// </summary>
    public long StepNs(long hostElapsedNs) => still is null ? hostElapsedNs : TickNs;

    /// <summary>
    /// Offers the game, at the services door, the actions and the window, look and saves folder that the game's window file and the
    /// switches give. As for every game: the window's place, size and mode and its VSync (overridden by <c>--no-vsync</c>) come from the
    /// game's window file (<c>Games\&lt;id&gt;\window.json</c>, set on the launcher's Play page); the picture's size from <c>--picture</c>
    /// (or else the window's own, with the Graphics page's Render Scale applied); the GPU from <c>--gpu</c>; and the modern look's quality
    /// from <c>--quality</c> (or else the renderer's choice for the GPU).
    /// </summary>
    public void Offer(ServiceSet services, bool windowless, string gameId, Windowing.GameWindowSettings windowKept) =>
        Offer(services, Setup(windowless, gameId, windowKept));

    /// <summary>Offers the game the actions and <paramref name="setup"/> (made by <see cref="Setup"/>), at the services door.</summary>
    public void Offer(ServiceSet services, Hosting.PlaySetup setup) => services.Add<IActions>(actions).Add(setup);

    /// <summary>
    /// Returns the window, look and saves folder that the game's window file and the switches give (what <see cref="Offer"/> offers):
    /// made before the game is loaded when the program opens its window first (its loading screen, <see cref="Hosting.GameLoading"/>).
    /// </summary>
    public Hosting.PlaySetup Setup(bool windowless, string gameId, Windowing.GameWindowSettings windowKept)
    {
        this.windowKept = windowKept;
        // The window code prints its lines itself: the log's file takes each once more, unless a game in a window's printed lines go
        // there already (the log's Say would print it to the terminal a second time).
        var window = WindowAsk(windowless, windowKept) with { Log = line => { if (TextConsole.Lines is null) log.Printed(line); } };
        var picture = still is not null ? (W: still.Width, H: still.Height) : cli.Size("--picture") ?? (0, 0);
        var look = new Hosting.ModernLookAsk(cli.Arg("--gpu"), cli.Arg("--quality"), VSyncOn(cli, windowKept.Read()), picture.W, picture.H);
        return new Hosting.PlaySetup(PlatformVersion.Text, window, look, UserData.Saves(gameId));
    }

    /// <summary>Returns whether a run waits for the screen: the game's window file's <c>vsync</c> (on unless it says off), overridden by <c>--no-vsync</c>.</summary>
    public static bool VSyncOn(Cli cli, Windowing.WindowKeys keys) => !cli.Flag("--no-vsync") && Windowing.FrameKeys.VSyncOn(keys);

    /// <summary>
    /// Returns the frame cap requested for a run (pictures per second; 0 for none): <c>--frame-cap</c>, or else the game's window file's
    /// frame limit (<c>framelimit</c>, set on the launcher's Play page). A switch outside its range stops the run, with the reason.
    /// </summary>
    public static float FrameCapFor(Cli cli, Windowing.WindowKeys keys)
    {
        if (cli.Arg("--frame-cap") is not { } text) return Windowing.FrameKeys.Limit(keys);
        if (!float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) || !(v is >= 0f and <= 1000f))
            throw new CommandLineException($"--frame-cap is pictures a second from 0 (none) to 1000, not '{text}'");
        return v;
    }

    /// <summary>
    /// Returns how the game's window opens (one window behavior for every game, the platform's): its place, size and mode kept per game
    /// (<c>Games\&lt;id&gt;\window.json</c>), borderless full screen at the desktop's size on a first start, and the platform's switches
    /// (<c>--window</c>, <c>--fullscreen</c>, <c>--borderless WxH</c>, <c>--size WxH</c>). A run's <c>--centered WxH</c> is a window of
    /// that size with no title bar at the center of the display's whole bounds, ignoring the taskbar (the window of <c>--borderless
    /// WxH</c>), and <c>--windowed WxH</c> is a window of that size with its title bar. A headless run's picture is <c>--size</c>'s, or
    /// 640x480.
    /// </summary>
    public Hosting.WindowAsk WindowAsk(bool windowless, Windowing.GameWindowSettings windowKept)
    {
        if (windowless)
        {
            var (w, h) = still is not null ? (still.Width, still.Height) : cli.Size("--size") ?? (ProgramLoop.PictureWidth, ProgramLoop.PictureHeight);
            return new Hosting.WindowAsk(Headless: false, w, h, SizeGiven: true, Windowed: false, FullScreen: false, Harness: true, Borderless: null);
        }
        var size = cli.Size("--size");
        bool windowFlag = cli.Flag("--window"), fullFlag = cli.Flag("--fullscreen");
        string? borderless = cli.Arg("--borderless");
        var windowed = cli.Size("--windowed");
        var centred = cli.Size("--centered");
        if (centred is { } c && borderless is null && windowed is null) borderless = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{c.Item1}x{c.Item2}");
        if (windowed is { } a) { windowFlag = true; size = a; }
        var (width, height) = size ?? (1280, 720);
        return new Hosting.WindowAsk(Headless: false, width, height, SizeGiven: size is not null, Windowed: windowFlag, FullScreen: fullFlag,
                                     Harness: false, Borderless: borderless) { Settings = windowKept };
    }

    /// <summary>Sets the program's menus over the game (<see cref="ProgramMenus"/>): their screens get the input first, and once the Controls page is saved, the bindings are made again.</summary>
    public void Menus(ProgramMenus menus)
    {
        over = this.menus = menus;
        menus.Saved = () => input.Apply(settings);
    }

    /// <summary>
    /// Takes a frame's input, before its ticks: the window is told (its place and size are kept from it), the picture's place in the
    /// window is given to the actions, and every event is taken by the screens over the game or by the actions (used for looking while
    /// the view holds the pointer). The window's close ends the game, and everything is released when a menu opens or closes.
    /// </summary>
    public void Hear(SdlHost host, ProgramDoor door, IReadOnlyList<LoopInput> frameInput)
    {
        frames++;
        if (still is not null && frames == still.Ticks + 1) OpenStill();   // its ticks run: the menu opened, the world held from here
        actions.BeginFrame();
        int ww = 0, wh = 0;
        if (host.HasWindow) SDL_GetWindowSize(host.Window, &ww, &wh);
        if (host.ModernLook is { } look && host.HasWindow)
        {
            float density = SDL_GetWindowPixelDensity(host.Window) is var d && d > 0f ? d : 1f;
            var r = look.PictureRect;
            var (pw, ph) = look.PixelSize;
            actions.SetPicture(r.X / density, r.Y / density, r.Width / density, r.Height / density, ph > 0 ? pw / (float)ph : 0f);
        }
        bool pointerFree = actions.PointerFree;   // the game's, as it said at its last frame
        bool looking = host.HasWindow && !pointerFree;
        foreach (var e in frameInput)
        {
            host.Heard(e);
            if (over is not null && over.Hear(e, pointerFree)) continue;   // the menus' and the screens' first
            actions.Take(e, looking, ww, wh);
        }
        over?.Dispatch();      // the actions the screens fired, to the modules, before the world's ticks
        // A text field typed in (Vitomir's own): the window's typed text on while it is, off after.
        bool typing = over?.Typing == true && host.HasWindow;
        if (typing != textOn) { host.TextInput(typing); textOn = typing; }
        if (actions.QuitAsked && !door.Quitting) door.Quit(0, "the window's close");
        // A menu opened or closed, or a screen that takes every event (the developer window): release everything, so a key held as it
        // opened does not stay held (its release went to the screen).
        bool pausedNow = over is { Pauses: true } || over is { Modal: true };
        if (pausedNow != paused) actions.ReleaseAll();
        paused = pausedNow;
        if (headlessFrames > 0 && frames > headlessFrames && !door.Quitting) door.Quit(0, $"headless: its {headlessFrames} frames run");
    }

    /// <summary>Opens the menus' still's menu over the game, as its switches ask: the page, a key cell waiting, a key pressed into it, and the focus.</summary>
    void OpenStill()
    {
        if (menus is null || still is null) return;
        var m = menus.Menus;
        m.OpenPause();
        if (still.Name == "controls") m.OpenControls();
        if (still.Name == "graphics") m.OpenGraphics();
        if (cli.Arg("--ui-wait") is { } wait && m.Page is { } page)
        {
            var dot = wait.LastIndexOf('.');
            page.Wait(dot > 0 ? wait[..dot] : wait, dot > 0 && wait[(dot + 1)..] == "1" ? 1 : 0);
            if (page.Waiting is null) log.Say($"--ui-wait: no action \"{wait}\"");
            if (cli.Arg("--ui-press") is { } press)
            {
                if (BindingNames.Parse(press, SdlKeys.Code) is { } source) page.Press(source);
                else log.Say($"--ui-press: \"{press}\" names no key, button or wheel");
            }
        }
        var top = m.Top!;
        top.Layout(new Interface.UiMetrics(still.Width, still.Height, settings.InterfaceScale));
        if (m.Page?.Waiting is { } waiting) top.SetFocus(m.Page.Cell(waiting.Action, waiting.Slot));
        if (cli.Arg("--ui-focus") is { } focus)
        {
            if (top.Find(focus) is { } piece) top.SetFocus(piece);
            else log.Say($"--ui-focus: no piece \"{focus}\" on {still.Name}");
        }
    }

    /// <summary>Called after the frame is drawn: applies the frame cap and handles the screenshot key (the picture as drawn, saved into the user folder's Screenshots); neither while the game is restarting.</summary>
    public void Drawn(SdlHost host, ProgramDoor door, long timeNs)
    {
        if (door.RestartArgs is not null) return;
        Cap(host, door, timeNs);
        if (still is not null)
        {
            Still(host, door);
            return;
        }
        if (!input.Pressed("screenshot") || host.ModernLook is not { } look) return;
        var shot = Path.Combine(UserData.Ensure(UserData.Screenshots), $"platform-{DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)}.png");
        look.SaveScreenshot(shot);
        log.Say($"screenshot: {shot}");
    }

    /// <summary>The menus' still, after each frame drawn with its menu open: once the look has settled, saves the picture and ends the run.</summary>
    void Still(SdlHost host, ProgramDoor door)
    {
        if (still is null || frames <= still.Ticks || door.Quitting) return;
        if (host.ModernLook is not { } look)
        {
            log.Say($"{MenuStill.Flag} {still.Name}: the game drew no picture with the modern look; nothing saved");
            door.Quit(1, "the menus' still: no picture");
            return;
        }
        if (menus is null)
        {
            log.Say($"{MenuStill.Flag} {still.Name}: the game reads no screens, so it has no program's menus to draw");
            door.Quit(1, "the menus' still: no menus");
            return;
        }
        if (++stillDrawn < Math.Max(1, look.StillFrames)) return;
        look.SaveScreenshot(still.Png);
        log.Say($"headless-screen: {still.Name} to {Path.GetFullPath(still.Png)} ({still.Width}x{still.Height}, over the game after {still.Ticks} ticks)");
        door.Quit(0, "the menus' still saved");
    }

    /// <summary>
    /// The frame cap (the game's window file's <c>framelimit</c>, or <c>--frame-cap</c>): the next picture comes no earlier than its time on
    /// the host's clock. Once the window is open, the cap is made an even fraction of the display's refresh rate, and logged once; the
    /// simulation's tick is untouched.
    /// </summary>
    void Cap(SdlHost host, ProgramDoor door, long timeNs)
    {
        if (!capAsked && (host.HasWindow || cli.Flag("--headless")))
        {
            capAsked = true;
            var keys = windowKept?.Read() ?? Windowing.WindowKeys.None;
            float asked = FrameCapFor(cli, keys);
            if (asked > 0f)
            {
                float refresh = 0f;
                if (host.HasWindow && SDL_GetCurrentDisplayMode(SDL_GetDisplayForWindow(host.Window)) is var mode && mode != null) refresh = mode->refresh_rate;
                double fps = FrameCap.Effective(asked, refresh);
                capNs = (long)Math.Round(1e9 / fps);
                log.Say(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"frame cap: {fps:0.##} pictures a second ({asked:0.##} asked; {(refresh > 0f ? $"the display at {refresh:0.##} Hz" : "the display's refresh not known")}; vsync {(VSyncOn(cli, keys) ? "on" : "off")}; the simulation's tick untouched)"));
            }
        }
        if (capNs <= 0) return;
        if (capNext == 0 || timeNs - capNext > capNs) capNext = timeNs;   // late by more than a picture: from now
        capNext += capNs;
        door.NotBefore(capNext);
    }
}

/// <summary>
/// The program's menus drawn over a game to a picture for review (<c>--headless-screen pause|controls|graphics &lt;png&gt;</c>), for a
/// game played with them (its manifest's <c>"menus": "program"</c>). The game is played headless for <c>--seconds</c> (1 by default),
/// one tick per frame; then the menu is opened over it with the world held, and the picture is saved once the look has settled, at
/// <c>--picture</c> (2560x1440 by default). <c>--ui-wait action.slot</c> leaves a key cell waiting, <c>--ui-press &lt;name&gt;</c>
/// then presses a key into it, <c>--ui-focus &lt;id&gt;</c> puts the focus on a piece, and <c>--ui-scale</c> sets the interface's
/// scale. A module's screen (<c>--headless-screen module:screens/name</c>) is the program's own still, drawn without the game.
/// </summary>
internal sealed record MenuStill(string Name, string Png, int Ticks, int Width, int Height)
{
    /// <summary>The switch.</summary>
    public const string Flag = "--headless-screen";

    /// <summary>The menus it draws.</summary>
    public static readonly string[] Names = ["pause", "controls", "graphics"];

    /// <summary>
    /// Returns the still the command line asks for, or null: when none is asked for, when it is a module's screen, or when there is a
    /// problem (<paramref name="problem"/>: no picture named, or not one of the menus).
    /// </summary>
    public static MenuStill? Of(Cli cli, out string? problem)
    {
        problem = null;
        if (cli.Arg(Flag) is not { } name || name.Contains(':')) return null;
        int at = Array.IndexOf(cli.Args, Flag);
        var png = at + 2 < cli.Args.Length && !cli.Args[at + 2].StartsWith("--", StringComparison.Ordinal) ? cli.Args[at + 2] : null;
        if (png is null || !Names.Contains(name))
        {
            problem = $"{Flag} wants pause|controls|graphics|<module>:screens/<name> <png>, for example {Flag} controls controls.png";
            return null;
        }
        var (w, h) = cli.Size("--picture") ?? (2560, 1440);
        int ticks = Math.Max(0, (int)MathF.Round(cli.Float("--seconds", 1f) * Core.World.TicksPerSecond));
        return new MenuStill(name, png, ticks, w, h);
    }
}
