// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What a game asks of the program through the services door (one loop for every module).
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Hosting;

/// <summary>A module's own folders: its install folder (read-only), its user folder and its cache.</summary>
[Preview]
public readonly record struct ModuleFolders(string Module, string User, string Cache);

/// <summary>
/// The program, as a game sees it. The program's one loop runs every game the same way: it hands the frame's time to
/// the world's time policy and steps the world as the policy says. A game whose world uses frame time (<see cref="Core.FrameTime"/>,
/// like the Classic game) is stepped once per frame on the program's host, and its systems read the current frame here (its
/// number, the program's clock when it began, the input gathered since the last frame). It also holds what the game was started
/// with (its command line, its folders, the base game's files) and what the game can ask of the program: no next frame before a
/// given time (for idling or a frame limit), and ending, with the process's exit code.
/// </summary>
[Preview]
public interface IProgram
{
    /// <summary>The game's command line as the program passes it on (with the program's own switches removed).</summary>
    IReadOnlyList<string> Args { get; }
    /// <summary>The base game's files the program found (the original game's install, for the Classic game), or null.</summary>
    string? GameFolder { get; }
    /// <summary>Whether the run has no window (<c>--headless</c>); its frames still run on the program's host.</summary>
    bool Headless { get; }
    /// <summary>Returns the folders of the module <paramref name="moduleId"/>, created by the program on first use.</summary>
    ModuleFolders Folders(string moduleId);
    /// <summary>Writes a line to the program's log.</summary>
    void Say(string line);

    /// <summary>The frame being run (1 for the first).</summary>
    long Frame { get; }
    /// <summary>The program's clock when the frame began, in nanoseconds (as <see cref="IHostClock.Now"/> reads it).</summary>
    long FrameTimeNs { get; }
    /// <summary>The input gathered since the last frame, oldest first.</summary>
    IReadOnlyList<LoopInput> FrameInput { get; }

    /// <summary>Asks for the next frame no earlier than <paramref name="timeNs"/> on the program's clock (0 for immediately).</summary>
    void NotBefore(long timeNs);
    /// <summary>Asks to end: the frame finishes, then the program exits with <paramref name="exitCode"/>.</summary>
    void Quit(int exitCode = 0, string reason = "");
    /// <summary>Whether an end has been asked for.</summary>
    bool Quitting { get; }
    /// <summary>Raised when the program ends, after the last frame, so a game can release anything it holds for the process.</summary>
    event Action? Ending;

    /// <summary>
    /// Restarts the game: the frame finishes, the game ends (raising <see cref="Ending"/>), and the program
    /// starts it again in the same window with <paramref name="args"/> as its command line (the program's own switches unchanged),
    /// its modules loaded and its world built fresh. This is how a game loads a save made in another setup of itself (every
    /// load builds the save's game, then reads the save). A program that can't do this throws a <see cref="NotSupportedException"/>.
    /// </summary>
    [Preview]
    void Restart(IReadOnlyList<string> args, string reason = "") => throw new NotSupportedException("this program cannot start a game again");

    /// <summary>The game's modules as the program loaded them for this run (null while they load, and for a program that keeps no such view).</summary>
    [Preview]
    ILoadedGame? Game => null;

    /// <summary>Whether the program's developer mode is on (<c>--developer</c>), which allows the modules' undeclared switches and the developer window.</summary>
    [Preview]
    bool Developer => false;

    /// <summary>
    /// Returns whether the program takes the switch <paramref name="name"/> (as written, <c>--size</c>) itself for this game: its window, its
    /// picture, its frame cap, a headless run's frames. A game that checks its own command line (players' switches against developers') lets
    /// these pass.
    /// </summary>
    [Preview]
    bool IsProgramSwitch(string name) => false;
}
