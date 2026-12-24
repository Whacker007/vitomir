// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Tests;

/// <summary>
/// <b>A level's light as a game reads it</b> (Vitomir's own; a request of the levels'): a probe's open sky from where it sees sky
/// (the whole sky above 1, none 0, a sky half hidden between), its sun bounce, the two taken trilinearly between probes and from the
/// nearest edge outside them; and a fixture's own lights found by name among the level's, with each state's share and a reach in
/// meters.
/// </summary>
public class SpaceSkyTests
{
    /// <summary>The nine coefficients (the cook's order) of a probe that sees sky where <paramref name="sky"/> says, projected numerically.</summary>
    static float[] Project(Func<Vector3, bool> sky)
    {
        var c = new double[9];
        const int n = 400;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < 2 * n; j++)
            {
                double theta = (i + 0.5) * Math.PI / n, phi = (j + 0.5) * Math.PI / n;
                var d = new Vector3((float)(Math.Sin(theta) * Math.Cos(phi)), (float)(Math.Sin(theta) * Math.Sin(phi)), (float)Math.Cos(theta));
                if (!sky(d)) continue;
                double w = Math.Sin(theta) * (Math.PI / n) * (Math.PI / n);
                double[] y =
                [
                    0.282095, 0.488603 * d.Y, 0.488603 * d.Z, 0.488603 * d.X, 1.092548 * d.X * d.Y, 1.092548 * d.Y * d.Z,
                    0.315392 * (3 * d.Z * d.Z - 1), 1.092548 * d.X * d.Z, 0.546274 * (d.X * d.X - d.Y * d.Y),
                ];
                for (int k = 0; k < 9; k++) c[k] += y[k] * w;
            }
        return [.. c.Select(v => (float)v)];
    }

    [Fact]
    public void A_probes_open_sky_is_one_under_the_whole_sky_none_under_a_roof_and_between_in_a_street()
    {
        Assert.Equal(1f, SpaceSky.OpenOf(Project(d => d.Z > 0f)), 2);                                   // the open ground
        Assert.Equal(0f, SpaceSky.OpenOf(Project(_ => false)), 3);                                       // a room
        Assert.Equal(1f, SpaceSky.OpenOf(Project(_ => true)), 2);                                        // high in the air: held to 1
        // A street running along x between walls rising 45° either side sees only the sky's band overhead.
        float street = SpaceSky.OpenOf(Project(d => d.Z > MathF.Abs(d.Y)));
        Assert.InRange(street, 0.55f, 0.8f);
        // A deep alley, walls rising to 70°: less still.
        float alley = SpaceSky.OpenOf(Project(d => d.Z > 2.75f * MathF.Abs(d.Y)));
        Assert.InRange(alley, 0.2f, street - 0.1f);
        Assert.Equal(0.282095f * (0.2126f * 0.1f + 0.7152f * 0.2f + 0.0722f * 0.3f), SpaceSky.BounceOf(0.1f, 0.2f, 0.3f), 5);
        Assert.Equal(0f, SpaceSky.BounceOf(-1f, -1f, -1f));
    }

    [Fact]
    public void A_probes_sky_seen_sideways_is_one_in_the_open_none_in_a_room_and_more_towards_a_passages_open_end()
    {
        Assert.Equal(1f, SpaceSky.SideOf(Project(d => d.Z > 0f)), 2);                                   // the open ground
        Assert.Equal(0f, SpaceSky.SideOf(Project(_ => false)), 3);                                       // a room
        // A passage along x, roofed, open at its +x end: the end's opening seen as a cone about +x. Near the end it is wide,
        // further in narrow; overhead, nothing.
        float near = SpaceSky.SideOf(Project(d => d.X > 0.5f && d.Z > -0.2f));
        float far = SpaceSky.SideOf(Project(d => d.X > 0.95f && d.Z > -0.05f));
        Assert.True(SpaceSky.OpenOf(Project(d => d.X > 0.5f && d.Z > -0.2f)) < near / 2f, "the end's opening is seen far more sideways than above");
        Assert.InRange(near, 0.3f, 1f);
        Assert.InRange(far, 0.01f, near - 0.1f);
        // The same opening turned to face -y reads the same: the brightest of the eight ways round.
        Assert.Equal(near, SpaceSky.SideOf(Project(d => -d.Y > 0.5f && d.Z > -0.2f)), 2);
        // A street between walls rising 45° either side, open along x: its ends and its sky seen sideways.
        Assert.InRange(SpaceSky.SideOf(Project(d => d.Z > MathF.Abs(d.Y))), 0.4f, 1f);
    }

    [Fact]
    public void Between_probes_each_is_taken_trilinearly_and_outside_them_the_nearest_edges()
    {
        // Two by one by two probes, two meters apart, from (10, 0, 0).
        var sky = new SpaceSky(new(10, 0, 0), 2f, 2, 1, 2, open: [0f, 1f, 0.5f, 0.5f], bounce: [0f, 0.2f, 0f, 0f], new(0, 0, 2));
        Assert.Equal(Vector3.UnitZ, sky.ToSun);
        Assert.Equal(0f, sky.OpenAt(new(10, 0, 0)), 5);
        Assert.Equal(1f, sky.OpenAt(new(12, 0, 0)), 5);
        Assert.Equal(0.5f, sky.OpenAt(new(11, 0, 0)), 5);
        Assert.Equal(0.5f, sky.OpenAt(new(11, 0, 2)), 5);
        Assert.Equal(0.5f, sky.OpenAt(new(11, 5, 1)), 5);                // y clamped to the one row: (0.5 + 0.5) / 2 at x, half up
        Assert.Equal(1f, sky.OpenAt(new(40, 0, -3)), 5);                 // beyond the last probe, at the floor: its value
        Assert.Equal(0.1f, sky.BounceAt(new(11, 0, 0)), 5);
        Assert.Equal(sky.OpenAt(new(11, 0, 1)), sky.SideAt(new(11, 0, 1)), 5);   // no sideways values given: the sky above's
        Assert.Throws<ArgumentException>(() => new SpaceSky(Vector3.Zero, 1f, 2, 1, 1, [1f], [1f, 1f], Vector3.UnitZ));
        // A level's probes as the game takes them.
        var grid = new L2ProbeGrid
        {
            Nx = 1, Ny = 1, Nz = 1, Origin = new(1, 2, 3), Spacing = 4f, ToSun = new(0, 0.6f, 0.8f), Rays = 1, State = [1],
            Visibility = Project(d => d.Z > 0f), SunBounce = [0.3f, 0.3f, 0.3f, 0, 0, 0, 0, 0, 0, 0, 0, 0], SkyBounce = new float[12],
        };
        var taken = LevelSpace.SkyOf(grid);
        Assert.Equal(1f, taken.OpenAt(new(1, 2, 3)), 2);
        Assert.Equal(1f, taken.SideAt(new(1, 2, 3)), 2);
        Assert.Equal(0.282095f * 0.3f, taken.BounceAt(new(1, 2, 3)), 4);
        Assert.Equal(new Vector3(0, 0.6f, 0.8f), taken.ToSun);
    }

    [Fact]
    public void A_fixtures_own_lights_are_found_by_name_with_each_states_share_and_its_reach_in_meters()
    {
        var f = new L2Fixture
        {
            Name = "forge", Kind = "fire", Lights = ["forge_light", "forge_glow"], At = [1f, 2f, 0.5f],
            States = [new() { Name = "lit", Share = 1f }, new() { Name = "low", Share = 0.45f }, new() { Name = "out", Share = 0f }],
        };
        L2Light[] lights =
        [
            new("FORGE_LIGHT", L2Light.Point, new(1, 2, 1), new(1f, 0.5f, 0.2f), 2f, 6f),
            new("other", L2Light.Point, new(9, 9, 9), Vector3.One, 1f, 3f),
            new("forge_glow", L2Light.Point, new(1, 2, 0.6f), new(0.8f, 0.3f, 0.1f), 0.5f, 2f),
        ];
        var s = LevelSpace.FixtureOf(f, lights);
        Assert.Equal(new Vector3(1f, 2f, 0.5f), s.At);                                    // meters, as the space's
        Assert.Equal([1f, 0.45f, 0f], s.Shares);
        Assert.Equal(0.45f, s.ShareOf(1));
        Assert.Equal(2, s.Lights.Count);
        Assert.Equal(new SpaceLight(new(1, 2, 1), 2f, 6f), s.Lights[0]);                  // the brightest channel times the intensity
        Assert.Equal(0.4f, s.Lights[1].Brightness, 5);
        Assert.Empty(LevelSpace.FixtureOf(f).Lights);
        // A fixture whose manifest gives no shares: lit burns fully, every other state not at all.
        var bare = new SpaceFixture("wheel", "candle", ["lit", "out"], "out", "lit", ["hand"], false, null);
        Assert.Equal(1f, bare.ShareOf(0));
        Assert.Equal(0f, bare.ShareOf(1));
        Assert.Equal(0f, bare.ShareOf(7));
    }
}
