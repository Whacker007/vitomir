// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Tests;

/// <summary>
/// <b>A level's lights a player can put out and light, as the world keeps them</b> (Vitomir's own; a request of the levels', stage 1): each
/// starts in its start for the hour, changes on <see cref="LevelFixtures.Set"/>, takes a still's switches, is in the world's digest,
/// and is saved and restored by its name.
/// </summary>
public class LevelFixturesTests
{
    static SpaceFixture Fixture(string name, string kind, string day, string night, params string[] states) =>
        new(name, kind, states, day, night, ["hand"], false, null);

    static LevelFixtures Make() => new([Fixture("wheel", "candle", "out", "lit", "lit", "out"), Fixture("forge", "fire", "lit", "low", "lit", "low", "out")]);

    [Fact]
    public void The_sun_is_down_by_night_at_the_levels_latitude()
    {
        Assert.False(LevelFixtures.IsNight(12f, 135));
        Assert.True(LevelFixtures.IsNight(23f, 135));
        Assert.True(LevelFixtures.IsNight(1f, 135));
        Assert.False(LevelFixtures.IsNight(19f, 172));                                     // midsummer's evening
        Assert.True(LevelFixtures.IsNight(19f, 355));                                      // midwinter's
    }

    [Fact]
    public void Each_starts_for_the_hour_and_changes_when_set()
    {
        var f = Make();
        f.Start(23f, 135);
        Assert.Equal(["lit", "low"], new[] { f.StateName(0), f.StateName(1) });
        f.Start(12f, 135);
        Assert.Equal(["out", "lit"], new[] { f.StateName(0), f.StateName(1) });
        f.Start(night: true);
        Assert.Equal(["lit", "low"], new[] { f.StateName(0), f.StateName(1) });
        f.Start(night: false);
        Assert.True(f.Set(0, "LIT", 240));
        Assert.Equal((0, 240L), (f.StateOf(0), f.Since(0)));
        Assert.False(f.Set(0, "smoulder", 300));                                           // a state it doesn't have: nothing
        Assert.Equal(240L, f.Since(0));
        Assert.Equal([0, 0], f.States);
        Assert.Equal(1, f.IndexOf("Forge"));
        Assert.Equal(-1, f.IndexOf("hearth"));
    }

    [Fact]
    public void A_stills_switches_set_them_and_say_what_they_cant()
    {
        var f = Make();
        f.Start(12f, 135);
        var problems = new List<string>();
        f.Ask("out", [], 0, problems);
        Assert.Equal(["out", "out"], new[] { f.StateName(0), f.StateName(1) });
        f.Ask("start", ["forge=low", "wheel=blazing", "hearth=lit", "nonsense"], 0, problems);
        Assert.Equal(["out", "low"], new[] { f.StateName(0), f.StateName(1) });
        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, p => p.Contains("its states are lit, out"));
        Assert.Contains(problems, p => p.Contains("no fixture hearth"));
        f.Ask("low", [], 0, problems);                                                     // the wheel has no low: left
        Assert.Equal("out", f.StateName(0));
    }

    [Fact]
    public void The_states_are_in_the_digest_and_saved_by_name()
    {
        var f = Make();
        f.Start(12f, 135);
        static ulong Digest(LevelFixtures x) { var h = new Fnv1a64(); x.Digest(ref h); return h.Value; }
        ulong before = Digest(f);
        f.Set(1, "out", 600);
        Assert.NotEqual(before, Digest(f));
        var kept = f.Keep();
        // A level cooked again with the fixtures in another order and one more: each finds its own.
        var again = new LevelFixtures([Fixture("new_lamp", "lamp", "lit", "lit", "lit", "out"), .. Make().Fixtures]);
        again.Start(12f, 135);
        again.Restore(kept);
        Assert.Equal(["lit", "out", "out"], new[] { again.StateName(0), again.StateName(1), again.StateName(2) });
        Assert.Equal(600L, again.Since(2));
    }
}
