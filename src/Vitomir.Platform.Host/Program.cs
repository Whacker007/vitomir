// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using System.Globalization;
using SDL;
using Vitomir.Platform.Audio;
using Vitomir.Platform.Control;
using Vitomir.Platform.Cameras;
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render;
using Vitomir.Platform.Render.Windowing;
using Vitomir.Platform.Setup;
using static SDL.SDL3;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's entry for its console build, <c>vitomir-platform-cli.exe</c>: the same program, which a console waits for and which
/// shows the log as it runs (src/Vitomir.Platform.Cli).
/// </summary>
public static class Entry
{
    /// <summary>Returns whether a run's errors go only to the log and the exit code, never to a box on the screen: the headless runs
    /// (a still, a screen, a module's loop: <c>--headless</c> alone), the checks and dumps of recordings, and the test harness's surveys,
    /// drives, arenas and scenarios. A box would wait for a click and hold up a test.</summary>
    public static bool ErrorsStayInTheLog(Cli cli) =>
        cli.Flag("--headless") || cli.Arg("--headless-screen") is not null
        || cli.Arg("--replay-check") is not null || cli.Arg("--replay-dump") is not null
        || cli.Arg("--snagcheck") is not null || cli.Arg("--record-drive") is not null || cli.Arg("--arena") is not null
        || cli.Arg("--aim-survey") is not null || cli.Arg("--arc-survey") is not null || cli.Arg("--camera-survey") is not null
        || cli.Arg("--scenario") is not null || cli.Flag("--describe") || cli.Arg("--trace-event") is not null;

    public static int Run(string[] args) => Program.Run(args);
}

/// <summary><c>vitomir-platform</c>: the command line, the window, and the program's loop (<see cref="LoopCommand"/>).</summary>
internal static unsafe class Program
{
    static int Main(string[] args) => Run(args);

    internal static int Run(string[] args)
    {
        // The log window's viewer (a game's log window: the same program started with --log-viewer) comes before anything else: no log, no
        // settings, no archive, and no user folder is touched.
        if (LogViewer.Asked(args)) return LogViewer.Run(args);
        var cli = new Cli(args);
        // The console comes first (Windowing.TextRuns): a run whose whole job is text uses the terminal it was started from, the dedicated
        // host gets a console window of its own, and a game in a window gets none at all (its lines go to the log).
        TextConsole.Open(TextRuns.WantedFor(args, platform: true));
        try
        {
            if (cli.Flag("--help") || cli.Flag("-h"))
            {
                Console.WriteLine(ProgramUsage.Usage);
                GameHelp(cli);
                return 0;
            }
            // A start with no command line (double-clicked, without the launcher) runs the readiness check, and shows a box sending the player to
            // the launcher when anything a start needs isn't ready (BareStart). With a command line, a user folder that can't be used (vitomir.ini
            // with a problem, its folder or drive missing, under Program Files, or not writable) refuses the run with exit code 3 before anything
            // is read or written there: never a quiet fallback to another folder.
            if (args.Length == 0 && Bare() is { } bare) return bare;
            if (args.Length > 0 && UserFolderRefusal() is { } refusal)
            {
                Console.Error.WriteLine($"vitomir-platform: {refusal}");
                return SetupCommand.Exit.NotTheData;
            }
            // --describe and --check with --json write one JSON document to stdout, so the log's lines go to stderr.
            var stdout = Console.Out;
            if (cli.Flag("--json") && (cli.Flag("--describe") || cli.Flag("--check") || cli.Arg("--trace-event") is not null)) Console.SetOut(Console.Error);   // --trace-event --json
            try { return RunLogged(cli, args, stdout); }
            finally { Console.SetOut(stdout); }
        }
        finally
        {
            // The dedicated host's own window is held open on its last line until a key is pressed; nothing happens for any other run.
            TextConsole.Ending();
        }
    }

    /// <summary>
    /// A start with no command line: returns null when the readiness check finds everything a start needs ready (the game carries on), or
    /// else exit code 3 after the box (<see cref="BareStart"/>; Windows' message box for a game in a window, or the lines printed for a
    /// console). Its lines go to a log of its own in the user folder when that folder is ready, or else nowhere (nothing is written to a
    /// folder that wasn't chosen).
    /// </summary>
    static int? Bare()
    {
        var report = BareStart.Check();
        if (report.Ready) return null;
        using var log = report["userfolder"] is { Stops: false } ? new HostLog(null) : null;
        IStartDialog dialog = TextConsole.Chosen == TextConsole.Choice.Nothing && !FailureBox.Off ? WindowsStartDialog.ForThisMachine : new PrintedStartDialog();
        return BareStart.Run(report, dialog, BareStart.LauncherPath(AppContext.BaseDirectory), BareStart.Open, line => { if (log is null) Console.WriteLine(line); else log.Say(line); });
    }

    /// <summary>Prints the box's words (for a console's start with no command line); nothing waits for an answer.</summary>
    sealed class PrintedStartDialog : IStartDialog
    {
        public bool AskOpenLauncher(string title, string text, bool launcherFound)
        {
            Console.WriteLine(text);
            return false;
        }
    }

    /// <summary>Returns why this program's user folder can't be used for a run with a command line, or null (<see cref="BareStart.CommandLineRefusal"/>).</summary>
    static string? UserFolderRefusal() => BareStart.CommandLineRefusal(UserData.Choice, FolderPlaces.ThisMachine());

    /// <summary>The switch that sets the near cells' distance for a run (meters; <see cref="NearDistance"/>).</summary>
    internal const string NearDistanceSwitch = "--near-distance";

    /// <summary>
    /// Sets the modern look's near cells' distance for this run to <paramref name="value"/> meters (0 to 4,000) by the stream's own
    /// <c>VITOMIR_STREAM_NEAR</c>, over the quality preset's; returns the line saying so, or why it was not taken.
    /// </summary>
    internal static string NearDistance(string value)
    {
        if (!float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float m)
            || !float.IsFinite(m) || m < 0f || m > 4000f)
            return $"{NearDistanceSwitch}: is 0 to 4000 (meters), not '{value}'; the quality's own kept";
        Environment.SetEnvironmentVariable("VITOMIR_STREAM_NEAR", m.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return $"{NearDistanceSwitch}: the near cells drawn within {m:0.#} m of the eye, the far versions beyond (over the quality's own)";
    }

    static int RunLogged(Cli cli, string[] args, TextWriter stdout)
    {
        using var log = new HostLog(cli.Arg("--log-file"));
        log.Say($"{PlatformVersion.Text} ({RuntimeInformationLine()})");
        // The methods the game's last start compiled, compiled ahead on spare cores (the runtime's multicore JIT; ours).
        StartupJit.Start(UserData.Folder, ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame);
        if (TextConsole.Said is { } consoleSaid) log.Say(consoleSaid);
        // Streamer mode is each game's own setting, kept in the running game's user folder (the platform kept one for every game before 2.0,
        // carried over once); --streamer turns it on for this run (a players' switch, declared in each game's manifest).
        log.Say(Vitomir.Platform.Presentation.StreamerMode.Start(
            LoopCommand.UserFolderOf(ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame), args, log.Say, UserData.Folder));
        string moduleLogs = Path.Combine(LoopCommand.UserFolderOf(ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame), "Logs");
        if (TextConsole.Lines is { } lines)
        {
            // For a game in a window, what it prints (the module's lines among them) goes into this log, and a crash's box names it.
            lines.AlreadyLogged = () => HostLog.Saying;
            lines.Log = log.Printed;
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                var error = e.ExceptionObject as Exception;
                log.Say($"error: the program stopped on an unhandled error: {error}");
                FailureBox.Show("Vitomir Platform", 1, [$"Vitomir stopped on an unhandled error: {error?.GetType().Name}: {error?.Message}"], log.LogPath, moduleLogs);
            };
        }
        // A viewer of its own: the log window, for developers (the program's own switch, never the module's), showing this run's lines so
        // far, then live.
        // The near cells' distance for a run (a developer's harness switch, the stream's VITOMIR_STREAM_NEAR): every block nearer
        // than this has its cells drawn, every one beyond its far version, so a still can show the far versions from anywhere.
        if (cli.Arg(NearDistanceSwitch) is { } near) log.Say(NearDistance(near));
        if (cli.Flag("--log-window")) log.Say(TextConsole.OpenLogWindow($"Vitomir log: {ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame}"));
        int code = RunGame(cli, args, stdout, log);
        // A game in a window that ended with an error has no terminal to show it, so a message box names the logs.
        FailureBox.Show("Vitomir Platform", code, null, log.LogPath, moduleLogs);
        return code;
    }

    static int RunGame(Cli cli, string[] args, TextWriter stdout, HostLog log)
    {
        // The setup and import tool's logic (--setup) runs before anything of a game is read.
        if (SetupCommand.Asked(cli))
        {
            using var stop = new CancellationTokenSource();
            ConsoleCancelEventHandler stopped = (_, e) => { e.Cancel = true; stop.Cancel(); };
            Console.CancelKeyPress += stopped;
            try
            {
                int setup = SetupCommand.Run(cli, log.Say, cancel: stop.Token);
                log.Say($"setup: exit code {setup}");
                return setup;
            }
            finally { Console.CancelKeyPress -= stopped; }
        }
        // A tool's switch belongs to vitomir-tools, and is refused in one line with exit code 2 before anything is read, as an undeclared
        // switch is (also with --developer, which used to accept it and carry on into the game). Under any game except the Classic game, a
        // switch the game reads itself (such as --gait) belongs to the game (ToolSwitches.AlsoThePlatforms).
        bool moduleLoop = (ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame) == ModuleLoader.ClassicGame;
        if (ToolSwitches.First(args, moduleLoop) is { } tool)
        {
            log.Say(ToolSwitches.Refusal(tool));
            return 2;
        }
        // The program's settings, with the running game's own controls (each game's, in its folder of the user folder).
        var settings = PlatformSettings.Load(UserData.SettingsPath, log.Say, ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame);
        try
        {
            if (cli.Flag("--bind") || cli.Flag("--bindings")) return SdlKeys.BindCommand(args, settings, UserData.SettingsPath, log.Say);
            if (cli.Flag("--check-modules")) return ModulesCommand.Check(cli, settings, log);
            // A module's screen drawn over black (--headless-screen <module>:screens/<name>): the game's modules are loaded, and no game is played.
            if (cli.Arg(MenuStill.Flag) is { } screenName && screenName.Contains(':')) return ModuleScreenStill(cli, settings, log, screenName);
            // The game's own command lines and tools (the scenarios, the arena, the surveys, the snag check, a recording's check and dump, the
            // recorded drives, its stills), answered by its module's start.
            if (GameTools(cli, settings, log, stdout) is { } answered) return answered;
            // A game played a frame at a time on the program's loop (every game: the Classic game, or a game of fixed ticks that draws a frame
            // at a time), with the still of the program's menus over it among its runs.
            return LoopCommand.Run(cli, settings, log) ?? NotPlayed(cli, log);
        }
        catch (ModuleRefusedException refused)
        {
            log.Say($"The rules module {refused.ModuleId} refused to start (fail closed):");
            foreach (var r in refused.Reasons) log.Say($"  - {r}");
            if (refused.Hint.Length > 0) log.Say(refused.Hint);
            ShowError("Vitomir Platform", $"The rules module {refused.ModuleId} refused to start (fail closed).\n\n"
                + string.Join("\n", refused.Reasons.Take(12).Select(r => "- " + r))
                + (refused.Reasons.Count > 12 ? $"\n... and {refused.Reasons.Count - 12} more (the log has them all)" : "")
                + (refused.Hint.Length > 0 ? "\n\n" + refused.Hint : ""), cli);
            return 2;
        }
        catch (ModuleCheckException check)
        {
            // The modules themselves were refused: a manifest, a dependency, an id, or an override.
            log.Say("The game's modules were refused (fail closed):");
            foreach (var p in check.Problems) log.Say($"  - {p}");
            ShowError("Vitomir Platform", "The game's modules were refused (fail closed).\n\n"
                + string.Join("\n", check.Problems.Take(12).Select(p => "- " + p))
                + (check.Problems.Count > 12 ? $"\n... and {check.Problems.Count - 12} more (the log has them all)" : ""), cli);
            return 2;
        }
        catch (Exception e) when (e is CommandLineException || GamesOwn(e))
        {
            // A game's own error (from its start or its tools: a level not given, a switch value it doesn't accept), worded by the game.
            log.Say($"error: {e.Message}");
            ShowError("Vitomir Platform", e.Message, cli);
            return 1;
        }
    }

    /// <summary>
    /// Returns whether <paramref name="e"/> is a game's own error, reported as the game words it: its type belongs to a game (its module or
    /// its library), not to the program, the platform or .NET, whose errors the program reports itself.
    /// </summary>
    internal static bool GamesOwn(Exception e)
    {
        string name = e.GetType().Assembly.GetName().Name ?? "";
        return !(name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("Microsoft", StringComparison.Ordinal)
                 || name == "mscorlib" || name.StartsWith("Vitomir.Platform", StringComparison.Ordinal) || name.StartsWith("Vitomir.Formats", StringComparison.Ordinal)
                 || name.StartsWith("SDL", StringComparison.Ordinal));
    }

    /// <summary>Reports a game the loop can't play (its world of fixed ticks draws nothing a frame at a time), with exit code 1.</summary>
    static int NotPlayed(Cli cli, HostLog log)
    {
        string words = $"The game {ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame} draws nothing a frame at a time, so the program cannot play it.";
        log.Say($"error: {words}");
        ShowError("Vitomir Platform", words, cli);
        return 1;
    }

    /// <summary>
    /// Handles a command line the game answers itself (<see cref="Hosting.IGameEntry.Run"/>): the game's start, made from its modules'
    /// manifests, is asked with the program's door (the game's command line without the program's switches, the base game's folder, the
    /// user folders, the log), the whole command line's switches, the program's loader and its standard output. Returns null when the
    /// game has no start or the command line names none of its tools.
    /// </summary>
    static int? GameTools(Cli cli, PlatformSettings settings, HostLog log, TextWriter stdout)
    {
        var chosen = ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame;
        GameList game;
        try { game = ModuleLoader.FindGame(chosen, ModulesCommand.GameFolders); }
        catch (ModuleCheckException) { return null; }   // no such game: the program goes on and says so where it plays one
        var all = ModuleChecker.Find(ModulesCommand.ModuleFolders(cli.Arg("--modules")), []);
        var manifests = game.Modules.Select(id => all.FirstOrDefault(m => m.Id == id)).OfType<ModuleManifest>().ToList();
        if (ModuleLoader.Entry(manifests, log.Say) is not { } entry) return null;
        var door = new ProgramDoor(LoopCommand.OneOneArgs(cli.Args, null), GameFolder(cli, settings), headless: true,
            id => new Hosting.ModuleFolders("", LoopCommand.UserFolderOf(id), Path.Combine(LoopCommand.UserFolderOf(id), "cache")), log.Say)
            { Developer = cli.Flag(DeveloperSwitch.Flag) };
        var asked = new Hosting.GameAsk { Game = chosen, ModulesFolder = cli.Arg("--modules"), Switches = ModulesCommand.Switches(cli), Say = log.Say };
        return entry.Run(new Hosting.GameEntryContext(door, game.Id, PlatformVersion.Text, asked, new ServiceSet(), ProgramGameLoader.Instance)
                         { Output = stdout, Pictures = new ProgramPictures(cli, settings) });
    }

    /// <summary>
    /// Prints the game's own command line help after the program's (<c>--help</c>): its module's start is asked with <c>--help</c> alone
    /// (<see cref="Hosting.IGameEntry.Run"/>), and nothing is read or written in the user folder. Nothing is printed when the game has no
    /// start, or its modules aren't there.
    /// </summary>
    static void GameHelp(Cli cli)
    {
        try
        {
            var chosen = ModulesCommand.GameChoice(cli) ?? ModuleLoader.DefaultGame;
            var game = ModuleLoader.FindGame(chosen, ModulesCommand.GameFolders);
            var all = ModuleChecker.Find(ModulesCommand.ModuleFolders(cli.Arg("--modules")), []);
            var manifests = game.Modules.Select(id => all.FirstOrDefault(m => m.Id == id)).OfType<ModuleManifest>().ToList();
            if (ModuleLoader.Entry(manifests, _ => { }) is not { } entry) return;
            var door = new ProgramDoor(["--help"], null, headless: true, _ => new Hosting.ModuleFolders("", "", ""), _ => { });
            var asked = new Hosting.GameAsk { Game = chosen, ModulesFolder = cli.Arg("--modules"), Switches = new HashSet<string>(), Say = _ => { } };
            entry.Run(new Hosting.GameEntryContext(door, game.Id, PlatformVersion.Text, asked, new ServiceSet(), ProgramGameLoader.Instance)
                      { Output = Console.Out });
        }
        catch (ModuleCheckException) { }   // no such game, or its modules refused: the program's lines alone
    }

    static string RuntimeInformationLine() =>
        $"{System.Runtime.InteropServices.RuntimeInformation.OSDescription.Trim()}, .NET {Environment.Version}";

    internal static void ShowError(string title, string text, Cli cli)
    {
        if (Entry.ErrorsStayInTheLog(cli)) return;
        if (FailureBox.Off)
        {
            // Written where the run's output is read (by a test or a job), so it is clear that a box that would have waited didn't appear.
            Console.Error.WriteLine($"no box: {FailureBox.NoBoxesSetting} is 1");
            return;
        }
        FailureBox.Mark();
        SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, title, text, null);
    }


    /// <summary>
    /// Returns the base game's folder for a game that reads it from the door (for example, to read 1.1's characters): <c>--oneone</c>, or
    /// else <c>--game</c> when it names a folder, or else the one used last (the program's setting), or else <c>VTMR_GAME_DIR</c>, or else
    /// the developers' usual folder; the first that exists, or null.
    /// </summary>
    internal static string? GameFolder(Cli cli, PlatformSettings settings)
    {
        foreach (var candidate in new[] { cli.Arg("--oneone"), cli.Arg("--game"), settings.GameFolder, Environment.GetEnvironmentVariable("VTMR_GAME_DIR"), @"C:\Games\VTMR" })
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate)) return Path.GetFullPath(candidate);
        return null;
    }

    /// <summary>
    /// <c>--open-screen &lt;module&gt;:screens/&lt;name&gt;</c> (for developers; several can be given, separated by commas): opens those
    /// screens at the start, so that a module's screen can be seen (in a still or in play) before its code opens it.
    /// </summary>
    internal static void OpenScreens(Cli cli, Interface.ScreenService? screens, HostLog log)
    {
        if (cli.Arg("--open-screen") is not { } asked) return;
        if (screens is null) { log.Say("screens: --open-screen, but this game offers no screens"); return; }
        foreach (var name in asked.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!AssetId.TryParse(name, out var id, out var problem)) { log.Say($"screens: --open-screen {name}: {problem}"); continue; }
            if (!screens.Has(id)) { log.Say($"screens: --open-screen {name}: no such screen"); continue; }
            screens.Open(id);
            log.Say($"screens: {id} opened (--open-screen)");
        }
    }

    // ---- a module's screen, headless ----

    /// <summary>
    /// <c>--headless-screen &lt;module&gt;:screens/&lt;name&gt; &lt;png&gt;</c>: draws a module's screen over black for review. The game's
    /// modules are loaded as for play (<c>--game</c>, <c>--modules</c>), so its words and any module's override of it are the game's,
    /// and <c>--screen-data name=value,...</c> is set in its data first. Drawn at <c>--picture</c> (2560x1440 by default).
    /// </summary>
    static int ModuleScreenStill(Cli cli, PlatformSettings settings, HostLog log, string name)
    {
        int at = Array.IndexOf(cli.Args, MenuStill.Flag);
        if (at + 2 >= cli.Args.Length || cli.Args[at + 2].StartsWith("--", StringComparison.Ordinal))
        {
            log.Say($"{MenuStill.Flag} {name} wants a picture, for example {MenuStill.Flag} {name} screen.png");
            return 2;
        }
        var png = cli.Args[at + 2];
        if (!AssetId.TryParse(name, out var id, out var problem)) { log.Say($"--headless-screen {name}: {problem}"); return 2; }
        LoadedGame game;
        try
        {
            game = ModuleLoader.Load(new ModuleLoadOptions
            {
                ModuleFolders = ModulesCommand.ModuleFolders(cli.Arg("--modules")),
                Game = ModuleLoader.FindGame(ModulesCommand.GameChoice(cli), ModulesCommand.GameFolders),
                Switches = ModulesCommand.Switches(cli),
                Say = log.Say,
                MoreServices = Interface.ScreenService.Offer(log.Say),
            });
        }
        catch (Exception e) when (e is ModuleCheckException or ModuleRefusedException)
        {
            log.Say($"--headless-screen {name}: the game does not load: {e.Message}");
            return 2;
        }
        var screens = (Interface.ScreenService)game.Services.Get<Interface.IScreens>();
        if (!screens.Has(id)) { log.Say($"--headless-screen {name}: no such screen (the game's: {string.Join(", ", screens.Ids)})"); return 2; }
        var open = screens.Open(id);
        foreach (var pair in (cli.Arg("--screen-data") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (pair.IndexOf('=') is var eq and > 0) open.Data.Set(pair[..eq], pair[(eq + 1)..]);
        var size = cli.Size("--picture") ?? (2560, 1440);
        if (cli.Float("--ui-scale", 0f) is var scale && scale > 0f) settings.InterfaceScale = scale;
        var list = ScreenEvents.Over(new Interface.DrawList(), null, screens, size.Item1, size.Item2, settings.InterfaceScale);
        var view = new FrameView { ShowReticle = false, Banner = null, StatusLine = null };
        using var renderer = PlatformRenderer.CreateHeadless(size.Item1, size.Item2, new RendererOptions(cli.Arg("--gpu") ?? "", cli.Arg("--quality") ?? "", false));
        renderer.Graphics = settings.GraphicsFor(cli);
        for (int i = 0; i < Math.Max(1, renderer.StillFrames); i++) renderer.Draw(view, list);
        renderer.SaveScreenshot(png);
        log.Say($"headless-screen: {id} to {Path.GetFullPath(png)} ({size.Item1}x{size.Item2}, {list?.Count ?? 0} drawn"
              + (screens.Problems.Count > 0 ? $"; said of its file: {string.Join("; ", screens.Problems)}" : "") + ")");
        return 0;
    }
}
