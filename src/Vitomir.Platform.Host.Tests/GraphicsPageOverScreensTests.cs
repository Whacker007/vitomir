// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The program's Graphics page over a game's own interface (<see cref="GraphicsPageOverScreens"/>; 2.0, Q328 and Q334): opened where
/// 1.1's Advanced display screen was, as one of the screens the game draws over its interface and gives the input first; each change
/// shown at once, Escape putting back what was drawn, OK keeping the rows in the program's settings.
/// </summary>
public sealed class GraphicsPageOverScreensTests
{
    static LoopInput Down(int code) => new(LoopInputKind.KeyDown) { Code = code };

    [Fact]
    public void The_page_opens_over_the_game_s_screens_shows_each_change_and_keeps_its_rows_on_OK()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "Modules", "Enhanced")));
        var settings = new PlatformSettings();
        var drawn = new Render.GraphicsChoice { AntiAliasing = "fxaa" };
        var shown = new List<Render.GraphicsChoice>();
        var page = new GraphicsPageOverScreens(screens, settings, () => drawn, g => { shown.Add(g); drawn = g; });
        Assert.False(page.IsOpen);
        Assert.True(page.Open());
        Assert.True(page.IsOpen);
        Assert.True(page.Open());                                    // open already: the same page
        var open = Assert.Single(screens.Opened);
        Assert.Equal(GraphicsPageOverScreens.Id, open.Id);
        Assert.True(screens.Pauses);                                 // the game's clock waits while it is open
        Assert.Equal("FXAA", open.Data.Text("antiAliasing"));
        screens.Draw(new UiMetrics(1280, 720));
        // The first row has the keys as it opens: Right steps it (from Off (Default) to 2x), shown at once.
        Assert.True(screens.Hear(Down(LoopScancode.Right), pointerFree: true));
        screens.Dispatch();
        Assert.Equal(new Render.GraphicsChoice { Anisotropy = 2, AntiAliasing = "fxaa" }, drawn);
        // Escape: Cancel, what was drawn put back, the page closed, nothing kept.
        screens.Hear(Down(LoopScancode.Escape), pointerFree: true);
        screens.Dispatch();
        Assert.False(page.IsOpen);
        Assert.Empty(screens.Opened);
        Assert.Equal(new Render.GraphicsChoice { AntiAliasing = "fxaa" }, drawn);
        Assert.Null(settings.Anisotropy);
        // Again: a step, then OK (Enter on it): kept in the settings.
        Assert.True(page.Open());
        screens.Draw(new UiMetrics(1280, 720));
        screens.Hear(Down(LoopScancode.Right), pointerFree: true);
        screens.Hear(Down(LoopScancode.Right), pointerFree: true);
        for (int i = 0; i < 10; i++) screens.Hear(Down(LoopScancode.Tab), pointerFree: true);   // past the eight rows, Defaults and Cancel
        screens.Hear(Down(LoopScancode.Return), pointerFree: true);
        screens.Dispatch();
        Assert.False(page.IsOpen);
        Assert.Equal((4, "fxaa"), (settings.Anisotropy, settings.AntiAliasing));
        Assert.Equal(new Render.GraphicsChoice { Anisotropy = 4, AntiAliasing = "fxaa" }, drawn);
    }

    /// <summary>
    /// Each look's page lists only what it draws (Q390): the 1.1 look (the Classic game) has no temporal pass, so
    /// its anti-aliasing list is Off and FXAA, a "temporal" kept from an older setting shows as FXAA (what it draws), and its hint names no
    /// other game; the modern look lists Temporal too, and its hint says which two rows it does not draw.
    /// </summary>
    [Fact]
    public void Each_look_s_page_lists_only_the_anti_aliasing_it_draws()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "Modules", "Enhanced")));
        var drawn = new Render.GraphicsChoice { AntiAliasing = "temporal" };
        var classic = new GraphicsPageOverScreens(screens, new PlatformSettings(), () => drawn, g => drawn = g);
        Assert.True(classic.Open());
        var open = Assert.Single(screens.Opened);
        Assert.Equal("Off (Default)|FXAA", open.Data.Text("antiAliasingOptions"));
        Assert.Equal("FXAA", open.Data.Text("antiAliasing"));
        Assert.DoesNotContain("game", open.Data.Text("hint"));
        screens.Hear(Down(LoopScancode.Escape), pointerFree: true);
        screens.Dispatch();
        Assert.Empty(screens.Opened);

        var modern = new GraphicsPageOverScreens(screens, new PlatformSettings(), () => drawn, g => drawn = g, modernLook: () => true);
        Assert.True(modern.Open());
        open = Assert.Single(screens.Opened);
        Assert.Equal("Off (Default)|FXAA|Temporal", open.Data.Text("antiAliasingOptions"));
        Assert.Equal("Temporal", open.Data.Text("antiAliasing"));
        Assert.Contains("Multisampling and Draw Distance have no effect in this game.", open.Data.Text("hint"));
    }

    /// <summary>
    /// The page's rows are drop-down lists: each lists its values, the look's own marked "(Default)" (the 1.1 look's
    /// unless the program gives another, the modern look's from its quality preset). A click opens the list, a click on an option chooses it
    /// and shows it at once; choosing the "(Default)" one keeps the row at the look's own (null).
    /// </summary>
    [Fact]
    public void Each_row_is_a_drop_down_its_look_s_own_value_marked_default_and_a_click_on_an_option_chooses_it()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "Modules", "Enhanced")));
        var drawn = new Render.GraphicsChoice();
        var modern = Render.GraphicsChoice.OneOneLook with { Anisotropy = 16, AmbientOcclusion = "half", AntiAliasing = "fxaa", BloomPercent = 50 };
        var page = new GraphicsPageOverScreens(screens, new PlatformSettings(), () => drawn, g => drawn = g, defaults: () => modern);
        Assert.True(page.Open());
        var open = Assert.Single(screens.Opened);
        Assert.Equal("Off|2x|4x|8x|16x (Default)", open.Data.Text("anisotropyOptions"));
        Assert.Equal("Off|Half (Default)|Full", open.Data.Text("ambientOcclusionOptions"));
        Assert.Equal("Off|25%|50% (Default)|75%|100%", open.Data.Text("bloomOptions"));
        Assert.Equal("100% (Default)|125%|150%|200%|250%|300%|400%", open.Data.Text("drawDistanceOptions"));
        Assert.Equal("16x (Default)", open.Data.Text("anisotropy"));
        screens.Draw(new UiMetrics(1280, 720));
        var screen = screens.Input!;
        var af = Assert.IsType<Dropdown>(screen.Find("anisotropy"));
        var at = screen.Metrics.ToPixels(af.Rect);
        LoopInput Press(LoopInputKind kind, float x, float y) => new(kind) { Code = LoopButton.Left, X = x, Y = y };
        void Click(float x, float y)
        {
            screens.Hear(new LoopInput(LoopInputKind.PointerMove) { X = x, Y = y }, pointerFree: true);
            screens.Hear(Press(LoopInputKind.ButtonDown, x, y), pointerFree: true);
            screens.Hear(Press(LoopInputKind.ButtonUp, x, y), pointerFree: true);
            screens.Dispatch();
        }
        Click(at.X + at.Width / 2, at.Y + at.Height / 2);
        Assert.Same(af, screen.OpenList);
        // The third option (4x), a click in its row.
        var list = screen.Metrics.ToPixels(screen.ListRect);
        float row = af.RowHeight * screen.Metrics.Pixel, top = list.Y + 4f * screen.Metrics.Pixel;
        Click(list.X + list.Width / 2, top + 2.5f * row);
        Assert.Null(screen.OpenList);
        Assert.Equal(4, drawn.Anisotropy);
        // The "(Default)" one: the look's own again (null).
        Click(at.X + at.Width / 2, at.Y + at.Height / 2);
        Click(list.X + list.Width / 2, top + 4.5f * row);
        Assert.Null(drawn.Anisotropy);
        // A click outside the open list closes it and changes nothing.
        Click(at.X + at.Width / 2, at.Y + at.Height / 2);
        Click(5, 5);
        Assert.Null(screen.OpenList);
        Assert.Null(drawn.Anisotropy);
    }
}
