// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>The lights that cast shadows, kept from frame to frame</b> (Vitomir's own; a request of the levels' about lights that
/// snap as one walks): the first frame takes the brightest few whole; a light already casting keeps its place against one a
/// little brighter and gives it up to one more than the margin brighter, fading out over the fade's time while the newcomer
/// waits, then the newcomer fades in; after a pause of more than a second the set is taken whole again; the packed lights
/// carry each one's strength. No GPU.
/// </summary>
public class ModernShadowSetTests
{
    static readonly float M = ModernMath.UnitsPerMetre;
    static long At(double seconds) => (long)(1_000_000 + seconds * Stopwatch.Frequency);

    [Fact]
    public void A_casting_light_keeps_its_place_within_the_margin_and_hands_it_over_by_fading_beyond_it()
    {
        var camera = new FreeCamera { Position = Vector3.Zero, Yaw = 0, Pitch = 0 };
        var planes = ModernMath.FrustumPlanes(ModernRenderer.ViewProjection(camera, 16f / 9f));
        // Two lights 5 m ahead; light 1 a fifth brighter than light 0 at first; the budget one.
        var lights = new List<ModernPointLight>
        {
            new(new Vector3(5 * M, 1 * M, 0), Vector3.One * 5, 5 * M),
            new(new Vector3(5 * M, -1 * M, 0), Vector3.One * 4, 5 * M),
        };
        var set = new ModernShadowSet();
        Assert.Equal([0], set.Update(lights, camera.Position, 1, planes, At(0)));
        Assert.Equal(1f, set.StrengthOf(0));                                       // the first frame: whole
        // Light 1 grows a fifth brighter than light 0: within the margin, light 0 keeps its place.
        lights[1] = lights[1] with { Colour = Vector3.One * 6 };
        Assert.Equal([0], set.Update(lights, camera.Position, 1, planes, At(0.1)));
        Assert.Equal(1f, set.StrengthOf(0));
        // Twice as bright: light 0 fades out over the fade's time, light 1 waiting for the place.
        lights[1] = lights[1] with { Colour = Vector3.One * 10 };
        Assert.Equal([0], set.Update(lights, camera.Position, 1, planes, At(0.2)));
        Assert.Equal(1f - 0.1f / ModernShadowSet.FadeSeconds, set.StrengthOf(0), 3);
        Assert.Equal(0f, set.StrengthOf(1));
        Assert.Equal([0], set.Update(lights, camera.Position, 1, planes, At(0.4)));
        Assert.Equal(1f - 0.3f / ModernShadowSet.FadeSeconds, set.StrengthOf(0), 3);
        // Gone: the place is light 1's, its shadow fading in.
        Assert.Equal([1], set.Update(lights, camera.Position, 1, planes, At(0.6)));
        Assert.Equal(0f, set.StrengthOf(0));
        Assert.Equal(0.2f / ModernShadowSet.FadeSeconds, set.StrengthOf(1), 3);
        Assert.Equal([1], set.Update(lights, camera.Position, 1, planes, At(1.0)));
        Assert.Equal(1f, set.StrengthOf(1));
        // The packed lights carry it: light 1 casting at its strength, light 0 not.
        var packed = ModernLights.Pack(lights, [1], set.StrengthOf);
        Assert.Equal((-1f, 0f), (packed[0 * 4 + 3].Z, packed[0 * 4 + 3].W));
        Assert.Equal((0f, 1f), (packed[1 * 4 + 3].Z, packed[1 * 4 + 3].W));
        Assert.Equal(1f, ModernLights.Pack(lights, [1])[1 * 4 + 3].W);              // without a set: whole
    }

    [Fact]
    public void After_a_pause_of_more_than_a_second_the_set_is_taken_whole_and_a_changed_budget_starts_afresh()
    {
        var camera = new FreeCamera { Position = Vector3.Zero, Yaw = 0, Pitch = 0 };
        var planes = ModernMath.FrustumPlanes(ModernRenderer.ViewProjection(camera, 16f / 9f));
        var lights = new List<ModernPointLight>
        {
            new(new Vector3(5 * M, 1 * M, 0), Vector3.One * 5, 5 * M),
            new(new Vector3(5 * M, -1 * M, 0), Vector3.One * 4, 5 * M),
            new(new Vector3(6 * M, 0, 0), Vector3.One * 1, 5 * M),
        };
        var set = new ModernShadowSet();
        Assert.Equal([0, 1], set.Update(lights, camera.Position, 2, planes, At(0)));
        lights[2] = lights[2] with { Colour = Vector3.One * 50 };
        Assert.Equal([0, 2], set.Update(lights, camera.Position, 2, planes, At(5)));    // a pause: whole, the bright one in at once
        Assert.Equal((1f, 1f, 0f), (set.StrengthOf(0), set.StrengthOf(2), set.StrengthOf(1)));
        Assert.Equal([2], set.Update(lights, camera.Position, 1, planes, At(5.1)));     // a new budget: afresh, whole
        Assert.Equal(1f, set.StrengthOf(2));
    }
}
