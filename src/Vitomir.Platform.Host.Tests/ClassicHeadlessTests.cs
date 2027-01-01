// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using System.Reflection;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The Classic module, headless under the loader. These tests run in a
/// process that has neither the engine nor the scripting of its own (the program's tests reference the program, which
/// compiles against neither), so the module, its engine, its scripting, IKVM and the converted ecj are all found in
/// <c>Modules\Classic\bin\</c> beside the tests, laid out as beside the program. They prove: the game loads through the
/// loader with its libraries from its bin; a place loads, its scripts compile into the module's own cache and run, and
/// frames step; and <b>each frame's digest equals the window's</b> (the platform's program recorded in its window with the
/// same launch, seed and fixed frame time; earlier, the old program's, against the headless loop's copy of the frame, retired),
/// frame for frame, in places of each kind. The proof needs the 1.1 install (VTMR_GAME_DIR) and a GPU (the world steps only on a
/// frame whose picture was had, a window's or the headless host's own target).
/// </summary>
public sealed class ClassicHeadlessTests
{
    static readonly string Here = AppContext.BaseDirectory;

    /// <summary>The module's user folder for these tests (its scripts' cache is kept between runs, as the scripting tests' is).</summary>
    static readonly string UserFolder = Path.Combine(Path.GetTempPath(), "vitomir-classic-host-tests");

    static LoadedGame LoadClassic(GameInstall? install, List<string>? said = null) => ModuleLoader.Load(new ModuleLoadOptions
    {
        ModuleFolders = [ModuleLoader.ProgramModules],
        Game = ModuleLoader.FindGame("classic", [ModuleLoader.ProgramGames]),
        OneOne = install,
        Say = line => said?.Add(line),
    });

    [Fact]
    public void The_classic_game_loads_through_the_loader_with_its_libraries_from_its_bin()
    {
        // This process has no engine of its own: what the module needs must come from its bin.
        var tpa = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? "").Split(Path.PathSeparator).Select(Path.GetFileNameWithoutExtension).ToHashSet();
        Assert.DoesNotContain("Vitomir.Engine", tpa);
        Assert.DoesNotContain("Vitomir.Scripting", tpa);

        var bin = Path.Combine(ModuleLoader.ProgramModules, "Classic", "bin");
        foreach (var file in new[] { "Vitomir.Modules.Classic.dll", "Vitomir.Engine.dll", "Vitomir.Scripting.dll", "IKVM.Runtime.dll", "IKVM.Java.dll", "ecj.dll",
                                     "NLayer.dll", "ikvm.properties" })
            Assert.True(File.Exists(Path.Combine(bin, file)), $"{file} is not laid out in {bin}");
        Assert.True(Directory.Exists(Path.Combine(bin, "ikvm")), $"IKVM's runtime folder is not laid out in {bin}");
        Assert.Contains(ModuleDependencies.NativeNames("ikvm"), n => File.Exists(Path.Combine(bin, n)));
        Assert.False(File.Exists(Path.Combine(bin, "Vitomir.Platform.dll")), "the platform is the program's; a module never ships its own");

        var game = LoadClassic(GameInstall.TryOpen());
        var module = Assert.Single(game.Modules);
        Assert.Equal("classic", module.Manifest.Id);
        Assert.Equal(ModuleKind.Rules, module.Manifest.Kind);
        Assert.Equal(Path.Combine(ModuleLoader.ProgramModules, "Classic"), module.Manifest.Folder);
        Assert.StartsWith(bin, module.Code!.GetType().Assembly.Location, StringComparison.Ordinal);
        // Its libraries are loaded as its folder is added, before any worker could ask for one: NLayer, which only the sound
        // reads, is loaded already, and IKVM's two from the bin, so no thread loads them by path while another starts them.
        foreach (var library in new[] { "NLayer", "IKVM.Runtime", "IKVM.Java", "ecj" })
            Assert.Contains(System.Runtime.Loader.AssemblyLoadContext.Default.Assemblies,
                            a => a.GetName().Name == library && a.Location.StartsWith(bin, StringComparison.Ordinal));
        Assert.True(ProgramLoop.ByTheFrame(ProgramLoop.Build(game)));             // played a frame at a time by the program's one loop
        Assert.Contains(bin, ModuleDependencies.Folders);
    }

    /// <summary>
    /// The windowed game's door (the pushed frame; since 2.0.0 the program's one loop): the Classic game's world keeps the
    /// frame's time, so the program steps it a frame at a time on its host, which it offers at the services door (it was an
    /// <c>IClassicGame</c> with a loop of its own, then a module's loop, until then); the frame controller
    /// (<c>Vitomir.Classic</c>) is laid out in the module's bin, and the platform's renderer and SDL, managed and native, are not
    /// (the program's one copy serves). <b>Nor is the old glue</b> (<c>Vitomir.Render</c>): the module never draws, the
    /// host's renderer draws what it says.
    /// </summary>
    [Fact]
    public void The_classic_loop_is_a_windowed_game_with_its_controller_in_its_bin()
    {
        var bin = Path.Combine(ModuleLoader.ProgramModules, "Classic", "bin");
        Assert.True(File.Exists(Path.Combine(bin, "Vitomir.Classic.dll")), $"Vitomir.Classic.dll is not laid out in {bin}");
        Assert.False(File.Exists(Path.Combine(bin, "Vitomir.Render.dll")), "Vitomir.Render.dll is laid out in the module's bin: the module draws nothing");
        foreach (var file in new[] { "Vitomir.Platform.Render.dll", "SDL3-CS.dll", "libSDL3.so", "SDL3.dll" })
            Assert.False(File.Exists(Path.Combine(bin, file)), $"{file} is the program's; the module never ships its own");
        Assert.True(ProgramLoop.ByTheFrame(ProgramLoop.Build(LoadClassic(GameInstall.TryOpen()))),
                    "the Classic game is played a frame at a time on the program's host");
    }

    /// <summary>
    /// The Classic module has no cell world (2.0): a cooked level of cells is the platform's own (its level
    /// space, its renderer, the reimagined campaign). The manifest declares none of the cell levels' switches, and in the module's own
    /// load context neither the engine nor the controller's library has a type of the old cell world. The controller's side is
    /// <c>ControllerBoundaryTests</c>'.
    /// </summary>
    [Fact]
    public void The_Classic_module_has_no_cell_world()
    {
        var problems = new List<string>();
        var m = ModuleManifest.Parse(File.ReadAllText(Path.Combine(ModuleLoader.ProgramModules, "Classic", ModuleManifest.FileName)), "module.json", problems)!;
        var names = m.Switches.Select(s => s.Name).ToHashSet();
        foreach (var cells in new[] { "level-l2", "cook-l2", "l2", "convert-l2", "relayout-l2", "stream-fly", "probes-at", "place" })
            Assert.DoesNotContain(cells, names);
        var module = Assert.Single(LoadClassic(GameInstall.TryOpen()).Modules);
        var context = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(module.Code!.GetType().Assembly)!;
        foreach (var assembly in new[] { "Vitomir.Engine", "Vitomir.Classic" })
            Assert.Empty(context.LoadFromAssemblyName(new AssemblyName(assembly)).GetTypes()
                .Where(t => t.Namespace == "Vitomir.Engine.Levels.Cells" || t.Name is "CellWorlds" or "ICellWorld")
                .Select(t => t.FullName));
    }

    /// <summary>1.1's command line from the program's: the program's own switches out, the install found named as 1.1's <c>--game</c>.</summary>
    [Fact]
    public void The_windowed_game_is_handed_1_1_s_command_line()
    {
        Assert.Equal(["--game", "/vtmr", "--level", "P1_OLDT", "--size", "1280x720", "--player"],
            LoopCommand.OneOneArgs(["--game", "classic", "--oneone", "/x", "--level", "P1_OLDT", "--modules", "/m", "--size", "1280x720", "--log-file", "l.txt", "--player"], "/vtmr"));
        Assert.Equal(["--menu"], LoopCommand.OneOneArgs(["--game", "classic", "--menu"], null));
    }

    /// <summary>
    /// A place loaded, its scripts compiled into the module's own cache, frames stepped (through the one frame, the
    /// program's host with no window, in a process of its own: the module's loop no longer has a frame of its own to run in this one).
    /// A fresh user folder: the scripts are compiled there, by the ecj in the module's bin, into its cache, never the program's folder.
    /// </summary>
    [Fact]
    public void The_classic_loop_loads_a_place_compiles_its_scripts_into_its_own_cache_and_steps_frames()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-fresh-{Guid.NewGuid():N}")).FullName;
        try
        {
            string user = Path.Combine(dir, "user");
            var (code, said) = RunClassic(dir, ["--level", "P1_HAVN", "--frames", "30", "--frame-ms", "33"], game!, user);
            Assert.True(code == 0, said);
            Assert.Contains("game classic: headless, 31 frames of the host run, exit code 0", said);   // the run's start, then its 30
            var cache = Path.Combine(user, "Modules", "classic", "cache", "codex");
            Assert.True(Directory.Exists(cache) && Directory.EnumerateFileSystemEntries(cache).Any(), $"no scripts' cache at {cache}");
            Assert.False(Directory.Exists(Path.Combine(Here, "cache")), "the scripts' cache was made in the program's folder");
            // The shipped classes (Codex.nob's), bridged into the cache; the source path's sources with VITOMIR_SCRIPT_SOURCES=1.
            string what = Environment.GetEnvironmentVariable("VITOMIR_SCRIPT_SOURCES") is { Length: > 0 } v && v != "0" ? " sources, " : " classes (the shipped ones, bridged), ";
            Assert.Contains(said.Split('\n'), l => l.StartsWith("scripts: ", StringComparison.Ordinal) && l.Contains(what, StringComparison.Ordinal) && l.Contains("compiled in", StringComparison.Ordinal));
            Assert.DoesNotContain("installed settings from", said, StringComparison.Ordinal);               // none read from the program's folder
            Assert.True(File.Exists(Path.Combine(user, "Modules", "classic", "rules.cfg")), "no rules.cfg in the user folder");   // the player's copy
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    [Fact]
    public void A_note_typed_in_the_console_is_kept_with_a_picture_and_where_it_was_taken_and_the_inspector_logs_its_lines()
    {
        // The console's note (Vitomir's own, 2.0, a note pin): taken once the console is down, into the Classic game's Notes folder: the
        // picture, its sidecar and a line in notes.md. And the developer window's inspector, written to the log at the run's end
        // (--debug-log inspector): with nothing under the pointer, the steered character.
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-note-{Guid.NewGuid():N}")).FullName;
        try
        {
            string user = Path.Combine(dir, "user");
            var (code, said) = RunClassic(dir, ["--level", "P1_OTDY", "--player", "--entrance", "1", "--frames", "20", "--frame-ms", "33",
                                                "--size", "320x240", "--console-run", "note the stable wall", "--debug-log", "inspector"], game!, user);
            Assert.True(code == 0, said);
            var notes = Path.Combine(user, "Modules", "classic", "Notes");
            var sidecar = Assert.Single(Directory.GetFiles(notes, "*.json"));
            Assert.True(File.Exists(Path.ChangeExtension(sidecar, ".png")), said);
            var o = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(sidecar))!;
            Assert.Equal(("the stable wall", "P1_OTDY", "classic", "Christof"),
                         ((string)o["note"]!, (string)o["level"]!, (string)o["game"]!, (string)o["steered"]!["template"]!));
            Assert.StartsWith("--level P1_OTDY --pos ", (string)o["again"]!);
            var line = Assert.Single(File.ReadAllLines(Path.Combine(notes, "notes.md")));
            Assert.Contains(", P1_OTDY, Christof at 3465, 1176, -128: the stable wall (", line);
            Assert.Contains("inspector: Name: Christof", said);
            Assert.Contains("inspector: Render Flags: Drop Shadow, Full Shadow (0xc)", said);
            Assert.Contains("inspector: Health: 100 of 100", said);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// The Display screen's Advanced Options button opens Advanced Graphical Settings from the main menu's Options too (2.0): the
    /// front end draws the program's screens over its menus and gives them the input first, as a game does. Until then only a
    /// game did, so from the main menu the button opened the page where nothing drew it. Two stills of the main menu's Display
    /// screen, the button pressed and not: the page covers the middle of one.
    /// </summary>
    [Fact]
    public void From_the_main_menu_the_Advanced_Options_button_opens_Advanced_Graphical_Settings()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-advanced-{Guid.NewGuid():N}")).FullName;
        try
        {
            byte[] Still(string open, out int w, out int h)
            {
                string png = Path.Combine(dir, open + ".png");
                var (code, said) = Run(Platform, dir, ["--game", "classic", "--developer", "--oneone", game!, "--menu", "--headless", png,
                                                       "--size", "640x480", "--menu-open", open],
                                       new() { ["VITOMIR_USERDATA"] = Path.Combine(dir, "user") });
                Assert.True(code == 0 && File.Exists(png), $"--menu-open {open} (exit {code}): {string.Join(" | ", said.Split('\n').TakeLast(3))}");
                return Vitomir.Platform.Render.Png.Read(png, out w, out h)!;
            }
            var display = Still("display", out int w, out int h);
            var advanced = Still("advanced", out int w2, out int h2);
            Assert.Equal((w, h), (w2, h2));
            // The middle third of the picture: the page's rows, over the Display screen's lists.
            int differ = 0, all = 0;
            for (int y = h / 3; y < 2 * h / 3; y++)
                for (int x = w / 3; x < 2 * w / 3; x++, all++)
                {
                    int i = (y * w + x) * 4, most = 0;
                    for (int c = 0; c < 3; c++) most = Math.Max(most, Math.Abs(display[i + c] - advanced[i + c]));
                    if (most > 24) differ++;
                }
            Assert.True(differ * 5 > all, $"only {differ} of {all} pixels in the middle differ: the page is not drawn over the main menu's Options");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// Player Setup's portrait window shows the character under the interface's default layout (GitHub #17: the window was
    /// empty for every character in 2.0.0). At 640 × 480 the default layout gives the panes the 16:9 stretch's shape, as at
    /// 1920 × 1080, so the window is wider for its height than 1.1's at 640 × 480: the still's middle of the window holds the model.
    /// </summary>
    [Fact]
    public void Player_Setup_s_portrait_window_shows_the_character_under_the_default_layout()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-portrait-{Guid.NewGuid():N}")).FullName;
        try
        {
            string png = Path.Combine(dir, "create.png");
            var (code, said) = Run(Platform, dir, ["--game", "classic", "--developer", "--oneone", game!, "--menu", "--headless", png,
                                                   "--size", "640x480", "--menu-open", "mpplayercreate"],
                                   new() { ["VITOMIR_USERDATA"] = Path.Combine(dir, "user") });
            Assert.True(code == 0 && File.Exists(png), $"--menu-open mpplayercreate (exit {code}): {string.Join(" | ", said.Split('\n').TakeLast(3))}");
            Assert.Contains("portrait: MP_", said);
            var rgba = Vitomir.Platform.Render.Png.Read(png, out int w, out _)!;
            // The window's middle (it reaches 46 to 302 across and, under this layout, 92 to 270 down): black but for the model.
            int lit = 0, all = 0;
            for (int y = 100; y < 260; y++)
                for (int x = 60; x < 290; x++, all++)
                {
                    int i = (y * w + x) * 4;
                    if (Math.Max(rgba[i], Math.Max(rgba[i + 1], rgba[i + 2])) > 48) lit++;
                }
            Assert.True(lit * 33 > all, $"only {lit} of {all} pixels in the portrait window are lit: no character is drawn there");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>The platform's program beside the tests (its Modules\ and Games\ are the tests'): <c>vitomir-platform</c>.</summary>
    static string Platform => Path.Combine(Here, OperatingSystem.IsWindows() ? "vitomir-platform.exe" : "vitomir-platform");

    /// <summary>Runs a program to its end with these arguments and environment; its exit code and what it printed.</summary>
    static (int Code, string Output) Run(string program, string folder, IEnumerable<string> args, Dictionary<string, string> env)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = folder };
        foreach (var a in args) start.ArgumentList.Add(a);
        foreach (var (k, v) in env) start.Environment[k] = v;
        // No window where there is no screen to put one on (a container, a CI box): SDL's own offscreen driver.
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("DISPLAY") is null
            && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is null && Environment.GetEnvironmentVariable("SDL_VIDEO_DRIVER") is null)
            start.Environment["SDL_VIDEO_DRIVER"] = "offscreen";
        using var p = new Process { StartInfo = start };
        var err = new System.Text.StringBuilder();
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (err) err.AppendLine(e.Data); };
        p.Start();
        p.BeginErrorReadLine();
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        lock (err) return (p.ExitCode, output + err);
    }

    /// <summary>
    /// The Classic game run by the platform's program, headless, in a process of its own (one Classic per process: the
    /// engine keeps its launch in statics, and a second in one process starts from the first's), its log read back.
    /// </summary>
    static (int Code, string Log) RunClassic(string folder, IEnumerable<string> args, string game, string? user = null)
    {
        string log = Path.Combine(folder, $"platform-{Guid.NewGuid():N}.log");
        var (code, output) = Run(Platform, folder, ["--game", "classic", "--developer", "--headless", "--oneone", game, "--log-file", log, .. args],
            new() { ["VITOMIR_USERDATA"] = user ?? UserFolder });                 // the module's user folder: <user data>\Modules\classic
        // The program's log, then what the game printed (the frame's own lines, the digest's among them, are the controller's).
        return (code, (File.Exists(log) ? File.ReadAllText(log) : "") + "\n" + output);
    }

    /// <summary>
    /// The GPU's poses, light and shadow pictures draw what the CPU's drew (Vitomir's own, 2.0: <c>ScenePoses.OnGpu</c>,
    /// <c>WorldSnapshot.GpuSilhouettes</c>): the Old Town by day with a crowd, a still each way (the CPU's with
    /// <c>--cpu-poses --cpu-silhouettes</c>). They differ only at edges and by a level of light here and there: fewer than one
    /// pixel in five hundred by more than 8 a channel (on a 1280×720 still from a software Vulkan device, about 400 of 921,600).
    /// </summary>
    [Fact]
    public void The_GPU_s_poses_light_and_shadow_pictures_draw_what_the_CPU_s_drew()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-gpu-poses-{Guid.NewGuid():N}")).FullName;
        try
        {
            string[] launch = ["--level", "P1_OTDY", "--player", "--entrance", "1", "--crowd", "civ04merchant2_pe:40", "--crowd-spacing", "150",
                               "--frames", "40", "--frame-ms", "33", "--seed", "1", "--size", "640x360"];
            string gpu = Path.Combine(dir, "gpu.png"), cpu = Path.Combine(dir, "cpu.png");
            var (a, aLog) = RunClassic(dir, [.. launch, "--shot", gpu], game!);
            Assert.True(a == 0 && File.Exists(gpu), $"the GPU's run (exit {a}): {string.Join(" | ", aLog.Split('\n').TakeLast(3))}");
            var (b, bLog) = RunClassic(dir, [.. launch, "--cpu-poses", "--cpu-silhouettes", "--shot", cpu], game!);
            Assert.True(b == 0 && File.Exists(cpu), $"the CPU's run (exit {b}): {string.Join(" | ", bLog.Split('\n').TakeLast(3))}");
            var x = Vitomir.Platform.Render.Png.Read(gpu, out int w, out int h)!;
            var y = Vitomir.Platform.Render.Png.Read(cpu, out int w2, out int h2)!;
            Assert.Equal((w, h), (w2, h2));
            int differ = 0;
            for (int i = 0; i < w * h; i++)
            {
                int most = 0;
                for (int c = 0; c < 3; c++) most = Math.Max(most, Math.Abs(x[i * 4 + c] - y[i * 4 + c]));
                if (most > 8) differ++;
            }
            Assert.True(differ * 500 < w * h, $"{differ} of {w * h} pixels differ by more than 8");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>The places the proof runs: a quiet one, a street with its people and the player, a new game, a multiplayer chronicle's.</summary>
    public static TheoryData<string, string[], int> Places => new()
    {
        { "haven", ["--level", "P1_HAVN"], 60 },
        { "old-town", ["--level", "P1_OLDT", "--player"], 120 },
        { "new-game", ["--new-game"], 150 },
        { "lobby-multiplayer", ["--level", "N1_LOBY", "--chronicle", "MP_LeavesThree", "--player"], 60 },
    };

    /// <summary>
    /// Headless is the window's frame (the headless loop's copy retired): the same launch recorded in
    /// the platform's window (<c>--record</c>: the tape's digest, every frame) and run headless (<c>--headless</c>: the same frame on the
    /// host with no window), each frame's digest checked against the window's. Earlier, the headless run was a copy of the frame of its
    /// own, checked against the old program's window here; the old program is needed no more (the replay tapes are the cross-program check).
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void Each_frames_digest_equals_the_windowed_runs(string name, string[] place, int frames)
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        Assert.SkipWhen(Environment.GetEnvironmentVariable("VITOMIR_NO_REPLAYS") == "1", "VITOMIR_NO_REPLAYS=1: the windowed runs left out");

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-proof-{name}-{Guid.NewGuid():N}")).FullName;
        try
        {
            // The platform's program in its window, recorded: the same launch, seed 1, a fixed 33 ms frame, no sound out, no films.
            string tape = Path.Combine(dir, name + ".tape");
            string[] launch = [.. place, "--frames", frames.ToString(System.Globalization.CultureInfo.InvariantCulture), "--frame-ms", "33", "--seed", "1", "--size", "1024x576"];
            var (recorded, recording) = Run(Platform, dir, ["--game", "classic", "--developer", "--oneone", game!, .. launch, "--mute", "--no-video", "--record", tape],
                new() { ["VITOMIR_USERDATA"] = UserFolder, ["SDL_AUDIODRIVER"] = "dummy" });
            Assert.True(recorded == 0 && File.Exists(tape + ".digest"), $"the windowed run (exit {recorded}): {string.Join(" | ", recording.Split('\n').TakeLast(3))}");

            // The same through the program headless, each frame's digest checked against the window's.
            var (code, log) = RunClassic(dir, [.. launch, "--digest-check", tape + ".digest"], game!);
            Assert.True(code == 0, $"{name}: exit {code}\n{string.Join("\n", log.Split('\n').Where(l => l.Contains("digest", StringComparison.Ordinal) || l.Contains("failed", StringComparison.Ordinal)))}");
            Assert.Contains($"classic: digest check: {frames} frames agreed, none differed", log);
            Assert.Contains($"game classic: headless, {frames + 1} frames of the host run, exit code 0", log);   // the run's start, then its frames
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    [Fact]
    public void The_same_launch_run_twice_by_the_program_gives_the_same_digest()
    {
        // Needs only the install: the module's own determinism, under the program, where no GPU is had for the old one.
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-classic-twice-{Guid.NewGuid():N}")).FullName;
        try
        {
            string digest = Path.Combine(dir, "first.digest");
            string[] launch = ["--level", "P1_OLDT", "--player", "--frames", "90", "--frame-ms", "33", "--seed", "1", "--size", "1024x576"];
            var (first, firstLog) = RunClassic(dir, [.. launch, "--digest", digest], game!);
            Assert.True(first == 0, firstLog);
            Assert.True(File.Exists(digest));
            var (second, secondLog) = RunClassic(dir, [.. launch, "--digest-check", digest], game!);
            Assert.True(second == 0, secondLog);
            Assert.Contains("classic: digest check: 90 frames agreed, none differed", secondLog);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
