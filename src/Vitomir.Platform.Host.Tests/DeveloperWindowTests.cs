// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The developer window (2.0): opened and closed with its key, which the game never hears; its pages listed and
/// chosen; a choice setting the game's state at once, a value read again, a button acting; a row that throws said, the game going on.
/// </summary>
public sealed class DeveloperWindowTests
{
    static LoopInput Down(int code) => new(LoopInputKind.KeyDown) { Code = code };
    static LoopInput Up(int code) => new(LoopInputKind.KeyUp) { Code = code };

    /// <summary>
    /// Over the program's menus (a game played on the program's loop), the open window takes the pointer without pausing: the screens
    /// say Modal, not Pauses, so the game gives the pointer back for it (the campaign held it to steer its view, and the window could
    /// not be clicked) and runs on behind it.
    /// </summary>
    [Fact]
    public void Open_over_the_program_s_menus_it_takes_the_pointer_and_the_game_runs_on()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));
        IScreensOver menus = new ProgramMenus(screens, new PlatformSettings(), () => null, _ => { });
        var window = new DeveloperWindow(_ => { });
        window.Attach(screens);
        window.Add(new DeveloperPage("Program", [new DeveloperValue("Frames", () => "3")]));
        Assert.False(menus.Modal);
        window.Take([Down(DeveloperWindow.Key)]);
        Assert.True(window.IsOpen);
        Assert.True(menus.Modal);
        Assert.True(((IScreensOver)screens).Modal);
        Assert.False(menus.Pauses);
        Assert.True(menus.Hear(new LoopInput(LoopInputKind.PointerMove) { X = 100, Y = 100 }, pointerFree: false));   // the pointer is the window's
        window.Take([Down(DeveloperWindow.Key)]);
        Assert.False(window.IsOpen);
        Assert.False(menus.Modal);
    }

    [Fact]
    public void Its_key_opens_and_closes_it_and_its_rows_read_set_and_act_on_the_game()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));
        var said = new List<string>();
        var window = new DeveloperWindow(said.Add);
        window.Attach(screens);
        bool fog = true;
        int pressed = 0, frames = 3;
        window.Add(new DeveloperPage("Program", [new DeveloperValue("Frames", () => frames.ToString(System.Globalization.CultureInfo.InvariantCulture))]));
        window.Add(new DeveloperPage("World",
        [
            DeveloperChoice.Toggle("Fog", () => fog, v => fog = v),
            new DeveloperButton("Spawn", "Spawn here", () => pressed++),
            new DeveloperValue("Broken", () => throw new InvalidOperationException("no place")),
        ]));
        // The key: the window opens, and the game hears none of it; any other key passes.
        var heard = window.Take([Down(DeveloperWindow.Key), Up(DeveloperWindow.Key), Down(LoopScancode.Grave), Down(LoopScancode.W)]);
        Assert.Equal([Down(LoopScancode.Grave), Down(LoopScancode.W)], heard);   // the key under Escape stays the game's (1.1's console)
        Assert.True(window.IsOpen);
        var open = Assert.Single(screens.Opened);
        Assert.Equal(DeveloperWindow.Id, open.Id);
        Assert.False(screens.Pauses);                                   // the game runs on behind it
        Assert.Equal(2, open.Data.Count("pages"));
        Assert.Equal("Program", open.Data.Text("pageName"));
        // Another page chosen: its rows shown, the choice read from the game.
        Assert.True(window.Choose("world"));
        Assert.Equal("World", open.Data.Text("pageName"));
        Assert.Equal(3, open.Data.Count("rows"));
        screens.Draw(new UiMetrics(1920, 1080));
        // The choice stepped (Tab past Close and the two pages to it): the game's fog off at once.
        for (int i = 0; i < 3; i++) screens.Hear(Down(LoopScancode.Tab), pointerFree: true);
        Assert.True(screens.Hear(Down(LoopScancode.Right), pointerFree: true));
        screens.Dispatch();
        Assert.False(fog);
        // The button pressed (Tab to it, Enter).
        screens.Hear(Down(LoopScancode.Tab), pointerFree: true);
        screens.Hear(Down(LoopScancode.Return), pointerFree: true);
        screens.Dispatch();
        Assert.Equal(1, pressed);
        // The value that throws: said, and the window goes on.
        window.Frame(long.MaxValue / 2);
        Assert.Contains(said, s => s.Contains("Broken: reading it failed (InvalidOperationException: no place)", StringComparison.Ordinal));
        // The key again: closed.
        window.Take([Down(DeveloperWindow.Key)]);
        Assert.False(window.IsOpen);
        Assert.Empty(screens.Opened);
        // A page asked for before the game adds it: shown once it is added.
        Assert.False(window.Choose("Level"));                          // by its list name
        window.Add(new DeveloperPage("Map Level", [], listName: "Level"));
        Assert.Equal(("Map Level", "Level"), (window.Pages[^1].Name, window.Pages[^1].ListName));
        Assert.Equal(2, window.Current);
        // A page put in place of one of the same name; one taken away.
        window.Add(new DeveloperPage("Program", []));
        Assert.Equal(3, window.Pages.Count);
        Assert.True(window.Remove("Program"));
        Assert.False(window.Remove("Program"));
    }

    /// <summary>
    /// A row of typed text (Vitomir's own; the campaign's notes): Enter on its box begins the typing, the screens say so (the host turns its
    /// typed text on), the typed text and Backspace go to the box and none of it to the game, and Enter gives the line to the game, the
    /// box then showing what the game shows (emptied once the line is used).
    /// </summary>
    [Fact]
    public void A_text_row_is_typed_in_and_Enter_gives_its_line_to_the_game()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));
        var window = new DeveloperWindow();
        window.Attach(screens);
        var given = new List<string>();
        string shown = "";
        window.Add(new DeveloperPage("Capture", [new DeveloperText("Note", () => shown, line => { given.Add(line); shown = ""; }, "a note for the picture")]));
        Assert.True(window.Open());
        var open = Assert.Single(screens.Opened);
        Assert.True(((ScreenData)open.Data).Items("rows")[0].Flag("isText"));
        Assert.Equal("a note for the picture", ((ScreenData)open.Data).Items("rows")[0].Text("placeholder"));
        screens.Draw(new UiMetrics(1920, 1080));
        for (int i = 0; i < 2; i++) screens.Hear(Down(LoopScancode.Tab), pointerFree: true);   // past Close and the page, to the box
        Assert.False(screens.Typing);
        Assert.True(screens.Hear(Down(LoopScancode.Return), pointerFree: true));
        Assert.True(screens.Typing);
        Assert.True(screens.Hear(new LoopInput(LoopInputKind.Text) { Text = "the arch" }, pointerFree: true));   // none of it the game's
        Assert.True(screens.Hear(Down(LoopScancode.W), pointerFree: true));
        screens.Hear(Down(LoopScancode.Backspace), pointerFree: true);
        Assert.Equal("the arc", ((ScreenData)open.Data).Items("rows")[0].Text("value"));
        screens.Hear(Down(LoopScancode.Return), pointerFree: true);
        Assert.False(screens.Typing);
        screens.Dispatch();
        Assert.Equal(["the arc"], given);
        Assert.Equal("", ((ScreenData)open.Data).Items("rows")[0].Text("value"));   // the game emptied its line
        Assert.True(window.IsOpen);                                          // Enter did not close the window
    }

    [Fact]
    public void Its_last_line_names_the_key_bound_to_it_a_chord_as_one_or_unbound()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));
        var window = new DeveloperWindow();
        window.Attach(screens);
        window.Add(new DeveloperPage("World", []));
        string Line() => screens.Opened[0].Data.Text("hint");   // written again each time a page is shown (and four times a second)
        // The program's own key, while no game binds one.
        Assert.True(window.Toggle());
        Assert.Equal("The game runs unpaused in the background. Press F10 or Escape to close the developer window.", Line());
        // The game's: read each time, so a key moved on the key page is named at once.
        IReadOnlyList<string> keys = ["F10"];
        window.GameBindsKey = true;
        window.GameKeyNames = () => keys;
        window.Choose("World");
        Assert.EndsWith("Press F10 or Escape to close the developer window.", Line(), StringComparison.Ordinal);
        keys = ["Ctrl+F9"];
        window.Choose("World");
        Assert.EndsWith("Press Ctrl+F9 or Escape to close the developer window.", Line(), StringComparison.Ordinal);
        keys = ["F10", "Shift+Keypad 4"];
        Assert.Equal("F10, Shift+Keypad 4", window.KeysNamed());
        keys = [];
        window.Choose("World");
        Assert.EndsWith("Press -unbound- or Escape to close the developer window.", Line(), StringComparison.Ordinal);
    }
    /// <summary>
    /// A note asked for at once (Vitomir's own; the campaign's Shift+F11): <see cref="DeveloperWindow.Type"/> opens the window at the page with
    /// the typing begun in the row (the screens say so once laid out), the typed line and Enter give it to the game, and the window, which
    /// this opened, closes again. Opened already, it stays open after the line. No such page or row: false, nothing opened.
    /// </summary>
    [Fact]
    public void Type_opens_it_at_the_page_typing_in_the_row_and_closes_it_again_once_the_line_is_given()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));
        var window = new DeveloperWindow();
        window.Attach(screens);
        var given = new List<string>();
        window.Add(new DeveloperPage("World", [new DeveloperValue("Tick", () => "1")]));
        window.Add(new DeveloperPage("Capture", [new DeveloperButton("Capture", "Capture", () => { }),
                                                  new DeveloperText("Note", () => "", given.Add, "a note for the picture")]));
        Assert.False(window.Type("Capture", "Comment"));
        Assert.False(window.Type("Notes", "Note"));
        Assert.False(window.IsOpen);

        Assert.True(window.Type("capture", "note"));   // names in any case, as a page is chosen
        Assert.True(window.IsOpen);
        Assert.Equal(1, window.Current);
        screens.Draw(new UiMetrics(1920, 1080));
        Assert.True(screens.Typing);
        Assert.True(screens.Hear(new LoopInput(LoopInputKind.Text) { Text = "light up the corner" }, pointerFree: true));
        screens.Hear(Down(LoopScancode.Return), pointerFree: true);
        screens.Dispatch();
        Assert.Equal(["light up the corner"], given);
        Assert.False(window.IsOpen);

        // Opened by hand first: the line given, it stays open.
        Assert.True(window.Toggle());
        Assert.True(window.Type("Capture", "Note"));
        screens.Draw(new UiMetrics(1920, 1080));
        Assert.True(screens.Typing);
        screens.Hear(new LoopInput(LoopInputKind.Text) { Text = "again" }, pointerFree: true);
        screens.Hear(Down(LoopScancode.Return), pointerFree: true);
        screens.Dispatch();
        Assert.Equal(["light up the corner", "again"], given);
        Assert.True(window.IsOpen);
    }

    /// <summary>
    /// A row's own key (<see cref="DeveloperRow.Key"/>; the campaign's F11 and Shift+F11 on its Capture page): with the window open it works
    /// its row from any page and the game never hears it, nor its release; with the window closed only a row's key that works then does
    /// (<see cref="DeveloperRow.KeyWhenClosed"/>), the rest going to the game as ever; a chord is its key with exactly its modifiers; while a
    /// box is typed in, every key is the box's.
    /// </summary>
    [Fact]
    public void A_row_s_own_key_works_its_row_from_any_page_and_the_game_never_hears_it()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "TestData", "ScreensModule")));
        var window = new DeveloperWindow();
        window.Attach(screens);
        int plain = 0, noted = 0;
        var given = new List<string>();
        window.Add(new DeveloperPage("World", [new DeveloperValue("Tick", () => "1")]));
        window.Add(new DeveloperPage("Capture",
        [
            new DeveloperButton("Capture", "Capture (F11)", () => plain++) { Key = new DeveloperKey(LoopScancode.F11, LoopMods.None, "F11") },
            new DeveloperButton("Capture and Note", "Capture and Note (Shift+F11)", () => noted++)
                { Key = new DeveloperKey(LoopScancode.F11, LoopMods.Shift, "Shift+F11"), KeyWhenClosed = true },
            new DeveloperText("Note", () => "", given.Add),
        ]));
        var f11 = Down(LoopScancode.F11);
        var shiftF11 = f11 with { Mods = LoopMods.LeftShift };

        // Closed: F11 is the game's; Shift+F11 works its row, and neither its press nor its release reaches the game.
        Assert.Equal([f11], window.Take([f11]));
        Assert.Equal(0, plain);
        Assert.Empty(window.Take([shiftF11, Up(LoopScancode.F11)]));
        Assert.Equal(1, noted);
        Assert.False(window.IsOpen);

        // Open on another page: F11 works the Capture page's row; a chord with another modifier is no key of the window's.
        Assert.True(window.Toggle());
        Assert.Equal(0, window.Current);
        Assert.Empty(window.Take([f11]));
        Assert.Equal(1, plain);
        var ctrlShiftF11 = f11 with { Mods = LoopMods.LeftShift | LoopMods.RightCtrl };
        Assert.Equal([ctrlShiftF11], window.Take([ctrlShiftF11]));
        Assert.Equal((1, 1), (plain, noted));
        Assert.True(new DeveloperKey(LoopScancode.F11, LoopMods.Shift, "Shift+F11").Matches(LoopScancode.F11, LoopMods.RightShift | LoopMods.Caps));

        // While the box is typed in, F11 is the box's.
        Assert.True(window.Type("Capture", "Note"));
        screens.Draw(new UiMetrics(1920, 1080));
        Assert.True(screens.Typing);
        Assert.Equal([f11], window.Take([f11]));
        Assert.Equal(1, plain);
    }
}
