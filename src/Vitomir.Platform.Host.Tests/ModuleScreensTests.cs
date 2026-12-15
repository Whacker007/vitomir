// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Platform.Control;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The modules' screens in the program (<see cref="ScreenEvents"/>): which screen the window's events go to, a press on a screen's
/// button heard by the module, and the HUD and the screens open drawn as one list over play.
/// </summary>
public sealed class ModuleScreensTests
{
    const string Board = """
        { "back": "close",
          "root": { "type": "anchor", "at": "top-left", "margin": 40,
                    "child": { "type": "button", "id": "rest", "text": "Rest", "action": "rest" } } }
        """;

    const string Note = """
        { "modal": true, "pauses": true, "back": "close",
          "root": { "type": "anchor", "at": "centre", "child": { "type": "button", "id": "ok", "text": "OK", "action": "ok" } } }
        """;

    static readonly UiMetrics Size = new(2560, 1440);

    static (ScreenService Screens, string Root) Load()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-host-screens-").FullName;
        var dir = Path.Combine(root, "Board");
        Directory.CreateDirectory(Path.Combine(dir, "Interface", "screens"));
        File.WriteAllText(Path.Combine(dir, "module.json"),
            """{ "id": "board", "name": "module board", "version": "1.0.0", "platform": "2.0.0", "kind": "content", "dependencies": { } }""");
        File.WriteAllText(Path.Combine(dir, "Interface", "screens", "board.json"), Board);
        File.WriteAllText(Path.Combine(dir, "Interface", "screens", "note.json"), Note);
        var game = ModuleLoader.Load(new ModuleLoadOptions
        {
            ModuleFolders = [root],
            Game = new GameList("test", "the test game", ["board"]),
            MoreServices = ScreenService.Offer(),
        });
        return (Assert.IsType<ScreenService>(game.Services.Get<IScreens>()), root);
    }

    static SDL_Event Motion(float x, float y)
    {
        var e = new SDL_Event();
        e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        e.motion.x = x;
        e.motion.y = y;
        return e;
    }

    static SDL_Event Button(bool down, float x, float y, byte button = 0)
    {
        var e = new SDL_Event();
        e.type = (uint)(down ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
        e.button.button = button == 0 ? (byte)BindingNames.SdlLeft : button;
        e.button.x = x;
        e.button.y = y;
        return e;
    }

    static SDL_Event KeyDown(SDL_Scancode code)
    {
        var e = new SDL_Event();
        e.type = (uint)SDL_EventType.SDL_EVENT_KEY_DOWN;
        e.key.scancode = code;
        return e;
    }

    static (float X, float Y) Same(float x, float y) => (x, y);

    static (float X, float Y) Middle(Screen s, string id)
    {
        var r = s.Find(id)!.Rect;
        return ((r.X + r.Width / 2f) * s.Metrics.Pixel, (r.Y + r.Height / 2f) * s.Metrics.Pixel);
    }

    [Fact]
    public void A_screen_that_only_shows_takes_the_free_pointer_over_its_button_and_the_module_hears_the_press()
    {
        var (screens, root) = Load();
        try
        {
            var heard = new List<ScreenAction>();
            screens.Acted += heard.Add;
            var board = screens.Open(AssetId.Of("board", "screens/board"));
            screens.Draw(Size);
            var top = screens.Stack[0];
            var (x, y) = Middle(top, "rest");

            // The pointer steering the view (not free): nothing goes to a screen that only shows.
            Assert.Null(ScreenEvents.Target(screens, pointerFree: false, Motion(x, y)));
            Assert.Null(ScreenEvents.Target(screens, pointerFree: false, Button(true, x, y)));
            // Free: its moves go to it (its hover; the program gives them to the game's cursor too); a press over its button to it.
            var move = Motion(x, y);
            Assert.Same(top, ScreenEvents.Target(screens, true, move));
            ScreenEvents.Take(top, move, Same);
            var down = Button(true, x, y);
            Assert.Same(top, ScreenEvents.Target(screens, true, down));
            ScreenEvents.Take(top, down, Same);
            var up = Button(false, x, y);
            Assert.Same(top, ScreenEvents.Target(screens, true, up));     // the release of the press it took
            ScreenEvents.Take(top, up, Same);
            screens.Dispatch();
            Assert.Equal([new ScreenAction(board.Id, "rest", "")], heard);

            // A press away from its pieces, a right button, a key and the window's own events stay the game's.
            var away = Motion(2000f, 1000f);
            ScreenEvents.Take(top, away, Same);
            Assert.Null(ScreenEvents.Target(screens, true, Button(true, 2000f, 1000f)));
            Assert.Null(ScreenEvents.Target(screens, true, Button(true, x, y, (byte)BindingNames.SdlRight)));
            Assert.Null(ScreenEvents.Target(screens, true, KeyDown(SDL_Scancode.SDL_SCANCODE_W)));
            var quit = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_QUIT };
            Assert.Null(ScreenEvents.Target(screens, true, quit));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void A_modal_screen_takes_every_event_but_the_window_s_and_a_key_that_is_none_of_a_screen_s_is_handed_back()
    {
        var (screens, root) = Load();
        try
        {
            var heard = new List<ScreenAction>();
            screens.Acted += heard.Add;
            screens.Open(AssetId.Of("board", "screens/board"));
            var note = screens.Open(AssetId.Of("board", "screens/note"));
            Assert.True(screens.Modal);
            Assert.True(screens.Pauses);
            screens.Draw(Size);
            var top = screens.Stack[1];

            Assert.Same(top, ScreenEvents.Target(screens, pointerFree: false, KeyDown(SDL_Scancode.SDL_SCANCODE_W)));
            Assert.Same(top, ScreenEvents.Target(screens, false, Button(true, 10f, 10f)));
            Assert.Null(ScreenEvents.Target(screens, false, new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST }));

            Assert.True(ScreenEvents.Take(top, KeyDown(SDL_Scancode.SDL_SCANCODE_W), Same));        // not a screen's key: the caller's
            Assert.False(ScreenEvents.Take(top, KeyDown(SDL_Scancode.SDL_SCANCODE_RETURN), Same));  // the focused button, OK
            Assert.False(ScreenEvents.Take(top, KeyDown(SDL_Scancode.SDL_SCANCODE_ESCAPE), Same));  // its back
            screens.Dispatch();
            Assert.Equal([new ScreenAction(note.Id, "ok", ""), new ScreenAction(note.Id, "close", "")], heard);

            note.Close();
            Assert.False(screens.Modal);
            Assert.Null(ScreenEvents.Target(screens, false, KeyDown(SDL_Scancode.SDL_SCANCODE_W)));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Over_play_the_HUD_comes_first_and_every_screen_open_after_it_bottom_to_top_in_one_list()
    {
        var (screens, root) = Load();
        try
        {
            var into = new DrawList();
            var hud = new DrawList();
            hud.Begin(2560, 1440);
            hud.Text("HUD", FaceId.Book, 30f, default, new Rgba(1f, 1f, 1f, 1f), TextLook.Plain);
            Assert.Same(hud, ScreenEvents.Over(into, hud, screens, 2560, 1440, 1f));        // no screen open: the HUD's own list
            Assert.Null(ScreenEvents.Over(into, null, null, 2560, 1440, 1f));

            screens.Open(AssetId.Of("board", "screens/board"));
            screens.Open(AssetId.Of("board", "screens/note"));
            var over = ScreenEvents.Over(into, hud, screens, 2560, 1440, 1f);
            Assert.Same(into, over);
            Assert.Equal((2560, 1440), (over!.Width, over.Height));
            Assert.Equal("HUDRestOK", string.Concat(over.Texts()).Replace(" ", "", StringComparison.Ordinal));   // a capital may be a run of its own
            Assert.Null(ScreenEvents.Over(into, null, screens, 0, 0, 1f));   // no picture yet
        }
        finally { Directory.Delete(root, true); }
    }

}
