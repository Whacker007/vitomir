// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Control;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The program's pause menu and Controls page on the one loop (<see cref="ProgramMenus"/>), for a game
/// whose manifest asks (<c>"menus": "program"</c>): Escape opens the pause menu over the game's screens and the screens hold the
/// world's time while it is open; every event but the window's goes to the menu; Resume and the menu's back close it, Quit ends the
/// run; Controls opens the page with the actions the game lists (its <see cref="IGameControls"/>), and OK hands the game its
/// options and keeps the page's own values in the program's settings. The manifest's field is read and checked.
/// </summary>
public sealed class ProgramMenusTests
{
    /// <summary>A game's part of the page: two actions listed, no options of its own, its OKs counted.</summary>
    sealed class Game : IGameControls
    {
        public int Accepted;
        public ControlsActions Actions { get; } = new([new ActionRow("forward", "Walk Forward"), new ActionRow("menu", "Menu")], "", [], []);
        public string Note => "the game's note";
        public IControlsOptions? OpenOptions() => null;
        public void Accept(IControlsOptions? options) => Accepted++;
    }

    static ScreenService Screens() => new(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));

    static LoopInput Down(int code) => new(LoopInputKind.KeyDown) { Code = code };

    static (ProgramMenus Menus, Game Game, List<int> Quits, PlatformSettings Settings) Made()
    {
        var game = new Game();
        var quits = new List<int>();
        var settings = new PlatformSettings();
        return (new ProgramMenus(Screens(), settings, () => game, quits.Add), game, quits, settings);
    }

    /// <summary>Works the menu's piece <paramref name="id"/> as the keyboard does (its focus, then Enter), and answers the frame.</summary>
    static void Work(ProgramMenus menus, string id)
    {
        var top = menus.Menus.Top!;
        top.SetFocus(top.Find(id));
        Assert.True(menus.Hear(Down(LoopScancode.Return), pointerFree: true));
        menus.Dispatch();
    }

    [Fact]
    public void Escape_opens_the_pause_menu_over_the_game_s_screens_and_the_world_waits_until_it_closes()
    {
        var (menus, _, quits, _) = Made();
        Assert.False(menus.Pauses);
        Assert.False(menus.Hear(Down(LoopScancode.W), pointerFree: false));          // the game's, with nothing open
        Assert.True(menus.Hear(Down(LoopScancode.Escape), pointerFree: false));
        Assert.True(menus.Menus.Open);
        Assert.True(menus.Pauses);                                                    // the game holds its world's time
        Assert.True(menus.Modal);                                                     // and gives the pointer back
        Assert.Single(menus.Draw(new UiMetrics(1280, 720)));                          // no screen of the game's open: the menu alone
        Assert.True(menus.Hear(Down(LoopScancode.W), pointerFree: false));           // the menu's while it is open
        Assert.False(menus.Hear(new LoopInput(LoopInputKind.FocusLost), pointerFree: false));   // the window's own go to the game
        // The menu's back (Escape) is Resume.
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        menus.Dispatch();
        Assert.False(menus.Menus.Open);
        Assert.False(menus.Pauses);
        Assert.False(menus.Modal);
        Assert.Empty(menus.Draw(new UiMetrics(1280, 720)));
        Assert.Empty(quits);
    }

    [Fact]
    public void Resume_closes_the_menu_and_Quit_ends_the_run()
    {
        var (menus, _, quits, _) = Made();
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Work(menus, "resume");
        Assert.False(menus.Menus.Open);
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Work(menus, "quit");
        Assert.False(menus.Menus.Open);
        Assert.Equal([0], quits);
    }

    [Fact]
    public void The_Controls_page_lists_the_game_s_actions_and_OK_hands_the_game_its_part_and_keeps_the_page_s_own()
    {
        var (menus, game, _, settings) = Made();
        int saved = 0;
        menus.Saved = () => saved++;    // what the program does once the page is saved (the reimagined campaign's bindings made anew)
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Work(menus, "controls");
        var page = Assert.IsType<ControlsPage>(menus.Menus.Page);
        Assert.Equal("Walk Forward", page.Label("forward"));
        Assert.Contains("forward", page.MainActions());
        Assert.Null(menus.Menus.PageOptions);                                          // the game sets no options of its own in
        Work(menus, "ok");
        Assert.Null(menus.Menus.Page);                                                 // back to the pause menu
        Assert.True(menus.Menus.Open);
        Assert.Equal(1, game.Accepted);
        Assert.Equal(1, saved);
        Assert.Equal(PlatformSettings.DefaultBindings().Count, settings.Bindings.Count);
    }

    [Fact]
    public void A_game_with_no_controls_of_its_own_gets_every_action_named_from_its_identifier()
    {
        var settings = new PlatformSettings();
        var menus = new ProgramMenus(Screens(), settings, () => null, _ => { });
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Work(menus, "controls");
        var page = Assert.IsType<ControlsPage>(menus.Menus.Page);
        Assert.Equal(ControlsActions.None, page.Listed);
        Assert.Equal("Quick Save", page.Label("quickSave"));
    }

    [Fact]
    public void The_Graphics_page_shows_each_change_at_once_puts_it_back_on_Cancel_and_keeps_it_on_OK()
    {
        var (menus, _, _, settings) = Made();
        // No rows given (a test's, a host with no look): no Graphics button.
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Assert.False(menus.Menus.Top!.Find("graphics")!.Shown);
        menus.Menus.Close();
        var drawn = new Render.GraphicsChoice { AntiAliasing = "fxaa" };
        var shown = new List<Render.GraphicsChoice>();
        menus.Menus.GraphicsNow = () => drawn;
        menus.Menus.GraphicsPreview = g => { shown.Add(g); drawn = g; };
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Work(menus, "graphics");
        var page = Assert.IsType<GraphicsPage>(menus.Menus.Graphics);
        menus.Draw(new UiMetrics(1280, 720));   // a picture drawn before the player works it
        Assert.Equal("Off (Default)", page.Data.Text("anisotropy"));   // the 1.1 look's own, marked (no defaults given)
        Assert.Equal("Off (Default)|2x|4x|8x|16x", page.Data.Text("anisotropyOptions"));
        Assert.Equal("FXAA", page.Data.Text("antiAliasing"));
        // A row stepped: shown at once.
        var top = menus.Menus.Top!;
        top.SetFocus(top.Find("anisotropy"));
        menus.Hear(Down(LoopScancode.Right), pointerFree: true);
        menus.Dispatch();
        Assert.Equal(new Render.GraphicsChoice { Anisotropy = 2, AntiAliasing = "fxaa" }, shown[^1]);
        // Cancel: what was drawn when the page opened, and nothing kept.
        Work(menus, "cancel");
        Assert.Null(menus.Menus.Graphics);
        Assert.Equal(new Render.GraphicsChoice { AntiAliasing = "fxaa" }, shown[^1]);
        Assert.Null(settings.Anisotropy);
        Assert.True(menus.Menus.Open);   // back on the pause menu
        // Again: two steps (2x, 4x), then OK keeps the rows in the settings.
        Work(menus, "graphics");
        menus.Draw(new UiMetrics(1280, 720));
        top = menus.Menus.Top!;
        top.SetFocus(top.Find("anisotropy"));
        for (int i = 0; i < 2; i++) { menus.Hear(Down(LoopScancode.Right), pointerFree: true); menus.Dispatch(); }
        Work(menus, "ok");
        Assert.Null(menus.Menus.Graphics);
        Assert.Equal((4, "fxaa"), (settings.Anisotropy, settings.AntiAliasing));
        Assert.Equal(new Render.GraphicsChoice { Anisotropy = 4, AntiAliasing = "fxaa" }, drawn);
        // The page left open as the menu closes: as Cancel.
        Work(menus, "graphics");
        menus.Draw(new UiMetrics(1280, 720));
        top = menus.Menus.Top!;
        top.SetFocus(top.Find("bloom"));
        menus.Hear(Down(LoopScancode.Right), pointerFree: true);
        menus.Dispatch();
        Assert.Equal(25, drawn.BloomPercent);
        menus.Menus.Close();
        Assert.Null(drawn.BloomPercent);
    }

    [Fact]
    public void A_manifest_asks_for_the_program_s_menus_by_its_field_and_a_wrong_value_is_a_problem()
    {
        static string Text(string menus) =>
            $$"""{ "id": "m", "name": "M", "version": "1.0.0", "platform": "2.0.0", "kind": "rules"{{menus}} }""";
        var problems = new List<string>();
        Assert.True(ModuleManifest.Parse(Text(", \"menus\": \"program\""), "m", problems)!.ProgramMenus);
        Assert.False(ModuleManifest.Parse(Text(""), "m", problems)!.ProgramMenus);
        Assert.Empty(problems);
        Assert.Null(ModuleManifest.Parse(Text(", \"menus\": \"own\""), "m", problems));
        Assert.Contains("'menus' is 'own'", Assert.Single(problems));
        Assert.True(ProgramMenus.Asked([ModuleManifest.Parse(Text(", \"menus\": \"program\""), "m", [])!, ModuleManifest.Parse(Text(""), "m", [])!]));
        // The program's own games: the Classic game keeps 1.1's menus; nothing of its asks.
        var classic = ModuleManifest.Read(Path.Combine(ModuleLoader.ProgramModules, "Classic"), problems)!;
        Assert.False(classic.ProgramMenus);
    }

    /// <summary>The window's modes as a host gives them, for the Display page: what was asked, kept.</summary>
    sealed class Modes : Hosting.IWindowModes
    {
        public int Row = Windowing.WindowModes.Borderless;
        public List<(int Row, int Width, int Height)> Asked = [];
        public int Mode() => Row;
        public IReadOnlyList<(int Width, int Height)> ModesFor(int row) =>
            row == Windowing.WindowModes.Borderless ? [(7680, 1440)] : [(1280, 720), (1920, 1080), (2560, 1440)];
        public (int Width, int Height) CurrentFor(int row) => row == Windowing.WindowModes.Borderless ? (7680, 1440) : (1920, 1080);
        public bool SetDisplay(int row, int width, int height) { Asked.Add((row, width, height)); Row = row; return true; }
        public bool IsFull => Row >= Windowing.WindowModes.Borderless;
        public (int Width, int Height) Current() => (7680, 1440);
        public (int Width, int Height)? Desktop() => (7680, 1440);
        public IReadOnlyList<(int Width, int Height)>? FullModes() => null;
        public bool SetFullMode(int width, int height) => false;
        public (int Width, int Height) WindowSize() => (7680, 1440);
        public bool SetWindowSize(int width, int height) => false;
    }

    [Fact]
    public void The_Display_page_lists_a_modes_sizes_and_sets_the_window_on_OK_only()
    {
        // A first start on a three-screen desktop: borderless full screen at its 7680 x 1440 (a request of the levels', his).
        var (menus, _, _, _) = Made();
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        Assert.False(menus.Menus.Top!.Find("display")!.Shown);          // no window's modes given: no Display button
        menus.Menus.Close();
        var modes = new Modes();
        menus.Menus.DisplayModes = () => modes;
        menus.Hear(Down(LoopScancode.Escape), pointerFree: false);
        menus.Draw(new UiMetrics(1280, 720));
        Assert.True(menus.Menus.Top!.Find("display")!.Shown);
        Work(menus, "display");
        var page = Assert.IsType<DisplayPage>(menus.Menus.Display);
        menus.Draw(new UiMetrics(1280, 720));
        var d = page.Screen.Data;
        Assert.Equal("Window|Borderless Window|Borderless Full Screen|Full Screen", d.Text("displayModeOptions"));
        Assert.Equal("Borderless Full Screen", d.Text("displayMode"));
        Assert.Equal("7680 x 1440", d.Text("resolution"));
        // Window chosen: its sizes listed, its own size now chosen; nothing is done to the window yet.
        d.Set("displayMode", "Window");
        page.Handle("modeChanged");
        Assert.Equal("1280 x 720|1920 x 1080|2560 x 1440", d.Text("resolutionOptions"));
        Assert.Equal("1920 x 1080", d.Text("resolution"));
        d.Set("resolution", "2560 x 1440");
        page.Handle("changed");
        Assert.Empty(modes.Asked);
        // Cancel: the window as it was.
        Work(menus, "cancel");
        Assert.Null(menus.Menus.Display);
        Assert.Empty(modes.Asked);
        Assert.True(menus.Menus.Open);                                   // back on the pause menu
        // Again, and OK: the window is asked for the mode and the size chosen.
        Work(menus, "display");
        page = menus.Menus.Display!;
        page.Screen.Data.Set("displayMode", "Window");
        page.Handle("modeChanged");
        page.Screen.Data.Set("resolution", "2560 x 1440");
        page.Handle("changed");
        Work(menus, "ok");
        Assert.Null(menus.Menus.Display);
        Assert.Equal([(Windowing.WindowModes.Window, 2560, 1440)], modes.Asked);
    }
}
