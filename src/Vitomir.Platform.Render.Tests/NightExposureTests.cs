// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The night's lift a level's areas count from (Vitomir's own; <see cref="CellLooks.NightLift"/>,
/// <see cref="Vitomir.Formats.L2.L2Area.StopsBy"/>): the dusk look's exposure over the morning's, by night only, and none
/// when an exposure is asked for outright.
/// </summary>
public class NightExposureTests
{
    [Fact]
    public void The_nights_lift_is_the_dusk_looks_over_the_mornings_by_night_only_and_none_with_an_exposure_asked_for()
    {
        var dusk = new ModernSettings();
        Assert.True(ModernLooks.Apply(dusk, "dusk"));
        var day = new ModernSettings();
        Assert.True(ModernLooks.Apply(day, "morning"));
        Assert.Equal(MathF.Log2(dusk.Exposure / day.Exposure), ModernLooks.NightLiftStops, 4);
        Assert.InRange(ModernLooks.NightLiftStops, 2.4f, 2.7f);

        Assert.Equal(ModernLooks.NightLiftStops, new CellLooks { Look = "dusk" }.NightLift);
        Assert.Equal(ModernLooks.NightLiftStops, new CellLooks { Look = "DUSK" }.NightLift);
        Assert.Null(new CellLooks().NightLift);                             // the morning: by day
        Assert.Null(new CellLooks { Look = "golden" }.NightLift);
        Assert.Equal(0f, new CellLooks { Look = "dusk", Exposure = 2f }.NightLift);
    }
}
