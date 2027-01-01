// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The advanced graphics page's rows (2.0) as the looks take them: each row's values checked, the modern look's rows
/// over its preset (a row left null keeps the preset's own), and the 1.1 look's filtering at none unless asked.
/// </summary>
public sealed class GraphicsChoiceTests
{
    [Fact]
    public void A_row_out_of_its_sense_is_the_look_s_own_and_a_row_in_it_is_kept_in_its_range()
    {
        var c = new GraphicsChoice { Anisotropy = 32, AmbientOcclusion = " Half ", AntiAliasing = "smaa", BloomPercent = -5, SharpenPercent = 140, RenderScalePercent = 400, Multisample = 3, DrawDistancePercent = 900 }.Checked();
        Assert.Equal(16, c.Anisotropy);
        Assert.Equal("half", c.AmbientOcclusion);
        Assert.Null(c.AntiAliasing);
        Assert.Equal(0, c.BloomPercent);
        Assert.Equal(100, c.SharpenPercent);
        Assert.Equal(200, c.RenderScalePercent);
        Assert.Equal(2, c.Multisample);
        Assert.Equal(400, c.DrawDistancePercent);
        Assert.Equal(100, new GraphicsChoice { DrawDistancePercent = 20 }.Checked().DrawDistancePercent);
        Assert.Equal(8, new GraphicsChoice { Multisample = 64 }.Checked().Multisample);
        Assert.Equal(50, new GraphicsChoice { RenderScalePercent = 10 }.Checked().RenderScalePercent);
        Assert.Equal(GraphicsChoice.AutoRenderScale, new GraphicsChoice { RenderScalePercent = GraphicsChoice.AutoRenderScale }.Checked().RenderScalePercent);   // Auto kept
        Assert.Equal("render scale auto", new GraphicsChoice { RenderScalePercent = GraphicsChoice.AutoRenderScale }.Line());
        Assert.Equal("each look's own", new GraphicsChoice().Line());
        Assert.Equal("anisotropic filtering 16x, ambient occlusion half, bloom 0 %, sharpening 100 %, render scale 200 %, draw distance 400 %, multisampling 2x", c.Line());
    }

    [Fact]
    public void The_modern_look_s_rows_go_over_its_preset_and_a_row_left_null_keeps_the_preset_s()
    {
        var preset = new ModernSettings();
        ModernQualityPreset.For(ModernQuality.Low).Apply(preset);   // low: AO off, FXAA, no TAA, 4x
        var s = new ModernSettings();
        ModernQualityPreset.For(ModernQuality.Low).Apply(s);
        CellLooks.Apply(s, new GraphicsChoice());
        Assert.Equal((preset.AmbientOcclusion, preset.Fxaa, preset.Taa, preset.Anisotropy, preset.BloomIntensity),
                     (s.AmbientOcclusion, s.Fxaa, s.Taa, s.Anisotropy, s.BloomIntensity));
        CellLooks.Apply(s, new GraphicsChoice { Anisotropy = 16, AmbientOcclusion = "full", AntiAliasing = "temporal", BloomPercent = 100 });
        Assert.True(s.AmbientOcclusion && s.SkyOcclusion && s.AoFullResolution);
        Assert.True(s.Taa && s.Fxaa);
        Assert.Equal(16f, s.Anisotropy);
        Assert.True(s.Bloom);
        Assert.Equal(GraphicsChoice.BloomAtFull, s.BloomIntensity, 6);
        CellLooks.Apply(s, new GraphicsChoice { AmbientOcclusion = "off", AntiAliasing = "off", BloomPercent = 0 });
        Assert.False(s.AmbientOcclusion || s.SkyOcclusion || s.Fxaa || s.Taa || s.Bloom);
        // 50 % is the modern look's own bloom.
        CellLooks.Apply(s, new GraphicsChoice { BloomPercent = 50 });
        Assert.Equal(new ModernSettings().BloomIntensity, s.BloomIntensity, 6);
    }

    [Fact]
    public void A_look_s_rows_are_its_own_until_the_program_chooses()
    {
        var looks = new CellLooks();
        Assert.Null(looks.Graphics);
        var s = new ModernSettings();
        looks.Graphics = new GraphicsChoice { AntiAliasing = "temporal" };
        looks.Apply(s);   // the preset (none here), then the program's rows
        Assert.True(s.Taa);
    }
}
