// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.World;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Modules;

namespace Vitomir.Modules.Classic.Tests;

/// <summary>
/// The Classic module's own pieces: its manifest and code agree and the loader takes it;
/// its world keeps the frame's time and its one system is 1.1's frame; and it has no frame of its own to run in a test's
/// process: every frame, headless too, is the controller's on the program's host (its runs, its folders and its digests are the
/// program's tests', ClassicHeadlessTests and ClassicFoldersTests).
/// </summary>
[Collection("classic")]
public sealed class ClassicModuleTests
{
    static string Folder => Path.Combine(ModuleLoader.ProgramModules, "Classic");

    [Fact]
    public void Its_manifest_and_its_code_agree_and_the_loader_takes_it()
    {
        var problems = new List<string>();
        var manifest = ModuleManifest.Read(Folder, problems);
        Assert.Empty(problems);
        Assert.NotNull(manifest);
        var module = new ClassicModule();
        Assert.Equal("classic", manifest!.Id);
        Assert.Equal(ModuleKind.Rules, manifest.Kind);
        Assert.Equal(manifest.Version.ToString(), module.Info.Version);
        Assert.Null(PlatformApi.Refuses(manifest.Platform));
        Assert.Equal("bin/Vitomir.Modules.Classic.dll", manifest.Assembly);
        Assert.Equal(typeof(ClassicModule).FullName, manifest.Type);

        var game = ModuleLoader.Load(new ModuleLoadOptions { ModuleFolders = [ModuleLoader.ProgramModules], Game = new GameList("classic", "test", ["classic"]) });
        var loaded = Assert.Single(game.Modules);
        Assert.Equal("classic", loaded.Manifest.Id);
        Assert.IsType<ClassicModule>(loaded.Code);
        Assert.True(ProgramLoop.ByTheFrame(ProgramLoop.Build(game)));                             // played a frame at a time
    }

    [Fact]
    public void Its_world_keeps_the_frames_time_and_1_1s_frame_is_its_one_system()
    {
        var module = new ClassicModule();
        module.Configure(new ModuleConfigContext { Assets = AssetRegistry.ForModule(Folder).For("classic") });
        var world = new WorldBuilder(1);
        var before = WorldBuilder.RunOrder(world.Peek);
        module.Register(world);
        var built = world.Build();
        Assert.Equal([.. before, "Input/0/classic.frame"], WorldBuilder.RunOrder(built));
        Assert.IsType<Vitomir.Platform.Core.FrameTime>(built.Time);
        Assert.Equal("classic", module.Stamp.ModuleId);
    }

    /// <summary>
    /// No frame of its own (the headless loop's copy retired): 1.1's frame plays only on the program's host (in a window, or
    /// headless on the host with no window), so stepped without the program's door and host it refuses in one line, naming where it
    /// is played.
    /// </summary>
    [Fact]
    public void Without_the_programs_host_it_refuses_saying_where_it_is_played()
    {
        var module = new ClassicModule();
        module.Configure(new ModuleConfigContext { Assets = AssetRegistry.ForModule(Folder).For("classic") });
        var builder = new WorldBuilder(1);
        module.Register(builder);
        var world = builder.Build();
        world.Time.Elapse(0.033);
        Assert.True(world.Time.TakeTick());
        var refused = Assert.ThrowsAny<Exception>(world.Step);
        Assert.Equal("ClassicStartException", refused.GetType().Name);
        Assert.Contains("played on the program's host (vitomir-platform --game classic;", refused.Message);
    }

    /// <summary>
    /// A headless run's line: the harness's seed unless one is given, no sound and no films, as the copy's was; a network game
    /// and a tape refused in one line each (a network game's windowless runs and a tape are a window's run's).
    /// </summary>
    [Fact]
    public void A_headless_runs_line_is_the_harnesss_and_refuses_a_network_game_and_a_tape()
    {
        Assert.Equal(["--level", "P1_OLDT", "--seed", "1", "--mute", "--no-video"], ClassicFrames.Headless(["--level", "P1_OLDT"]));
        Assert.Equal(["--seed", "7", "--mute", "--no-video"], ClassicFrames.Headless(["--seed", "7", "--mute"]));
        foreach (var network in ClassicFrames.NetworkSwitches)
            Assert.Contains("a network game is not played headless", Assert.ThrowsAny<Exception>(() => ClassicFrames.Headless([network, "x"])).Message);
        foreach (var tape in ClassicFrames.TapeSwitches)
            Assert.Contains("a tape works on a run that shows its picture", Assert.ThrowsAny<Exception>(() => ClassicFrames.Headless([tape, "x.tape"])).Message);
    }
}

[CollectionDefinition("classic", DisableParallelization = true)]
public sealed class ClassicCollection;
