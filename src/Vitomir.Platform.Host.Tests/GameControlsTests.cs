// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The controls are each game's own (Whacker007's words: *"Platform wide settings should be very limited and truly
/// apply to all modules and functionality"*): the bindings, the mouse's sensitivity and inverting the view, which the program's
/// Controls page edits for the game that asks for the program's menus, are kept in that game's own folder of the user folder
/// (<c>Modules\&lt;game&gt;\controls.json</c>), not the program's <c>settings.json</c>. The one set the program's file kept until 2.0
/// was the 1.x program's own play's: a start takes it out of the file with that play's other settings, once, and gives it to no
/// game. The interface's scale stays the program's (it sizes the platform's own screens in every game). A load with no game (a
/// tool's, a test's) keeps them in the program's file as before.
/// </summary>
public sealed class GameControlsTests : IDisposable
{
    readonly string user = Path.Combine(Path.GetTempPath(), $"vitomir-gamecontrols-{Guid.NewGuid():N}");
    string Program => Path.Combine(user, "settings.json");
    string Own(string game) => PlatformSettings.ControlsPathFor(Program, game);

    public GameControlsTests() => Directory.CreateDirectory(user);

    public void Dispose()
    {
        if (Directory.Exists(user)) Directory.Delete(user, recursive: true);
    }

    void ProgramFile(string text)
    {
        File.WriteAllText(Program, text);
        File.SetLastWriteTimeUtc(Program, DateTime.UtcNow.AddSeconds(5));
    }

    const string Kept = """
        {
          "settingsVersion": 5,
          "vSync": false,
          "interfaceScale": 1.25,
          "mouseSensitivity": 0.005,
          "invertY": true,
          "bindings": { "forward": ["Up"], "jump": ["J"] }
        }
        """;

    [Fact]
    public void A_file_from_before_2_0_loses_the_old_play_s_controls_and_settings_once_and_keeps_the_program_s_own()
    {
        ProgramFile(Kept.Replace("\"vSync\": false,", "\"vSync\": false,\n  \"modelsFolder\": \"the models\",\n  \"turnHeadRate\": 300,", StringComparison.Ordinal));
        var said = new List<string>();
        var classic = PlatformSettings.Load(Program, said.Add, "classic");
        Assert.Equal(Own("classic"), classic.ControlsPath);
        Assert.Equal(["W"], classic.Bindings["forward"]);   // the game's own: the defaults (it has no file)
        Assert.False(classic.InvertY);
        Assert.Null(classic.Unknown);
        Assert.Single(said, l => l.Contains("6 settings of the 1.x program's own play taken out", StringComparison.Ordinal));
        // Written at once without them: the program's own kept, its version the current one; no game given the old controls.
        var program = (JsonObject)JsonNode.Parse(File.ReadAllText(Program))!;
        foreach (var name in PlatformSettings.ControlNames.Concat(["modelsFolder", "turnHeadRate", "vSync"])) Assert.False(program.ContainsKey(name), name);
        Assert.Equal(1.25f, program["interfaceScale"]!.GetValue<float>());
        Assert.Equal(PlatformSettings.CurrentVersion, program["settingsVersion"]!.GetValue<int>());
        Assert.False(Directory.Exists(Path.Combine(user, "Modules")));
        Assert.Equal(1.25f, classic.InterfaceScale);

        // Once: the next start has nothing to take out, and a game that asks for the program's menus starts from its defaults.
        said.Clear();
        var other = PlatformSettings.Load(Program, said.Add, "other");
        Assert.Empty(said);
        Assert.Equal(["W"], other.Bindings["forward"]);
        Assert.Equal(0.0022f, other.MouseSensitivity);
    }

    /// <summary>
    /// A file of 2.0's first candidates (version 6) loses the window's, the picture's, the GPU's, the quality's, VSync's and the frame
    /// cap's settings once (each game's window file keeps its own), and keeps everything else, a later build's setting too.
    /// </summary>
    [Fact]
    public void A_version_6_file_loses_the_window_s_and_the_picture_s_settings_once()
    {
        ProgramFile("""
            {
              "settingsVersion": 6,
              "window": "centered", "windowWidth": 2560, "windowHeight": 1440, "pictureWidth": 2560, "pictureHeight": 1440,
              "driver": "", "quality": "", "vSync": true, "frameCap": 0,
              "interfaceScale": 1.25, "anisotropy": 8, "aLaterBuildsSetting": 7
            }
            """);
        var said = new List<string>();
        var s = PlatformSettings.Load(Program, said.Add, "classic");
        Assert.Single(said, l => l.Contains("9 settings of the window and the picture taken out", StringComparison.Ordinal));
        var program = (JsonObject)JsonNode.Parse(File.ReadAllText(Program))!;
        foreach (var name in PlatformSettings.MovedToTheGames) Assert.False(program.ContainsKey(name), name);
        Assert.Equal(7, program["aLaterBuildsSetting"]!.GetValue<int>());
        Assert.Equal(8, program["anisotropy"]!.GetValue<int>());
        Assert.Equal(PlatformSettings.CurrentVersion, program["settingsVersion"]!.GetValue<int>());
        Assert.Equal(1.25f, s.InterfaceScale);
        said.Clear();
        PlatformSettings.Load(Program, said.Add, "classic");
        Assert.Empty(said);
    }

    [Fact]
    public void A_later_build_s_setting_survives_a_save_here()
    {
        ProgramFile($$"""{ "settingsVersion": {{PlatformSettings.CurrentVersion}}, "interfaceScale": 1.5, "aLaterBuildsSetting": 7 }""");
        var s = PlatformSettings.Load(Program, null, "classic");
        Assert.True(s.Unknown is { } kept && kept.ContainsKey("aLaterBuildsSetting"));
        s.Save(Program);
        Assert.Contains("\"aLaterBuildsSetting\": 7", File.ReadAllText(Program), StringComparison.Ordinal);
    }

    [Fact]
    public void Each_game_keeps_its_own_changes()
    {
        var one = PlatformSettings.Load(Program, null, "one");
        one.Bindings["jump"] = ["K"];
        one.MouseSensitivity = 0.001f;
        one.Save(Program);
        var two = PlatformSettings.Load(Program, null, "two");
        Assert.Equal(["Space"], two.Bindings["jump"]);
        two.InvertY = true;
        two.Save(Program);

        var oneAgain = PlatformSettings.Load(Program, null, "one");
        Assert.Equal(["K"], oneAgain.Bindings["jump"]);
        Assert.Equal((0.001f, false), (oneAgain.MouseSensitivity, oneAgain.InvertY));
        var twoAgain = PlatformSettings.Load(Program, null, "two");
        Assert.Equal(["Space"], twoAgain.Bindings["jump"]);
        Assert.True(twoAgain.InvertY);
        Assert.DoesNotContain("bindings", File.ReadAllText(Program), StringComparison.Ordinal);
    }

    [Fact]
    public void A_game_s_own_file_is_never_overwritten_by_the_program_s_old_one()
    {
        var mine = PlatformSettings.Load(Program, null, "reimagined");
        mine.Bindings["jump"] = ["L"];
        mine.Save(Program);
        ProgramFile(Kept);   // an older build saved its set since
        Assert.Equal(["L"], PlatformSettings.Load(Program, null, "reimagined").Bindings["jump"]);
        Assert.DoesNotContain("bindings", File.ReadAllText(Program), StringComparison.Ordinal);
    }

    [Fact]
    public void A_load_with_no_game_keeps_them_in_the_program_s_file()
    {
        ProgramFile(Kept);
        var s = PlatformSettings.Load(Program);
        Assert.Null(s.ControlsPath);
        Assert.Equal(["Up"], s.Bindings["forward"]);
        s.Save(Program);
        Assert.Contains("\"bindings\"", File.ReadAllText(Program), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(user, "Modules", "reimagined")) && File.Exists(Own("reimagined")));
    }
}
