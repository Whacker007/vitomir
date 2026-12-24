// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// <b>The picture of a level's fixtures</b> (Vitomir's own; a request of the levels', stage 1): a fixture's lights eased to its state's share and
/// colour, its parts drawn only in their states, its start by day or by night when the world hands in none, and a light no fixture
/// names left as it was; an out light is never given a shadow.
/// </summary>
public class ModernFixturesTests
{
    static (ModernFixtures Fixtures, List<ModernPointLight> Lights) Make()
    {
        var manifest = new L2Manifest
        {
            Fixtures =
            [
                new L2Fixture { Name = "wheel", Kind = "candle", Lights = ["wheel_light"],
                                States = [new() { Name = "lit", Share = 1 }, new() { Name = "out", Share = 0 }],
                                Start = new() { Day = "out", Night = "lit" } },
                new L2Fixture { Name = "forge", Kind = "fire", Lights = ["forge_light"],
                                States = [new() { Name = "lit", Share = 1 }, new() { Name = "smoulder", Share = 0.5f, Colour = [1f, 0.25f, 0f] },
                                          new() { Name = "out", Share = 0 }],
                                Start = new() { Day = "lit", Night = "lit" } },
            ],
            FixtureParts = [new L2FixturePart { Fixture = 0, States = ["lit"] }, new L2FixturePart { Fixture = 1, States = ["lit", "smoulder"] }],
        };
        L2Light Light(string name) => new(name, L2Light.Point, Vector3.Zero, new Vector3(1f, 0.5f, 0.25f), 4f, 8f);
        var level = new List<L2Light> { Light("torch00"), Light("wheel_light"), Light("forge_light") };
        // A light of the look's own first, so the level's start at 1 in the scene's list.
        var scene = new List<ModernPointLight> { new(Vector3.Zero, Vector3.One, 100f) };
        scene.AddRange(level.Select(l => new ModernPointLight(l.Position, l.Colour * l.Intensity, l.Range)));
        return (new ModernFixtures(manifest, level, scene, firstLight: 1), scene);
    }

    [Fact]
    public void Each_fixture_starts_by_day_or_by_night_and_shows_its_parts_in_its_states()
    {
        var (fx, lights) = Make();
        fx.Follow([], night: false, seconds: 0);
        Assert.Equal(1, fx.StateOf(0));                                                  // by day the wheel is out
        Assert.False(fx.Shown(1));
        Assert.True(fx.Shown(2));
        Assert.True(fx.Shown(0));                                                        // a draw of no fixture
        Assert.Equal(Vector3.Zero, lights[2].Colour);                                     // the wheel's light at once
        Assert.Equal(new Vector3(4f, 2f, 1f), lights[1].Colour);                          // a torch of the cook's: as it was
        Assert.Equal(Vector3.One, lights[0].Colour);
        fx.Follow([], night: true, seconds: 1);
        Assert.Equal(0, fx.StateOf(0));
        Assert.True(fx.Shown(1));
    }

    [Fact]
    public void A_light_eases_to_its_state_quickly_out_and_a_fire_slowly_with_its_own_colour()
    {
        var (fx, lights) = Make();
        fx.Follow([0, 0], night: false, seconds: 0);
        Assert.Equal(new Vector3(4f, 2f, 1f), lights[2].Colour);
        // The candle out: gone in a fifth of a second; its flame at once.
        fx.Follow([1, 0], night: false, seconds: 0.1);
        Assert.False(fx.Shown(1));
        Assert.InRange(lights[2].Colour.X, 1.9f, 2.1f);                                  // halfway down
        fx.Follow([1, 0], night: false, seconds: 0.25);
        Assert.Equal(Vector3.Zero, lights[2].Colour);
        // The forge to its embers: half its brightness, red, over three seconds.
        fx.Follow([1, 1], night: false, seconds: 1.25);
        Assert.True(fx.Shown(2));
        Assert.InRange(lights[3].Colour.X, 2.1f, 3.9f);                                  // a second in, on its way
        fx.Follow([1, 1], night: false, seconds: 5);
        Assert.Equal(new Vector3(2f, 0.5f, 0f), lights[3].Colour);                       // its colour at half the light's brightness
        fx.Follow([1, 2], night: false, seconds: 9);
        Assert.False(fx.Shown(2));
        // Out lights cast no shadow.
        Assert.DoesNotContain(2, ModernLights.PickShadowed(lights, Vector3.Zero, 8, new Vector4[6]));
    }

    [Fact]
    public void A_burning_fire_gives_a_plume_of_hot_air_by_the_share_of_its_light_and_a_candle_none()
    {
        var (fx, _) = Make();
        var haze = new List<ModernHazeSource>();
        fx.Follow([], night: false, seconds: 0);                                          // the forge lit, the wheel out by day
        fx.Haze(haze);
        var plume = Assert.Single(haze);
        Assert.Equal(Vector3.Zero, plume.Position);
        Assert.Equal(0.45f * ModernMath.UnitsPerMetre, plume.Radius);
        Assert.Equal(1.8f * ModernMath.UnitsPerMetre, plume.Height);
        Assert.Equal(1f, plume.Strength);
        fx.Follow([0, 0], night: true, seconds: 1);                                       // the wheel lit too: a candle gives none
        fx.Haze(haze);
        Assert.Single(haze);
        for (int t = 2; t <= 6; t++) fx.Follow([0, 1], night: true, seconds: t);         // smouldering: half its light (eased down), half its haze
        fx.Haze(haze);
        Assert.Equal(0.5f, Assert.Single(haze).Strength, 3);
        for (int t = 7; t <= 11; t++) fx.Follow([0, 2], night: true, seconds: t);        // out: none
        fx.Haze(haze);
        Assert.Empty(haze);
        Assert.Null(ModernFixtures.HazeOf("lantern"));
        Assert.Equal(0.5f, ModernFixtures.HazeOf("torch")!.Value.Strength);
    }
}
