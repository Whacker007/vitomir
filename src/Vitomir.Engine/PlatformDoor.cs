// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The platform's services as the engine holds them (Vitomir's own, since 2.0): the game reaches the platform only through its API, so
// what it asks of the platform's (the network, the films, streamer mode, the setup, the player's modules, the release, the window,
// the strings and the saves) it asks here.
using Vitomir.Platform.Films;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Net;
using Vitomir.Platform.PlayerModules;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Saves;
using Vitomir.Platform.Setup;
using Vitomir.Platform.Text;

namespace Vitomir.Engine;

/// <summary>
/// The platform's services the engine asks for, taken from the services door: the Classic module hands its door in as it
/// registers (<see cref="Take"/>), vitomir-tools and the tests theirs. One Classic per process, so one door, as the engine's launch
/// is (its statics). A service the door does not offer is null: the game then does without it (no films' FFmpeg, streamer mode
/// off, no window's grip), except the network, which a network game cannot do without.
/// </summary>
public static class PlatformDoor
{
    /// <summary>The door taken last (empty until one is).</summary>
    public static IServices Services { get; private set; } = new ServiceSet();

    /// <summary>The network the game's transports are opened from.</summary>
    public static INetwork? Network { get; private set; }

    /// <summary>The films: the player's FFmpeg, the improved versions.</summary>
    public static IFilms? Films { get; private set; }

    /// <summary>Streamer mode.</summary>
    public static IStreamerMode? Streamer { get; private set; }

    /// <summary>The setup: the install the imported data came from, the manifest this program carries.</summary>
    public static IGameSetup? Setup { get; private set; }

    /// <summary>The release: this build's version line.</summary>
    public static IRelease? Release { get; private set; }

    /// <summary>The player's modules: an imported module's folder read.</summary>
    public static IPlayerModules? PlayerModules { get; private set; }

    /// <summary>The program's strings, which the game's string tables go into; none in a tool's run or a test's, where the game keeps its own.</summary>
    public static IStrings? Strings { get; private set; }

    /// <summary>
    /// The game's saves: the manifest a Classic save is written under and the check it is read after; none in a tool's run
    /// or a test's, where the Classic game writes its own manifest and checks nothing.
    /// </summary>
    public static ISaves? Saves { get; private set; }

    /// <summary>The window (its grip), when the program has one.</summary>
    public static IWindow? Window { get; private set; }

    /// <summary>
    /// The program's Graphics page (2.0's advanced graphics rows), opened where 1.1's Advanced display screen was; none
    /// in a tool's run or a test's, where 1.1's own screen opens as before.
    /// </summary>
    public static IGraphicsPage? GraphicsPage { get; private set; }

    /// <summary>The program's graphics rows a game applies itself (the draw distance); none in a tool's run or a test's.</summary>
    public static IGraphicsRows? GraphicsRows { get; private set; }

    /// <summary>How far the world is drawn, as a multiple of 1.1's own (the program's draw distance row; 1 with none).</summary>
    public static float DrawDistance => GraphicsRows?.DrawDistance is { } d && float.IsFinite(d) && d > 1f ? Math.Min(d, 4f) : 1f;

    /// <summary>The controllers plugged in (what each is), when the program has a window to hear them in.</summary>
    public static IControllers? Controllers { get; set; }

    /// <summary>The keyboards plugged in (their names), when the program has a window to hear them in.</summary>
    public static IKeyboards? Keyboards { get; set; }

    /// <summary>Takes <paramref name="door"/>'s services, every one of them at once.</summary>
    public static void Take(IServices door)
    {
        ArgumentNullException.ThrowIfNull(door);
        Services = door;
        Network = door.Find<INetwork>();
        Films = door.Find<IFilms>();
        Streamer = door.Find<IStreamerMode>();
        Setup = door.Find<IGameSetup>();
        Release = door.Find<IRelease>();
        PlayerModules = door.Find<IPlayerModules>();
        Strings = door.Find<IStrings>();
        Saves = door.Find<ISaves>();
        Window = door.Find<IWindow>();
        GraphicsPage = door.Find<IGraphicsPage>();
        GraphicsRows = door.Find<IGraphicsRows>();
        Controllers = door.Find<IControllers>();
        Keyboards = door.Find<IKeyboards>();
    }

    /// <summary>The layer of the imported player module in <paramref name="folder"/>; throws when it is not one, or no door offers the modules.</summary>
    public static PlayerModuleLayer OpenLayer(string folder)
    {
        var problems = new List<string>();
        var modules = PlayerModules ?? throw new InvalidOperationException("the game has no player modules: the program offers them at the services door (IPlayerModules)");
        return modules.Open(folder, problems)
            ?? throw new InvalidDataException($"{folder} is not an imported player module: {string.Join("; ", problems)}");
    }
}
