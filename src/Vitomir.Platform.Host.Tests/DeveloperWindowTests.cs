// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The developer window (2.0, Q329 to Q333): opened and closed with its key, which the game never hears; its pages listed and
/// chosen; a choice setting the game's state at once, a value read again, a button acting; a row that throws said, the game going on.
/// </summary>
public sealed class DeveloperWindowTests
{
    static LoopInput Down(int code) => new(LoopInputKind.KeyDown) { Code = code };
    static LoopInput Up(int code) => new(LoopInputKind.KeyUp) { Code = code };

    [Fact]
    public void Its_key_opens_and_closes_it_and_its_rows_read_set_and_act_on_the_game()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "Modules", "Enhanced")));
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

    [Fact]
    public void Its_last_line_names_the_key_bound_to_it_a_chord_as_one_or_unbound()
    {
        var screens = new ScreenService(AssetRegistry.ForModule(Path.Combine(AppContext.BaseDirectory, "Modules", "Enhanced")));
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
}
