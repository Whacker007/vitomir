// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The module SDK: what a player module's code is given, and what it may promise to keep working.
using System.Numerics;

namespace Vitomir.Classic.Sdk;

/// <summary>
/// The SDK's own version (semantic). A module names the version it was built for (its <c>module.json</c>'s <c>code.sdk</c>); the
/// game loads it when the major versions are the same and the module's is not newer than this one.
/// </summary>
public static class SdkVersion
{
    /// <summary>This SDK's version.</summary>
    public const string Current = "1.0.0";
}

/// <summary>
/// **A player module's code**: the type its <c>module.json</c> names (<c>code.type</c>) implements this, with a constructor that
/// takes no arguments. <see cref="Load"/> is called once, before the game's first run, in the order the modules load; there the
/// module registers its actions and commands and subscribes to the game's events. It must not keep the game busy: everything it
/// does later happens in the events it subscribed to.
/// </summary>
public interface IClassicMod
{
    /// <summary>The module's start: register and subscribe through <paramref name="sdk"/>.</summary>
    void Load(IClassicSdk sdk);
}

/// <summary>What the game gives a module's code (<see cref="IClassicMod.Load"/>).</summary>
public interface IClassicSdk
{
    /// <summary>The module's id (its <c>module.json</c>'s <c>id</c>).</summary>
    string ModuleId { get; }

    /// <summary>The SDK version the game provides (<see cref="SdkVersion.Current"/> of the game's own build).</summary>
    string Version { get; }

    /// <summary>The module's own folder (read only: its <c>module.json</c>, <c>bin\</c> and data).</summary>
    string ModuleFolder { get; }

    /// <summary>A line in the game's log, marked with the module's id.</summary>
    void Log(string line);

    /// <summary>The game's events.</summary>
    IClassicEvents Events { get; }

    /// <summary>The interface actions the module's code does (each declared in its <c>module.json</c>'s <c>provides</c>).</summary>
    IActionRegistry Actions { get; }

    /// <summary>The developer console's commands the module adds.</summary>
    ICommandRegistry Commands { get; }

    /// <summary>The module's own block in each save (what it keeps between a save and its load).</summary>
    ISaveData SaveData { get; }

    /// <summary>What the module adds to the game's interface (buttons on the status bar).</summary>
    IInterfaceRegistry Interface { get; }

    /// <summary>The game being played, or null between runs (at <see cref="IClassicMod.Load"/>, the menus, a load in progress).</summary>
    IGame? Game { get; }
}

/// <summary>
/// **The game's events.** Each is raised on the game's own thread, in the order the modules loaded; an exception a handler throws
/// is logged with the module's id and the handler is not called again in that run. With no module subscribed, nothing is done.
/// </summary>
public interface IClassicEvents
{
    /// <summary>A run of the game began: a new game, a load (a load ends the run and starts another) or a network game joined.</summary>
    event Action<IGame>? RunStarted;

    /// <summary>The run ended (the game quit to the menus, a load began, the program ends).</summary>
    event Action? RunEnded;

    /// <summary>A level was loaded and its scene begun (the run's first, and each journey's).</summary>
    event Action<IGame>? LevelLoaded;

    /// <summary>After each frame of the game's simulation (not while it is paused, not in the menus).</summary>
    event Action<IGame>? Tick;
}

/// <summary>The game being played, as a module sees it.</summary>
public interface IGame
{
    /// <summary>The level's name, as 1.1's files name it (<c>P1_CNVT</c>).</summary>
    string Level { get; }

    /// <summary>Whether this is a network game (the module's code runs on every machine that has it).</summary>
    bool NetworkGame { get; }

    /// <summary>The character the player steers, or null.</summary>
    IThing? Steered { get; }

    /// <summary>The party, its members in order.</summary>
    IReadOnlyList<IThing> Party { get; }

    /// <summary>Every thing in the level's world now.</summary>
    IEnumerable<IThing> Things { get; }

    /// <summary>The thing with that id (1.1's GUID), or null.</summary>
    IThing? Find(int guid);

    /// <summary>A line in the game's message box, as the game's own messages are.</summary>
    void Message(string text);
}

/// <summary>A thing in the game's world: a character, a prop, an item lying about, a door.</summary>
public interface IThing
{
    /// <summary>Its id (1.1's GUID), the same for its life in the level.</summary>
    int Guid { get; }

    /// <summary>The template it was made from (<c>Christof</c>, <c>swordBroad</c>).</summary>
    string Template { get; }

    /// <summary>The name the game shows for it.</summary>
    string Name { get; }

    /// <summary>Where it stands, in the level's units.</summary>
    Vector3 Position { get; }

    /// <summary>Whether it is a character (it has health, blood and stats).</summary>
    bool IsCharacter { get; }

    /// <summary>Its health now, and its most (0 for a thing that is not a character).</summary>
    int Health { get; }

    /// <inheritdoc cref="Health"/>
    int MaxHealth { get; }

    /// <summary>Its blood now (0 for a thing that is not a character).</summary>
    int Blood { get; }

    /// <summary>Whether it is dead.</summary>
    bool Dead { get; }

    /// <summary>Whether it is in the world now (not removed, not carried off).</summary>
    bool InWorld { get; }
}

/// <summary>The interface actions a module's code does.</summary>
public interface IActionRegistry
{
    /// <summary>
    /// The action of that name, declared in the module's <c>module.json</c> (<c>provides.actions</c>), is done by
    /// <paramref name="run"/>, which answers in a few words what happened (the game logs it). An action not declared there is
    /// refused (an <see cref="ArgumentException"/>), as is a second registration of one.
    /// </summary>
    void Register(string name, Func<IGame, string> run);
}

/// <summary>The developer console's commands a module adds (the console opens with the developer's key).</summary>
public interface ICommandRegistry
{
    /// <summary>
    /// A console command: <paramref name="name"/> (3 to 30 lower-case letters, digits and <c>-</c>, not one of the game's own),
    /// its help line, and <paramref name="run"/>, given the words after the name and answering a line for the console.
    /// </summary>
    void Register(string name, string help, Func<IGame, IReadOnlyList<string>, string> run);
}

/// <summary>
/// **A module's own block in each save.** The game writes it beside its own parts (a save is a zip of readable parts; the module's
/// is <c>modules/&lt;id&gt;.jsonc</c>) and gives it back when that save is loaded. The block is text the module writes as it likes
/// (JSON of its own is easiest to read and to mend), up to a million characters.
/// </summary>
public interface ISaveData
{
    /// <summary>
    /// The module keeps a block: <paramref name="save"/> is asked for it each time the game saves (null or empty: no block in that
    /// save), and <paramref name="load"/> is given it when the game loads a save that has one, with the <paramref name="version"/> of
    /// the module's own format it was written under (so a later version of the module can read an earlier one's), before the run's
    /// <see cref="IClassicEvents.RunStarted"/>. A save without the module's block (a new game, a save made without the module) calls
    /// nothing. One registration a module; a second is refused (an <see cref="InvalidOperationException"/>).
    /// </summary>
    void Register(int version, Func<IGame, string?> save, Action<IGame, int, string> load);
}

/// <summary>Which of the game's status bars a button goes on: they are laid out differently, so a button names its place on each.</summary>
public enum StatusBarLayout
{
    /// <summary>The single-player bar (1.1's <c>statusBarSP</c>).</summary>
    SinglePlayer,
    /// <summary>A network game's bar (1.1's <c>statusBarMP</c>: its portrait where the single-player bar's party orders are).</summary>
    Network,
}

/// <summary>
/// **A button on a status bar**, in the bar's own space: 640 wide, with <c>Y</c> measured up from the bar's bottom edge as 1.1's
/// layouts measure it (the map button is at 114, 10; the regroup button at 29, 19). <see cref="Picture"/> is drawn over the bar's
/// own artwork and <see cref="Pressed"/> while it is held; both are pictures of the module's (a <c>.tga</c> in its
/// <c>Data\ui\Materials\</c>, named without the folder). A click does <see cref="Action"/>: one of Vitomir's interface actions
/// (<c>open-advancement</c>, <c>open-vault</c>, <c>open-map</c> …) or one a module's code provides. <see cref="Hint"/> is the
/// words the small box shows while the pointer is over it.
/// </summary>
/// <param name="Name">The button's name: 3 to 40 letters, digits and <c>_</c>, starting with a letter, and none of the bar's own.</param>
/// <param name="Action">The interface action a click does.</param>
/// <param name="Layout">The bar it goes on (register it again with the other layout's place for both).</param>
/// <param name="X">Its left edge, 0 to 639.</param>
/// <param name="Y">Its bottom edge above the bar's, 0 to 138.</param>
/// <param name="Width">Its width, 1 to 128.</param>
/// <param name="Height">Its height, 1 to 128.</param>
/// <param name="Picture">Its picture.</param>
public sealed record StatusBarButton(string Name, string Action, StatusBarLayout Layout, int X, int Y, int Width, int Height, string Picture)
{
    /// <summary>Its picture while it is held down, or null for <see cref="Picture"/>.</summary>
    public string? Pressed { get; init; }

    /// <summary>The words shown while the pointer is over it, or null for none.</summary>
    public string? Hint { get; init; }
}

/// <summary>What a module adds to the game's interface.</summary>
public interface IInterfaceRegistry
{
    /// <summary>
    /// Adds a button to a status bar (<see cref="StatusBarButton"/>), from <see cref="IClassicMod.Load"/>. A button that breaks a rule
    /// (its name, its place, its size, its picture's name, an action that is neither Vitomir's nor provided) is refused with an
    /// <see cref="ArgumentException"/> that names the rule; one whose name the bar already has is left off when the bar is built,
    /// and said in the log.
    /// </summary>
    void AddStatusBarButton(StatusBarButton button);
}
