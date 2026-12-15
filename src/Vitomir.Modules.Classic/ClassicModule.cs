// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Modules;

namespace Vitomir.Modules.Classic;

/// <summary>
/// The Classic module: 1.1, the base game, as a module on the platform — release 1.
/// Its rules, story and simulation are Vitomir's remake of 1.1 as it stands (<c>Vitomir.Engine</c> and
/// <c>Vitomir.Scripting</c>, shipped in its <c>bin\</c>). Its world keeps the frame's time (<see cref="FrameTime"/>), and its one
/// system is 1.1's whole frame (<see cref="ClassicFrames"/>), which the program's one loop steps once a frame on its host. It
/// reads no data of its own through the registry yet (1.1's files are the player's install, the program's
/// <see cref="IProgram.GameFolder"/>). It never draws: it says each frame to the 1.1 look.
/// </summary>
public sealed class ClassicModule : IModule
{
    /// <summary>The module's version, as its <c>module.json</c> says.</summary>
    public const string Version = "0.1.0";
    /// <summary>What its stamp names as its formulae: the original game's, version 1.1.</summary>
    public const string Formulae = "1.1";

    ClassicFrames? frames;
    IProgram? program;
    IClassicHost? host;
    global::Vitomir.Platform.Net.INetwork? network;
    /// <summary>The modules' screens the program offers at the services door, if it offers them (handed to the frame).</summary>
    global::Vitomir.Platform.Interface.IScreensOver? screens;

    public ModuleInfo Info { get; } = new("classic", Version, Formulae);

    public ModuleStamp Stamp { get; private set; } = new("classic", "1.1", Formulae, false, "");

    /// <summary>
    /// Nothing to read or refuse yet: the game's files are the player's 1.1 install. What the program offers at the services door is
    /// kept for the frame: the program itself (<see cref="IProgram"/>), its host's services (made the game's host contract,
    /// <see cref="IClassicHost"/>: the window, the clock, the keyboard, the pointer, the clipboard, the look's opening, the speakers,
    /// the developer's when offered),
    /// the network (<see cref="global::Vitomir.Platform.Net.INetwork"/>: the game's transports opened from it), and the modules' screens (<see cref="global::Vitomir.Platform.Interface.IScreens"/>), which the game draws over its interface.
    /// </summary>
    public void Configure(ModuleConfigContext context)
    {
        Stamp = new("classic", context.Profile ?? "1.1", Formulae, false, "");
        global::Vitomir.Engine.PlatformDoor.Take(context.Services);   // what the engine asks of the platform's (the network, the films, streamer mode, the setup, the release, the window)
        program = context.Services.Find<IProgram>();
        host = context.Services.Find<IWindow>() is { } window && context.Services.Find<IHostClock>() is { } clock
               && context.Services.Find<IKeyboard>() is { } keyboard && context.Services.Find<IPointer>() is { } pointer
               && context.Services.Find<IClipboard>() is { } clipboard && context.Services.Find<IClassicLooks>() is { } looks
               && context.Services.Find<ISpeakers>() is { } speakers
            ? new DoorHost(window, clock, keyboard, pointer, clipboard, looks, speakers, context.Services.Find<IDeveloperHost>())
            : null;                                               // the host contract made of the door's services (none: unhosted)
        network = context.Services.Find<global::Vitomir.Platform.Net.INetwork>();
        screens = context.Services.Find<global::Vitomir.Platform.Interface.IScreensOver>();
    }

    /// <summary>The game's world keeps the frame's time, and 1.1's frame is its one system (one for the module's life: the engine's statics).</summary>
    public void Register(WorldBuilder world) =>
        world.UseTime(new FrameTime()).System(Phase.Input, 0, "classic.frame", frames ??= new ClassicFrames(program, host, screens, network));
}
