// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.World;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The draw distance row (Vitomir's own; 2.0's advanced graphics page): the far clip and a linear fog's start and end moved out together by
/// the row's multiple; the game's own (1) and the exponential fogs left as they are.
/// </summary>
public sealed class DrawDistanceRowTests
{
    [Fact]
    public void The_far_clip_and_a_linear_fog_move_out_together_and_the_game_s_own_is_untouched()
    {
        var fog = new FogSettings(1, new Vector3(0.5f), 2_000f, 9_000f, 2_000f);
        Assert.Equal(30_000f, DrawDistanceRow.Far(10_000f, 3f));
        Assert.Equal(fog with { Start = 6_000f, End = 27_000f }, DrawDistanceRow.Fog(fog, 3f));
        Assert.Equal(10_000f, DrawDistanceRow.Far(10_000f, 1f));
        Assert.Equal(fog, DrawDistanceRow.Fog(fog, 1f));
        var exponential = fog with { Type = 2 };
        Assert.Equal(exponential, DrawDistanceRow.Fog(exponential, 3f));
        Assert.Equal(FogSettings.None, DrawDistanceRow.Fog(FogSettings.None, 3f));
    }
}
