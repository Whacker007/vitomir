// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Core;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Tests;

/// <summary>
/// <b>The parts of a level that move, as the world keeps them</b> (Vitomir's own; a request of the levels'): each starts in its start,
/// is worked to a state (and its linked mover with it) and played there by its clip, turned back the way it came when worked again on
/// the way, held while the game says a body is in the way, sent back by itself when it closes so, takes a still's switches, is in
/// the world's digest, and is saved and restored by name, a move under way included.
/// </summary>
public class LevelMoversTests
{
    /// <summary>A door's leaf turning a quarter about Z over a second (31 poses), from shut, where the level places it, to open.</summary>
    static SpaceMoverPart Leaf(int mover)
    {
        var poses = new List<float>();
        for (int i = 0; i <= 30; i++)
        {
            var m = Matrix4x4.CreateRotationZ(i / 30f * MathF.PI / 2);
            poses.AddRange([m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, m.M41, m.M42, m.M43]);
        }
        return new SpaceMoverPart(mover, $"leaf{mover}", [[.. poses]], []);
    }

    static SpaceMover Door(string name, int part, string? linked = null, float? closesAfter = null) =>
        new(name, "turn", ["shut", "open"], "shut", "shut", "shut")
        {
            Clips = [new SpaceMoverClip("open", "shut", "open", 1f)], Parts = [part], Linked = linked, ClosesAfter = closesAfter,
        };

    static LevelMovers Make(float? closesAfter = null) =>
        new([Door("gate_n", 0, linked: "gate_s"), Door("gate_s", 1), Door("hatch", 2, closesAfter: closesAfter)], [Leaf(0), Leaf(1), Leaf(2)]);

    static float Turned(LevelMovers m, int part) => MathF.Atan2(Vector3.Transform(Vector3.UnitX, m.PoseOf(part)).Y, Vector3.Transform(Vector3.UnitX, m.PoseOf(part)).X) * 180f / MathF.PI;

    [Fact]
    public void A_mover_worked_open_plays_its_clip_and_rests_there_and_its_linked_mover_goes_with_it()
    {
        var m = Make();
        m.Start(night: false);
        Assert.Equal(["shut", "shut", "shut"], Enumerable.Range(0, 3).Select(m.StateName));
        Assert.All(m.Poses, p => Assert.Equal(Matrix4x4.Identity, p));
        Assert.True(m.Work(0, "open", tick: 10));
        Assert.True(m.Moving(0));
        Assert.True(m.Moving(1));                                                          // linked: the other leaf goes too
        Assert.False(m.Moving(2));
        m.Step(0.5f, 40);
        Assert.Equal(45f, Turned(m, 0), 1);
        Assert.Equal(45f, Turned(m, 1), 1);
        Assert.Equal(0.5f, m.Progress(0), 3);
        m.Step(0.6f, 76);
        Assert.False(m.Moving(0));
        Assert.Equal("open", m.StateName(0));
        Assert.Equal(90f, Turned(m, 0), 1);
        Assert.Equal(76, m.Since(0));
        Assert.True(m.Work(0, "open", 80));                                                // already there: nothing
        Assert.False(m.Moving(0));
        Assert.False(m.Work(0, "ajar", 80));                                               // no such state: nothing
    }

    [Fact]
    public void A_mover_with_one_clip_is_played_backward_and_worked_again_on_the_way_turns_back_from_where_it_is()
    {
        var m = Make();
        m.Start(night: false);
        m.Set(2, "open", 0);
        Assert.Equal(90f, Turned(m, 2), 1);
        Assert.True(m.Use(2, 1));                                                          // to the other state: shut, the clip backward
        m.Step(0.25f, 9);
        Assert.Equal(67.5f, Turned(m, 2), 1);
        Assert.True(m.Use(2, 10));                                                         // turned back on the way
        Assert.Equal("open", m.StateName(2));
        m.Step(0.05f, 11);
        Assert.InRange(Turned(m, 2), 67.5f, 72f);                                          // from where it was, not from the start
        m.Step(1f, 50);
        Assert.Equal(90f, Turned(m, 2), 1);
        Assert.False(m.Moving(2));
    }

    [Fact]
    public void A_body_in_the_way_holds_a_move_and_one_that_closes_by_itself_goes_back_to_its_start()
    {
        var m = Make(closesAfter: 3f);
        m.Start(night: false);
        bool blocked = true;
        m.MayMove = (mover, seconds) => !(blocked && mover == 2 && seconds > 0.3f);
        m.Work(2, "open", 0);
        for (int i = 0; i < 30; i++) m.Step(1f / 30f, i);
        Assert.True(m.Moving(2));
        Assert.InRange(Turned(m, 2), 26f, 28f);                                            // held just short of where the body is
        blocked = false;
        for (int i = 0; i < 30; i++) m.Step(1f / 30f, 30 + i);
        Assert.Equal("open", m.StateName(2));
        Assert.False(m.Moving(2));
        m.Step(2.5f, 100);                                                                 // open some 2.8 seconds now
        Assert.Equal("open", m.StateName(2));
        m.Step(0.3f, 106);                                                                 // three seconds open: back it goes
        Assert.True(m.Moving(2));
        Assert.Equal("shut", m.StateName(2));
        m.Step(1.1f, 140);
        Assert.Equal(0f, Turned(m, 2), 1);
    }

    [Fact]
    public void A_stills_switches_put_movers_in_their_states_at_once_and_say_what_they_cant()
    {
        var m = Make();
        m.Start(night: true);
        var problems = new List<string>();
        m.Ask(null, ["hatch=open", "gate_n=ajar", "nothing=open", "gate_s"], 0, problems);
        Assert.Equal("open", m.StateName(2));
        Assert.False(m.Moving(2));
        Assert.Equal(90f, Turned(m, 2), 1);
        Assert.Equal(3, problems.Count);
        problems.Clear();
        m.Ask("open", [], 0, problems);
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal("open", m.StateName(i)));
        m.Ask("rest", [], 0, problems);
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal("shut", m.StateName(i)));
        Assert.Empty(problems);
        m.Ask("ajar", [], 0, problems);
        Assert.Single(problems);
    }

    [Fact]
    public void The_movers_are_in_the_digest_and_saved_by_name_a_move_under_way_included()
    {
        var m = Make();
        m.Start(night: false);
        var before = Digest(m);
        m.Work(2, "open", 5);
        m.Step(0.4f, 17);
        Assert.NotEqual(before, Digest(m));
        var kept = m.Keep();
        var back = Make();
        back.Start(night: false);
        back.Restore(kept);
        Assert.True(back.Moving(2));
        Assert.Equal("open", back.StateName(2));
        Assert.Equal(Turned(m, 2), Turned(back, 2), 3);
        Assert.Equal(Digest(m), Digest(back));
        back.Step(0.7f, 40);
        Assert.Equal(90f, Turned(back, 2), 1);
        // A mover the level no longer has, or a state it no longer has, is passed over.
        var other = new LevelMovers([Door("hatch", 0)], [Leaf(0)]);
        other.Start(night: false);
        other.Restore(System.Text.Json.Nodes.JsonNode.Parse("""{ "gone": { "state": "open" }, "hatch": { "state": "ajar" } }""")!);
        Assert.Equal("shut", other.StateName(0));
    }

    [Fact]
    public void A_lid_with_many_ways_off_is_used_by_its_first_and_one_that_goes_one_way_never_comes_back_by_itself()
    {
        static float[] Still() { var m = Matrix4x4.Identity; return [.. Enumerable.Repeat(new[] { m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, 0f, 0f, 1f }, 31).SelectMany(x => x)]; }
        var lid = new SpaceMover("sarcophagus_lid", "slide", ["shut", "open", "off", "burst"], "shut", "shut", "shut")
        {
            Label = "coffin",
            Clips = [new SpaceMoverClip("open", "shut", "open", 1f), new SpaceMoverClip("close", "open", "shut", 1f),
                     new SpaceMoverClip("lift_off", "shut", "off", 1f), new SpaceMoverClip("set_on", "off", "shut", 1f),
                     new SpaceMoverClip("burst", "shut", "burst", 1f) { OneWay = true }],
            Parts = [0],
        };
        var m = new LevelMovers([lid], [new SpaceMoverPart(0, "lid", [Still(), Still(), Still(), Still(), Still()], [])]);
        m.Start(night: false);
        Assert.Equal(0, m.IndexOf("coffin"));                                             // by its name in the layout too
        Assert.True(m.Use(0, 0));
        Assert.Equal("open", m.StateName(0));                                             // the first way off: slid
        m.Step(1.1f, 40);
        Assert.True(m.Use(0, 41));
        Assert.Equal("shut", m.StateName(0));                                             // and back by its own clip
        m.Step(1.1f, 80);
        Assert.True(m.Work(0, "burst", 81));
        m.Step(0.5f, 100);
        Assert.False(m.Use(0, 101));                                                      // thrown off: no turning back
        Assert.False(m.Work(0, "shut", 101));
        m.Step(0.6f, 120);
        Assert.Equal("burst", m.StateName(0));
        Assert.False(m.Use(0, 121));                                                      // nor any way on from there
        Assert.Equal((-1, false), lid.ClipBetween("burst", "shut"));
    }

    [Fact]
    public void Movers_linked_through_others_go_together_and_one_carried_by_another_turns_with_it()
    {
        // The well: the drum works the rope and the bucket, which are linked to it; and a wicket carried by a leaf.
        var m = new LevelMovers(
            [Door("drum", 0), Door("rope", 1, linked: "drum"), Door("bucket", 2, linked: "rope"),
             new SpaceMover("wicket", "turn", ["shut", "open"], "shut", "shut", "shut") { Clips = [new SpaceMoverClip("open", "shut", "open", 1f)], Parts = [3], CarriedBy = "drum" }],
            [Leaf(0), Leaf(1), Leaf(2), Leaf(3)]);
        m.Start(night: false);
        Assert.True(m.Work(2, "open", 0));                                                  // the bucket: the rope, and through it the drum
        Assert.True(m.Moving(0) && m.Moving(1) && m.Moving(2));
        Assert.False(m.Moving(3));
        m.Step(1.1f, 40);
        // The wicket, shut on its own, is turned with the drum that carries it: a quarter.
        Assert.Equal(90f, Turned(m, 3), 1);
        m.Work(3, "open", 41);
        m.Step(1.1f, 80);
        Assert.Equal(180f, MathF.Abs(Turned(m, 3)), 1);                                    // its own quarter on the drum's
        m.Work(0, "shut", 81);                                                              // the drum shut again (the rope and bucket with it)
        m.Step(1.1f, 120);
        Assert.Equal(90f, Turned(m, 3), 1);                                                 // the wicket still open within it
        Assert.Equal("shut", m.StateName(2));
    }

    [Fact]
    public void A_clip_that_ends_where_it_began_plays_once_each_time_it_is_worked_its_linked_mover_with_it()
    {
        // A bell rung: its clip from its rest back to it, the clapper's linked (one animation keys both).
        static SpaceMover Bell(string name, int part, string? linked = null) =>
            new(name, "turn", ["rest", "moved"], "rest", "rest", "rest")
            {
                Clips = [new SpaceMoverClip("ring", "rest", "rest", 1f), new SpaceMoverClip("toll", "rest", "rest", 2f)], Parts = [part], Linked = linked,
            };
        static SpaceMoverPart Rung(int mover) { var one = Leaf(mover); return new SpaceMoverPart(mover, one.Node, [Poses(one, 0), Poses(one, 0)], []); }
        static float[] Poses(SpaceMoverPart part, int clip)
        {
            var f = new List<float>();
            for (int i = 0; i < part.PoseCount(clip); i++) { var q = part.Pose(clip, i); f.AddRange([q.M11, q.M12, q.M13, q.M21, q.M22, q.M23, q.M31, q.M32, q.M33, q.M41, q.M42, q.M43]); }
            return [.. f];
        }
        var m = new LevelMovers([Bell("bell", 0), Bell("clapper", 1, linked: "bell")], [Rung(0), Rung(1)]);
        m.Start(night: false);
        Assert.True(m.Movers[0].Clips[0].Round);
        Assert.True(m.Use(0, 1));
        Assert.True(m.Moving(0) && m.Moving(1));
        Assert.Equal("rest", m.StateName(0));
        m.Step(0.5f, 60);
        Assert.Equal(45f, Turned(m, 0), 1);                                                 // halfway through its ring
        Assert.True(m.Use(0, 61));                                                          // worked again on the way: nothing new
        m.Step(0.6f, 140);
        Assert.False(m.Moving(0) || m.Moving(1));
        Assert.Equal(0f, Turned(m, 0), 1);                                                  // back where it began
        Assert.Equal("rest", m.StateName(0));
        Assert.True(m.Play(0, 1, 141));                                                    // its toll, by name's index
        Assert.True(m.Moving(0));
        Assert.False(m.Play(0, 5, 142));
    }

    [Fact]
    public void A_round_clip_worked_on_any_of_a_bells_parts_plays_on_every_part_linked_to_it_however_far()
    {
        // A bell placed as three parts side by side, as the levels lay them: the clapper and the rope each linked to the bell (the
        // asset's links, each to the first its clip keys). Worked by the rope, the clapper rings too, though it isn't linked to the rope.
        static SpaceMover Part(string name, int part, string? linked = null) =>
            new(name, "clip", ["rest", "moved"], "rest", "rest", "rest") { Clips = [new SpaceMoverClip("ring", "rest", "rest", 1f)], Parts = [part], Linked = linked };
        static SpaceMoverPart Rung(int mover) { var one = Leaf(mover); return new SpaceMoverPart(mover, one.Node, [Poses(one, 0)], []); }
        static float[] Poses(SpaceMoverPart part, int clip)
        {
            var f = new List<float>();
            for (int i = 0; i < part.PoseCount(clip); i++) { var q = part.Pose(clip, i); f.AddRange([q.M11, q.M12, q.M13, q.M21, q.M22, q.M23, q.M31, q.M32, q.M33, q.M41, q.M42, q.M43]); }
            return [.. f];
        }
        var m = new LevelMovers([Part("bell", 0), Part("clapper", 1, linked: "bell"), Part("rope", 2, linked: "bell"), Part("hand_bell", 3)],
                                [Rung(0), Rung(1), Rung(2), Rung(3)]);
        m.Start(night: false);
        Assert.True(m.Use(2, 1));                                                           // the rope worked
        Assert.True(m.Moving(0) && m.Moving(1) && m.Moving(2));                             // the bell and the clapper with it
        Assert.False(m.Moving(3));                                                          // another bell, linked to none of them
        m.Step(1.1f, 140);
        Assert.False(m.Moving(0) || m.Moving(1) || m.Moving(2));
        Assert.All(new[] { 0, 1, 2 }, i => Assert.Equal("rest", m.StateName(i)));
    }

    static ulong Digest(LevelMovers m)
    {
        var h = new Fnv1a64();
        m.Digest(ref h);
        return h.Value;
    }
}
