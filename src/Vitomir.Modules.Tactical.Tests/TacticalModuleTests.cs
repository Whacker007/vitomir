// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;
using Vitomir.Platform.Audio;
using Vitomir.Platform.Core;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using Vitomir.Formats.Saves;
using Vitomir.Platform.Saves;
using Vitomir.Platform.Text;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// The tactical module as a module: its folder as laid out beside the tests (as a program lays a module out), its manifest
/// agreeing with its code and the platform's API, its assembly referencing the API and nothing else of Vitomir's, and what it puts
/// into a world.
/// </summary>
public sealed class TacticalModuleTests
{
    static string Folder => Path.Combine(AppContext.BaseDirectory, "Modules", "Tactical");

    /// <summary>The module's own files, as laid out beside the tests and checked as the loader checks them.</summary>
    internal static IModuleAssets Files => AssetRegistry.ForModule(Folder).For("tactical");

    [Fact]
    public void Its_folder_holds_its_manifest_and_assembly_and_the_manifest_agrees_with_the_code()
    {
        Assert.True(File.Exists(Path.Combine(Folder, "bin", "Vitomir.Modules.Tactical.dll")), "the module's assembly is not laid out in its bin folder");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "module.json")));
        var root = manifest.RootElement;
        var module = new TacticalModule();
        Assert.Equal(module.Info.Id, root.GetProperty("id").GetString());
        Assert.Equal(TacticalModule.Version, root.GetProperty("version").GetString());
        Assert.Equal(PlatformApi.Version, ModuleVersion.Parse(root.GetProperty("platform").GetString()!));
        Assert.Equal(typeof(TacticalModule).FullName, root.GetProperty("type").GetString());
        Assert.Equal("bin/Vitomir.Modules.Tactical.dll", root.GetProperty("assembly").GetString());
        Assert.Null(PlatformApi.Refuses(ModuleVersion.Parse(root.GetProperty("platform").GetString()!)));
    }

    [Fact]
    public void Its_assembly_references_the_platform_s_API_and_nothing_else_of_ours()
    {
        var refs = typeof(TacticalModule).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToList();
        Assert.Contains("Vitomir.Platform.Api", refs);
        Assert.All(refs, r => Assert.True(r == "Vitomir.Platform.Api" || r.StartsWith("System", StringComparison.Ordinal) || r is "netstandard",
            $"the tactical module references {r}"));
    }

    [Fact]
    public void It_registers_its_time_in_rounds_its_names_its_place_and_timers_and_its_board_in_the_resolve_phase()
    {
        var module = new TacticalModule();
        module.Configure(new ModuleConfigContext { Assets = Files, Profile = "skirmish" });
        Assert.Equal("skirmish", module.Stamp.ProfileId);
        var builder = new WorldBuilder(1);
        module.Register(builder);
        var world = builder.Build();
        var time = Assert.IsType<RoundsTime>(world.Time);
        Assert.Same(module.Time, time);
        Assert.Equal(TacticalModule.RoundTicks, time.RoundTicks);
        Assert.Same(module.Board, world.Service<Board>());
        Assert.NotNull(world.Service<PersistentIds>());
        Assert.NotNull(world.Service<Timers>());
        Assert.Equal(Board.Space, world.Service<PlaceScopes>().NameOf(module.Board!.Place));
        Assert.Same(module.Dialogue, world.Service<Dialogue>());
        Assert.Equal(["Input/-2147483648/platform.orders", "Resolve/0/tactical.board", "Resolve/1/tactical.dialogue", "Post/0/tactical.sounds", "Post/1/tactical.screen"], WorldBuilder.RunOrder(world));
    }

    [Fact]
    public void Loaded_as_a_program_loads_it_its_words_come_from_its_own_table_through_the_services_door()
    {
        var said = new List<string>();
        var game = ModuleLoader.Load(new ModuleLoadOptions
        {
            ModuleFolders = [Path.Combine(AppContext.BaseDirectory, "Modules")],
            Game = new GameList("tactical-test", "the tactical test game", ["tactical"]),
            Say = said.Add,
        });
        var module = Assert.IsType<TacticalModule>(Assert.Single(game.Code));
        var strings = Assert.IsType<IStrings>(module.Strings, exactMatch: false);
        Assert.Same(game.Services.Get<IStrings>(), strings);
        Assert.Equal("en", strings.Language);
        Assert.Contains(strings.Tables, t => t.Name == "tactical:en/tactical.json" && t.Owner == "tactical" && t.Language == "en");

        var sighting = new Sighting(4, new PersistentId(1, 2), new PersistentId(1, 5));
        Assert.Equal("In round 4, token 2 and token 5 catch sight of each other.", module.Describe(sighting));
        Assert.Equal("tactical.no_such_text", strings["tactical.no_such_text"]);   // a text missing looks missing

        // The world the program builds is given the same services.
        var builder = new WorldBuilder(1) { Services = game.Services };
        game.Register(builder);
        Assert.Same(strings, builder.Services.Get<IStrings>());
    }

    [Fact]
    public void Without_the_platform_s_strings_a_text_is_its_id_with_its_values_filled()
    {
        var module = new TacticalModule();
        module.Configure(new ModuleConfigContext { Assets = null! });
        Assert.Null(module.Strings);
        Assert.Equal("tactical.token", module.Name(new PersistentId(1, 3)));
    }

    [Fact]
    public void A_new_sighting_chimes_through_the_platform_s_sound_and_the_game_is_the_same_with_or_without_it()
    {
        static (List<ulong> Digests, AudioMixer? Mixer, int Chimes) Play(bool sound)
        {
            var module = new TacticalModule();
            var mixer = sound ? new AudioMixer() : null;
            var services = new ServiceSet();
            if (mixer is not null) services.Add<IAudio>(mixer);
            module.Configure(new ModuleConfigContext { Assets = Files, Services = services });
            var builder = new WorldBuilder(7);
            module.Register(builder);
            var world = builder.Build();
            var board = module.Board!;
            var a = board.Put(5, 5, side: 0, initiative: 1);
            board.Put(5, 10, side: 1, initiative: 0);
            board.Give(a, Step.North, Step.North, Step.North);
            var digests = new List<ulong>();
            int chimes = 0;
            if (mixer is not null) mixer.Ended += _ => chimes++;
            for (int t = 0; t < 4 * TacticalModule.RoundTicks; t++)
            {
                world.Step();
                if ((t + 1) % TacticalModule.RoundTicks == 0) digests.Add(world.Digest());
            }
            if (mixer is not null)
            {
                Assert.Equal(1, mixer.Voices);   // the one sighting's chime, playing
                mixer.Render(new short[24_000 * 2], 24_000);
            }
            return (digests, mixer, chimes);
        }
        var heard = Play(sound: true);
        var silent = Play(sound: false);
        Assert.Equal(1, heard.Chimes);                    // it played to its end
        Assert.Equal(0, heard.Mixer!.Voices);
        Assert.Equal(silent.Digests, heard.Digests);      // the sound changes nothing of the game
    }

    [Fact]
    public void Loaded_with_the_platform_s_screens_its_board_screen_is_open_shows_the_game_and_its_button_is_heard()
    {
        static (List<ulong> Digests, TacticalModule Module, ScreenService? Screens, List<string> Said) Play(bool screens)
        {
            var said = new List<string>();
            var game = ModuleLoader.Load(new ModuleLoadOptions
            {
                ModuleFolders = [Path.Combine(AppContext.BaseDirectory, "Modules")],
                Game = new GameList("tactical-test", "the tactical test game", ["tactical"]),
                Say = said.Add,
                MoreServices = screens ? ScreenService.Offer(said.Add) : null,
            });
            var module = Assert.IsType<TacticalModule>(Assert.Single(game.Code));
            var builder = new WorldBuilder(7) { Services = game.Services };
            game.Register(builder);
            var world = builder.Build();
            var board = module.Board!;
            var a = board.Put(5, 5, side: 0, initiative: 1);
            board.Put(5, 10, side: 1, initiative: 0);
            board.Give(a, Step.North, Step.North, Step.North);
            var digests = new List<ulong>();
            for (int t = 0; t < 4 * TacticalModule.RoundTicks; t++)
            {
                world.Step();
                if ((t + 1) % TacticalModule.RoundTicks == 0) digests.Add(world.Digest());
            }
            return (digests, module, game.Services.Find<IScreens>() as ScreenService, said);
        }

        var shown = Play(screens: true);
        var screens = shown.Screens!;
        var screen = Assert.IsType<IScreen>(shown.Module.BoardScreen, exactMatch: false);
        Assert.Equal(AssetId.Of("tactical", "screens/board"), screen.Id);
        Assert.Same(screen, Assert.Single(screens.Opened));
        Assert.False(screens.Modal);
        Assert.False(screens.Pauses);
        Assert.Empty(screens.Problems);
        Assert.Equal("4", screen.Data.Text("round"));
        // Every text drawn, run together without spaces (a name's capital is a run of its own, a wrapped line another).
        var seen = string.Concat(Assert.Single(screens.Draw(new UiMetrics(2560, 1440))).Texts()).Replace(" ", "", StringComparison.Ordinal);
        foreach (var words in new[] { "The board", "Round 4", "In round 2, token 1 and token 2 catch sight of each other.", "Rest" })
            Assert.Contains(words.Replace(" ", "", StringComparison.Ordinal), seen);

        // Its button, pressed as the program would give it the pointer, is heard once the program dispatches.
        var top = Assert.IsType<Screen>(screens.Input);
        var r = top.Find("rest")!.Rect;
        top.PointerMove(r.X + r.Width / 2f, r.Y + r.Height / 2f);
        top.PointerDown();
        top.PointerUp();
        screens.Dispatch();
        Assert.Equal([new ScreenAction(screen.Id, "rest", "")], shown.Module.Asked);

        // Without the screens there is no board screen, and the game is the same with or without one.
        var plain = Play(screens: false);
        Assert.Null(plain.Module.Screens);
        Assert.Null(plain.Module.BoardScreen);
        Assert.Equal(plain.Digests, shown.Digests);
    }

    /// <summary>A game of the module with the platform's saves: the world's section first, then the module's own.</summary>
    internal static (World World, TacticalModule Module, SaveService Saves) Saved(ulong seed = 7)
    {
        var module = new TacticalModule();
        var saves = new SaveService("tactical-test") { Modules = [new SaveModule("tactical", TacticalModule.Version, "")] };
        var services = new ServiceSet().Add<ISaves>(saves);
        module.Configure(new ModuleConfigContext { Assets = Files, Services = services });
        var builder = new WorldBuilder(seed) { Services = services };
        module.Register(builder);
        var world = builder.Build();
        var mine = saves.Sections.ToList();
        // The world's section goes first, as the program puts it.
        var fresh = new SaveService("tactical-test") { Modules = saves.Modules };
        fresh.Register(new WorldSection(world));
        foreach (var section in mine) fresh.Register(section);
        return (world, module, fresh);
    }

    static void Play(World world, RoundsTime time, int frames, Action? atEachTick = null)
    {
        for (int f = 0; f < frames; f++)
        {
            time.Elapse(1.0 / 60);
            while (time.TakeTick()) { world.Step(); atEachTick?.Invoke(); }
        }
    }

    [Fact]
    public void A_game_saved_mid_round_with_a_rest_waiting_loads_into_another_and_plays_on_through_its_stops_to_the_same_digests()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-tactical-save-").FullName;
        try
        {
            var (world, module, saves) = Saved();
            var board = module.Board!;
            board.PauseOnSighting = true;
            var a = board.Put(5, 2, side: 0, initiative: 3);
            var b = board.Put(6, 12, side: 1, initiative: 2);
            var c = board.Put(2, 2, side: 0, initiative: 1);
            board.Give(a, Step.North, Step.North, Step.North, Step.North, Step.North, Step.North);
            board.Give(b, Step.South, Step.Wait, Step.South, Step.West);
            board.Give(c, Step.East, Step.North, Step.North);
            board.Rest(c, 3);
            world.Random.For("tactical.test").NextULong();                   // a stream drawn from, to be kept
            Play(world, module.Time!, 70);                                    // 140 ticks: two rounds and a part of the third
            Assert.Equal(2, board.Rounds);
            Assert.NotEqual(0, module.Time!.TickInRound);                     // mid-round
            var path = Path.Combine(root, "mid.vsave");
            saves.Write(path);
            ulong atSave = world.Digest();
            var clockAtSave = (module.Time.Round, module.Time.TickInRound, module.Time.Between);
            long drawsAtSave = world.Random.For("tactical.test").Draws;

            // The game goes on, the clock stopping at its sighting and started again.
            var going = Continue(world, module);

            // A second game, built the same way, loads the save and goes on the same.
            var (world2, module2, saves2) = Saved(seed: 99);                 // another seed: the save's streams must win
            Assert.NotEqual(atSave, world2.Digest());
            Assert.Empty(saves2.Read(path));
            Assert.Equal(atSave, world2.Digest());
            Assert.Equal(clockAtSave, (module2.Time!.Round, module2.Time.TickInRound, module2.Time.Between));   // the clock as it stood
            Assert.Equal(drawsAtSave, world2.Random.For("tactical.test").Draws);                                // the streams as they stood
            Assert.Equal(board.Sightings.Take(module2.Board!.Sightings.Count), module2.Board.Sightings);
            var loaded = Continue(world2, module2);
            Assert.Equal(going, loaded);
            Assert.NotEmpty(module2.Board!.Sightings);
            // The story heard each sighting there and then: its count and the round of the first, in both games alike.
            foreach (var m in new[] { module, module2 })
            {
                Assert.Equal(m.Board!.Sightings.Count, (int)m.Story!.Number(TacticalModule.Sightings));
                Assert.Equal(m.Board.Sightings[0].Round, (long)m.Story.Number(TacticalModule.FirstSighting));
            }
            Assert.Contains("\"tactical:board\"", SaveContainer.ReadPart(path, SaveService.ManifestPart)!);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    /// <summary>Six more rounds from wherever the game is, restarting the clock whenever a sighting stops it; the digest after each tick.</summary>
    static List<ulong> Continue(World world, TacticalModule module)
    {
        var digests = new List<ulong>();
        var time = module.Time!;
        long until = module.Board!.Rounds + 6;
        for (int guard = 0; module.Board.Rounds < until; guard++)
        {
            Assert.True(guard < 10_000);
            if (time.Paused) time.Resume();
            Play(world, time, 1, () => digests.Add(world.Digest()));
        }
        return digests;
    }

    [Fact]
    public void A_world_with_a_digested_service_that_keeps_no_section_is_not_saved()
    {
        var builder = new WorldBuilder(1);
        builder.Service(new Unsaved());
        var world = builder.Build();
        var e = Assert.Throws<InvalidOperationException>(() => new WorldSection(world).Save());
        Assert.Contains(typeof(Unsaved).FullName!, e.Message);
    }

    sealed class Unsaved : IDigestedService
    {
        public void Digest(ref Fnv1a64 hash) => hash.Add(1);
    }

    /// <summary>
    /// The preview parts of the platform's API that the module uses are named, read from its assembly without running it: those
    /// only one game uses so far (its rounds, its orders, its sound), never the settled ones two games use (the world, the strings,
    /// the screens, the saves) [Q290].
    /// </summary>
    [Fact]
    public void The_preview_parts_of_the_API_it_uses_are_named_and_the_settled_ones_are_not()
    {
        var manifest = ModuleManifest.Read(Folder, [])!;
        var preview = PreviewUse.Of(manifest);
        Assert.Contains("Vitomir.Platform.Core.RoundsTime", preview);
        Assert.Contains("Vitomir.Platform.Core.Orders", preview);
        Assert.Contains("Vitomir.Platform.Audio.IAudio", preview);
        foreach (var settled in new[] { "Vitomir.Platform.Core.World", "Vitomir.Platform.Text.IStrings", "Vitomir.Platform.Interface.IScreens",
                                        "Vitomir.Platform.Saves.ISaves", "Vitomir.Platform.Modules.IModule", "Vitomir.Platform.Interface.IScreenData" })
            Assert.DoesNotContain(settled, preview);
        Assert.Equal(preview.Order(StringComparer.Ordinal), preview);
        Assert.Equal(preview.Distinct(), preview);
        Assert.Empty(PreviewUse.InAssembly(Path.Combine(Folder, "module.json")));   // no assembly at all: nothing, no throw
    }
}
