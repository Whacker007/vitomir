// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Anim;
using Vitomir.Engine.Scene;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Formats;
using Xunit;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The character screens' portrait window fits a model too big for it (Vitomir's own, GitHub #12: a module's character made for
/// another game stood out past the window): one that fits is drawn as 1.1 draws it; one that reaches past an edge is shrunk about
/// its feet until it is just inside.
/// </summary>
public class PortraitFitTests
{
    static readonly Matrix4x4 View = PortraitPass.ViewProjection(256, 238);

    [Fact]
    public void A_box_that_fits_is_left_and_one_too_big_is_shrunk_just_inside()
    {
        Assert.Equal(1f, PortraitPass.FitScale((new Vector3(-40, -30, 0), new Vector3(40, 30, 120)), View));
        float s = PortraitPass.FitScale((new Vector3(-40, -30, 0), new Vector3(40, 30, 240)), View);
        Assert.InRange(s, 0.4f, 0.6f);
        var top = Vector4.Transform(new Vector4(0, 0, 240 * s, 1), View);
        Assert.InRange(top.Y / top.W, PortraitPass.FitReach - 0.01f, PortraitPass.FitReach + 0.001f);
        Assert.True(PortraitPass.FitScale((new Vector3(-400, -30, 0), new Vector3(400, 30, 120)), View) < 0.5f);   // too wide
    }

    [Theory]
    [InlineData("MP_Christof_DA", true)]
    [InlineData("MP_Serena", true)]
    [InlineData("MP_HeavyG_DA", true)]
    [InlineData("MP_Erik", false)]                 // 1.1 cuts his head off at the window's top
    [InlineData("MP_Pink", false)]
    public void The_base_game_s_characters_are_left_as_1_1_draws_them_unless_1_1_cuts_them_off(string template, bool asDrawn)
    {
        using var files = Install.Open();
        var set = new TemplateSet(files);
        var motions = new MotionSets(files);
        var mesh = new SceneMesh();
        var poses = new ScenePoses(mesh);
        var thing = Location.Build(NsdThing.Placed(template, Vector3.Zero, Vector3.Zero, 0), set, 0, 1);
        Assert.True(mesh.AddThing(thing, 0, files, new MaterialCache(files), motions));
        poses.Things = [thing];
        thing.Animation?.Play(PortraitPass.Mode, motions, onMotion: true);
        float fit = 1f;
        for (int i = 0; i < 60; i++)
        {
            thing.Animation?.Advance(1f / 15f);
            poses.Pose();
            if (poses.BodyOf(thing) is { } body) fit = MathF.Min(fit, PortraitPass.FitScale(body, View));
        }
        if (asDrawn) Assert.Equal(1f, fit);
        else Assert.InRange(fit, 0.6f, 0.99f);
    }
}
