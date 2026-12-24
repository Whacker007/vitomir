// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Control;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's pause menu and Controls page on the one loop (Vitomir's own), for a game whose manifest asks for them
/// (<c>"menus": "program"</c>, <see cref="ModuleManifest.ProgramMenus"/>). The game reads and draws the screens as it always does,
/// through <see cref="IScreensOver"/>; this is that service with the program's menus on top of the game's screens. The action
/// <c>menu</c> (Escape, when it is bound to nothing else) opens the pause menu. While a menu is open, every event except the window's
/// own goes to it (<see cref="Menus.Take(in LoopInput)"/>), the screens report <see cref="Pauses"/> so the game holds its world's
/// time, and the menu is drawn over the game's screens. Resume closes it and Quit ends the run. OK on the Controls page hands the game
/// its options (<see cref="IGameControls"/>, found in its world when the page opens), saves the page's own values in the program's
/// settings, and makes the bindings again.
/// </summary>
public sealed class ProgramMenus : IScreensOver
{
    readonly ScreenService screens;
    readonly Action<int> quit;
    readonly Action<string> say;
    readonly List<DrawList> lists = [];

    /// <summary>
    /// Puts the program's menus over the game's screens (<paramref name="screens"/>). The game's part of the Controls page comes from
    /// <paramref name="controls"/> (asked for when the page opens); <paramref name="quit"/> ends the run; and the settings are saved to
    /// <paramref name="settingsPath"/> on OK (not at all when it is null, for tests).
    /// </summary>
    public ProgramMenus(ScreenService screens, PlatformSettings settings, Func<IGameControls?> controls, Action<int> quit,
                        Action<string>? say = null, string? settingsPath = null)
    {
        this.screens = screens;
        this.quit = quit;
        this.say = say ?? (_ => { });
        Menus = new Menus(settings, controls, say, screens.Loader(say)) { Table = SdlKeys.Table(settings.Bindings) };
        Menus.Accepted = (values, _) =>
        {
            Menus.Store(values, settings);   // the page's own; the game took its options already (IGameControls.Accept)
            if (settingsPath is not null) settings.Save(settingsPath);
            Menus.Table = SdlKeys.Table(settings.Bindings);
            this.say($"controls: saved{(settingsPath is null ? "" : $" to {settingsPath}")}");
            Saved?.Invoke();
        };
        Menus.GraphicsAccepted = g =>
        {
            settings.KeepGraphics(g);
            if (settingsPath is not null) settings.Save(settingsPath);
            this.say($"graphics: {g.Line()}, saved{(settingsPath is null ? "" : $" to {settingsPath}")}");
        };
    }

    /// <summary>What the program does once the Controls page is saved (makes the bindings again and applies the game's options).</summary>
    public Action? Saved { get; set; }

    /// <summary>The menus (their screens, and the open page).</summary>
    public Menus Menus { get; }

    /// <summary>Returns whether <paramref name="manifests"/> (a game's modules) ask for the program's menus: true when any one of them does.</summary>
    public static bool Asked(IEnumerable<ModuleManifest> manifests) => manifests.Any(m => m.ProgramMenus);

    // ---- IScreens: the game's own ----

    public bool Has(AssetId id) => screens.Has(id);

    public IScreen Open(AssetId id) => screens.Open(id);

    public IReadOnlyList<IScreen> Opened => screens.Opened;

    public event Action<ScreenAction>? Acted
    {
        add => screens.Acted += value;
        remove => screens.Acted -= value;
    }

    // ---- IScreensOver: the game's, with the menus on top ----

    /// <summary>Whether the game holds its world's time: one of the program's menus is open, or one of the game's pausing screens.</summary>
    public bool Pauses => Menus.Open || screens.Pauses;

    public float Scale => screens.Scale;

    public IReadOnlyList<DrawList> Draw(UiMetrics metrics)
    {
        var below = screens.Draw(metrics);
        if (!Menus.Open) return below;
        lists.Clear();
        lists.AddRange(below);
        if (Menus.Draw(metrics.PixelWidth, metrics.PixelHeight) is { } menu) lists.Add(menu);
        return lists;
    }

    public bool Hear(in LoopInput e, bool pointerFree)
    {
        if (Menus.Open)
        {
            if (LoopScreenEvents.IsWindow(e)) return false;   // the window's own go to the game whatever is open
            Menus.Take(e);
            return true;
        }
        if (OpensMenu(e))
        {
            Menus.OpenPause();
            return true;
        }
        return screens.Hear(e, pointerFree);
    }

    /// <summary>Returns whether <paramref name="e"/> presses the action <c>menu</c>: a source bound to it, or Escape bound to nothing.</summary>
    bool OpensMenu(in LoopInput e)
    {
        if (Menus.SourceOf(e) is not { } source || Menus.Table is not { } table) return false;
        var actions = table.ActionsOf(source);
        return actions.Contains("menu") || (actions.Count == 0 && e.Kind == LoopInputKind.KeyDown && e.Code == LoopScancode.Escape);
    }

    /// <inheritdoc/>
    public bool Typing => !Menus.Open && screens.Typing;

    /// <inheritdoc/>
    public bool Modal => Menus.Open || screens.Modal;

    public void Dispatch()
    {
        screens.Dispatch();
        switch (Menus.Update())
        {
            case MenuRequest.Resume: Menus.Close(); break;
            case MenuRequest.Quit: Menus.Close(); quit(0); break;
        }
    }
}
