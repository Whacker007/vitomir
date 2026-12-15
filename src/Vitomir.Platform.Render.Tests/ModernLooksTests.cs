// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Audio;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render.Characters;
using Vitomir.Platform.Render.Windowing;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The modern look at the services door: the host makes the platform renderer for the first game that
/// asks and keeps it; with no window it draws at the size asked; a window draws one look; a game's ask becomes the renderer's
/// options as the program's own settings made them.
/// </summary>
public sealed class ModernLooksTests
{
    /// <summary>A host with no window whose renderer is made on the test run's one device.</summary>
    sealed class NoWindowHost : SdlHost
    {
        public NoWindowHost() => Windowless = true;
        public int Made { get; private set; }
        public override AudioOutput Speakers(AudioFormat format) => new();
        protected override PlatformRenderer MakeModern(RendererOptions options, nint window, int width, int height)
        {
            Made++;
            return PlatformRenderer.CreateHeadless(width, height, options, Stills.Device());
        }
    }

    [Fact]
    public void The_first_ask_makes_the_look_at_the_size_asked_and_the_rest_have_the_same_one()
    {
        var host = new NoWindowHost();
        try
        {
            IModernLooks looks = host;
            var look = looks.Open(new ModernLookAsk(Quality: "low", PictureWidth: 96, PictureHeight: 64));
            Assert.Same(look, looks.Open(new ModernLookAsk(PictureWidth: 32, PictureHeight: 32)));
            Assert.Equal(1, host.Made);
            Assert.Equal((96, 64), look.PixelSize);
            Assert.Equal(1, look.StillFrames);                               // no level yet
            look.Draw(new FrameView { View = new ViewPoint(Vector3.Zero, 0, 0, 60), StatusLine = "the modern look" });
            string png = Path.Combine(Path.GetTempPath(), $"modern-look-{Guid.NewGuid():N}.png");
            try
            {
                look.SaveScreenshot(png);
                Assert.True(new FileInfo(png).Length > 0);
            }
            finally { File.Delete(png); }
        }
        finally { host.Close(); }
    }

    [Fact]
    public void A_window_draws_one_look_so_the_1_1_look_is_refused_once_the_modern_one_is_open()
    {
        var host = new NoWindowHost();
        try
        {
            ((IModernLooks)host).Open(new ModernLookAsk(Quality: "low", PictureWidth: 32, PictureHeight: 32));
            var e = Assert.Throws<InvalidOperationException>(() => ((IClassicLooks)host).Open(new LookAsk(null, false, false)));
            Assert.Contains("one look", e.Message);
        }
        finally { host.Close(); }
    }

    [Fact]
    public void A_games_ask_becomes_the_renderers_options()
    {
        var plain = PlatformRenderer.OptionsFor(new ModernLookAsk());
        Assert.Equal(new RendererOptions(), plain);
        var o = PlatformRenderer.OptionsFor(new ModernLookAsk("vulkan", "high", false, 1920, 1080, "dusk", 4096,
                                                              new PeopleSkinningAsk(Cull: false, NearMetres: 8, FarMetres: 50, MidEvery: 3, FarEvery: 6)));
        Assert.Equal(("vulkan", "high", false, 1920, 1080, "dusk", 4096), (o.Driver, o.Quality, o.VSync, o.PictureWidth, o.PictureHeight, o.Look, o.CharacterTextureLimit));
        Assert.Equal(new PeopleSkinning { Cull = false, NearMetres = 8, FarMetres = 50, MidEvery = 3, FarEvery = 6 }, o.PeopleSkinning);
        Assert.Same(PeopleSkinning.EveryFrame, PlatformRenderer.OptionsFor(new ModernLookAsk(Skinning: new PeopleSkinningAsk(EveryFrame: true))).PeopleSkinning);
        // The ask's own defaults are the renderer's (a game that says nothing gets what the program's settings give by default).
        Assert.Equal(PeopleSkinning.Default, PlatformRenderer.OptionsFor(new ModernLookAsk(Skinning: new PeopleSkinningAsk())).PeopleSkinning);
    }
}
