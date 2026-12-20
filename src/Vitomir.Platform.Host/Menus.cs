// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Platform.Control;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using static SDL.SDL3;

namespace Vitomir.Platform.Host;

/// <summary>What the menus ask the program to do after a frame's events.</summary>
public enum MenuRequest { None, Resume, Quit }

/// <summary>
/// The program's menus (Vitomir's own). Escape (the action <c>menu</c>) opens the pause menu (Resume, Controls, Quit) over the picture;
/// Controls opens the Controls page (<see cref="ControlsPage"/>) over it, and its OK or Cancel returns to the pause menu. While a menu
/// is open, the program steps no ticks and frees and shows the pointer, and the window's events come here instead of going to the
/// input: the pointer (in the picture's pixels), the keys the screens handle, and, while a key cell waits, the next key, mouse button
/// or wheel turn, which is bound there. OK hands the game its options (<see cref="IGameControls.Accept"/>) and the page's own values to
/// <see cref="Accepted"/>. It works for any game: what the page lists and the game's own rows come from the game's
/// <see cref="IGameControls"/>. The program's one loop uses it (<see cref="ProgramMenus"/>, for a game whose manifest asks), and so
/// can a game's own loop.
/// </summary>
public sealed class Menus
{
    readonly ScreenLoader loader;
    readonly PlatformSettings settings;
    readonly Func<IGameControls?> controls;
    readonly DrawList drawList = new();
    Screen? pause;
    ControlsPage? page;
    GraphicsPage? graphics;
    DisplayPage? display;

    /// <summary>Makes the menus of a game whose controls are <paramref name="controls"/> (asked for each time the page opens, since a game's world may be built after the menus).</summary>
    public Menus(PlatformSettings settings, Func<IGameControls?> controls, Action<string>? say = null, ScreenLoader? loader = null)
    {
        this.settings = settings;
        this.controls = controls;
        this.loader = loader ?? new ScreenLoader(say);   // the game's, with a module's restyling of the program's screens, when given
    }

    /// <summary>Makes the menus of a game whose controls are <paramref name="controls"/>.</summary>
    public Menus(PlatformSettings settings, IGameControls? controls, Action<string>? say = null, ScreenLoader? loader = null)
        : this(settings, () => controls, say, loader) { }

    /// <summary>Whether a menu is open (the simulation waits).</summary>
    public bool Open => pause is not null;

    /// <summary>The Controls page while it is open.</summary>
    public ControlsPage? Page => page;

    /// <summary>The Graphics page while it is open.</summary>
    public GraphicsPage? Graphics => graphics;

    /// <summary>The Display page while it is open.</summary>
    public DisplayPage? Display => display;

    /// <summary>The screen on top: the Controls page, the Graphics page or the Display page, or else the pause menu; null when none is open.</summary>
    public Screen? Top => page?.Screen ?? graphics?.Screen ?? display?.Screen ?? pause;

    /// <summary>
    /// Returns the window's modes as the Display page opens (the host's, <see cref="Hosting.IWindowModes"/>), or null, in which case the
    /// pause menu has no Display button (a run with no window, and tests).
    /// </summary>
    public Func<Hosting.IWindowModes?>? DisplayModes { get; set; }

    /// <summary>
    /// Returns the program's graphics rows as the Graphics page opens (its own, from the program's settings), or null, in which case the
    /// pause menu has no Graphics button (for tests).
    /// </summary>
    public Func<Render.GraphicsChoice>? GraphicsNow { get; set; }

    /// <summary>Shows a change of the Graphics page's rows at once (setting the look's rows); it is undone on Cancel.</summary>
    public Action<Render.GraphicsChoice>? GraphicsPreview { get; set; }

    /// <summary>Returns the look's own rows, as values, for the Graphics page's "(Default)" marks (none: the 1.1 look's).</summary>
    public Func<Render.GraphicsChoice>? GraphicsDefaults { get; set; }

    /// <summary>Returns whether the look the window draws is the modern one (its anti-aliasing list and hint differ); unset means the 1.1 look.</summary>
    public Func<bool>? GraphicsModernLook { get; set; }

    /// <summary>Called with the Graphics page's rows when the player presses OK (the program keeps them in its settings).</summary>
    public Action<Render.GraphicsChoice>? GraphicsAccepted { get; set; }

    /// <summary>Called with the page's own values and the game's options (after the game has taken them) when the player presses OK.</summary>
    public Action<ControlValues, IControlsOptions?>? Accepted { get; set; }

    /// <summary>The game's own rows on the open page (made again each time it opens), or null.</summary>
    public IControlsOptions? PageOptions { get; private set; }

    /// <summary>A line on the Controls page about the view's settings (when they take effect); the game's own note is used when it is empty.</summary>
    public string ViewNote { get; set; } = "";

    /// <summary>The bindings in force, so that the <c>menu</c> action's own key (when it isn't Escape) also closes the pause menu.</summary>
    public BindingTable? Table { get; set; }

    public void OpenPause()
    {
        pause = Pause();
        page = null;
        PageOptions = null;
        graphics?.Abandon();
        graphics = null;
        display = null;
    }

    /// <summary>Returns the pause menu, with its Graphics button shown when the program gave the page its rows (<see cref="GraphicsNow"/>).</summary>
    Screen Pause()
    {
        var made = loader.LoadEmbedded("pause");
        made.Data.Set("graphicsRows", GraphicsNow is not null);
        made.Data.Set("displayRows", DisplayModes?.Invoke() is not null);
        return made;
    }

    /// <summary>Opens the Graphics page over the pause menu (nothing happens when the program gave no rows: <see cref="GraphicsNow"/>).</summary>
    public void OpenGraphics()
    {
        if (GraphicsNow is null) return;
        pause ??= Pause();
        page = null;
        graphics = new GraphicsPage(loader, GraphicsNow(), g => GraphicsPreview?.Invoke(g), GraphicsDefaults?.Invoke(), GraphicsModernLook?.Invoke() == true);
    }

    /// <summary>Opens the Display page over the pause menu (nothing happens without the window's modes: <see cref="DisplayModes"/>).</summary>
    public void OpenDisplay()
    {
        if (DisplayModes?.Invoke() is not { } modes) return;
        pause ??= Pause();
        page = null;
        display = new DisplayPage(loader, modes, (row, width, height) => modes.SetDisplay(row, width, height));
    }

    public void OpenControls()
    {
        pause ??= Pause();
        var game = controls();
        PageOptions = game?.OpenOptions();
        page = new ControlsPage(loader, game?.Actions ?? ControlsActions.None, PageOptions, Values(settings), Values(new PlatformSettings()), SdlKeys.Code, SdlKeys.Name,
                                ViewNote.Length > 0 ? ViewNote : game?.Note ?? "");
    }

    public void Close()
    {
        pause = null;
        page = null;
        PageOptions = null;
        graphics?.Abandon();   // closed from outside: as Cancel, the rows put back
        graphics = null;
        display = null;
    }

    /// <summary>Returns the Controls page's own values from the settings: the bindings, the mouse's sensitivity, and inverting the view.</summary>
    public static ControlValues Values(PlatformSettings s) => new(s.Bindings, s.MouseSensitivity, s.InvertY);

    /// <summary>Stores the page's own values in the settings.</summary>
    public static void Store(ControlValues v, PlatformSettings s)
    {
        s.Bindings = v.Copy().Bindings;
        s.MouseSensitivity = v.MouseSensitivity;
        s.InvertY = v.InvertY;
    }

    // ---- the window's events ----

    /// <summary>
    /// Takes one of the window's events while a menu is open. <paramref name="toPicture"/> turns the window's coordinates into the
    /// picture's pixels (the picture is fitted in the window).
    /// </summary>
    public void Take(in SDL_Event e, Func<float, float, (float X, float Y)> toPicture)
    {
        var top = Top;
        if (top is null) return;
        // While the page asks whether to share or move a key, Escape answers Cancel (the key stays where it was) instead of closing the page.
        if (page?.Asking is not null && (SDL_EventType)e.type == SDL_EventType.SDL_EVENT_KEY_DOWN && e.key.scancode == SDL_Scancode.SDL_SCANCODE_ESCAPE)
        {
            if (!e.key.repeat) page.Answer(null);
            return;
        }
        // A waiting key cell takes the next key, button or wheel turn; Escape clears it.
        if (page?.Waiting is not null)
        {
            if ((SDL_EventType)e.type == SDL_EventType.SDL_EVENT_KEY_DOWN && e.key.scancode == SDL_Scancode.SDL_SCANCODE_ESCAPE)
            {
                if (!e.key.repeat) page.ClearWaiting();
                return;
            }
            if (InputCollector.SourceOf(e) is { } source)
            {
                page.Press(source);
                return;
            }
        }
        // The menu's own key, when the player bound it to something other than Escape, closes the pause menu just as it opened it.
        if (ScreenEvents.Take(top, e, toPicture) && !e.key.repeat && page is null && Table is not null
            && Table.ActionsOf(InputSource.Key((int)e.key.scancode)).Contains("menu"))   // a shared key works menu too
            top.Key(UiKey.Escape);
    }

    /// <summary>
    /// Takes one of the program's neutral events while a menu is open (from the one loop; the pointer in the picture's pixels), the same
    /// way as <see cref="Take(in SDL_Event, Func{float, float, ValueTuple{float, float}})"/>.
    /// </summary>
    public void Take(in LoopInput e)
    {
        var top = Top;
        if (top is null) return;
        bool escape = e.Kind == LoopInputKind.KeyDown && e.Code == LoopScancode.Escape;
        if (page?.Asking is not null && escape)
        {
            if (!e.Repeat) page.Answer(null);
            return;
        }
        if (page?.Waiting is not null)
        {
            if (escape)
            {
                if (!e.Repeat) page.ClearWaiting();
                return;
            }
            if (SourceOf(e) is { } source)
            {
                page.Press(source);
                return;
            }
        }
        if (LoopScreenEvents.Take(top, e) && e.Kind == LoopInputKind.KeyDown && !e.Repeat && page is null && Table is not null
            && Table.ActionsOf(InputSource.Key(e.Code)).Contains("menu"))
            top.Key(UiKey.Escape);
    }

    /// <summary>Returns the binding source a neutral event presses, or null (for a repeat, a release or a motion).</summary>
    public static InputSource? SourceOf(in LoopInput e) => e.Kind switch
    {
        LoopInputKind.KeyDown when !e.Repeat => InputSource.Key(e.Code),
        LoopInputKind.ButtonDown => InputSource.Mouse(e.Code),
        LoopInputKind.Wheel when e.DY != 0f => InputSource.Wheel(e.DY > 0f ? 1 : -1),
        _ => null,
    };

    /// <summary>Returns what the screens asked for since the last call, that is, what the program must do.</summary>
    public MenuRequest Update()
    {
        var request = MenuRequest.None;
        if (page is not null)
        {
            foreach (var a in page.Screen.TakeActions()) page.Handle(a);
            if (page.Outcome == PageOutcome.Accepted)
            {
                controls()?.Accept(PageOptions);
                Accepted?.Invoke(page.Values, PageOptions);
            }
            if (page.Outcome != PageOutcome.Open)
            {
                page = null;
                pause?.SetFocus(pause.Find("controls"));
            }
        }
        else if (graphics is not null)
        {
            foreach (var a in graphics.Screen!.TakeActions()) graphics.Handle(a);
            if (graphics.Outcome == PageOutcome.Accepted) GraphicsAccepted?.Invoke(graphics.Values);
            if (graphics.Outcome != PageOutcome.Open)
            {
                graphics = null;
                pause?.SetFocus(pause.Find("graphics"));
            }
        }
        else if (display is not null)
        {
            foreach (var a in display.Screen.TakeActions()) display.Handle(a);
            if (display.Outcome != PageOutcome.Open)
            {
                display = null;
                pause?.SetFocus(pause.Find("display"));
            }
        }
        else if (pause is not null)
        {
            foreach (var a in pause.TakeActions())
                switch (a.Name)
                {
                    case "resume": request = MenuRequest.Resume; break;
                    case "quit": request = MenuRequest.Quit; break;
                    case "controls": OpenControls(); break;
                    case "graphics": OpenGraphics(); break;
                    case "display": OpenDisplay(); break;
                }
        }
        return request;
    }

    /// <summary>Lays out and draws the open screen for a picture of <paramref name="width"/> × <paramref name="height"/>; null when none is open.</summary>
    public DrawList? Draw(int width, int height)
    {
        var top = Top;
        if (top is null || width <= 0 || height <= 0) return null;
        top.Layout(new UiMetrics(width, height, settings.InterfaceScale));
        top.Draw(drawList);
        return drawList;
    }
}
