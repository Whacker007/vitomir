// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Host;

/// <summary>
/// The Graphics page over a game's own interface (<see cref="IGraphicsPage"/>; since 2.0). For a game that draws its own interface
/// (the Classic game, as 1.1 did), the program's page opens as one of the screens over it (<paramref name="screens"/>, the ones the
/// game draws and gives the input to first), where 1.1 opened its Advanced display screen. Its rows are what the host draws
/// (<paramref name="drawn"/>: the settings, with the run's switches applied). Each change is shown at once (<paramref name="show"/>);
/// OK keeps the rows in the program's settings (saved to <paramref name="settingsPath"/>, or not at all for tests), and Cancel restores
/// what was drawn when it opened. [Q328, Q334]
/// </summary>
public sealed class GraphicsPageOverScreens : IGraphicsPage
{
    /// <summary>The page's screen, the program's own.</summary>
    public static readonly Modules.AssetId Id = ScreenService.Platform("graphics");

    readonly IScreens screens;
    readonly PlatformSettings settings;
    readonly Func<GraphicsChoice> drawn;
    readonly Action<GraphicsChoice> show;
    readonly string? settingsPath;
    readonly Action<string> say;
    readonly Func<GraphicsChoice>? defaults;
    readonly Func<bool>? modernLook;
    IScreen? screen;
    GraphicsPage? page;

    public GraphicsPageOverScreens(IScreens screens, PlatformSettings settings, Func<GraphicsChoice> drawn, Action<GraphicsChoice> show,
                                   string? settingsPath = null, Action<string>? say = null, Func<GraphicsChoice>? defaults = null,
                                   Func<bool>? modernLook = null)
    {
        this.defaults = defaults;
        this.modernLook = modernLook;
        this.screens = screens;
        this.settings = settings;
        this.drawn = drawn;
        this.show = show;
        this.settingsPath = settingsPath;
        this.say = say ?? (_ => { });
        screens.Acted += Heard;
    }

    public bool IsOpen => screen?.IsOpen == true;

    public bool Open()
    {
        if (IsOpen) return true;
        if (!screens.Has(Id)) return false;
        screen = screens.Open(Id);
        page = new GraphicsPage(drawn(), show, screen.Data, defaults?.Invoke(), modernLook?.Invoke() == true);
        return true;
    }

    /// <summary>Handles the page's own actions (the screens' other actions belong to their modules).</summary>
    void Heard(ScreenAction a)
    {
        if (a.Screen != Id || page is null || screen is null) return;
        page.Handle(a.Name);
        if (page.Outcome == PageOutcome.Open) return;
        if (page.Outcome == PageOutcome.Accepted)
        {
            settings.KeepGraphics(page.Values);
            if (settingsPath is not null) settings.Save(settingsPath);
            say($"graphics: {page.Values.Line()}, saved{(settingsPath is null ? "" : $" to {settingsPath}")}");
        }
        screen.Close();
        (screen, page) = (null, null);
    }
}
