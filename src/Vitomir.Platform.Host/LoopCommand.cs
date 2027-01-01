// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Audio;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Render.Classic;

namespace Vitomir.Platform.Host;

/// <summary>
/// Plays a game one frame at a time (the program's one loop). <c>--game &lt;id&gt;</c> naming a game whose world keeps the frame's
/// time (<see cref="Core.FrameTime"/>; the Classic game, <c>Games\classic.json</c>) is stepped once a frame on the program's host,
/// not by the platform's session and its fixed ticks: in a window, as a still (<c>--headless &lt;file.png&gt;</c>), or headless with
/// <c>--headless --frames &lt;n&gt; --frame-ms &lt;ms&gt; --size &lt;w&gt;x&lt;h&gt;</c> (by default 60 frames of 33 ms at 640x480),
/// where the same frame is made on the host with no window, its picture drawn into a target of that size and never shown
/// (<c>SdlHost.Windowless</c>). The game's systems read the frame through the program's door (<see cref="Hosting.IProgram"/>), which
/// also hands them the rest of the command line (the Classic game reads the original program's <c>--level</c>, <c>--player</c>,
/// <c>--new-game</c>, <c>--seed</c>, <c>--digest</c>, <c>--digest-check</c> …), each module's own folder and user folder
/// (<c>&lt;user data&gt;\Modules\&lt;id&gt;\</c>), and the 1.1 install (<c>--oneone</c>). A game whose world keeps fixed ticks and
/// draws nothing a frame at a time isn't handled here: this returns null and the program carries on as before.
/// </summary>
public static class LoopCommand
{
    /// <summary>A developer's measure (Vitomir's own): <c>--measure-frame [frames]</c>, the frame's stages measured once after so many frames.</summary>
    public const string MeasureFrameFlag = "--measure-frame";

    /// <summary>What the developer window's Program page reads of the modern look's frames, or null with none (the 1.1 look).</summary>
    static DeveloperProgramPages.LookMeasures? LookMeasures(Render.Windowing.SdlHost host)
    {
        if (host.ModernLook is not Render.PlatformRenderer look) return null;
        return new(() => look.FrameSplit,
                   () => look.LastCounts is { } c ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{c.Drawn} of {c.Draws}, {c.Lights} lights") : "no level drawn",
                   look.MeasureFrame,
                   () => look.ProbeRelights is { } r ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{r.Count}, the last {r.LastMs:0.0} ms") : "no probes")
        {
            GpuSkinning = () => look.GpuSkinning, SetGpuSkinning = on => look.GpuSkinning = on,
            CameraClusters = () => look.Switches.CameraClusters, SetCameraClusters = on => look.Switches = look.Switches with { CameraClusters = on },
        };
    }

    /// <summary>How many frames a headless run plays when <c>--frames</c> isn't given.</summary>
    public const int DefaultFrames = 60;

    /// <summary>Each frame's time when <c>--frame-ms</c> isn't given: 33 ms, the old test harness's settle step.</summary>
    public const double DefaultFrameMs = 33;

    /// <summary>Returns the module's own user folder under the program's.</summary>
    public static string UserFolderOf(string moduleId) => Path.Combine(UserData.Folder, "Modules", moduleId);

    /// <summary>Where the people's textures are kept block-compressed between runs: <c>Cache\PeopleTextures</c> under the user folder.</summary>
    public static string PeopleTexturesOf(string userFolder) => Path.Combine(userFolder, "Cache", "PeopleTextures");

    /// <summary>Returns the game's window settings file under the program's user folder: <c>Games\&lt;id&gt;\window.json</c>.</summary>
    public static string WindowSettingsOf(string gameId) => Vitomir.Platform.Windowing.GameWindowSettings.PathFor(UserData.Folder, gameId);

    /// <summary>The program's own switches, which 1.1's command line never sees: the game, the modules folder, the install, the log file, the screens opened at the start, and the advanced graphics rows.</summary>
    static readonly string[] Ours = ["--game", "--modules", "--oneone", "--log-file", "--open-screen",
                                     "--anisotropy", "--ambient-occlusion", "--anti-aliasing", "--bloom", "--sharpen", "--render-scale", "--multisample", "--draw-distance",
                                     "--developer-page", Program.NearDistanceSwitch];

    /// <summary>The program's own switches with no value: the developer switch (which allows a module's undeclared switches and changes nothing in the game), the program's log window, the graphics test, and the developer window.</summary>
    static readonly string[] OursBare = [DeveloperSwitch.Flag, "--log-window", GraphicsTest.Flag, GraphicsTest.SwitchFlag, "--developer-window"];

    /// <summary>Returns whether <paramref name="name"/> is a switch the program takes itself (its own, with or without a value, or, for a game played with the program's menus, one of <see cref="ProgramPlay.Switches"/>).</summary>
    public static bool IsProgramSwitch(string name, bool programMenus) =>
        Ours.Contains(name) || OursBare.Contains(name) || programMenus && ProgramPlay.Switches.Contains(name);

    /// <summary>The program's notice over the game (a line at the top that takes no input; the graphics test uses it).</summary>
    static readonly Modules.AssetId NoticeId = Interface.ScreenService.Platform("notice");

    /// <summary>Returns whether the player pressed a key or a button in the frame (which the graphics test marks in its step).</summary>
    static bool Touched(IReadOnlyList<Modules.LoopInput> input) =>
        input.Any(e => e.Kind is Modules.LoopInputKind.KeyDown or Modules.LoopInputKind.ButtonDown);

    /// <summary>
    /// Ends the graphics test (or the switch test): restores the player's rows (and the switches as they were), writes the report into the
    /// game's logs folder and logs it, and ends the program.
    /// </summary>
    static void EndGraphicsTest(GraphicsTest test, ClassicHost host, Render.GraphicsChoice? playerRows, string gameId, Cli cli, PlatformSettings settings,
                                ProgramDoor door, HostLog log, bool switches = false, Action? restore = null)
    {
        if (switches) restore?.Invoke();
        else host.Graphics = playerRows;
        string folder = Path.Combine(UserFolderOf(gameId), "Logs");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"{(switches ? "switch" : "graphics")}-test-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        string machine = $"{System.Runtime.InteropServices.RuntimeInformation.OSDescription}; {Environment.ProcessorCount} logical processors; "
                       + $"the GPU through {host.GpuDriver}; vsync {(ProgramPlay.VSyncOn(cli, new Vitomir.Platform.Windowing.GameWindowSettings(WindowSettingsOf(gameId)).Read()) ? "on" : "off")}. A row a look does not "
                       + "draw (multisampling and the draw distance on the modern look) measures as the look's own.";
        File.WriteAllText(file, test.Report(gameId, machine));
        log.Say($"{(switches ? "switch" : "graphics")} test: done; the report is {file}");
        if (!door.Quitting) door.Quit(0, "the graphics test done");
    }

    /// <summary>
    /// Returns 1.1's command line, made from the program's: the program's own switches and their values are taken out, and the 1.1 install
    /// is named the way 1.1's controller names it (<c>--game &lt;folder&gt;</c>), when the program found one.
    /// </summary>
    public static string[] OneOneArgs(IReadOnlyList<string> args, string? install)
    {
        var kept = new List<string>();
        for (int i = 0; i < args.Count; i++)
        {
            if (Ours.Contains(args[i])) { i++; continue; }
            if (OursBare.Contains(args[i])) continue;
            kept.Add(args[i]);
        }
        if (install is not null) kept.InsertRange(0, ["--game", install]);
        return [.. kept];
    }

    /// <summary>
    /// Returns a headless run's 1.1 command line: <c>--headless</c> is taken out (to 1.1's controller it names a still's picture), and the
    /// frame count, the frame time and the picture's size are added as this program's headless loop had them by default
    /// (<see cref="DefaultFrames"/> frames of <see cref="DefaultFrameMs"/> ms, 640x480) when the line doesn't give them.
    /// </summary>
    public static string[] HeadlessArgs(IReadOnlyList<string> oneOne)
    {
        var made = oneOne.Where(a => a != "--headless").ToList();
        if (!made.Contains("--frames")) made.AddRange(["--frames", DefaultFrames.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        if (!made.Contains("--frame-ms")) made.AddRange(["--frame-ms", DefaultFrameMs.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        if (!made.Contains("--size")) made.AddRange(["--size", $"{ProgramLoop.PictureWidth}x{ProgramLoop.PictureHeight}"]);
        return [.. made];
    }

    /// <summary>
    /// Returns the program's own switches in <paramref name="args"/>, with their values: what a restarted game keeps
    /// (<see cref="Hosting.IProgram.Restart"/>), with its own command line after them.
    /// </summary>
    public static string[] ProgramSwitches(IReadOnlyList<string> args)
    {
        var kept = new List<string>();
        for (int i = 0; i < args.Count; i++)
        {
            if (Ours.Contains(args[i])) { kept.Add(args[i]); if (i + 1 < args.Count) kept.Add(args[++i]); }
            else if (OursBare.Contains(args[i])) kept.Add(args[i]);
        }
        return [.. kept];
    }

    /// <summary>
    /// Runs the game's module loop and returns the exit code, or null when the requested game has none (the program carries on). A game
    /// that asks to be restarted (<see cref="Hosting.IProgram.Restart"/>) runs again with its new command line in the same window.
    /// </summary>
    public static int? Run(Cli cli, PlatformSettings settings, HostLog log)
    {
        ClassicHost? kept = null;
        while (true)
        {
            var code = RunOnce(cli, settings, log, ref kept, out var restart);
            if (restart is null || code is null) return code;
            cli = new Cli([.. ProgramSwitches(cli.Args), .. restart]);
            log.Say($"game: started again in the same window, its command line: {SecretSwitches.Line(restart)}");
        }
    }

    /// <summary>
    /// The loading phase's line for the log (Vitomir's own): when the window and the first loading picture came, counted from the program's
    /// start, the look's own words for its opening and its level, the build's account, and the loading pictures with the longest wait between
    /// two (what the window answered least often).
    /// </summary>
    internal static string LoadingLine<T>(LoadingPhase.Outcome<T> phase, LoadingProgress progress, string opening, double sinceStartMs)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        double phaseStart = sinceStartMs - phase.PhaseMs;
        string first = phase.FirstPictureMs >= 0 ? string.Create(ci, $", the first loading picture at {(phaseStart + phase.FirstPictureMs) / 1000:0.0} s") : ", no loading pictures (a game started again keeps its last)";
        return string.Create(ci, $"loading: the window open {(phaseStart + phase.WindowMs) / 1000:0.0} s after the program started, the look {(phaseStart + phase.LookMs) / 1000:0.0} s{first}; ")
             + (opening.Length > 0 ? opening + "; " : "")
             + progress.BuildWords()
             + (phase.SpeakersMs > 0.5 ? string.Create(ci, $"; the speakers opened ahead in {phase.SpeakersMs:N0} ms") : "")
             + string.Create(ci, $"; {phase.Pictures} loading pictures, the longest wait between two {phase.LongestWaitMs:N0} ms; the frames begin at {sinceStartMs / 1000:0.0} s");
    }

    static int? RunOnce(Cli cli, PlatformSettings settings, HostLog log, ref ClassicHost? keptHost, out IReadOnlyList<string>? restart)
    {
        restart = null;
        var chosen = ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame;
        var game = ModuleLoader.FindGame(chosen, ModulesCommand.GameFolders);
        // The game's modules' manifests, in the game's order. A game with its own start (a manifest's entry) reads its own command line and
        // reports what is loaded, so none of its switches is checked against a manifest, its command line names no install, and it
        // decides itself whether it needs the base game's files.
        var allManifests = ModuleChecker.Find(ModulesCommand.ModuleFolders(cli.Arg("--modules")), []);
        var gameManifests = game.Modules.Select(id => allManifests.FirstOrDefault(m => m.Id == id)).OfType<ModuleManifest>().ToList();
        bool ownStart = gameManifests.Any(m => m.Entry is not null);
        // A game whose manifest asks for the program's pause menu and Controls page reads its screens with the menus over them
        // (ProgramMenus); its part of the page is its world's IGameControls, found when the page opens.
        bool programMenus = ProgramMenus.Asked(gameManifests);
        // The program's menus drawn over the game to a picture (--headless-screen pause|controls|graphics), for a game that has them.
        var menuStill = MenuStill.Of(cli, out var stillProblem);
        if (stillProblem is not null || menuStill is not null && !programMenus)
        {
            log.Say(stillProblem ?? $"{MenuStill.Flag} {menuStill!.Name}: the game {game.Id} has menus of its own; the program's are drawn over a game "
                                    + "that asks for them (its manifest's \"menus\": \"program\")");
            return 2;
        }
        // A switch that no module of the game declares is refused before anything else is asked for, including the base game's files: what
        // the start refuses for its words alone needs no install (the same refusal as below, from the manifests read from the disk).
        if (!cli.Flag(DeveloperSwitch.Flag) && !ownStart)
        {
            var declared = gameManifests.SelectMany(m => m.Switches).ToList();
            var early = DeveloperSwitch.Undeclared(declared, OneOneArgs(cli.Args, null));
            if (declared.Count > 0 && early.Count > 0)
            {
                string refusal = DeveloperSwitch.Refusal(game.Id, early);
                log.Say(refusal);
                Program.ShowError("Vitomir Platform", refusal, cli);
                return 2;
            }
        }
        // The base game's files are the imported data (--setup), or --oneone's (a developer's override), or VTMR_GAME_DIR's (a developer's).
        // With none, the start says plainly that setup is needed and how, and ends (exit code 3).
        var data = SetupCommand.Resolve(cli, UserData.Folder);
        if (data.Refusal is { } notSetUp && !ownStart)
        {
            log.Say($"game {game.Id}: {notSetUp}");
            Program.ShowError("Vitomir Platform", notSetUp, cli);
            return data.Code;
        }
        // A game with its own start plays without the base game's files if it can (for example, with a ground built in code and its own levels).
        string? dataFolder = data.Refusal is null ? data.Folder : Program.GameFolder(cli, settings);
        log.Say($"game {game.Id}: {(data.Refusal is null ? data.Line : $"the base game's files: {dataFolder ?? "none"} (the game plays with its own start)")}");
        // The user folder is held, shared, for the game's run (games may run side by side): a move of it is refused meanwhile, and a game
        // doesn't start while a move is copying it.
        using var held = Vitomir.Platform.Setup.UserFolderLock.HoldShared(UserData.Folder, out bool moving);
        if (moving)
        {
            string words = $"Your user folder ({UserData.Folder}) is being moved: the game starts once the move has ended.";
            log.Say($"game {game.Id}: not started: {words}");
            Program.ShowError("Vitomir Platform", words, cli);
            return SetupCommand.Exit.NotTheData;
        }
        using var install = GameInstall.TryOpen(dataFolder);
        // The improved movies the player made and chose on the launcher's Movies page (Vitomir's own), from this user folder, played instead of 1.1's.
        Vitomir.Platform.Films.FilmVersions.Active = new Vitomir.Platform.Films.FilmVersions(UserData.Folder);
        // The people's textures kept block-compressed between runs (Vitomir's own), under the user folder: VITOMIR_PEOPLE_TEXTURES=rgba keeps RGBA8.
        Render.PlatformRenderer.PeopleTextureFolder = PeopleTexturesOf(UserData.Folder);
        // The player's modules: the game's list is resolved and checked before anything runs. Errors refuse the start (exit code 7), and so
        // do warnings not accepted for this combination (8), with every problem reported; the enabled modules are handed to the game as layers.
        var (playerModules, modulesRefused, modulesWords) = SetupCommand.StartModules(game.Id, install, log.Say);
        if (modulesRefused is { } refusedCode)
        {
            Program.ShowError("Vitomir Platform", modulesWords, cli);
            return refusedCode;
        }
        // The kind of run, from its command line alone: a still (`--headless <file.png>`, 1.1's command line: no window, the picture
        // written), or `--headless` with no picture (the same frame made on the same host with no window, SdlHost.Windowless, with the frame
        // count, time and picture size passed to 1.1's command line), or a window.
        bool still = cli.Arg("--headless") is { } png && png.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        bool windowless = cli.Flag("--headless") && !still || menuStill is not null;
        var oneOne = OneOneArgs(cli.Args, ownStart ? null : install?.Root);   // a game with its own start reads the install from the door
        if (windowless) oneOne = HeadlessArgs(oneOne);
        else Render.PlatformRenderer.PrepareEarly();   // a window: what every look needs, made on a worker while the game loads (ours)
        oneOne = [.. oneOne, .. playerModules.SelectMany(folder => new[] { "--player-module", folder })];
        // The program's door (IProgram: the game's command line, its folders, the frame, its end) and the program's host are made before the
        // modules are loaded, so both are offered at the services door along with the window, clock, keyboard, pointer and clipboard
        // services, the 1.1 look's opening, the speakers and the network (and the developer services, only with --developer); the Classic
        // game makes its host contract from them. The window's keys are the platform's, kept per game.
        IReadOnlyDictionary<string, string> moduleFolders = new Dictionary<string, string>();   // each module's own, once loaded
        var door = new ProgramDoor(oneOne, install?.Root, windowless,
            id => new Hosting.ModuleFolders(moduleFolders.TryGetValue(id, out var own) ? own : "", UserFolderOf(id), Path.Combine(UserFolderOf(id), "cache")),
            log.Say) { Developer = cli.Flag(DeveloperSwitch.Flag), ProgramSwitches = name => IsProgramSwitch(name, programMenus) };
        var window = new Vitomir.Platform.Windowing.GameWindowSettings(WindowSettingsOf(game.Id), log.Say);
        ClassicHost? host = null;
        // The developer window: in developer mode only, its pages are offered to the game at the services door.
        var developer = cli.Flag(DeveloperSwitch.Flag) ? new DeveloperWindow(log.Say) : null;
        // Its drawing in the world (IDebugDraw): lines and labels that anything may add, taken and drawn by the game that draws the frame.
        var debugDraw = developer is not null ? new Hosting.DebugDrawList() : null;
        var reuse = keptHost;   // a game started again keeps the window (its host: the GPU, the window, the looks)
        var screensOffer = Interface.ScreenService.Offer(log.Say);   // the modules' screens, drawn by the game over its interface
        World? built = null;
        // A game played with the program's menus and the modern look: the player's actions from their bindings, the window, look and saves
        // setup offered, each frame's input read, the frame cap, and the screenshot.
        var play = programMenus ? new ProgramPlay(cli, settings, log) : null;
        // The game's own start, before its modules are loaded: it reads its command line and settings, and reports what is loaded (a save's
        // or a recording's own switches and data overrides) and the world's seed; the services it adds go to the door.
        var asked = new Hosting.GameAsk { Game = chosen, ModulesFolder = cli.Arg("--modules"), Switches = ModulesCommand.Switches(cli), Say = log.Say };
        var entryServices = new ServiceSet();
        var start = ModuleLoader.Entry(gameManifests, log.Say)?.Start(new Hosting.GameEntryContext(door, game.Id, PlatformVersion.Text, asked, entryServices, ProgramGameLoader.Instance));
        if (start?.Refusal is { } refusedStart)
        {
            log.Say($"game {game.Id}: {refusedStart}");
            Program.ShowError("Vitomir Platform", refusedStart, cli);
            door.End();
            return 2;
        }
        var load = start?.Ask ?? asked;
        // The loading screen (Vitomir's own; GameStart.Loading): a game that asks for it, played in a window with the program's menus, has
        // its window and look opened at once and its world built on a worker meanwhile (LoadingPhase). The host is made first for that, its
        // graphics rows set before the build begins; the build only adds the game's sound to it.
        var playSetup = play?.Setup(windowless, game.Id, window);
        var loadingAsk = start?.Loading is { } askedLoading && !windowless && !still && playSetup is not null && LoadingPhase.Enabled ? askedLoading : null;
        var progress = loadingAsk is not null ? new LoadingProgress() : null;
        ClassicHost? loadingHost = null;
        if (loadingAsk is not null)
        {
            host = loadingHost = reuse ?? new ClassicHost(log.Say, window, windowless: false);
            loadingHost.Graphics = settings.GraphicsFor(cli);
        }
        var loadOptions = new ModuleLoadOptions
        {
            ModuleFolders = ModulesCommand.ModuleFolders(load.ModulesFolder),
            Game = game,
            OneOne = install,
            Switches = load.Switches,
            DataOverrides = Vitomir.Platform.Modules.DataOverrides.FromNote(load.DataOverrides),
            Say = log.Say,
            MoreServices = (services, assets, problems) =>
            {
                services.AddAll(entryServices);   // the game's start's own
                if (!programMenus)
                {
                    screensOffer(services, assets, problems);
                    // The program's Graphics page, opened over the game's own interface where 1.1 opened its Advanced display screen.
                    if (services.Find<Interface.IScreensOver>() is { } over)
                        services.Add<Hosting.IGraphicsPage>(new GraphicsPageOverScreens(over, settings, () => host?.Graphics ?? new Render.GraphicsChoice(),
                                                                                        g => { if (host is not null) host.Graphics = g; }, UserData.SettingsPath, log.Say,
                                                                                        () => host?.LookDefaults ?? Render.GraphicsChoice.OneOneLook,
                                                                                        () => host?.ModernLook is not null));
                }
                else
                {
                    var own = new Interface.ScreenService(assets, services.Find<Text.IStrings>(), log.Say);
                    own.Check(problems);
                    var menus = new ProgramMenus(own, settings, () => built is not null && built.TryService<Control.IGameControls>(out var c) ? c : null,
                                                 code => door.Quit(code, "the pause menu's Quit"), log.Say, UserData.SettingsPath);
                    services.Add<Interface.IScreens>(own).Add<Interface.IScreensOver>(menus);
                    // The Graphics page: the rows drawn now (the settings, with a run's switches applied), each change shown on the host's look.
                    menus.Menus.GraphicsNow = () => host?.Graphics ?? new Render.GraphicsChoice();
                    menus.Menus.GraphicsPreview = g => { if (host is not null) host.Graphics = g; };
                    menus.Menus.GraphicsDefaults = () => host?.LookDefaults ?? Render.GraphicsChoice.OneOneLook;
                    menus.Menus.GraphicsModernLook = () => host?.ModernLook is not null;
                    menus.Menus.DisplayModes = () => host?.Modes;   // the Display page: the window's mode and size (none without a window)
                    play?.Menus(menus);
                    log.Say($"game {game.Id}: the program's pause menu and Controls page (its manifest asks)");
                }
                // The game's sound goes through the program's (the device, the player's master volume); the Classic game brings its own mixer,
                // played at its own format.
                var sound = new SoundOutputs(format => ClassicSpeakers.Open(format, log.Say), services.Find<IAudio>() as AudioMixer)
                {
                    Muted = programMenus && (cli.Flag("--mute") || windowless),   // a game the program mixes (the Classic game's is its own)
                };
                host = loadingHost ?? reuse ?? new ClassicHost(log.Say, window, windowless: windowless, sound: sound);
                host.UseSound(sound);
                if (loadingHost is null) host.Graphics = settings.GraphicsFor(cli);   // the advanced graphics page's rows, for whichever look the game opens
                log.Say($"graphics: {host.Graphics!.Line()}");
                services.Add<Hosting.IProgram>(door).Add<Hosting.IWindow>(host).Add<Hosting.IHostClock>(host)
                        .Add<Hosting.IKeyboard>(host).Add<Hosting.IPointer>(host).Add<Hosting.IClipboard>(host)
                        .Add<Hosting.IClassicLooks>(host).Add<Hosting.IModernLooks>(host)   // the 1.1 look's opening, the modern look's
                        .Add<Hosting.IGraphicsRows>(host)                                   // the rows a game applies itself (the draw distance)
                        .Add<Hosting.ISpeakers>(host)                                       // the sound device
                        .Add<Hosting.IControllers>(host)                                    // the controllers plugged in
                        .Add<Hosting.IKeyboards>(host)                                      // and the keyboards
                        .AddPlatform(Vitomir.Platform.Films.FilmVersions.Active)   // the network, the films, streamer mode, the setup, the release
                        .Add<Hosting.IGameLoader>(ProgramGameLoader.Instance);      // a game's own modules loaded on its ask (its tools' worlds, a save's game)
                if (cli.Flag(DeveloperSwitch.Flag)) services.Add<Hosting.IDeveloperHost>(host);
                if (developer is not null) services.Add<Hosting.IDeveloperPages>(developer);
                if (debugDraw is not null) services.Add<Hosting.IDebugDraw>(debugDraw);
                if (playSetup is not null) play?.Offer(services, playSetup);
                if (progress is not null) services.Add<Hosting.ILoadingSteps>(progress);   // how far the game's loading has come, while it is built
            },
        };
        // The game's modules loaded, then its world built (every module registered in the game's order): on this thread, or on a worker
        // behind the loading screen. The program's one loop then steps it as its time policy says, on this program's host. A world that keeps
        // the frame's time (the Classic game's) is played a frame at a time; a world of fixed ticks that draws a frame at a time (its frame
        // systems) is stepped as its ticks fall due and drawn each frame; a world of fixed ticks that doesn't draw that way isn't handled by
        // this command yet (the program carries on as before).
        (LoadedGame Loaded, World World) LoadAndBuild()
        {
            var made = ModuleLoader.Load(loadOptions);
            door.Game = ProgramGameLoader.View(made);   // the game's modules as loaded, read by the game through the door
            moduleFolders = made.Modules.ToDictionary(m => m.Manifest.Id, m => m.Manifest.Folder, StringComparer.Ordinal);
            progress?.ModulesLoaded();
            return (made, ProgramLoop.Build(made, start?.Seed ?? 0));
        }
        LoadedGame loaded;
        World world;
        bool closedWhileLoading = false;
        if (loadingAsk is not null && loadingHost is not null && playSetup is not null && progress is not null)
        {
            var screen = new HostLoadingWindow(loadingHost, playSetup, loadingAsk, again: reuse is not null, speakers: !cli.Flag("--mute"));
            LoadingPhase.Outcome<(LoadedGame, World)> phase;
            try { phase = LoadingPhase.Run(screen, progress, LoadAndBuild, pictures: reuse is null); }
            catch
            {
                loadingHost.Close();   // the window opened for the loading screen, closed before the failure is said
                throw;
            }
            (loaded, world) = phase.Built;
            closedWhileLoading = phase.CloseAsked;
            log.Say(LoadingLine(phase, progress, screen.OpeningWords(), StartupFrames.SinceProcessStart()));
        }
        else (loaded, world) = LoadAndBuild();
        keptHost = host;
        built = world;
        if (!ProgramLoop.OnTheLoop(world) || host is null)
        {
            log.Say($"game {game.Id}: its world keeps fixed ticks and draws nothing a frame at a time; it is played in the platform's world");
            if (loadingHost is not null) loadingHost.Close();
            return null;
        }
        // While the game's screens pause it (the program's pause menu, or a pausing screen), a world of fixed ticks is held.
        var screensOver = loaded.Services.Find<Interface.IScreensOver>();
        // The players' switches are the ones the modules' manifests declare. Any other (the test harness's, a developer's) is allowed only
        // with --developer; without it, the start is refused in one line. [1.1's question 6]
        var declaredAll = loaded.Modules.SelectMany(m => m.Manifest.Switches).ToList();
        IReadOnlyList<string> undeclared = ownStart ? [] : DeveloperSwitch.Undeclared(declaredAll, OneOneArgs(cli.Args, null));
        if (undeclared.Count > 0 && !cli.Flag(DeveloperSwitch.Flag))
        {
            string refusal = DeveloperSwitch.Refusal(game.Id, undeclared);
            log.Say(refusal);
            loadingHost?.Close();   // the loading screen's window, before the refusal is shown
            Program.ShowError("Vitomir Platform", refusal, cli);
            door.End();
            return 2;
        }
        // The window closed while the game was built: it ends before its first frame, as a close in play would.
        if (closedWhileLoading)
        {
            log.Say($"game {game.Id}: the window was closed while the game was built; it ends before its first frame");
            door.Quit(0, "the window closed while loading");
        }
        if (cli.Flag(DeveloperSwitch.Flag))
            log.Say($"game {game.Id}: {DeveloperSwitch.Flag}: the module's every switch is taken, its manifest's and the developer's"
                  + (undeclared.Count > 0 ? $" ({string.Join(' ', undeclared)})" : ""));
        log.Say(windowless
            ? $"game {game.Id}: played a frame at a time; headless: its frames on this program's host with no window; "
              + $"1.1 install {install?.Root ?? "not found"}; its command line: {SecretSwitches.Line(oneOne)}"
            : $"game {game.Id}: played a frame at a time in a window on this program's host; 1.1 install {install?.Root ?? "not found"}; "
              + $"its command line: {SecretSwitches.Line(oneOne)}");                 // --password's value never written
        if (windowless) { }                                                          // no window: nothing of the window's to say
        else if (!window.Kept)
            log.Say($"window: no window settings kept for the game {game.Id} yet ({window.Path}): a first start "
                  + "(borderless full screen at the desktop's own size, unless --size, --window, --fullscreen, --borderless, "
                  + "a harness run or a replay says otherwise)");
        else log.Say($"window: the game {game.Id}'s window settings from {window.Path}");
        int code;
        long hostFrames = 0;
        try
        {
            // The modules' screens at the player's interface scale, and any that a developer asked to open at the start (--open-screen).
            if (loaded.Services.Find<Interface.IScreens>() is Interface.ScreenService screens)
            {
                screens.Scale = settings.InterfaceScale;
                Program.OpenScreens(cli, screens, log);
            }
            var frameClock = new DeveloperProgramPages.FrameClock();
            var frameParts = new FramePartsLine(() => (host.ModernLook as Render.PlatformRenderer)?.DrawParts);   // where a frame goes (ours)
            if (developer is not null && loaded.Services.Find<Interface.IScreens>() is { } developerScreens)
            {
                developer.Attach(developerScreens);
                var drawing = host;
                DeveloperProgramPages.Add(developer, game.Id, frameClock, () => drawing.Graphics, g => drawing.Graphics = g,
                                          () => (drawing.ModernLook as Render.PlatformRenderer)?.GpuDescription ?? drawing.GpuDriver,
                                          () => drawing.LookDefaults, () => drawing.ModernLook is not null, () => LookMeasures(drawing), log.Say,
                                          frameParts);
                log.Say($"developer window: F10 opens it; {developer.Pages.Count} pages");
            }
            // --developer-window [--developer-page <name>]: the window is open from the start, on a page (so every view can be captured as a still from a switch).
            if (developer is not null && loaded.Services.Find<Interface.IScreens>() is { } openOn && cli.Flag("--developer-window"))
            {
                developer.Attach(openOn);
                if (cli.Arg("--developer-page") is { } pageName && !developer.Choose(pageName))
                    log.Say($"--developer-page: no page \"{pageName}\" yet (the program's: {string.Join(", ", developer.Pages.Select(p => p.Name))}); shown when the game adds it");
                developer.Open();
            }
            // --graphics-test (for developers): tries the window's graphics rows in turn where the game stands, records the frame times, restores
            // the player's rows and ends the program with the report.
            // --switch-test (for developers, ours): the same over the modern look's switches (Render.RenderSwitches), the frame's parts said under
            // each step, the switches as they were back at the end.
            GraphicsTest? graphicsTest = null;
            Interface.IScreen? graphicsNotice = null;
            var playerRows = host.Graphics;
            bool switchTest = cli.Flag(GraphicsTest.SwitchFlag) && !cli.Flag(GraphicsTest.Flag);
            Render.RenderSwitches? switchesBefore = null;
            string testFlag = switchTest ? GraphicsTest.SwitchFlag : GraphicsTest.Flag;
            if (cli.Flag(GraphicsTest.Flag) && cli.Flag(GraphicsTest.SwitchFlag)) log.Say($"{GraphicsTest.SwitchFlag}: not with {GraphicsTest.Flag}; the graphics test is run");
            if (cli.Flag(GraphicsTest.Flag) || switchTest)
            {
                if (!cli.Flag(DeveloperSwitch.Flag)) log.Say($"{testFlag}: a developer's switch; with {DeveloperSwitch.Flag} only, so not run");
                else if (windowless) log.Say($"{testFlag}: needs a window; not run headless");
                else
                {
                    var testHost = host;
                    if (!switchTest) graphicsTest = new GraphicsTest(g => { testHost.Graphics = g; log.Say($"graphics test: {g.Line()}"); });
                    else
                    {
                        // The switches as the run has them are read as the test begins (the modern look is opened by the game), and each
                        // step's change is made over them; a step that would draw as the run already does is passed over.
                        Render.RenderSwitches Start() => switchesBefore ??= (testHost.ModernLook as Render.PlatformRenderer)?.Switches ?? Render.RenderSwitches.FromEnvironment();
                        graphicsTest = new GraphicsTest(GraphicsTest.SwitchSteps, s =>
                        {
                            var now = (s.Switches ?? default).Over(Start());
                            if (testHost.ModernLook is Render.PlatformRenderer look) look.Switches = now;
                            else log.Say("switch test: the game draws with no modern look, so its switches change nothing");
                            log.Say($"switch test: {now.Line()}");
                        }, frameParts.Line, "switch test", taken: s => GraphicsTest.ChangesSomething(s, Start()));
                    }
                    // On screen, at the top: what it is doing, and to leave the game alone (each step measures the same view).
                    string title = switchTest ? "Switch test" : "Graphics test";
                    if (loaded.Services.Find<Interface.IScreens>() is { } noticeOn && noticeOn.Has(NoticeId))
                    {
                        graphicsNotice = noticeOn.Open(NoticeId);
                        graphicsNotice.Data.Set("notice", $"{title}: waiting for the game to settle. Leave the game alone until it closes, about {(switchTest ? "1½" : "2½")} minutes.");
                        var test = graphicsTest;
                        graphicsTest.StepBegun += (i, s) => graphicsNotice?.Data.Set("notice",
                            $"{title}, step {i + 1} of {test.StepList.Count}: {s.Name}. Leave the game alone until it closes.");
                    }
                    log.Say(switchTest
                        ? $"switch test: up to {GraphicsTest.SwitchSteps.Length} steps of 8 seconds where the game stands, once it is steady; the switches as they are back at the end"
                        : $"graphics test: {GraphicsTest.Steps.Length} steps of 8 seconds where the game stands, once it is steady; the player's rows ({playerRows?.Line()}) back at the end");
                }
            }
            // Each of the host's frames: the door is told the frame, the world is stepped as its policy says, and the game answers (with its
            // next frame's earliest time, or the end).
            // --measure-frame [frames] (a developer's measure): after that many frames (300 unless told), the next frame's stages measured and logged.
            long measureAt = cli.Flag(MeasureFrameFlag) ? Math.Max(1, cli.Int(MeasureFrameFlag, 300)) : 0;
            var startup = new StartupFrames(StartupFrames.SinceProcessStart());   // the start's first frames, said once (ours)
            world.SystemTimes = [];   // the first frames' ticks timed by system, said with them, then no more (ours)
            host.Frames(tick =>
            {
                hostFrames++;
                if (hostFrames == measureAt)
                {
                    log.Say(frameParts.Line());   // the last second's frames in parts, before the measured frame
                    if (host.ModernLook is Render.PlatformRenderer measured) measured.MeasureFrame(log.Say);
                    else log.Say($"{MeasureFrameFlag}: the game draws with no modern look, so there is no frame to measure");
                }
                var input = tick.Input;
                if (developer is not null)
                {
                    input = developer.Take(input);   // the window's key, the game never hears it
                    frameClock.Add(tick.ElapsedNs);
                    developer.Frame(tick.TimeNs);
                }
                if (graphicsTest?.Frame(tick.ElapsedNs, Touched(tick.Input)) == true)
                {
                    graphicsNotice?.Close();
                    EndGraphicsTest(graphicsTest, host, playerRows, game.Id, cli, settings, door, log, switchTest,
                                    () => { if (switchesBefore is { } b && host.ModernLook is Render.PlatformRenderer look) look.Switches = b; });
                }
                play?.Hear(host, door, input);    // the frame's input, before its ticks
                ProgramLoop.Frame(world, door, tick.Index, tick.TimeNs, play?.StepNs(tick.ElapsedNs) ?? tick.ElapsedNs, input, held: screensOver is { Pauses: true },
                                  parts: frameParts.Loop);
                frameParts.Frame();
                if (startup.Frame(frameParts, (host.ModernLook as Render.PlatformRenderer)?.DrawParts,
                                  loadingHost is not null ? null : () => (host.ModernLook as Render.PlatformRenderer)?.OpeningWords() ?? "") is { } started)
                {
                    log.Say(started);
                    if (world.SystemTimes is { } systems) log.Say(StartupFrames.SystemsLine(systems, world.Tick));
                    world.SystemTimes = null;
                }
                // A level the device cannot draw (SDL's Direct3D 12 sampler heap): the run ends with the reason, as the docs promise
                // (it went on with no world drawn).
                if (Render.PlatformRenderer.CannotDraw is { } cannot && !door.Quitting) door.Quit(Render.PlatformRenderer.CannotDrawExitCode, cannot);
                play?.Drawn(host, door, tick.TimeNs);     // the frame cap and the screenshot
                return door.Quitting ? -1 : door.NextFrameNs;
            });
            code = door.ExitCode;
            restart = door.RestartArgs;
            door.End();                                              // the game's end heard while the host is still open (its sound, its files)
            if (restart is null) host.Close();                       // the GPU, the window's place, the window and SDL (kept to start again)
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Say($"game {game.Id}: its game failed: {e.GetType().Name}: {e.Message}");
            log.Say(e.StackTrace ?? "");
            code = 1;
        }
        door.End();
        if (windowless) log.Say($"game {game.Id}: headless, {hostFrames} frames of the host run, exit code {code}");
        log.Say($"game {game.Id}: ended, exit code {code}");
        return code;
    }
}
