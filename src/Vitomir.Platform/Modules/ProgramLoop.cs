// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The program's one loop for every game, and its side of the door a game asks it for (IProgram).
using Vitomir.Platform.Core;
using Vitomir.Platform.Hosting;

namespace Vitomir.Platform.Modules;

/// <summary>
/// The program's side of the door (<see cref="IProgram"/>): what the game was started with, the frame being run (set by
/// <see cref="Begin"/> before each one), and what the game asked for (the next frame's earliest time, and the end with its exit code).
/// </summary>
public sealed class ProgramDoor(IReadOnlyList<string> args, string? gameFolder, bool headless, Func<string, ModuleFolders> folders,
                                Action<string> say) : IProgram
{
    public IReadOnlyList<string> Args { get; } = args;
    public string? GameFolder { get; } = gameFolder;
    public bool Headless { get; } = headless;
    public ModuleFolders Folders(string moduleId) => folders(moduleId);
    public void Say(string line) => say(line);

    public long Frame { get; private set; }
    public long FrameTimeNs { get; private set; }
    public IReadOnlyList<LoopInput> FrameInput { get; private set; } = [];

    /// <summary>The earliest time of the next frame that the game asked for during this frame (0 for none).</summary>
    public long NextFrameNs { get; private set; }
    public void NotBefore(long timeNs) => NextFrameNs = timeNs;

    public bool Quitting { get; private set; }
    /// <summary>The exit code the game ended with.</summary>
    public int ExitCode { get; private set; }
    /// <summary>Why the game ended, as the game said it.</summary>
    public string Reason { get; private set; } = "";

    public void Quit(int exitCode = 0, string reason = "")
    {
        if (Quitting) return;
        Quitting = true;
        ExitCode = exitCode;
        Reason = reason;
    }

    /// <summary>The command line the game asked to be restarted with (<see cref="Restart"/>), or null.</summary>
    public IReadOnlyList<string>? RestartArgs { get; private set; }

    public void Restart(IReadOnlyList<string> args, string reason = "")
    {
        if (Quitting) return;
        Quit(0, reason);
        RestartArgs = [.. args];
    }

    public event Action? Ending;

    /// <summary>The game's modules as the program loaded them for this run, once loaded.</summary>
    public ILoadedGame? Game { get; set; }

    /// <summary>Whether the program's developer mode is on (<c>--developer</c>).</summary>
    public bool Developer { get; init; }

    /// <summary>The switches the program takes itself for this game (<see cref="IsProgramSwitch"/>); none when null.</summary>
    public Func<string, bool>? ProgramSwitches { get; init; }

    public bool IsProgramSwitch(string name) => ProgramSwitches?.Invoke(name) ?? false;

    /// <summary>Begins a frame: its number, the program's clock when it began, and the input since the last frame.</summary>
    public void Begin(long frame, long timeNs, IReadOnlyList<LoopInput> input)
    {
        Frame = frame;
        FrameTimeNs = timeNs;
        FrameInput = input;
        NextFrameNs = 0;
    }

    /// <summary>Ends the program, once: the game's <see cref="Ending"/> is called.</summary>
    public void End()
    {
        var ending = Ending;
        Ending = null;
        ending?.Invoke();
    }
}

/// <summary>
/// The program's one loop, the same for every game: the frame's time is handed to the game world's time policy, and the world is
/// stepped as the policy says (a world that keeps the frame's time, <see cref="FrameTime"/>, once a frame; a world of fixed ticks, 120
/// a second, as many times as the frame's time holds, at most <see cref="MostCaughtUpSeconds"/>'s), with its systems reading the frame through the door (<see cref="ProgramDoor"/>),
/// and then its frame systems run once (<see cref="World.Frame"/>: what a fixed-tick world draws between its ticks). No module keeps a
/// loop of its own.
/// </summary>
public static class ProgramLoop
{
    /// <summary>A headless run's picture size, unless <c>--size</c> gives another.</summary>
    public const int PictureWidth = 640, PictureHeight = 480;

    /// <summary>
    /// The most of one frame's time a world of fixed ticks is given to catch up (Vitomir's own): a quarter of a second, 30 ticks. A longer
    /// frame (the first pictures' loading, a dragged window, a debugger's stop) leaves the game's time behind the clock instead of the next
    /// frame running hundreds of ticks, which would make it as long again (the spiral that "Fix Your Timestep!" caps the same way). A world
    /// that keeps the frame's time is given it whole, as its own loop caps it.
    /// </summary>
    public const double MostCaughtUpSeconds = 0.25;

    /// <summary>Returns whether <paramref name="world"/> keeps the frame's time: a game played a frame at a time on the program's host.</summary>
    public static bool ByTheFrame(World world) => world.Time is FrameTime;

    /// <summary>Returns whether <paramref name="world"/> is played on the one loop: it keeps the frame's time, or it draws a frame at a time (its frame systems).</summary>
    public static bool OnTheLoop(World world) => ByTheFrame(world) || world.HasFrameSystems;

    /// <summary>
    /// Runs one frame: the door is told the frame (<paramref name="index"/>, the clock when it began, and the input since the last frame),
    /// the time since the last frame is handed to the world's policy, and the world is stepped as often as the policy says (until the game
    /// asks to end), then its frame systems run. A world of fixed ticks is held while the game's screens pause it (<paramref name="held"/>:
    /// a menu is open, no step is due, and the time is dropped so that none is owed afterwards); a world that keeps the frame's time holds
    /// itself (its one step is its frame). With <paramref name="parts"/> the ticks and the frame systems are timed (<see cref="TicksPart"/>).
    /// </summary>
    public static void Frame(World world, ProgramDoor door, long index, long timeNs, long elapsedNs, IReadOnlyList<LoopInput> input, bool held = false,
                             FrameParts? parts = null)
    {
        door.Begin(index, timeNs, input);
        if (held && !ByTheFrame(world)) world.Time.Hold();
        else world.Time.Elapse(ByTheFrame(world) ? elapsedNs / 1e9 : Math.Min(elapsedNs / 1e9, MostCaughtUpSeconds));
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!door.Quitting && world.Time.TakeTick()) world.Step();
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!door.Quitting) world.Frame();
        if (parts is null) return;
        parts.Add(TicksPart, t1 - t0);
        parts.Add(PicturePart, System.Diagnostics.Stopwatch.GetTimestamp() - t1);
        parts.Frame();
    }

    /// <summary>
    /// The parts <see cref="Frame"/> times when it is given a <see cref="FrameParts"/> made with <see cref="PartNames"/> (Vitomir's own, a
    /// developer's measure): the world's ticks (the game's simulation) and its frame systems (the picture: the game's own work for it and
    /// the drawing).
    /// </summary>
    public const int TicksPart = 0, PicturePart = 1;

    /// <summary>The names of <see cref="TicksPart"/> and <see cref="PicturePart"/>, in that order.</summary>
    public static readonly string[] PartNames = ["ticks", "picture"];

    /// <summary>
    /// Builds the game's world: the platform's services the modules were given (the door among them) are passed on, and every module is
    /// registered in the game's order.
    /// </summary>
    public static World Build(LoadedGame game, ulong seed = 0)
    {
        var builder = new WorldBuilder(seed) { Services = game.Services };
        game.Register(builder);
        return builder.Build();
    }
}
