// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Audio;
using Vitomir.Engine.Net;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **The Storyteller's noises** (issue 8): Possess says `ui.nag`'s `STPOSSESS` and Create its `STCREATEOBJ`, as 1.1's
/// do; and the head, a mindless walker steered from the seat, says nothing as it goes (its motion set has no walk tags)
/// and one scuff as it stops (its foley, `enemyHopper.nag`, has scuffs and no `stopmove`) — it said nothing at all before.
/// </summary>
public class StoryNoiseTests
{
    static bool Heard(GameAudio audio, string sound) =>
        audio.Mixer.Channels.Any(c => c?.Sound?.Name is { } n && n.Contains(sound, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Possess_and_Create_make_their_noises_and_the_head_scuffs_once_as_it_stops()
    {
        using var files = Install.Open();
        Assert.SkipUnless(File.Exists(Path.Combine(files.Root, "Sounds.nob")), "Sounds.nob is not in this install");
        using var host = StoryCarryTests.Open(files);
        var inn = host.Inn;
        var audio = new GameAudio(files);
        inn.Audio = audio;
        audio.Enter(inn);
        var mine = inn.Player!.Thing;
        var powers = new StoryPowers(host.Server, inn, null);
        host.Server.Storyteller = true;
        try
        {
            var drunk = inn.Things.First(t => t.Template.Equals("civ07drunk", StringComparison.OrdinalIgnoreCase));
            Assert.NotEqual("", powers.Possess(drunk));
            Assert.True(Heard(audio, "ui_possess"));
            powers.Possess(null);
            powers.Create("Rat");
            Assert.True(Heard(audio, "ui_createObject"));

            var spot = StoryCarryTests.FloorNear(inn, mine.Position, 150f);
            Assert.StartsWith("the ghost put at", powers.Ground(inn, new Hit(spot, (int)inn.At(spot, mine.Sector), 0, -1, true, 0f),
                                                                InputModifier.None, move: false, mine));
            var ghost = powers.Ghost!;
            Assert.Null(ghost.Mind);
            var sim = new Simulation(inn);
            sim.Step(1f / 30f);
            audio.Mixer.StopAll();
            var walkTo = StoryCarryTests.FloorNear(inn, spot, 120f);
            Assert.True(inn.SteeredWalker!.WalkTo(walkTo, inn.Walk!.Find(walkTo, 256f)));
            bool walked = false, scuffedOnTheWay = false;
            for (int i = 0; i < 300 && inn.SteeredWalker.Walking; i++)
            {
                sim.Step(1f / 30f);
                walked |= ghost.Walking;
                scuffedOnTheWay |= inn.SteeredWalker.Walking && Heard(audio, "_scuff");
            }
            Assert.False(inn.SteeredWalker.Walking, "the head never got there");
            sim.Step(1f / 30f);
            Assert.True(walked, "the head's footfalls never saw it walk");
            Assert.False(scuffedOnTheWay);
            Assert.True(Heard(audio, "_scuff"), "the head said nothing as it stopped");
            Assert.False(Heard(audio, "footstep_hopper"));
        }
        finally { host.Server.Storyteller = false; }
    }
}
