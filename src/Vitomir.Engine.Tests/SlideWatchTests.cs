// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The slide watch (a diagnostic of Vitomir's): a character that goes somewhere while its body is not walking is said once in the
/// log, with what its channels hold, and once more when it walks again; one that walks, or stands still, says nothing.
/// </summary>
public class SlideWatchTests
{
    [Fact]
    public void A_character_moving_in_its_stand_is_said_once_and_again_when_it_walks()
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_MON1", sky: false, scene: "MON1_8_2", player: "Christof");
        var christof = place.Player!.Thing;
        var anim = christof.Animation!;
        var lines = new List<string>();
        var watch = new SlideWatch(lines.Add);
        var who = new[] { (christof, "Anna", "the host's snapshots") };
        int now = 1000;

        anim.Play("stand", place.Motions!);
        watch.Look(now, who);                                        // the first look only takes note
        now += 500;
        watch.Look(now, who);                                        // standing still: nothing
        Assert.Empty(lines);

        // Moved 60 units in half a second, standing: said, once.
        christof.Position += new Vector3(60f, 0f, 0f);
        now += 500;
        watch.Look(now, who);
        var line = Assert.Single(lines);
        Assert.StartsWith("slide watch: Anna went 60 units in 0.5 s showing motion `stand`", line);
        Assert.Contains("walked here by the host's snapshots", line);
        christof.Position += new Vector3(60f, 0f, 0f);
        now += 500;
        watch.Look(now, who);
        Assert.Single(lines);

        // Walking, its frame moving: the end said.
        anim.Play("walk", place.Motions!);
        anim.Motion!.Player.Frame += 5f;
        christof.Position += new Vector3(60f, 0f, 0f);
        now += 500;
        watch.Look(now, who);
        Assert.Equal(2, lines.Count);
        Assert.StartsWith("slide watch: Anna walks or stands again after", lines[1]);

        // A character that stops inside the look (its stand begun in it) is not a slide, however far it went first.
        christof.Position += new Vector3(60f, 0f, 0f);
        anim.Play("stand", place.Motions!);
        now += 500;
        watch.Look(now, who);
        Assert.Equal(2, lines.Count);
        anim.Play("walk", place.Motions!);
        now += 500;
        watch.Look(now, who);                                        // standing still, the walk begun: nothing
        Assert.Equal(2, lines.Count);

        // A walk whose frame does not move is a frozen walk, said as one.
        christof.Position += new Vector3(60f, 0f, 0f);
        now += 500;
        watch.Look(now, who);
        Assert.Equal(3, lines.Count);
        Assert.Contains("motion `walk` frozen at frame", lines[2]);
        Assert.Equal(2, watch.Said);
    }

    [Fact]
    public void The_gait_families_are_the_walk_the_run_and_the_limp_with_their_stances()
    {
        Assert.True(SlideWatch.Gait(Player.ModeWalk));
        Assert.True(SlideWatch.Gait(Player.ModeWalk + 15));
        Assert.True(SlideWatch.Gait(Player.ModeRun + 1));
        Assert.True(SlideWatch.Gait(Player.ModeLimp));
        Assert.False(SlideWatch.Gait(Player.ModeStand));
        Assert.False(SlideWatch.Gait(Anim.ChatLips.TalkMode));
    }
}
