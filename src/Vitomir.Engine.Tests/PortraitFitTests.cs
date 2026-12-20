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
    static readonly Matrix4x4 View = PortraitPass.Fitted;

    [Fact]
    public void The_fit_is_measured_in_1_1_s_own_window_whatever_the_screen_s_shape()
    {
        Assert.Equal(PortraitPass.ViewProjection(PortraitPass.ViewW, PortraitPass.ViewH), PortraitPass.Fitted);
        Assert.Equal((256, 238), (PortraitPass.ViewW, PortraitPass.ViewH));
    }

    /// <summary>
    /// GitHub #17: in the window under the 16:9 stretch (256 × 178 at 640 × 480) a character's feet are below the bottom edge
    /// whatever its size, so no shrink brings it inside; it is left whole (1), never drawn at the smallest scale.
    /// </summary>
    [Fact]
    public void A_box_whose_feet_no_scale_brings_inside_is_left_whole()
    {
        var stretched = PortraitPass.ViewProjection(256, 178);
        var feet = Vector4.Transform(new Vector4(0, 0, 0, 1), stretched);
        Assert.True(MathF.Abs(feet.Y / feet.W) > 1f);
        Assert.Equal(1f, PortraitPass.FitScale((new Vector3(-30, -28, -1), new Vector3(32, 33, 129)), stretched));
    }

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

    static readonly (Vector3, Vector3) Christof = (new Vector3(-30, -28, -1), new Vector3(32, 33, 129));

    /// <summary>
    /// Framed whole in the window as drawn: in 1.1's own window the camera stands where 1.1's does; in the window under the 16:9
    /// stretch it stands farther back along 1.1's line, just far enough that the character's head and feet are inside.
    /// </summary>
    [Fact]
    public void The_camera_stands_back_only_as_far_as_the_window_as_drawn_needs_to_show_the_whole_character()
    {
        Assert.Equal(1f, PortraitPass.PullBack(Christof, 256, 238));
        float back = PortraitPass.PullBack(Christof, 256, 178);
        Assert.InRange(back, 1.05f, 1.6f);
        var vp = PortraitPass.ViewProjection(256, 178, back, 0f, 0f);
        foreach (var z in new[] { -1f, 129f })
        {
            var p = Vector4.Transform(new Vector4(0, 0, z, 1), vp);
            Assert.InRange(MathF.Abs(p.Y / p.W), 0.5f, 1f);
        }
        Assert.Equal(PortraitPass.ViewProjection(256, 238), PortraitPass.ViewProjection(256, 238, 1f, 0f, 117f));
    }

    /// <summary>The wheel's far end: the camera at the close-up's distance, the head in the middle of the picture.</summary>
    [Fact]
    public void Zoomed_all_the_way_the_head_is_in_the_middle_of_the_picture_close_up()
    {
        var vp = PortraitPass.ViewProjection(256, 178, 1.3f, 1f, 117f);
        var head = Vector4.Transform(new Vector4(0, 0, 117, 1), vp);
        Assert.InRange(MathF.Abs(head.X / head.W), 0f, 0.001f);
        Assert.InRange(MathF.Abs(head.Y / head.W), 0f, 0.001f);
        float distance = (PortraitPass.Eye - PortraitPass.LookAt).Length() * PortraitPass.CloseUp;
        Assert.Equal(distance, head.W, 1);
    }

    /// <summary>
    /// The wheel's other end (Vitomir's own, for a character the fit leaves too large for the window): the camera twice as far back
    /// along the same line, so the character is about half as tall in the picture and still in front of the far plane, even from
    /// the farthest the window's own pull-back stands; half-way out is between. 1.1's far plane while not zoomed out.
    /// </summary>
    [Fact]
    public void Zoomed_all_the_way_out_the_character_is_half_as_tall_and_still_drawn()
    {
        float Top(float back, float zoom)
        {
            var p = Vector4.Transform(new Vector4(0, 0, 129, 1), PortraitPass.ViewProjection(256, 178, back, zoom, 117f));
            return p.Y / p.W;
        }
        float whole = Top(1.3f, 0f), half = Top(1.3f, -0.5f), farthest = Top(1.3f, -1f);
        Assert.InRange(farthest / whole, 0.45f, 0.55f);
        Assert.InRange(half, farthest, whole);
        foreach (float back in new[] { 1f, PortraitPass.MaxBack })
            foreach (float z in new[] { -1f, 129f })
            {
                var p = Vector4.Transform(new Vector4(0, 0, z, 1), PortraitPass.ViewProjection(256, 178, back, -1f, 117f));
                Assert.InRange(p.Z / p.W, 0f, 1f);
            }
        Assert.Equal(PortraitPass.ViewProjection(256, 178, 1.3f, 0f, 117f), PortraitPass.ViewProjection(256, 178, 1.3f, 0f, 0f));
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
