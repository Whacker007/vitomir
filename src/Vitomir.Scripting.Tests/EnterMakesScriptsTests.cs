// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// **Entering a place makes the scripts its characters' effects and disciplines are missing, and starts them**, and a
/// script that changes the place as it starts — a thing spawned, an effect put on or taken off — does not stop the
/// entering. 1.2.0's network test: Age of Redemption's effect script put another effect on the character it started on
/// while the entering walked that character's effects, and the host's game ended (*Collection was modified*) at the exit
/// to Temesvar Exploration.
/// </summary>
[Collection("scripts")]
public class EnterMakesScriptsTests(Scripts s)
{
    [Fact]
    public void A_script_that_spawns_or_adds_an_effect_as_it_starts_does_not_stop_the_entering()
    {
        s.Ready();
        using var files = new GameFiles(GameFiles.Locate()!);
        var set = ChronicleSet.Load(files);
        var place = Location.Load(files, "P1_MON1", sky: false, scene: "MON1_8_2", player: "Christof");
        var christof = place.Player!.Thing;
        place.Awaken(new Vitomir.Engine.Ai.AiClasses(files), 1, new EffectDefinitions(files));    // the effect table
        // Before the place has scripts: an elemental whose summoning effect spawns a thing as it starts, and Christof
        // with two effects of his own, so the walk of his list is under way when anything is added to it.
        var elemental = place.Place("elemental", christof.Position + new Vector3(80f, 0f, 0f), christof.Orientation, christof.Sector)!;
        Assert.NotNull(EffectRuntime.Apply(elemental, "ef_disc_summonelemental", 1, durationMs: 60000, creator: christof));
        Assert.NotNull(EffectRuntime.Apply(christof, "ef_disc_potence", 1, durationMs: 60000));
        Assert.NotNull(EffectRuntime.Apply(christof, "ef_disc_celerity1", 1, durationMs: 60000));
        int things = place.Things.Count;
        var scenes = new CodexScenes(s.Runtime!) { Chronicles = set };
        int added = 0;
        scenes.EffectStartedHook = (thing, _) =>
        {
            if (ReferenceEquals(thing, christof) && added++ == 0)
                EffectRuntime.Apply(christof, "ef_disc_fortitude", 1, durationMs: 60000);   // as AoR's start did
        };

        scenes.Enter(place);

        Assert.True(place.Things.Count > things, "the summoning's start spawned nothing");
        Assert.Contains(christof.Effects.All, e => e.Definition.Name == "ef_disc_fortitude");
        Assert.All(christof.Effects.All.Where(e => !e.Spent && e.Definition.Script.Length > 0), e => Assert.NotNull(e.Script));
    }
}
