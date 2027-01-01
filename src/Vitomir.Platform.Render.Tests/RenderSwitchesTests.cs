// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Presentation;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The modern look's switches a developer measures (<see cref="PlatformRenderer.Switches"/>, the program's switch test): set, they reach
/// the level drawn now and a level loaded after, and the level is drawn the same with the camera's clusters either way.
/// </summary>
public sealed class RenderSwitchesTests
{
    [Fact]
    public void The_switches_set_reach_the_level_drawn_and_a_level_loaded_after_and_come_back()
    {
        var level = Stills.Level();
        var (w, h) = Stills.Size(320, 180);
        using var r = Stills.Headless(w, h);
        var before = r.Switches;
        Assert.Equal(RenderSwitches.FromEnvironment(), before);   // no level yet: each switch as the run starts
        r.LoadLevel(level);
        Assert.Equal(before, r.Switches);

        var frame = new FrameView { View = Stills.StartView(level), ShowReticle = false };
        var whole = Stills.SteadyPixels(r, frame);   // steady, as the next is: what a still waits on can finish a frame later

        var other = new RenderSwitches(!before.GpuSkinning, !before.CameraClusters, before.FarCascadeEvery == 1 ? 2 : 1, !before.PeopleOwnIndices);
        r.Switches = other;
        Assert.Equal(other, r.Switches);
        r.Switches = before with { CameraClusters = !before.CameraClusters };
        var clustered = Stills.SteadyPixels(r, frame);
        Assert.Equal(0f, Stills.Differing(whole, clustered));   // the same picture, the camera's clusters either way

        r.Switches = other;
        r.LoadLevel(level);                                      // a level loaded after keeps them
        Assert.Equal(other, r.Switches);
        Stills.Still(r, frame);                                  // and draws with them
        r.Switches = before;
        Assert.Equal(before, r.Switches);
    }
}
