// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Windowing;

namespace Vitomir.Platform.Host.Tests;

/// <summary>How a game on the program's loop asks for its window: the platform's, kept in the game's window file, and the switches.</summary>
public sealed class LoopWindowTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "vitomir-loopwindow-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    Hosting.WindowAsk Ask(PlatformSettings settings, string[] args, bool kept = false)
    {
        Directory.CreateDirectory(root);
        string windowFile = Path.Combine(root, "Games", "reimagined", GameWindowSettings.FileName);
        if (kept) { Directory.CreateDirectory(Path.GetDirectoryName(windowFile)!); File.WriteAllText(windowFile, "{ }"); }
        using var log = new HostLog(Path.Combine(root, "test.log"));
        return new ProgramPlay(new Cli(args), settings, log).WindowAsk(false, new GameWindowSettings(windowFile));
    }

    [Fact]
    public void The_window_is_the_game_s_window_file_s_and_the_switches_name_a_size()
    {
        // A first start, or a window kept: the platform's own window (its file read by the host), no size of the program's settings.
        foreach (bool kept in new[] { false, true })
        {
            var plain = Ask(new PlatformSettings(), [], kept);
            Assert.Null(plain.Borderless);
            Assert.False(plain.Windowed);
            Assert.False(plain.SizeGiven);
        }
        // --centered WxH: no title bar on the display's whole bounds, the taskbar ignored; --windowed WxH: a window with its title bar.
        Assert.Equal("1920x1080", Ask(new PlatformSettings(), ["--centered", "1920x1080"]).Borderless);
        var windowed = Ask(new PlatformSettings(), ["--windowed", "1600x900"]);
        Assert.True(windowed.Windowed);
        Assert.Null(windowed.Borderless);
        Assert.Equal((1600, 900), (windowed.Width, windowed.Height));
        Assert.True(Ask(new PlatformSettings(), ["--window"]).Windowed);
    }
}
