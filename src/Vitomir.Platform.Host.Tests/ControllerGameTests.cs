// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using Vitomir.Platform.Assets;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// <b>A controller in the Classic game</b> (Vitomir's own; GitHub #21), through the platform's program in a window: a gamepad's
/// events, pushed by the harness as SDL's own, reach the game's bindings. With nothing bound a gamepad does nothing; with its
/// bottom face button (<c>Pad A</c>) or the left stick pushed down (<c>Pad LS Down</c>) bound to Skip Line, each press skips a
/// line of a conversation, as Space does.
/// </summary>
public sealed class ControllerGameTests
{
    static readonly string Here = AppContext.BaseDirectory;
    static string Platform => Path.Combine(Here, OperatingSystem.IsWindows() ? "vitomir-platform.exe" : "vitomir-platform");

    /// <summary>A run of a 28-line conversation with no replies; the harness's steps; how many lines were begun.</summary>
    static int Lines(string game, string folder, string? keys, string steps)
    {
        var (logged, output) = Run(game, folder, keys, steps, talk: true);
        static int Begun(string text) => text.Split('\n').Count(l => l.Contains("talk: <", StringComparison.Ordinal));
        string said = Begun(logged) > 0 ? logged : output;
        int lines = Begun(said);
        Assert.True(lines > 0, "no line of the conversation began:\n" + said[Math.Max(0, said.Length - 3000)..]);
        return lines;
    }

    /// <summary>A run in the first level (with the conversation, or none): what the program said, in its log and in its output.</summary>
    static (string Log, string Output) Run(string game, string folder, string? keys, string steps, bool talk, int frames = 160)
    {
        string user = Path.Combine(folder, "user-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(user, "Modules", "classic"));
        // Subtitles on: a line with a recording is shown, and so said in the log, only with them (the original's option, off by
        // default; a machine without the voices shows every line whatever it is).
        File.WriteAllText(Path.Combine(user, "Modules", "classic", "vitomir.ini"),
                          "[options]\nForceSubtitles = 1\n" + (keys is null ? "" : "[keys]\n" + keys + "\n"));
        // The program's log as well as what it printed (its output and its errors), whichever holds the game's lines.
        string log = Path.Combine(folder, $"platform-{Guid.NewGuid():N}.log");
        var start = new ProcessStartInfo(Platform) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = folder };
        foreach (var a in new[] { "--game", "classic", "--developer", "--oneone", game, "--log-file", log, "--player", "--size", "640x480",
                                  "--frame-ms", "33", "--frames", frames.ToString(System.Globalization.CultureInfo.InvariantCulture), "--mute", "--no-video" })
            start.ArgumentList.Add(a);
        if (talk) { start.ArgumentList.Add("--talk"); start.ArgumentList.Add("8_4_Visit"); }
        start.ArgumentList.Add("--ui-click");
        start.ArgumentList.Add(steps);
        start.Environment["VITOMIR_USERDATA"] = user;
        start.Environment["SDL_AUDIODRIVER"] = "dummy";
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("DISPLAY") is null
            && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is null && Environment.GetEnvironmentVariable("SDL_VIDEO_DRIVER") is null)
            start.Environment["SDL_VIDEO_DRIVER"] = "offscreen";
        using var p = new Process { StartInfo = start };
        var err = new System.Text.StringBuilder();
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (err) err.AppendLine(e.Data); };
        p.Start();
        p.BeginErrorReadLine();
        string output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        lock (err) output += "\n" + err;
        Assert.True(p.ExitCode == 0, output);
        return (File.Exists(log) ? File.ReadAllText(log) : "", output);
    }

    [Fact]
    public void A_gamepads_button_and_stick_skip_lines_once_bound_and_do_nothing_before()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-controller-{Guid.NewGuid():N}")).FullName;
        try
        {
            const string presses = "wait:60;pad:0;wait:10;pad:0;wait:10;pad:0;wait:10";
            const string pushes = "wait:60;axis:1=0.9;wait:4;axis:1=0;wait:6;axis:1=0.9;wait:4;axis:1=0.1;wait:6;axis:1=0.8;wait:4;axis:1=0;wait:6";
            // Unbound, the presses skip nothing: the lines begun are the conversation's own pace (one where there are no voices,
            // more where the voices are short). Bound, the three presses or pushes each begin one more.
            int unbound = Lines(game!, folder, null, presses);
            int pressed = Lines(game!, folder, "skipline = Space, Pad A", presses);
            int pushed = Lines(game!, folder, "skipline = Space, Pad LS Down", pushes);
            Assert.True(pressed >= unbound + 2, $"Pad A on Skip Line: {pressed} lines begun, {unbound} with nothing bound");
            Assert.True(pushed >= unbound + 2, $"the stick on Skip Line: {pushed} lines begun, {unbound} with nothing bound");
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// <b>A long press and a pair</b> (Vitomir's own; GitHub #21): <c>Hold Pad Y</c> on Skip Line skips nothing tapped and a line each
    /// time Y is held its half second; <c>Pad LB+Pad A</c> skips nothing for A alone and a line for each A pressed with LB held.
    /// </summary>
    [Fact]
    public void A_long_press_acts_only_held_and_a_pair_only_with_its_other_button_held()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-controller-{Guid.NewGuid():N}")).FullName;
        try
        {
            const string taps = "wait:60;pad:3;wait:10;pad:3;wait:10;pad:3;wait:10";
            const string holds = "wait:60;paddown:3;wait:20;padup:3;wait:10;paddown:3;wait:20;padup:3;wait:10;paddown:3;wait:20;padup:3;wait:10";
            const string alone = "wait:60;pad:0;wait:10;pad:0;wait:10;pad:0;wait:10";
            const string withLb = "wait:60;paddown:9;wait:2;pad:0;wait:10;pad:0;wait:10;pad:0;wait:3;padup:9;wait:10";
            int unbound = Lines(game!, folder, null, taps);
            int tapped = Lines(game!, folder, "skipline = Space, Hold Pad Y", taps);
            int held = Lines(game!, folder, "skipline = Space, Hold Pad Y", holds);
            int single = Lines(game!, folder, "skipline = Space, Pad LB+Pad A", alone);
            int paired = Lines(game!, folder, "skipline = Space, Pad LB+Pad A", withLb);
            Assert.True(tapped <= unbound, $"Y tapped with Hold Pad Y bound: {tapped} lines begun, {unbound} with nothing bound");
            Assert.True(held >= unbound + 2, $"Y held with Hold Pad Y bound: {held} lines begun, {unbound} with nothing bound");
            Assert.True(single <= unbound, $"A alone with Pad LB+Pad A bound: {single} lines begun, {unbound} with nothing bound");
            Assert.True(paired >= unbound + 2, $"A with LB held, Pad LB+Pad A bound: {paired} lines begun, {unbound} with nothing bound");
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// <b>The center aim</b> (Vitomir's own; GitHub #21): a controller's Act pressed with the pointer where the mouse left it clicks at
    /// the middle of the world's view, not there; the camera stick begins the aim too; and moving the mouse ends it.
    /// </summary>
    [Fact]
    public void A_controllers_click_is_at_the_middle_and_the_mouse_takes_the_pointer_back()
    {
        var game = GameInstall.Locate();
        Assert.SkipWhen(game is null, "the 1.1 install is not here (VTMR_GAME_DIR)");
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-controller-{Guid.NewGuid():N}")).FullName;
        try
        {
            static string Said((string Log, string Output) run) => run.Log + "\n" + run.Output;
            string clicked = Said(Run(game!, folder, "act = Left Click, Pad A", "wait:60;move:560,300;wait:5;pad:0;wait:20", talk: false, frames: 100));
            Assert.Contains("center aim on (a controller)", clicked);
            string stick = Said(Run(game!, folder, "act = Left Click, Pad A\n[controller]\ncamera = right",
                                    "wait:60;move:560,300;wait:5;axis:2=0.9;wait:10;axis:2=0;wait:3;move:200,150;wait:10", talk: false, frames: 110));
            int on = stick.IndexOf("center aim on (a controller)", StringComparison.Ordinal);
            Assert.True(on >= 0, "the camera stick began no center aim:\n" + stick[Math.Max(0, stick.Length - 3000)..]);
            Assert.True(stick.IndexOf("center aim off (the mouse moved the cursor)", on, StringComparison.Ordinal) > on, "the mouse did not end it");
            // With nothing bound, a controller's stick and buttons leave the pointer to the mouse.
            string none = Said(Run(game!, folder, null, "wait:60;move:560,300;wait:5;pad:0;axis:2=0.9;wait:10;axis:2=0;wait:10", talk: false, frames: 100));
            Assert.DoesNotContain("center aim on", none);
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
