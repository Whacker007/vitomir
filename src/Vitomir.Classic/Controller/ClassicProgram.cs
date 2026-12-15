// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The process's loop of runs (once vitomir.exe's top-level statements; now the Classic module's library, any host's, a frame at a time).
using Vitomir.Classic;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Modules;
using Vitomir.Scripting;

namespace Vitomir;

/// <summary>
/// The tools a run's start hands over to: what <c>vitomir-tools</c> runs besides the game, each answering an exit code
/// when the command line asked for it, or null to go on. The start calls them at the points the old program ran them, in the
/// same order, so a tool's run is what it was. They are <c>vitomir-tools</c>'; the Classic module under the
/// platform's program has none.
/// </summary>
interface IRunTools
{
    /// <summary>Before the install is looked for: the data, export, relayout, probes, place, cook, convert, stream-fly and glTF commands (a cook may rewrite the arguments).</summary>
    int? Commands(ref string[] args);
    /// <summary>With the install's files: the interface art tool, <c>--sweep</c>, <c>--story-sweep</c>.</summary>
    int? WithFiles(string[] args, GameFiles files);
    /// <summary><c>--list-saves</c>.</summary>
    int? ListSaves(string[] args);
    /// <summary>After a save is read: <c>--chronicles</c>, <c>--saves</c>, <c>--gait</c>.</summary>
    int? Reports(string[] args, ChronicleSet chronicles, string gameDir, GameFiles files);
    /// <summary>Once the place is loaded: <c>--things</c>, <c>--scripts-all</c>, <c>--storm</c>, <c>--sky-groups</c>, <c>--modes</c>, <c>--find</c>.</summary>
    int? PlaceLoaded(string[] args, Location location, CodexScenes? scenes, GameFiles files, ChronicleSet chronicles, string levelName);
}

/// <summary>
/// The process's runs, a frame at a time (what <c>vitomir.exe</c>'s
/// top-level statements were, any host's; the pushed frame). The front end and a game are
/// each one run of a <see cref="RunStart"/> and a <see cref="ClassicFrontEnd"/> or a <see cref="ClassicGame"/>, and moving between
/// them — a new game, a load, back to the main menu — ends the run with the next one's arguments in
/// <see cref="IClassicHost.NextRun"/>. The window, the GPU and the host outlive the runs, so the picture never goes away; everything
/// the world owns is built afresh, which is what 1.1 does too (it tears the game down before a load and before the main
/// menu). The flags that only set a run up, which a run started from the menus inherits from the one that started it, are
/// <see cref="RunSettings"/>'s. A run given nothing else is the front end.
/// <para><b>The program steps it</b> (<see cref="Frame"/>, once per frame: the Classic game world's one system on the program's
/// one loop): the program gathers the frame's input and its time and hands them in; the frame is a run's start (its own frame:
/// the arguments, the install, a place loaded, nothing drawn) or one step of the run under way (the front end's, the opening
/// films', the game's with its film screen), and answers to go on (with the host's wait, when 1.1 waits; the next run, when one
/// ended and another begins, started on the next frame), or the end with the process's exit code when none follows. Each loop the controller ran until then (the front end's, <c>PlayFilm</c>'s, the game's, this one's) is a
/// state of the one frame, cut at the top of its loop: everything it did from one poll of its input to the next is one frame,
/// in the same order.</para>
/// </summary>
sealed class ClassicProgram
{
    readonly IClassicHost host;
    readonly IRunTools? tools;

    /// <summary>The modules' screens the program offers (drawn over the game's interface and under its cursor), or none.</summary>
    readonly global::Vitomir.Platform.Interface.IScreensOver? screens;
    readonly FrameInput input;
    string[] launch;
    RunStart? start;
    ClassicRun? run;

    /// <summary>
    /// The runs from <paramref name="args"/>, on <paramref name="host"/>: the tape reads its launch (<c>--record</c>, <c>--replay</c>,
    /// <c>--replay-check</c>) and its live side is the input the host hands in. Nothing runs until the first frame.
    /// </summary>
    public ClassicProgram(string[] args, IClassicHost host, IRunTools? tools, global::Vitomir.Platform.Interface.IScreensOver? screens = null)
    {
        launch = InputTape.Launch(args);                          // `--record`, `--replay`, `--replay-check` (InputTape)
        this.host = host;
        this.tools = tools;
        this.screens = screens;
        input = new FrameInput(host.Input);
        InputTape.Live = input;                                   // the tape's live side is the host's input, handed in
    }

    /// <summary>
    /// One frame of the process: the host's input since the last frame queued for the frame to read, then the run's start (a frame
    /// of its own) or the run's step; what the host does next.
    /// </summary>
    public ProgramStep Frame(long timeNs, IReadOnlyList<LoopInput> frameInput)
    {
        input.Hand(frameInput);
        if (run is null)
        {
            host.NextRun = null;
            // The last run's string tables taken out of the program's strings (Q277 (a)): each run puts the original's own again,
            // as 1.1 loads them for the game it starts.
            Vitomir.Engine.PlatformDoor.Strings?.Withdraw(Vitomir.Engine.Ui.Strings.Owner);
            // The run's start (its arguments, its settings, a tool's or a report's exit, the install, a save), then the front end's
            // or the game's own start; the install's files are closed with the run.
            start = new RunStart(host, launch, tools);
            int? ended = start.Prepare();
            if (ended is null)
            {
                // Multiplayer's windowless runs (a host nobody plays on, a player that plays itself) are a run of their own.
                run = start.windowless ? NetRuns.Run(host, start, input)
                    : RunSettings.FrontEndWanted(start.args) ? new ClassicFrontEnd(host, start, input, screens) : new ClassicGame(host, start, input, tools, screens);
                ended = run.Begin((ulong)timeNs);
            }
            return ended is { } code ? End(code) : ProgramStep.On;
        }
        var step = run.Step((ulong)timeNs);
        if (step.Ended is { } exit) return End(exit);
        // The player's frame limit and the millisecond a frame is never shorter than (ClassicRun.PaceNs), from this frame's start.
        ulong next = run.PaceNs is > 0 and var pace ? Math.Max(step.NextFrameNs, (ulong)timeNs + pace) : step.NextFrameNs;
        return new ProgramStep(null, (long)next);
    }

    /// <summary>
    /// A run ended with <paramref name="code"/>: the next run's arguments, or the end of the process (its exit code: a check's answer).
    /// The host closes itself (the GPU, the window's place, the window and SDL) once the frames are over.
    /// </summary>
    ProgramStep End(int code)
    {
        start?.Dispose();
        start = null;
        run = null;
        host.Runs++;
        // A level the host's renderer could not draw (Vitomir's own: Direct3D 12's sampler heap): said once, and the process ends with its code.
        if (host.Stopped is not null) { host.NextRun = null; code = IClassicHost.StoppedExitCode; }
        if (host.NextRun is null) return new ProgramStep(InputTape.Exit(code));
        launch = host.NextRun;
        return ProgramStep.On;                                    // the next run, started on the next frame
    }
}

/// <summary>
/// One step of a run: the run goes on (with the host clock its next frame begins no sooner than, or 0), or it ended with
/// the exit code given.
/// </summary>
/// <summary>What a frame of the process asks of the program: the end with its exit code, or the next frame's earliest time (0: at once).</summary>
readonly record struct ProgramStep(int? Quit, long NextFrameNs = 0, string Reason = "")
{
    public static ProgramStep On => new(null);
}

readonly record struct RunStep(int? Ended, ulong NextFrameNs = 0)
{
    public static RunStep On => new(null);
    public static RunStep After(ulong timeNs) => new(null, timeNs);
    public static RunStep Done(int code) => new(code);
}
