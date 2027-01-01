// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The program's one loop: every game the same way, the frame's time handed to the game world's time policy and the
/// world stepped as it says; a world that keeps the frame's time stepped once a frame, its systems told the frame through the
/// door (<see cref="IProgram"/>) and asking it the next frame's earliest time and the end; a game's world keeps the frame's time
/// when a module of it asks for it.
/// </summary>
public sealed class ProgramLoopTests
{
    static ProgramDoor Door(List<string>? said = null) =>
        new(["--level", "P1_OLDT"], "C:/Games/VTMR", headless: true, id => new ModuleFolders($"m/{id}", $"u/{id}", $"u/{id}/cache"),
            line => said?.Add(line));

    /// <summary>A world that keeps the frame's time, whose one system writes down what the door tells it and does what it is told.</summary>
    static World Framed(ProgramDoor door, List<(long Frame, long TimeNs, int Input)> seen, Action<IProgram>? also = null)
    {
        var builder = new WorldBuilder(1).UseTime(new FrameTime());
        builder.System(Phase.Input, 0, "test.frame", _ =>
        {
            seen.Add((door.Frame, door.FrameTimeNs, door.FrameInput.Count));
            also?.Invoke(door);
        });
        return builder.Build();
    }

    static readonly LoopInput Key = new(LoopInputKind.KeyDown) { Key = LoopKey.Space };

    [Fact]
    public void A_world_that_keeps_the_frames_time_is_stepped_once_a_frame_and_told_the_frame()
    {
        var door = Door();
        var seen = new List<(long, long, int)>();
        var world = Framed(door, seen);
        Assert.True(ProgramLoop.ByTheFrame(world));
        ProgramLoop.Frame(world, door, 1, 1_000, 33_000_000, []);
        ProgramLoop.Frame(world, door, 2, 34_000_000, 33_000_000, [Key, Key]);
        ProgramLoop.Frame(world, door, 3, 1_034_000_000, 1_000_000_000, [Key]);
        Assert.Equal([(1L, 1_000L, 0), (2L, 34_000_000L, 2), (3L, 1_034_000_000L, 1)], seen);
        Assert.Equal(3, world.Tick);
        Assert.False(door.Quitting);
        Assert.Equal(1.0, ((FrameTime)world.Time).FrameSeconds, 9);                     // the frame's own seconds, however long
    }

    [Fact]
    public void A_game_asks_the_door_for_the_next_frames_time_and_for_the_end()
    {
        var door = Door();
        var seen = new List<(long, long, int)>();
        var world = Framed(door, seen, program =>
        {
            if (program.Frame == 1) program.NotBefore(5_000_000_000);
            if (program.Frame == 2) program.Quit(4, "enough");
        });
        ProgramLoop.Frame(world, door, 1, 0, 33_000_000, []);
        Assert.Equal(5_000_000_000, door.NextFrameNs);
        ProgramLoop.Frame(world, door, 2, 0, 33_000_000, []);
        Assert.Equal(0, door.NextFrameNs);                                              // each frame asks its own
        Assert.True(door.Quitting);
        Assert.Equal((4, "enough"), (door.ExitCode, door.Reason));
        door.Quit(9);                                                                   // the first end asked stands
        Assert.Equal(4, door.ExitCode);
        ProgramLoop.Frame(world, door, 3, 0, 33_000_000, []);
        Assert.Equal(2, seen.Count);                                                    // an ended game is not stepped again
    }

    [Fact]
    public void A_world_of_fixed_ticks_is_stepped_as_its_policy_says()
    {
        var door = Door();
        int steps = 0;
        var world = new WorldBuilder(1).System(Phase.Input, 0, "count", _ => steps++).Build();
        Assert.False(ProgramLoop.ByTheFrame(world));
        ProgramLoop.Frame(world, door, 1, 0, 105_000_000, []);                          // a tenth of a second and a little
        Assert.Equal(World.TicksPerSecond / 10, steps);                                 // its whole ticks, the rest kept for the next
    }

    /// <summary>
    /// A long frame (the first pictures' loading, a dragged window) is caught up to a quarter of a second's ticks at most: the game's time
    /// falls behind rather than the next frame running hundreds of ticks. A world that keeps the frame's time is given it whole.
    /// </summary>
    [Fact]
    public void A_long_frame_is_caught_up_a_quarter_second_at_most()
    {
        var door = Door();
        int steps = 0;
        var world = new WorldBuilder(1).System(Phase.Input, 0, "count", _ => steps++).Build();
        ProgramLoop.Frame(world, door, 1, 0, 3_400_000_000, []);                        // a first frame of 3.4 s
        Assert.InRange(steps, 29, 30);                                                  // a quarter second's ticks (a tick a hair over 1/120 s), not 408
        steps = 0;
        ProgramLoop.Frame(world, door, 2, 0, 1_000_000_000 / 60, []);                   // the next, an ordinary one: nothing more owed
        Assert.InRange(steps, 1, 3);
        var framed = Framed(door, []);
        ProgramLoop.Frame(framed, door, 3, 0, 3_400_000_000, []);
        Assert.Equal(3.4, ((FrameTime)framed.Time).FrameSeconds, 9);
    }

    /// <summary>
    /// A world of fixed ticks that draws a frame at a time: stepped as its ticks fall due (none, one or
    /// several a frame), then its frame systems once, in their order, seeing how far the time is between ticks; held while its
    /// screens pause it (no step, the time dropped, the frame systems still run, so it is drawn still); a world without frame systems
    /// is not the loop's.
    /// </summary>
    [Fact]
    public void A_world_of_fixed_ticks_with_frame_systems_is_drawn_once_a_frame_between_its_ticks_and_held_while_paused()
    {
        var door = Door();
        var log = new List<string>();
        var builder = new WorldBuilder(1).System(Phase.Input, 0, "tick", w => log.Add($"tick {w.Tick}"));
        builder.FrameSystem(2, "sound", w => log.Add("sound"));
        builder.FrameSystem(1, "picture", w => log.Add($"picture {w.Time.Between:0.00}"));
        var world = builder.Build();
        Assert.False(ProgramLoop.ByTheFrame(world));
        Assert.True(world.HasFrameSystems);
        Assert.True(ProgramLoop.OnTheLoop(world));
        Assert.False(ProgramLoop.OnTheLoop(new WorldBuilder(1).Build()));
        long tick = 1_000_000_000L / World.TicksPerSecond;
        ProgramLoop.Frame(world, door, 1, 0, tick / 2, []);                 // half a tick: none due, drawn halfway
        ProgramLoop.Frame(world, door, 2, 0, tick * 2, []);                 // two and a half: two due
        Assert.Equal(["picture 0.50", "sound", "tick 0", "tick 1", "picture 0.50", "sound"], log);
        log.Clear();
        ProgramLoop.Frame(world, door, 3, 0, tick * 5, [], held: true);    // paused: nothing steps, the half dropped, still drawn
        Assert.Equal(["picture 0.00", "sound"], log);
        Assert.Equal(2, world.Tick);
        log.Clear();
        ProgramLoop.Frame(world, door, 4, 0, tick * 3 / 2, []);             // going on, nothing owed for the paused time
        Assert.Equal(["tick 2", "picture 0.50", "sound"], log);
        Assert.Throws<InvalidOperationException>(() => new WorldBuilder(1).FrameSystem(0, "a", _ => { }).FrameSystem(0, "a", _ => { }));
    }

    /// <summary>
    /// With the parts given (a developer's measure, Vitomir's own), a frame's ticks and its frame systems are timed apart, and once a
    /// whole second has passed each part's mean a frame is kept: a world whose tick waits 30 ms and whose picture waits 10 ms says so.
    /// </summary>
    [Fact]
    public void Given_the_parts_a_frames_ticks_and_picture_are_timed_apart_as_the_last_seconds_means()
    {
        var door = Door();
        var builder = new WorldBuilder(1).System(Phase.Input, 0, "tick", _ => Thread.Sleep(30));
        builder.FrameSystem(0, "picture", _ => Thread.Sleep(10));
        var world = builder.Build();
        var parts = new FrameParts(ProgramLoop.PartNames);
        Assert.Equal(["ticks", "picture"], parts.Names);
        long tick = 1_000_000_000L / World.TicksPerSecond;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int frames = 0;
        while (parts.Frames == 0 && clock.Elapsed.TotalSeconds < 5)
        {
            ProgramLoop.Frame(world, door, ++frames, 0, tick, [], parts: parts);
            Assert.True(frames < 60, "a second of frames of 40 ms is about 25");
        }
        Assert.Equal(frames, parts.Frames);
        // At least what they wait; above it as far as a busy machine's sleeps overrun (Windows' sleeps end on its timer's 15.6 ms ticks,
        // and the runner's suites run side by side: 61.4 ms a tick there once).
        Assert.InRange(parts.LastSecond[ProgramLoop.TicksPart], 29, 250);
        Assert.InRange(parts.LastSecond[ProgramLoop.PicturePart], 9, 200);
        Assert.True(parts.LastSecond[ProgramLoop.TicksPart] > parts.LastSecond[ProgramLoop.PicturePart]);
    }

    [Fact]
    public void A_step_end_system_runs_once_the_step_has_ended_its_doomed_gone_and_its_tick_counted()
    {
        var log = new List<string>();
        EntityId doomed = default;
        var builder = new WorldBuilder(1).System(Phase.Input, 0, "doom", w =>
        {
            doomed = w.Create();
            w.Destroy(doomed);
            log.Add($"step {w.Tick}");
        });
        builder.StepEndSystem(1, "second", w => log.Add($"second {w.Tick}"));
        builder.StepEndSystem(0, "first", w => log.Add($"first {w.Tick} {(w.Alive(doomed) ? "alive" : "gone")}"));
        var world = builder.Build();
        world.Step();
        world.Step();
        Assert.Equal(["step 0", "first 1 gone", "second 1", "step 1", "first 2 gone", "second 2"], log);
        Assert.Throws<InvalidOperationException>(() => new WorldBuilder(1).StepEndSystem(0, "a", _ => { }).StepEndSystem(0, "a", _ => { }));
    }

    [Fact]
    public void A_world_that_keeps_the_frames_time_is_not_held_by_the_loop_and_runs_its_frame_systems_after_its_step()
    {
        var door = Door();
        var log = new List<string>();
        var builder = new WorldBuilder(1).UseTime(new FrameTime()).System(Phase.Input, 0, "step", _ => log.Add("step"));
        builder.FrameSystem(0, "after", _ => log.Add("after"));
        var world = builder.Build();
        ProgramLoop.Frame(world, door, 1, 0, 33_000_000, [], held: true);   // its one step is its frame: it holds itself
        Assert.Equal(["step", "after"], log);
    }

    [Fact]
    public void A_game_asking_to_be_started_again_ends_its_run_with_its_new_command_line_once()
    {
        var door = Door();
        Assert.Null(door.RestartArgs);
        ((IProgram)door).Restart(["--load", "quick.vsave"], "quick load");
        Assert.True(door.Quitting);
        Assert.Equal(0, door.ExitCode);
        Assert.Equal("quick load", door.Reason);
        Assert.Equal(["--load", "quick.vsave"], door.RestartArgs);
        door.Restart(["--load", "other.vsave"]);     // the first ask stands
        Assert.Equal(["--load", "quick.vsave"], door.RestartArgs);
        var quit = Door();
        quit.Quit(3, "done");
        quit.Restart(["--level", "x"]);               // after the end asked, none
        Assert.Null(quit.RestartArgs);
        Assert.Equal(3, quit.ExitCode);
    }

    [Fact]
    public void The_door_says_what_the_game_was_started_with_and_its_end_is_heard_once()
    {
        var said = new List<string>();
        var door = Door(said);
        Assert.Equal(["--level", "P1_OLDT"], door.Args);
        Assert.Equal("C:/Games/VTMR", door.GameFolder);
        Assert.True(door.Headless);
        Assert.Equal(new ModuleFolders("m/classic", "u/classic", "u/classic/cache"), door.Folders("classic"));
        door.Say("hello");
        Assert.Equal(["hello"], said);
        int ended = 0;
        door.Ending += () => ended++;
        door.End();
        door.End();
        Assert.Equal(1, ended);
    }

    [Fact]
    public void The_API_is_2_x_with_the_one_loop_and_a_module_built_for_1_x_is_refused()
    {
        Assert.Equal((2, 17), (PlatformApi.Version.Major, PlatformApi.Version.Minor));   // the loop an addition (1.1.0); the audio output (1.2.0); the neutral input (1.3.0); the window's rules and settings, the developer switch (1.4.0); the pushed frame (1.5.0); the API's own assembly and the door, the loop as ILoopModule (1.6.0); lasting names, places and their timers (1.7.0); the time policies (1.8.0); the strings (1.9.0); the sound (1.10.0); the saves (1.11.0); the screens (1.12.0); a lasting name released and the policy's own seconds (1.13.0); timers on a place's clock (1.14.0); the world's words (1.15.0); the story's model (1.16.0); the scenes (1.17.0); the movement slots' interfaces (1.18.0); the story as data (1.19.0); the dialogue (1.20.0); the inventories (1.21.0); an item placed by a game's own rules (1.22.0); the orders (1.23.0); the host's services (1.24.0); the 1.1 look's data (1.25.0); the look as a service (1.26.0); one loop for every module, its own loops retired (2.0.0); the network as a service (2.1.0); the rest of the host through the door (2.2.0); the platform's data the game reads (2.3.0); the platform's own services at the door (2.4.0); the rest of what the Classic game asks (2.5.0); a game's string tables taken away (2.6.0); the manifest begun and a save checked by a game that writes its own file (2.7.0); the level's space through the API (2.8.0); the modern look's data (2.9.0); the actions and the bindings (2.10.0); a game's own options on the Controls page (2.11.0); what the reimagined campaign's library read of the platform's own (2.12.0); the settled parts (2.13.0); the modern look's opening (2.14.0); the actions at the door (2.15.0); a game's part of the program's menus (2.16.0)
        Assert.Contains("another major: incompatible", PlatformApi.Refuses(new ModuleVersion(1, 26, 0)));
        Assert.Null(PlatformApi.Refuses(new ModuleVersion(2, 0, 0)));
    }

    // ---- the loader and the program: a game's world keeps the frame's time when a module asks for it ----

    /// <summary>A module of the tests' own whose game keeps the frame's time.</summary>
    public sealed class FramedModule : IModule
    {
        public ModuleInfo Info { get; } = new("framed", "1.0.0", "1");
        public ModuleStamp Stamp { get; } = new("framed", "-", "1", false, "");
        public void Configure(ModuleConfigContext context) { }
        public void Register(WorldBuilder world) => world.UseTime(new FrameTime()).System(Phase.Input, 0, "framed.frame", _ => { });
    }

    /// <summary>A module of the platform's world (as the reimagined one): fixed ticks.</summary>
    public sealed class WorldModule : IModule
    {
        public ModuleInfo Info { get; } = new("worldly", "1.0.0", "1");
        public ModuleStamp Stamp { get; } = new("worldly", "-", "1", false, "");
        public void Configure(ModuleConfigContext context) { }
        public void Register(WorldBuilder world) { }
    }

    static string AddCode(string root, string folder, string id, Type type)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, folder)).FullName;
        var dll = Path.GetFileName(typeof(ProgramLoopTests).Assembly.Location);
        File.WriteAllText(Path.Combine(dir, ModuleManifest.FileName),
            $$"""{ "id": "{{id}}", "name": "module {{id}}", "version": "1.0.0", "platform": "2.0.0", "kind": "rules", "dependencies": {}, "assembly": "bin/{{dll}}", "type": "{{type.FullName}}" }""");
        Directory.CreateDirectory(Path.Combine(dir, "bin"));
        File.Copy(typeof(ProgramLoopTests).Assembly.Location, Path.Combine(dir, "bin", dll));
        return dir;
    }

    static LoadedGame Load(string root, params string[] modules) => ModuleLoader.Load(new ModuleLoadOptions
    {
        ModuleFolders = [root],
        Game = new GameList("test", "a test game", modules),
    });

    [Fact]
    public void A_games_world_keeps_the_frames_time_when_a_module_of_it_asks()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-loops-").FullName;
        try
        {
            AddCode(root, "Framed", "framed", typeof(FramedModule));
            AddCode(root, "Worldly", "worldly", typeof(WorldModule));
            Assert.True(ProgramLoop.ByTheFrame(ProgramLoop.Build(Load(root, "framed"))));
            Assert.Equal(["Input/0/framed.frame"], WorldBuilder.RunOrder(ProgramLoop.Build(Load(root, "worldly", "framed"))));
            Assert.False(ProgramLoop.ByTheFrame(ProgramLoop.Build(Load(root, "worldly"))));   // the platform's world, as the reimagined campaign
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    [Fact]
    public void A_modules_native_library_is_looked_for_by_the_systems_names()
    {
        var names = ModuleDependencies.NativeNames("ikvm").ToList();
        Assert.Equal("ikvm", names[0]);
        if (OperatingSystem.IsWindows()) Assert.Contains("ikvm.dll", names);
        else if (OperatingSystem.IsMacOS()) Assert.Contains("libikvm.dylib", names);
        else Assert.Equal(["ikvm", "ikvm.so", "libikvm.so"], names);
        Assert.DoesNotContain(ModuleDependencies.NativeNames("libikvm.so"), n => n.StartsWith("liblib", StringComparison.Ordinal));
    }
}
