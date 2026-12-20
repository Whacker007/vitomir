// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Interface.Tests;

/// <summary>
/// The platform's screens at the services door (<see cref="ScreenService"/>): a module's <c>Interface/screens/*.json</c> as its
/// assets, opened with their words from the strings and their data bound, replaced through the overrides door, checked as the
/// game loads, drawn bottom to top, and their actions heard.
/// </summary>
public sealed class ScreenServiceTests
{
    sealed class Scratch : IDisposable
    {
        public Scratch() { Root = Directory.CreateTempSubdirectory("vitomir-screens-").FullName; }

        public string Root { get; }

        public void Add(string folder, string manifest, params (string Path, string Text)[] files)
        {
            string dir = Path.Combine(Root, folder);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ModuleManifest.FileName), manifest);
            foreach (var (path, text) in files)
            {
                string full = Path.Combine(dir, path);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, text);
            }
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { }
        }
    }

    static string Manifest(string id, string deps = "", string extra = "") =>
        $$"""{ "id": "{{id}}", "name": "module {{id}}", "version": "1.0.0", "platform": "2.0.0", "kind": "content", "dependencies": { {{deps}} }{{(extra.Length > 0 ? ", " + extra : "")}} }""";

    const string Board = """
        {
          "title": "@board.title",
          "modal": true,
          "root": {
            "type": "anchor", "at": "top-left", "margin": 40,
            "child": {
              "type": "column", "gap": 10,
              "children": [
                { "type": "text", "id": "round", "text": "@board.round", "style": "value" },
                { "type": "text", "id": "said", "text": "@@home", "style": "value" },
                { "type": "button", "id": "rest", "text": "@board.rest", "action": "rest", "arg": "{round}" }
              ]
            }
          }
        }
        """;

    const string Words = """{ "board.title": "The board", "board.round": "Round {round}", "board.rest": "Rest" }""";

    static (LoadedGame Game, ScreenService Screens, List<string> Said) Load(Scratch s, params string[] modules)
    {
        var said = new List<string>();
        var game = ModuleLoader.Load(new ModuleLoadOptions
        {
            ModuleFolders = [s.Root],
            Game = new GameList("test", "the test game", modules),
            Say = said.Add,
            MoreServices = ScreenService.Offer(said.Add),
        });
        return (game, Assert.IsType<ScreenService>(game.Services.Get<IScreens>()), said);
    }

    static readonly UiMetrics Size = new(2560, 1440);

    /// <summary>Every text drawn, run together without spaces (a name's capital is a run of its own, a wrapped line another).</summary>
    internal static string Seen(DrawList list) => string.Concat(list.Texts()).Replace(" ", "", StringComparison.Ordinal);

    [Fact]
    public void A_module_s_screen_is_its_asset_opened_with_its_words_from_the_strings_and_its_data_bound()
    {
        using var s = new Scratch();
        s.Add("Board", Manifest("board"), ("Interface/screens/board.json", Board), ("Language/en/board.json", Words));
        var (_, screens, said) = Load(s, "board");

        var id = AssetId.Of("board", "screens/board");
        Assert.Equal([ScreenService.Platform("controls"), ScreenService.Platform("developer"), ScreenService.Platform("display"), ScreenService.Platform("graphics"), ScreenService.Platform("notice"), ScreenService.Platform("pause"), id], screens.Ids);   // the program's own first (the HUD is Reimagined's)
        Assert.True(screens.Has(id));
        Assert.False(screens.Has(AssetId.Of("board", "screens/none")));
        Assert.Empty(screens.Opened);

        var open = screens.Open(id);
        Assert.Equal(id, open.Id);
        Assert.True(open.IsOpen);
        Assert.Same(open, Assert.Single(screens.Opened));
        open.Data.Set("round", "3");
        var drawn = Seen(Assert.Single(screens.Draw(Size)));
        Assert.Contains("Round3", drawn);
        Assert.Contains("Rest", drawn);
        Assert.Contains("@home", drawn);                         // @@ for words that start with @
        Assert.Equal("The board", Assert.Single(screens.Stack).Title);
        Assert.Empty(screens.Problems);
        Assert.DoesNotContain(said, l => l.StartsWith("interface:", StringComparison.Ordinal));

        open.Data.Set("round", "4");                             // what the module set since is shown at the next draw
        Assert.Contains("Round4", Seen(Assert.Single(screens.Draw(Size))));

        open.Close();
        Assert.False(open.IsOpen);
        Assert.Empty(screens.Opened);
        Assert.Empty(screens.Draw(Size));
        open.Close();                                            // a second close does nothing

        var e = Assert.Throws<ArgumentException>(() => screens.Open(AssetId.Of("board", "screens/none")));
        Assert.Contains("no screen board:screens/none", e.Message);
    }

    [Fact]
    public void Another_module_replaces_a_screen_through_the_overrides_door_and_the_load_says_so()
    {
        using var s = new Scratch();
        s.Add("Board", Manifest("board"), ("Interface/screens/board.json", Board), ("Language/en/board.json", Words));
        s.Add("Restyle", Manifest("restyle", deps: "\"board\": \"1.0.0\"", extra: "\"overrides\": [ \"board:screens/board\" ]"),
              ("Overrides/board/screens/board.json", """{ "root": { "type": "text", "text": "Restyled: {round}" } }"""));
        var (_, screens, said) = Load(s, "board", "restyle");

        var open = screens.Open(AssetId.Of("board", "screens/board"));
        open.Data.Set("round", "7");
        Assert.Contains("Restyled:7", Seen(Assert.Single(screens.Draw(Size))));
        Assert.Contains(said, l => l.StartsWith("override: board:screens/board from module restyle", StringComparison.Ordinal));
    }

    [Fact]
    public void A_screen_that_is_not_JSON_refuses_the_game_and_an_unknown_piece_or_missing_words_are_said_only()
    {
        using var s = new Scratch();
        s.Add("Broken", Manifest("broken"), ("Interface/screens/bad.json", "{ not json"));
        var e = Assert.Throws<ModuleCheckException>(() => Load(s, "broken"));
        Assert.Contains(e.Problems, p => p.StartsWith("screen broken:screens/bad: not JSON", StringComparison.Ordinal));

        using var t = new Scratch();
        t.Add("Odd", Manifest("odd"), ("Interface/screens/odd.json",
              """{ "root": { "type": "column", "children": [ { "type": "dial" }, { "type": "text", "text": "@odd.missing" } ] } }"""),
              ("Interface/screens/picture.png", "not a screen"));
        var (_, screens, said) = Load(t, "odd");
        Assert.Equal([AssetId.Of("odd", "screens/odd")], screens.Ids.Where(i => i.Module == "odd"));            // a file that is not .json is not a screen
        Assert.Contains(said, l => l.Contains("odd:screens/odd: no piece \"dial\"", StringComparison.Ordinal));
        Assert.Contains(said, l => l.Contains("odd:screens/odd: no words for the string id odd.missing", StringComparison.Ordinal));
        Assert.Contains("odd.missing", Seen(Assert.Single(screens.Draw(Size, screens.Open(AssetId.Of("odd", "screens/odd"))))));
    }

    const string Restyle = """
        { "title": "Rest a while", "veil": "veil", "back": "resume",
          "root": { "type": "anchor", "at": "top-left", "margin": 60,
            "child": { "type": "panel", "id": "plate", "framed": true, "width": 520, "padding": [40, 30],
              "child": { "type": "column", "gap": 16, "children": [
                { "type": "text", "id": "title", "text": "Rest a while", "style": "title" },
                { "type": "button", "id": "resume", "text": "Back to the night", "action": "resume" },
                { "type": "button", "id": "controls", "text": "Controls", "action": "controls" },
                { "type": "button", "id": "quit", "text": "Leave", "action": "quit" } ] } } } }
        """;

    [Fact]
    public void A_module_restyles_the_program_s_pause_menu_through_the_overrides_door_without_depending_on_anything()
    {
        using var s = new Scratch();
        s.Add("Look", Manifest("look", extra: "\"overrides\": [ \"platform:screens/pause\" ]"), ("Overrides/platform/screens/pause.json", Restyle));
        var (game, screens, said) = Load(s, "look");

        var pause = ScreenService.Platform("pause");
        Assert.Equal("platform:screens/pause", pause.ToString());
        Assert.Contains(pause, screens.Ids);
        Assert.Contains(ScreenService.Platform("controls"), screens.Ids);
        Assert.True(screens.Has(pause));
        Assert.False(screens.Has(ScreenService.Platform("lobby")));
        Assert.Contains(said, l => l.StartsWith("override: platform:screens/pause from module look", StringComparison.Ordinal));

        // The program's loader reads the restyle for its pause menu, and its own for the screens no module overrides.
        var loader = screens.Loader();
        var shown = loader.LoadEmbedded("pause");
        Assert.Equal("Rest a while", shown.Title);
        Assert.NotNull(shown.Find("quit"));
        shown.Layout(Size);
        var list = new DrawList();
        shown.Draw(list);
        Assert.Contains("Backtothenight", Seen(list));
        Assert.Equal(new ScreenLoader().LoadEmbedded("controls").Title, loader.LoadEmbedded("controls").Title);
        Assert.Equal("Paused", new ScreenLoader().LoadEmbedded("pause").Title);    // a loader without the game's: the program's own

        // Opened like any screen (a modder's picture), the restyle is what is drawn.
        var opened = screens.Open(pause);
        Assert.Equal(pause, opened.Id);
        Assert.Contains("Restawhile", Seen(Assert.Single(screens.Draw(Size))));
        Assert.NotNull(game);
    }

    [Fact]
    public void A_restyle_of_a_screen_the_program_lacks_or_one_that_drops_a_piece_the_program_reaches_is_refused_and_no_module_is_named_platform()
    {
        using var s = new Scratch();
        s.Add("Odd", Manifest("odd", extra: "\"overrides\": [ \"platform:screens/lobby\" ]"), ("Overrides/platform/screens/lobby.json", Restyle));
        var e = Assert.Throws<ModuleCheckException>(() => Load(s, "odd"));
        Assert.Contains(e.Problems, p => p.StartsWith("module odd overrides platform:screens/lobby, which the program does not have", StringComparison.Ordinal));

        using var t = new Scratch();
        t.Add("Thin", Manifest("thin", extra: "\"overrides\": [ \"platform:screens/pause\" ]"),
              ("Overrides/platform/screens/pause.json", """{ "root": { "type": "button", "id": "resume", "text": "Go on", "action": "resume" } }"""));
        e = Assert.Throws<ModuleCheckException>(() => Load(t, "thin"));
        Assert.Contains(e.Problems, p => p == "module thin's override of platform:screens/pause lacks pieces the program reaches by name: plate, title, controls, quit");

        using var u = new Scratch();
        u.Add("Platform", Manifest("platform"));
        e = Assert.Throws<ModuleCheckException>(() => Load(u, "platform"));
        Assert.Contains(e.Problems, p => p.Contains("'id' 'platform' is the program's own assets' namespace and no module's", StringComparison.Ordinal));
    }

    [Fact]
    public void Screens_are_drawn_in_their_layers_game_menu_modal_whatever_order_they_were_opened_in()
    {
        static string One(string word, string extra) =>
            $$"""{ {{extra}} "root": { "type": "text", "id": "w", "text": "{{word}}", "style": "value" } }""";
        using var s = new Scratch();
        s.Add("Board", Manifest("board"),
              ("Interface/screens/ask.json", One("Ask", "\"modal\": true,")),                  // modal: its layer is modal
              ("Interface/screens/notice.json", One("Notice", "\"modal\": true, \"layer\": \"menu\",")),
              ("Interface/screens/menu.json", One("Menu", "\"layer\": \"menu\",")),
              ("Interface/screens/board.json", One("Board", "")),                                  // neither: the game's layer
              ("Interface/screens/odd.json", One("Odd", "\"layer\": \"sky\",")));
        var (_, screens, said) = Load(s, "board");
        IScreen Open(string name) => screens.Open(AssetId.Of("board", "screens/" + name));

        var ask = Open("ask");
        var menu = Open("menu");
        var board = Open("board");
        Assert.Equal([board, menu, ask], screens.Opened);                 // bottom to top by layer, not as opened
        Assert.Equal([ScreenLayer.Game, ScreenLayer.Menu, ScreenLayer.Modal], screens.Stack.Select(x => x.Layer));
        Assert.Equal("BoardMenuAsk", string.Concat(screens.Draw(Size).Select(Seen)));
        Assert.Same(screens.Stack[2], screens.Input);                     // the top modal screen takes the input

        var notice = Open("notice");                                      // modal, but in the menu layer: under the ask
        Assert.Equal([board, menu, notice, ask], screens.Opened);
        Assert.Same(screens.Stack[3], screens.Input);
        ask.Close();
        Assert.Same(screens.Stack[2], screens.Input);                     // now the notice, the top modal one
        notice.Close();
        Assert.Null(screens.Input);                                       // none modal, and these only show: the pointer passes them by

        var odd = Open("odd");                                            // a layer that is none: the game's, and said
        Assert.Equal(ScreenLayer.Game, screens.Stack[1].Layer);
        Assert.Equal([board, odd, menu], screens.Opened);
        Assert.Contains(said, l => l.Contains("no layer \"sky\" (game, menu or modal)", StringComparison.Ordinal));
    }

    [Fact]
    public void The_screens_draw_bottom_to_top_input_goes_to_the_top_modal_one_and_its_actions_are_heard_with_its_id()
    {
        using var s = new Scratch();
        s.Add("Board", Manifest("board"),
              ("Interface/screens/board.json", Board), ("Language/en/board.json", Words),
              ("Interface/screens/note.json", """{ "pauses": true, "layer": "modal", "root": { "type": "anchor", "at": "bottom-right", "child": { "type": "button", "id": "ok", "text": "OK", "action": "ok" } } }"""));
        var (_, screens, _) = Load(s, "board");
        var heard = new List<ScreenAction>();
        screens.Acted += heard.Add;

        Assert.Null(screens.Input);
        Assert.False(screens.Modal);
        var board = screens.Open(AssetId.Of("board", "screens/board"));
        board.Data.Set("round", "2");
        var note = screens.Open(AssetId.Of("board", "screens/note"));
        Assert.Equal([board, note], screens.Opened);
        Assert.True(screens.Modal);          // the board is
        Assert.True(screens.Pauses);         // the note is
        Assert.Equal(2, screens.Draw(Size).Count);

        // The note is on top (its layer the modal one) but only shows; the board is modal, so it takes the pointer.
        var input = Assert.IsType<Screen>(screens.Input);
        Assert.Same(screens.Stack[0], input);
        var (x, y) = Fixtures.Middle(input, input.Find("rest")!);
        input.PointerMove(x, y);
        input.PointerDown();
        input.PointerUp();
        Assert.Empty(heard);                  // heard only when the program dispatches
        screens.Dispatch();
        Assert.Equal([new ScreenAction(AssetId.Of("board", "screens/board"), "rest", "2")], heard);
        Assert.Equal("board:screens/board: rest(2)", heard[0].ToString());
        screens.Dispatch();
        Assert.Single(heard);                 // each action once

        board.Close();
        Assert.False(screens.Modal);
        Assert.Same(screens.Stack[0], screens.Input);   // the note, the only one
    }

    static LoopInput Key(int code, LoopMods mods = LoopMods.None, bool repeat = false) =>
        new(LoopInputKind.KeyDown) { Code = code, Mods = mods, Repeat = repeat };

    static LoopInput At(LoopInputKind kind, float x, float y, int button = 0) => new(kind) { X = x, Y = y, Code = button };

    [Fact]
    public void A_game_loop_s_events_go_to_a_modal_screen_first_and_the_window_s_to_the_game_whatever_is_open()
    {
        using var s = new Scratch();
        s.Add("Board", Manifest("board"), ("Interface/screens/board.json", Board), ("Language/en/board.json", Words));
        var (_, screens, _) = Load(s, "board");
        var heard = new List<ScreenAction>();
        screens.Acted += heard.Add;
        Assert.Null(LoopScreenEvents.Target(screens, true, Key(LoopScancode.Escape)));   // nothing open: the game's
        Assert.Null(LoopScreenEvents.Target(null, true, Key(LoopScancode.Escape)));      // no screens offered

        screens.Open(AssetId.Of("board", "screens/board")).Data.Set("round", "4");
        screens.Draw(Size);
        var board = Assert.Single(screens.Stack);
        // Modal: every key and every pointer event, the pointer held or not; never the window's.
        Assert.Same(board, LoopScreenEvents.Target(screens, false, Key(LoopScancode.A)));
        Assert.Same(board, LoopScreenEvents.Target(screens, false, At(LoopInputKind.PointerMove, 1f, 1f)));
        foreach (var kind in new[] { LoopInputKind.Quit, LoopInputKind.FocusLost, LoopInputKind.Resized, LoopInputKind.CloseRequested })
            Assert.Null(LoopScreenEvents.Target(screens, true, new LoopInput(kind)));

        // The pointer is in the picture's pixels: a press on its button works it.
        var (x, y) = Fixtures.Middle(board, board.Find("rest")!);
        Assert.False(LoopScreenEvents.Take(board, At(LoopInputKind.PointerMove, x, y)));
        Assert.False(LoopScreenEvents.Take(board, At(LoopInputKind.ButtonDown, x, y, LoopButton.Left)));
        Assert.False(LoopScreenEvents.Take(board, At(LoopInputKind.ButtonUp, x, y, LoopButton.Left)));
        screens.Dispatch();
        Assert.Equal([new ScreenAction(AssetId.Of("board", "screens/board"), "rest", "4")], heard);
        // A key none of a screen's is said back (the caller may answer it); the screen's own are not.
        Assert.True(LoopScreenEvents.Take(board, Key(LoopScancode.A)));
        Assert.False(LoopScreenEvents.Take(board, Key(LoopScancode.Tab)));

        // The keys a screen answers, Shift+Tab backwards.
        Assert.Equal(UiKey.BackTab, LoopScreenEvents.Key(Key(LoopScancode.Tab, LoopMods.LeftShift)));
        Assert.Equal(UiKey.Tab, LoopScreenEvents.Key(Key(LoopScancode.Tab)));
        Assert.Equal(UiKey.Enter, LoopScreenEvents.Key(Key(LoopScancode.KeypadEnter)));
        Assert.Equal(UiKey.Escape, LoopScreenEvents.Key(Key(LoopScancode.Escape)));
        Assert.Null(LoopScreenEvents.Key(Key(LoopScancode.Space)));
    }

    [Fact]
    public void A_screen_that_is_not_modal_hears_the_free_pointer_and_takes_only_a_press_on_its_pieces()
    {
        using var s = new Scratch();
        s.Add("Board", Manifest("board"), ("Interface/screens/board.json", Board.Replace("\"modal\": true", "\"modal\": false", StringComparison.Ordinal)),
              ("Language/en/board.json", Words));
        var (_, screens, _) = Load(s, "board");
        screens.Open(AssetId.Of("board", "screens/board"));
        screens.Draw(Size);
        var board = Assert.Single(screens.Stack);
        Assert.False(board.Modal);
        var (x, y) = Fixtures.Middle(board, board.Find("rest")!);

        Assert.Null(LoopScreenEvents.Target(screens, true, Key(LoopScancode.Escape)));                     // the keys are the game's
        Assert.Null(LoopScreenEvents.Target(screens, false, At(LoopInputKind.PointerMove, x, y)));         // the pointer held (a swivel)
        Assert.Same(board, LoopScreenEvents.Target(screens, true, At(LoopInputKind.PointerMove, 5f, 5f)));  // its hover
        LoopScreenEvents.Take(board, At(LoopInputKind.PointerMove, 5f, 5f));
        Assert.Null(LoopScreenEvents.Target(screens, true, At(LoopInputKind.ButtonDown, 5f, 5f, LoopButton.Left)));   // over nothing of its
        Assert.Null(LoopScreenEvents.Target(screens, true, At(LoopInputKind.ButtonDown, 5f, 5f, LoopButton.Right)));  // not its button
        LoopScreenEvents.Take(board, At(LoopInputKind.PointerMove, x, y));
        Assert.Same(board, LoopScreenEvents.Target(screens, true, At(LoopInputKind.ButtonDown, x, y, LoopButton.Left)));
        LoopScreenEvents.Take(board, At(LoopInputKind.ButtonDown, x, y, LoopButton.Left));
        Assert.Same(board, LoopScreenEvents.Target(screens, true, At(LoopInputKind.ButtonUp, 900f, 900f, LoopButton.Left)));   // the release of its press
    }
}

file static class ScreenServiceDraw
{
    /// <summary>The list of one screen just opened.</summary>
    public static IEnumerable<DrawList> Draw(this ScreenService screens, UiMetrics size, IScreen only)
    {
        var lists = screens.Draw(size);
        return [lists[screens.Opened.ToList().IndexOf(only)]];
    }
}

public sealed class DrawListAppendTests
{
    [Fact]
    public void A_list_takes_another_s_rectangles_words_and_clips_after_its_own_and_refuses_a_picture()
    {
        var a = new DrawList();
        a.Begin(100, 100);
        a.Solid(new PixelRect(0, 0, 10, 10), new Rgba(1f, 0f, 0f, 1f));
        var b = new DrawList();
        b.Begin(100, 100);
        b.PushClip(new PixelRect(0, 0, 50, 50));
        b.Text("words", FaceId.Book, 20f, default, new Rgba(1f, 1f, 1f, 1f), TextLook.Plain);
        b.PopClip();
        a.Append(b);
        Assert.Equal([DrawKind.Solid, DrawKind.PushClip, DrawKind.Text, DrawKind.PopClip], a.Commands.Select(c => c.Kind));
        Assert.Equal(["words"], a.Texts());

        var c = new DrawList();
        c.Picture(new PictureQuad(1, 0f, 0f, 10f, 10f, 0f, 0f, 1f, 1f, new Rgba(1f, 1f, 1f, 1f)));
        var e = Assert.Throws<InvalidOperationException>(() => a.Append(c));
        Assert.Contains("Picture", e.Message);
    }
}
