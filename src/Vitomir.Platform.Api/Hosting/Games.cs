// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A game's modules, loaded when a game asks for them (its tools' worlds, a recording's game, a save's), through the services door.
using Vitomir.Platform.Assets;
using Vitomir.Platform.Control;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Hosting;

/// <summary>
/// A module of a loaded game (<see cref="ILoadedGame"/>): its id, its folder, the switches its manifest declares (each with its help), and
/// the switches it was given.
/// </summary>
[Preview]
public sealed record GameModule(string Id, string Folder, IReadOnlyList<(string Name, string Help)> Declared, IReadOnlySet<string> Switches);

/// <summary>
/// A game's modules, loaded, checked and configured by the program (<see cref="IGameLoader"/>): the game's id, its modules in load order,
/// their code, the services they were configured with, their assets by id, and what a recording names of them. A game builds worlds from
/// them itself (its own tools' worlds, such as a fight measured a thousand times, or a scenario run headless) by registering them into a
/// builder in their order.
/// </summary>
[Preview]
public interface ILoadedGame
{
    /// <summary>The game's id (from its game list).</summary>
    string GameId { get; }

    /// <summary>The game's modules, in load order.</summary>
    IReadOnlyList<GameModule> Modules { get; }

    /// <summary>The modules with code, in load order.</summary>
    IReadOnlyList<IModule> Code { get; }

    /// <summary>The services the modules were configured with, for the world the game builds.</summary>
    IServices Services { get; }

    /// <summary>Registers every module with code in load order (the digest's order).</summary>
    void Register(WorldBuilder world);

    /// <summary>What the modules ask to be shown on screen while they run (such as a sandbox's warning), or null.</summary>
    string? Banner { get; }

    /// <summary>The modules as a recording names them: their ids, versions and file hashes, in load order.</summary>
    IReadOnlyList<TapeModule> Recorded { get; }

    /// <summary>Returns whether an asset resolves (a module's file, or the base game's through the install).</summary>
    bool Has(AssetId id);

    /// <summary>Returns the file an asset resolves to, or null (when it doesn't resolve, or it is the base game's).</summary>
    string? FileOf(AssetId id);

    /// <summary>Returns an asset's bytes (with the data overrides applied); throws, naming it, when it can't be read.</summary>
    byte[] Read(AssetId id);

    /// <summary>Returns a module's assets in <paramref name="folder"/> ("" for all), in id order.</summary>
    IReadOnlyList<AssetId> List(string module, string folder);

    /// <summary>The assets read so far (the modules' own reads, as they were configured).</summary>
    IReadOnlyCollection<AssetId> ReadSoFar { get; }

    /// <summary>The base game's files the modules were loaded with (its install), or null.</summary>
    IOneOneFiles? BaseGame { get; }

    /// <summary>
    /// Returns how these modules differ from the ones a recording names (<see cref="TapeModule.Differences"/>), in plain words.
    /// </summary>
    IReadOnlyList<string> Differences(IReadOnlyList<TapeModule> recorded, out bool sameModules) =>
        TapeModule.Differences(GameId, Recorded, recorded, out sameModules);
}

/// <summary>
/// What a game asks the program to load (<see cref="IGameLoader.Load"/>): the game (its id, or a game list's file; null for the program's
/// default), a folder of additional module folders, the switches the modules are given (each module gets the ones its manifest declares),
/// the data overrides (<see cref="Vitomir.Platform.Modules.DataOverrides.ToNote"/>'s JSON), and where the loader's lines go.
/// </summary>
[Preview]
public sealed record GameAsk
{
    /// <summary>The game's id or a game list's file; null for the program's default game.</summary>
    public string? Game { get; init; }

    /// <summary>A folder of module folders searched after the program's own, or null.</summary>
    public string? ModulesFolder { get; init; }

    /// <summary>The switches given (<c>sandbox</c> for <c>--sandbox</c>); each module gets the ones its manifest declares.</summary>
    public IReadOnlySet<string> Switches { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Module data values changed for this load (<see cref="Vitomir.Platform.Modules.DataOverrides.ToNote"/>'s JSON), or null.</summary>
    public string? DataOverrides { get; init; }

    /// <summary>Where the loader's lines go (every override applied, and every problem).</summary>
    public Action<string> Say { get; init; } = _ => { };
}

/// <summary>The opened base game's install (<see cref="IGameLoader.OpenInstall"/>): its files, its folder, and what to release when done.</summary>
[Preview]
public sealed record InstallOpened(IOneOneFiles Files, string Root, IDisposable Held);

/// <summary>
/// The program's loader of a game's modules, offered at the services door (Vitomir's own). A game asks for its own modules (or another
/// setup of itself, such as a recording's or a save's) to be loaded exactly as the program loads a game it plays: found, checked and
/// ordered (failing closed, with every problem named), and each configured in order. It also opens the base game's install and the levels.
/// </summary>
[Preview]
public interface IGameLoader
{
    /// <summary>
    /// Loads the game that <paramref name="ask"/> names, with the base game's files <paramref name="install"/> (or none); throws as the
    /// program's loader does when the modules are refused (<see cref="Refused"/> tells that case apart).
    /// </summary>
    ILoadedGame Load(GameAsk ask, IOneOneFiles? install);

    /// <summary>Returns whether <paramref name="e"/> is the loader's refusal of the game (from its modules' check), rather than a fault in what runs.</summary>
    bool Refused(Exception e);

    /// <summary>Returns the problems the loader named when it refused the game (<see cref="Refused"/>), or none for any other exception.</summary>
    IReadOnlyList<string> RefusalReasons(Exception e) => [];

    /// <summary>Opens the base game's install in <paramref name="folder"/> (or where the program finds it, for null); returns null when there is none.</summary>
    InstallOpened? OpenInstall(string? folder);

    /// <summary>How a level (a package's folder, or a ground built in code) is opened as its space.</summary>
    ILevelSpaces Levels { get; }
}

/// <summary>
/// A game's own start (a module's manifest names it with <c>"entry": "&lt;type&gt;"</c>, a type in its assembly with a public constructor
/// without parameters). The program runs it before the game's modules are loaded, so that the game reads its own command line
/// (<see cref="IProgram.Args"/>) and settings, and says what is loaded (a save's or a recording's setup: its switches and data overrides)
/// and with what seed the world is built. A game without an entry is loaded as its command line says.
/// </summary>
[Preview]
public interface IGameEntry
{
    /// <summary>
    /// Starts the game: returns what to load and the world's seed. Services added to <see cref="GameEntryContext.Door"/> are offered to the
    /// game's modules at the services door along with the program's. Throwing stops the start, and the message is shown to the player.
    /// </summary>
    GameStart Start(GameEntryContext context);

    /// <summary>
    /// Handles a run the game answers itself (its own tools' command lines), before the program would play it: returns the exit code, or null
    /// when the command line is the game played on the program's loop. The services of <see cref="GameEntryContext.Door"/> aren't offered to
    /// anything in such a run.
    /// </summary>
    int? Run(GameEntryContext context) => null;
}

/// <summary>
/// What a game's entry is given (<see cref="IGameEntry.Start"/>): the program (the game's command line, its folders, the base game's
/// folder, the log, the end), the game's id, the program's version line, what the program would load from the command line alone
/// (<see cref="Asked"/>), the services the entry adds for the game's modules, and the program's loader (for another setup of the game,
/// loaded when the game asks).
/// </summary>
[Preview]
public sealed record GameEntryContext(IProgram Program, string GameId, string Version, GameAsk Asked, ServiceSet Door, IGameLoader Loader)
{
    /// <summary>Where a run the game answers itself writes its document (the program's standard output).</summary>
    public TextWriter Output { get; init; } = Console.Out;

    /// <summary>The program's pictures without a window, for a run the game answers itself (its stills), or null where there are none.</summary>
    public IPictures? Pictures { get; init; }
}

/// <summary>A game's start (<see cref="IGameEntry.Start"/>): what the program loads (null for the command line's own request) and the world's seed.</summary>
[Preview]
public sealed record GameStart
{
    /// <summary>What the program loads; null for what the command line asks for (<see cref="GameEntryContext.Asked"/>).</summary>
    public GameAsk? Ask { get; init; }

    /// <summary>The seed the game's world is built with.</summary>
    public ulong Seed { get; init; }

    /// <summary>
    /// Why the game won't start, in a line shown to the player (for example, a switch its command line may not have), or null. The program
    /// shows it, loads nothing, and ends the run with exit code 2.
    /// </summary>
    public string? Refusal { get; init; }

    /// <summary>
    /// The loading screen the game asks for, or null for none (the game built before its window opens, as before). Asked, a game played
    /// in a window with the modern look and the program's menus has its window and look opened at once, its world built on a worker
    /// meanwhile, and the loading screen drawn until the world is built (<see cref="GameLoading"/>). A run with no window builds as before.
    /// </summary>
    public GameLoading? Loading { get; init; }
}

/// <summary>
/// The loading screen a game asks for at its start (<see cref="GameStart.Loading"/>): what the program opens before the game is built, so
/// the window shows at once and the look is ready when the game's first frame comes. The game's registration then runs off the program's
/// thread: it must not call the window, the look or the GPU (what it asks of them waits for its first frame), and it may say how far it
/// has come (<see cref="ILoadingSteps"/>).
/// </summary>
[Preview]
public sealed record GameLoading
{
    /// <summary>The level package made ready to draw while the game is built (its folder), or null for none: the game's first frame finds it loaded (<see cref="Presentation.IModernLook.LevelFolder"/>).</summary>
    public string? Level { get; init; }

    /// <summary>The modern look the game opens, made from the program's ask (<see cref="PlaySetup.Look"/>); null for the program's own.</summary>
    public Func<ModernLookAsk, ModernLookAsk>? Look { get; init; }
}

/// <summary>
/// How far a game's loading has come (offered at the services door while the game is built behind the loading screen,
/// <see cref="GameStart.Loading"/>): each named step said as it finishes, with the share of the game's loading done by then. The loading
/// screen's bar fills by it and never goes back. Called from the thread that builds the game; after the build, a step is ignored.
/// </summary>
[Preview]
public interface ILoadingSteps
{
    /// <summary>The step named by <paramref name="words"/> is done, and the game's loading has come <paramref name="reached"/> of the way (0 to 1).</summary>
    void Step(string words, float reached);
}

/// <summary>
/// What the program's settings and switches give a game it plays on its loop with the modern look and the program's menus (through the
/// services door): the window's title (the program's version line), the window (its kept place and size, and the run's switches), the
/// look (the GPU driver, the quality preset, VSync and the picture's size; the game adds its own requests), and the game's saves folder.
/// </summary>
[Preview]
public sealed record PlaySetup(string Title, WindowAsk Window, ModernLookAsk Look, string SavesFolder);
