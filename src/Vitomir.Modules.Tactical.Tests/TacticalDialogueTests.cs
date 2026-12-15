// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// The tactical game's parley (its <c>Data/dialogue/parley.json</c>, the platform's own conversation file, had through the
/// platform's <see cref="Dialogue"/>): the skirmish begins it between the two tokens of its sighting; it plays on the world's clock;
/// its replies keep what was answered in the story's state, the bribe offered only once a token was caught resting; and a game saved
/// in the middle of it loads into another and plays on to the same digests.
/// </summary>
public sealed class TacticalDialogueTests
{
    static (World World, TacticalModule Module) Make()
    {
        var module = new TacticalModule();
        module.Configure(new ModuleConfigContext { Assets = TacticalModuleTests.Files });
        var builder = new WorldBuilder(3);
        module.Register(builder);
        return (builder.Build(), module);
    }

    /// <summary>Three sightings by the sixth round, the third between c and d: the skirmish, and with it the parley.</summary>
    static (EntityId C, EntityId D) Set(World world, Board board, bool resting)
    {
        var a = board.Put(1, 1, side: 0, initiative: 1);
        board.Put(1, 4, side: 1, initiative: 1);
        var c = board.Put(10, 1, side: 0, initiative: 1);
        var d = board.Put(10, 10, side: 1, initiative: 1);
        board.Put(14, 14, side: 0, initiative: 1);
        board.Put(14, 11, side: 1, initiative: 1);
        board.Give(d, Step.South, Step.South, Step.South, Step.South, Step.South, Step.South, Step.South, Step.South);
        if (resting) board.Rest(a, 2);
        var ids = world.Service<PersistentIds>();
        return (ids.Find(c), ids.Find(d));
    }

    static void Ticks(World world, int ticks)
    {
        for (int t = 0; t < ticks; t++) world.Step();
    }

    [Fact]
    public void The_skirmish_begins_the_parley_between_its_two_tokens_on_the_world_s_clock_and_its_replies_keep_what_was_answered()
    {
        var (world, module) = Make();
        Assert.NotNull(module.Parley);
        Assert.Equal("tactical:parley", module.Parley!.Name);
        var (c, d) = Set(world, module.Board!, resting: false);
        var story = module.Story!;
        var heard = new List<string>();
        story.On(Dialogue.StepReached, t => heard.Add($"{t.B}.{t.C} {t.D} by {(t.Subject == c ? "c" : t.Subject == d ? "d" : "none")}"));

        Ticks(world, 6 * TacticalModule.RoundTicks);
        Assert.True(story.Flag(TacticalModule.SkirmishBegun));
        var place = module.Board!.Place;
        var run = module.Dialogue!.In(place);
        Assert.NotNull(run);
        Assert.Equal((c, d), (run.Cast[TacticalModule.First], run.Cast[TacticalModule.Second]));

        Ticks(world, 7 * World.TicksPerSecond);                      // the lines (3 s, 3.2 s), the pause, the replies: then it waits
        Assert.True(run.Waiting);
        Assert.Equal(["tactical.parley.yield", "tactical.parley.fight"], run.Offered.Select(o => o.Step.Text));   // no bribe: nobody was caught resting
        Assert.Equal(["0.0 3000 by c", "0.1 300 by none", "0.2 3200 by d", "0.3 50 by none", "0.4 50 by none"], heard.Take(5));

        Assert.True(module.Dialogue.Pick(place, 1, TacticalModule.Ms(world)));   // never!
        Assert.True(story.Flag(TacticalModule.Defiant));
        Ticks(world, 2 * World.TicksPerSecond);
        Assert.False(run.Running);
        Assert.Null(module.Dialogue.In(place));
        Assert.Equal(1, run.ReturnCode);
    }

    [Fact]
    public void The_bribe_is_offered_once_a_token_was_caught_resting_and_yielding_goes_on_to_its_event()
    {
        var (world, module) = Make();
        Set(world, module.Board!, resting: true);
        Ticks(world, 6 * TacticalModule.RoundTicks + 7 * World.TicksPerSecond);
        var place = module.Board!.Place;
        var run = module.Dialogue!.In(place)!;
        Assert.Equal(["tactical.parley.yield", "tactical.parley.fight", "tactical.parley.bribe"], run.Offered.Select(o => o.Step.Text));
        Assert.True(module.Dialogue.Pick(place, 0, TacticalModule.Ms(world)));   // we yield
        Ticks(world, 6 * World.TicksPerSecond);
        Assert.True(module.Story!.Flag(TacticalModule.Yielded));
        Assert.False(module.Story.Has(TacticalModule.Defiant));
        Assert.False(run.Running);
    }

    /// <summary>A game with the platform's saves, as <see cref="TacticalModuleTests"/> makes one.</summary>
    static (World World, TacticalModule Module, SaveService Saves) Saved(ulong seed)
    {
        var module = new TacticalModule();
        var saves = new SaveService("tactical-test") { Modules = [new SaveModule("tactical", TacticalModule.Version, "")] };
        var services = new ServiceSet().Add<ISaves>(saves);
        module.Configure(new ModuleConfigContext { Assets = TacticalModuleTests.Files, Services = services });
        var builder = new WorldBuilder(seed) { Services = services };
        module.Register(builder);
        var world = builder.Build();
        var mine = saves.Sections.ToList();
        var fresh = new SaveService("tactical-test") { Modules = saves.Modules };
        fresh.Register(new WorldSection(world));
        foreach (var section in mine) fresh.Register(section);
        return (world, module, fresh);
    }

    [Fact]
    public void A_game_saved_in_the_middle_of_the_parley_loads_into_another_and_plays_on_to_the_same_digests()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-tactical-parley-").FullName;
        try
        {
            var (world, module, saves) = Saved(7);
            Set(world, module.Board!, resting: true);
            Ticks(world, 6 * TacticalModule.RoundTicks + 4 * World.TicksPerSecond);   // into the second line
            var run = module.Dialogue!.In(module.Board!.Place)!;
            Assert.Equal((0, 2), (run.Event, run.Step));
            var path = Path.Combine(root, "parley.vsave");
            saves.Write(path);
            ulong atSave = world.Digest();

            var going = PlayOn(world, module);
            var (world2, module2, saves2) = Saved(99);
            Assert.Empty(saves2.Read(path));
            Assert.Equal(atSave, world2.Digest());
            var loaded = PlayOn(world2, module2);
            Assert.Equal(going, loaded);
            foreach (var m in new[] { module, module2 }) Assert.Equal(1, m.Story!.Number(TacticalModule.Bribes));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    /// <summary>Until the replies are offered, the bribe picked, three seconds more; the digest after each tick.</summary>
    static List<ulong> PlayOn(World world, TacticalModule module)
    {
        var digests = new List<ulong>();
        var place = module.Board!.Place;
        for (int guard = 0; module.Dialogue!.In(place) is not { Waiting: true }; guard++)
        {
            Assert.True(guard < 10_000);
            world.Step();
            digests.Add(world.Digest());
        }
        Assert.True(module.Dialogue.Pick(place, 2, TacticalModule.Ms(world)));
        for (int t = 0; t < 3 * World.TicksPerSecond; t++) { world.Step(); digests.Add(world.Digest()); }
        return digests;
    }
}
