// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The advanced graphics page's rows in the program's settings (2.0; the program's): absent, each look's own;
/// kept by name in the program's file; a switch over the setting for a run, a switch out of its sense refused.
/// </summary>
public sealed class GraphicsSettingsTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("vitomir-graphics-settings-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void The_rows_are_each_look_s_own_until_chosen_and_kept_by_name_in_the_program_s_file()
    {
        string path = Path.Combine(dir, "settings.json");
        var fresh = new PlatformSettings();
        Assert.Equal(new Render.GraphicsChoice(), fresh.Graphics);
        fresh.Anisotropy = 8;
        fresh.AmbientOcclusion = "full";
        fresh.AntiAliasing = "temporal";
        fresh.Bloom = 70;
        fresh.Sharpen = 25;
        fresh.RenderScale = 150;
        fresh.Multisample = 4;
        fresh.DrawDistance = 300;
        fresh.Save(path);
        var file = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal(8, file["anisotropy"]!.GetValue<int>());
        Assert.Equal("full", file["ambientOcclusion"]!.GetValue<string>());
        Assert.Equal("temporal", file["antiAliasing"]!.GetValue<string>());
        Assert.Equal(70, file["bloom"]!.GetValue<int>());
        Assert.Equal(25, file["sharpen"]!.GetValue<int>());
        Assert.Equal(150, file["renderScale"]!.GetValue<int>());
        Assert.Equal(4, file["multisample"]!.GetValue<int>());
        Assert.Equal(300, file["drawDistance"]!.GetValue<int>());
        Assert.False(file.ContainsKey("graphics"));
        var read = PlatformSettings.Load(path);
        Assert.Equal(new Render.GraphicsChoice { Anisotropy = 8, AmbientOcclusion = "full", AntiAliasing = "temporal", BloomPercent = 70, SharpenPercent = 25, RenderScalePercent = 150, Multisample = 4, DrawDistancePercent = 300 }, read.Graphics);
    }

    [Fact]
    public void A_switch_goes_over_the_setting_for_a_run_and_one_out_of_its_sense_is_refused()
    {
        var settings = new PlatformSettings { Anisotropy = 4, Bloom = 20 };
        var g = settings.GraphicsFor(new Cli(["--anisotropy", "16", "--ambient-occlusion", "half", "--anti-aliasing", "FXAA", "--sharpen", "50", "--render-scale", "75", "--multisample", "8", "--draw-distance", "200"]));
        Assert.Equal(new Render.GraphicsChoice { Anisotropy = 16, AmbientOcclusion = "half", AntiAliasing = "fxaa", BloomPercent = 20, SharpenPercent = 50, RenderScalePercent = 75, Multisample = 8, DrawDistancePercent = 200 }, g);
        Assert.Equal(4, settings.Anisotropy);   // the setting untouched
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--anisotropy", "17"])));
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--ambient-occlusion", "max"])));
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--anti-aliasing", "smaa"])));
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--bloom", "101"])));
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--sharpen", "-1"])));
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--render-scale", "49"])));
        Assert.Equal(Render.GraphicsChoice.AutoRenderScale, settings.GraphicsFor(new Cli(["--render-scale", "Auto"])).RenderScalePercent);
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--multisample", "3"])));
        Assert.Throws<CommandLineException>(() => settings.GraphicsFor(new Cli(["--draw-distance", "99"])));
    }

    [Fact]
    public void The_near_distance_switch_sets_the_stream_s_near_cells_for_the_run_and_a_value_out_of_its_sense_is_said_and_left()
    {
        string? before = Environment.GetEnvironmentVariable("VITOMIR_STREAM_NEAR");
        try
        {
            Environment.SetEnvironmentVariable("VITOMIR_STREAM_NEAR", null);
            Assert.Contains("is 0 to 4000", Program.NearDistance("far"));
            Assert.Contains("is 0 to 4000", Program.NearDistance("-5"));
            Assert.Contains("is 0 to 4000", Program.NearDistance("5000"));
            Assert.Null(Environment.GetEnvironmentVariable("VITOMIR_STREAM_NEAR"));
            Assert.Contains("within 30 m", Program.NearDistance("30"));
            Assert.Equal("30", Environment.GetEnvironmentVariable("VITOMIR_STREAM_NEAR"));
            Assert.True(LoopCommand.IsProgramSwitch(Program.NearDistanceSwitch, programMenus: false));   // never the game's to refuse
        }
        finally { Environment.SetEnvironmentVariable("VITOMIR_STREAM_NEAR", before); }
    }
}
