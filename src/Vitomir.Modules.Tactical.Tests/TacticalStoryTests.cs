// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// The tactical game's story as data (its <c>Data/story/rules.json</c>, the platform's <see cref="StoryRules"/>): the rules
/// count the sightings, keep the first one's round, count the tokens caught resting through the module's hook and begin the
/// skirmish at the third sighting with a trigger of their own; the module's effect hook rests a token from a rule; a wrong rules
/// file refuses the module, naming the file and the rule; a module given no files has no rules.
/// </summary>
public sealed class TacticalStoryTests
{
    static (World World, TacticalModule Module) Make(IModuleAssets? files)
    {
        var module = new TacticalModule();
        module.Configure(new ModuleConfigContext { Assets = files! });
        var builder = new WorldBuilder(3);
        module.Register(builder);
        return (builder.Build(), module);
    }

    static void Rounds(World world, int rounds)
    {
        for (int t = 0; t < rounds * TacticalModule.RoundTicks; t++) world.Step();
    }

    [Fact]
    public void Its_rules_count_the_sightings_keep_the_first_round_count_the_resting_caught_and_begin_the_skirmish_at_the_third()
    {
        var (world, module) = Make(TacticalModuleTests.Files);
        Assert.NotNull(module.Rules);
        Assert.Equal([Board.Sighted, TacticalModule.Skirmish], module.Rules!.Kinds);
        Assert.Equal(["tactical:parley", "tactical:resting"], module.Rules.Hooks);
        var board = module.Board!;
        var a = board.Put(1, 1, side: 0, initiative: 1);
        board.Put(1, 4, side: 1, initiative: 1);                    // three cells from a: seen at the first round
        board.Put(10, 1, side: 0, initiative: 1);
        var d = board.Put(10, 10, side: 1, initiative: 1);          // walks south: three cells from the third token at the sixth round
        board.Put(14, 14, side: 0, initiative: 1);
        board.Put(14, 11, side: 1, initiative: 1);                  // seen at the first round
        board.Give(d, Step.South, Step.South, Step.South, Step.South, Step.South, Step.South, Step.South, Step.South);
        board.Rest(a, 2);                                           // resting when it is seen
        var story = module.Story!;

        Rounds(world, 1);
        Assert.Equal(2, story.Number(TacticalModule.Sightings));
        Assert.Equal(1, story.Number(TacticalModule.FirstSighting));
        Assert.Equal(1, story.Number(TacticalModule.Surprises));
        Assert.False(story.Has(TacticalModule.SkirmishBegun));

        Rounds(world, 6);
        Assert.Equal(3, board.Sightings.Count);
        Assert.Equal(3, story.Number(TacticalModule.Sightings));
        Assert.Equal(1, story.Number(TacticalModule.FirstSighting));
        Assert.Equal(1, story.Number(TacticalModule.Surprises));
        Assert.True(story.Flag(TacticalModule.SkirmishBegun));
        Assert.Equal(6, story.Number(TacticalModule.SkirmishRound));
        Assert.Equal(6, board.Sightings[2].Round);
    }

    [Fact]
    public void Its_effect_hook_rests_a_token_from_a_rule_and_its_hooks_name_the_trigger_s_subject_or_other()
    {
        var (world, module) = Make(TacticalModuleTests.Files);
        var board = module.Board!;
        StoryRules.Parse("""
            { "rules": [ { "on": "tactical:sighted", "do": [ { "hook": "tactical:rest", "args": { "who": "other", "rounds": 2 } } ] } ] }
            """, "tactical", "test:rest").Attach(module.Story!, module.Hooks);
        var a = board.Put(1, 1, side: 0, initiative: 1);
        var b = board.Put(1, 4, side: 1, initiative: 1);
        board.Give(b, Step.South, Step.South, Step.South);
        board.Put(9, 9, side: 0, initiative: 1);                     // far from both
        Rounds(world, 1);                                            // b stepped south, then was seen: rested by the rule
        Assert.Single(board.Sightings);
        Assert.False(board.Of(a).Resting);
        Assert.True(board.Of(b).Resting);
        var at = board.Of(b).Y;
        Rounds(world, 1);
        Assert.Equal(at, board.Of(b).Y);                             // it takes no step while it rests
        Assert.True(module.Hooks!.HasCondition("tactical:resting") && module.Hooks.HasEffect("tactical:rest"));
    }

    [Fact]
    public void A_wrong_rules_file_refuses_the_module_naming_the_file_and_the_rule_and_with_no_files_it_has_no_rules()
    {
        string root = Path.Combine(Path.GetTempPath(), "vitomir-tactical-rules-" + Guid.NewGuid().ToString("N"));
        try
        {
            Copy(Path.Combine(AppContext.BaseDirectory, "Modules", "Tactical"), root);
            File.WriteAllText(Path.Combine(root, "Data", "story", "rules.json"),
                """{ "rules": [ { "on": "tactical:sighted", "do": [ { "add": "reimagined:sightings" } ] } ] }""");
            var files = AssetRegistry.ForModule(root).For("tactical");
            var e = Assert.Throws<ModuleRefusedException>(() => new TacticalModule().Configure(new ModuleConfigContext { Assets = files }));
            Assert.Equal("tactical", e.ModuleId);
            Assert.StartsWith("tactical:story/rules: rule 1 (tactical:sighted): \"add\" \"reimagined:sightings\" is another module's", Assert.Single(e.Reasons));
            File.Delete(Path.Combine(root, "Data", "story", "rules.json"));
            var gone = Assert.Throws<ModuleRefusedException>(() => new TacticalModule().Configure(
                new ModuleConfigContext { Assets = AssetRegistry.ForModule(root).For("tactical") }));
            Assert.Equal("its story rules (tactical:story/rules) are missing", Assert.Single(gone.Reasons));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }

        // Given no files (as some of its tests make it), its story hears the sightings and keeps nothing.
        var (world, module) = Make(null);
        Assert.Null(module.Rules);
        module.Board!.Put(1, 1, side: 0, initiative: 1);
        module.Board.Put(1, 2, side: 1, initiative: 1);
        Rounds(world, 1);
        Assert.Single(module.Board.Sightings);
        Assert.Empty(module.Story!.Names);
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
