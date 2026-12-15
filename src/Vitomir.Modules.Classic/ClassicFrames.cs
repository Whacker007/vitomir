// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// 1.1's frame as the game world's one system, on the program's one loop (Q276 (a)).
using System.Globalization;
using Vitomir.Engine.Diagnostics;
using Vitomir.Platform.Core;
using Vitomir.Platform.Hosting;

namespace Vitomir.Modules.Classic;

/// <summary>
/// 1.1's frame, the game world's one system (Vitomir's own; Q276 (a)). The program's one loop steps the Classic game's world once a
/// frame (it keeps the frame's time, <see cref="FrameTime"/>), and this system is the whole frame: 1.1's frame controller, the
/// module's library <c>Vitomir.Classic</c> — the process's runs, the front end, the game, its films, the network's windowless
/// runs — given the frame's time and input through the door (<see cref="IProgram"/>), and asking the program through it for the
/// next frame's earliest time and the end. Started on its first frame with the game's command line, on the program's host (the
/// Classic host contract, <see cref="IClassicHost"/>, offered at the door until it is retired). Its things are in the module's
/// folders (<see cref="IProgram.Folders"/>).
/// <para><b>Headless</b>: <c>--headless --frames n</c> is the same frame on the same host, made with no window
/// (<c>SdlHost.Windowless</c>: its picture a target of the run's size on the GPU, drawn and never shown), so every frame of a
/// headless run is the one frame a window's is.</para>
/// <para>One Classic per process: the engine keeps its launch in statics (<c>Chance</c>, the Fixes, the options).</para>
/// </summary>
internal sealed class ClassicFrames(IProgram? program, IClassicHost? host, global::Vitomir.Platform.Interface.IScreensOver? screens,
                                    global::Vitomir.Platform.Net.INetwork? network = null) : ISystem
{
    /// <summary>The controller's runs, once started.</summary>
    global::Vitomir.ClassicProgram? runs;

    /// <summary>The switches that make a run a network game: a headless run refuses them (the dedicated host and the bot open no window without it).</summary>
    internal static readonly string[] NetworkSwitches = ["--host", "--join", "--headless-server", "--net-bot", "--mp-game"];

    /// <summary>The headless copy's snapshot measure (<c>--snapshot</c>), retired with it: said and taken out.</summary>
    internal const string SnapshotSwitch = "--snapshot";

    /// <summary>The tape's switches, which work on a run that shows its picture (the tape's <c>window</c> and <c>drawn</c> lines are a window's).</summary>
    internal static readonly string[] TapeSwitches = ["--record", "--replay", "--replay-check"];

    /// <summary>The module's id, whose folders it keeps its things in.</summary>
    internal const string ModuleId = "classic";

    public void Run(World world)
    {
        var door = program ?? throw new ClassicStartException(Unhosted);
        runs ??= Start(door);
        var step = runs.Frame(door.FrameTimeNs, door.FrameInput);
        if (step.Quit is { } code) door.Quit(code, step.Reason);
        else if (step.NextFrameNs > 0) door.NotBefore(step.NextFrameNs);
    }

    const string Unhosted = "the Classic game is played on the program's host (vitomir-platform --game classic; "
        + "--headless <file.png> for a still, --headless --frames <n> for frames with no window)";

    /// <summary>
    /// 1.1 played on the program's host: the controller made with 1.1's command line (<see cref="IProgram.Args"/>). Its things in
    /// the module's folders: the player's settings (<c>vitomir.ini</c>), saves, multiplayer characters, logs and screenshots in the
    /// module's user folder, the installed settings layer read from the module's own folder, the scripts' cache in its cache folder
    /// (<see cref="HostFolders"/>), never the old program's <c>%LOCALAPPDATA%\Vitomir</c> nor the program's or the module's folder.
    /// </summary>
    global::Vitomir.ClassicProgram Start(IProgram door)
    {
        if (host is null) throw new ClassicStartException(Unhosted);
        string[] args = [.. door.Args];
        // The copy's measure of the snapshot: every frame of the one frame fills it, a window's or a headless one's, so the switch
        // is said and taken out.
        if (args.Contains(SnapshotSwitch))
        {
            door.Say($"classic: {SnapshotSwitch}: every frame fills the snapshot (the headless loop's copy, which measured it, is retired)");
            args = [.. args.Where(a => a != SnapshotSwitch)];
        }
        if (door.Headless) args = Headless(args);
        var folders = door.Folders(ModuleId);
        Directory.CreateDirectory(folders.User);
        // The game's transports opened from the program's network (Q272 (a)), as offered at the door.
        if (network is not null) global::Vitomir.Engine.Net.NetTape.Network = network;
        HostFolders.Use(folders.User, folders.Module, folders.Cache);
        door.Ending += HostFolders.Clear;                         // the process's folders let go with the program
        door.Say($"classic: the game's folder {HostFolders.User} (its settings, rules, saves, multiplayer characters, logs and screenshots); "
               + $"scripts' cache {Vitomir.Engine.Vfs.GameData.CodexCache}");
        return new global::Vitomir.ClassicProgram(args, host, tools: null, screens);
    }

    /// <summary>A headless run's command line: no network game, no tape; the harness's seed, muted, no films.</summary>
    internal static string[] Headless(string[] args)
    {
        if (NetworkSwitches.FirstOrDefault(args.Contains) is { } network)
            throw new ClassicStartException($"{network}: a network game is not played headless (--headless --frames); "
                + "host or join without --headless (a window), take a still with --headless <file.png> --settle <seconds>, "
                + "or run --headless-server or --net-bot, which open no window");
        if (TapeSwitches.FirstOrDefault(args.Contains) is { } tape)
            throw new ClassicStartException($"{tape}: a tape works on a run that shows its picture: leave out --headless "
                + "(SDL_VIDEO_DRIVER=offscreen runs it with no window on the screen)");
        var made = new List<string>(args);
        if (!made.Contains("--seed") && !made.Contains("--ai-seed"))
            made.AddRange(["--seed", Vitomir.Engine.Ai.Chance.HarnessSeed.ToString(CultureInfo.InvariantCulture)]);
        foreach (var quiet in new[] { "--mute", "--no-video" })
            if (!made.Contains(quiet)) made.Add(quiet);
        return [.. made];
    }
}

/// <summary>Why the Classic game would not start: said as the program's error.</summary>
internal sealed class ClassicStartException(string message) : Exception(message);
