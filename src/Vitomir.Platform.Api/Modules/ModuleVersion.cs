// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;

using Vitomir.Platform.Core;

namespace Vitomir.Platform.Modules;

/// <summary>
/// A module's or the platform's version, <c>major.minor.patch</c>. The major goes up for a change that breaks dependents (for a
/// content module, removing or renaming an asset id), so a dependency names the lowest version it accepts and, through it, the
/// major it needs (<see cref="Satisfies"/>).
/// </summary>
/// <param name="Major">Goes up for a change that breaks dependents.</param>
/// <param name="Minor">Goes up for an addition.</param>
/// <param name="Patch">Goes up for a fix.</param>
public readonly record struct ModuleVersion(int Major, int Minor, int Patch) : IComparable<ModuleVersion>
{
    /// <summary>Reads <c>major.minor.patch</c>: exactly three whole numbers (no <c>v</c> prefix, no pre-release tag).</summary>
    public static bool TryParse(string? text, out ModuleVersion version)
    {
        version = default;
        var parts = text?.Split('.') ?? [];
        if (parts.Length != 3) return false;
        var n = new int[3];
        for (int i = 0; i < 3; i++)
        {
            var p = parts[i];
            if (p.Length == 0 || p.Length > 9 || (p.Length > 1 && p[0] == '0')) return false;
            foreach (char c in p) if (c is < '0' or > '9') return false;
            n[i] = int.Parse(p, NumberStyles.None, CultureInfo.InvariantCulture);
        }
        version = new ModuleVersion(n[0], n[1], n[2]);
        return true;
    }

    /// <summary>Reads <c>major.minor.patch</c> as <see cref="TryParse"/> does; throws a <see cref="FormatException"/> for anything else.</summary>
    public static ModuleVersion Parse(string text) =>
        TryParse(text, out var v) ? v : throw new FormatException($"'{text}' is not a version (major.minor.patch)");

    /// <summary>
    /// Returns whether a dependency asking for at least <paramref name="least"/> accepts this version: the same major (a different major is
    /// a breaking change either way) and not lower.
    /// </summary>
    public bool Satisfies(ModuleVersion least) => Major == least.Major && CompareTo(least) >= 0;

    /// <summary>Orders versions by major, then minor, then patch.</summary>
    public int CompareTo(ModuleVersion other) =>
        Major != other.Major ? Major.CompareTo(other.Major)
        : Minor != other.Minor ? Minor.CompareTo(other.Minor)
        : Patch.CompareTo(other.Patch);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");
}

/// <summary>
/// The platform's public surface as modules see it. The surface is versioned: a module states the version it was built for, and
/// the loader refuses a module built for an incompatible one, naming it. This is the one place the platform API's version is
/// written.
/// </summary>
public static class PlatformApi
{
    /// <summary>
    /// The platform API's version. Raise the major when a change can break a module built for the old one (a member removed or
    /// changed in meaning), the minor when something is added, and the patch for a fix.
    /// </summary>
    /// <remarks>
    /// <para>1.1.0: a module's own frame loop (<c>IModule.Loop</c>, <c>IGameLoop</c>). A module built for 1.0.0 runs as before.</para>
    /// <para>1.2.0: the audio output (<c>Vitomir.Platform.Audio</c>) and <c>LoopContext.Sound</c> for a loop.</para>
    /// <para>1.3.0: the neutral input completed (<see cref="LoopInput.Key"/>, <see cref="LoopInput.Mods"/>,
    /// <see cref="LoopInput.Buttons"/>; the window's events in <see cref="LoopInputKind"/>; <see cref="LoopMods"/>,
    /// <see cref="LoopScancode"/>, <see cref="LoopKey"/>, <see cref="LoopButton"/>).</para>
    /// <para>1.4.0: the window's rules (<c>Vitomir.Platform.Windowing</c>: the modes, the desktop's usable area, the picture's bars,
    /// the saved position, <c>WindowKeys</c> and <c>IWindowSettings</c>), window settings saved per game
    /// (<c>GameWindowSettings</c>, <c>ReadOnlyWindowSettings</c>), and the developer switch (the platform's
    /// <c>DeveloperSwitch</c>: a module's loop accepts the switches its manifest declares, and any other only with it).</para>
    /// <para>1.5.0: the pushed frame. A loop played in a window is run frame by frame by the program's host, which hands it the
    /// host's services at the start (<c>LoopContext.Host</c>) and each frame's time on the host's clock (<c>HostFrame.TimeNs</c>);
    /// the loop says when the host may begin the next frame (<c>LoopResult.NextFrameNs</c>). The platform renderer's host contract
    /// lost its pulls (the movies' raw poll, the waits) and the windowed game's door (<c>IClassicGame</c>).</para>
    /// <para>1.6.0: the API in its own assembly (<c>Vitomir.Platform.Api</c>: the world, its entities, stores, events and schedule,
    /// and the module contract); the door to the platform's services (<see cref="IServices"/>, on
    /// <see cref="ModuleConfigContext.Services"/> and <see cref="WorldBuilder.Services"/>); a module's assets as an interface
    /// (<see cref="IModuleAssets"/>); and the parts that may still change marked with <see cref="PreviewAttribute"/>. A module's own
    /// frame loop moved from <c>IModule.Loop</c> to <c>ILoopModule</c> (beside <c>IGameLoop</c>, in <c>Vitomir.Platform</c>).
    /// Strictly a break, but kept a minor because the only module with a loop was the Classic game, built with the platform;
    /// <c>IGameLoop</c> itself goes in 2.0.0.</para>
    /// <para>1.7.0: lasting names for entities (<see cref="PersistentId"/>, <see cref="PersistentIds"/>), places and their scopes
    /// (<see cref="PlaceId"/>, <see cref="PlaceScopes"/>), and timers owned by a place (<see cref="Timers"/>). Preview.</para>
    /// <para>1.8.0: the game's time as a policy (<see cref="ITimePolicy"/>: <see cref="FixedTime"/>, <see cref="FrameTime"/>,
    /// <see cref="RoundsTime"/>; <see cref="WorldBuilder.UseTime"/>, <see cref="World.Time"/>). Preview.</para>
    /// <para>1.9.0: the game's visible text by id (<see cref="Text.IStrings"/>, <see cref="Text.StringTable"/>), given through the
    /// services door with each module's own tables (<c>Language\&lt;language&gt;\*.json</c>). Preview.</para>
    /// <para>1.10.0: the platform's sound (<see cref="Audio.IAudio"/>: buses, flat and positioned voices, a listener, music that
    /// crossfades; <see cref="Audio.AudioClip"/>, <see cref="Audio.PlayRequest"/>), given through the services door. Preview.</para>
    /// <para>1.11.0: the platform's saves (<see cref="Saves.ISaves"/>, <see cref="Saves.ISaveSection"/>,
    /// <see cref="Saves.SaveManifest"/>): a module's own sections in the platform's save container, checked as a whole before a
    /// load. Preview.</para>
    /// <para>1.12.0: the platform's screens (<see cref="Interface.IScreens"/>, <see cref="Interface.IScreen"/>,
    /// <see cref="Interface.IScreenData"/>, <see cref="Interface.ScreenAction"/>): a module's screens as its assets, opened, bound
    /// to its data and listened to. Preview.</para>
    /// <para>1.13.0: releasing an entity's lasting name so it can be given again (<see cref="PersistentIds.Release"/>), and the
    /// game's time as its policy counts it (<see cref="ITimePolicy.SecondsAfter"/>, <see cref="FrameTime.Seconds"/>: under the frame
    /// policy, <see cref="World.Seconds"/> is the frames' own times). Preview.</para>
    /// <para>1.14.0: timers on a place's own clock (<see cref="Timers.SetAt"/>, <see cref="Timers.TakeDue"/>,
    /// <see cref="ClockTimer"/>, <see cref="TimerArgs"/>): due at a time in seconds on the clock the module keeps for the place,
    /// kept in the order set, with ties ordered by the module's rule. Preview.</para>
    /// <para>1.15.0: the world's words (<see cref="NameTable"/>, <see cref="NameId"/>): a word a component refers to is held as a
    /// number, so the component stays plain data; the table is digested and saved with the world. Preview.</para>
    /// <para>1.16.0: the story model (<see cref="Story"/>, <see cref="Trigger"/>): triggers whose handlers run immediately in
    /// their place's scope, nesting, and the story's named state, digested and saved with the world. Preview.</para>
    /// <para>1.17.0: scenes (<see cref="Scenes"/>, <see cref="SceneHolds"/>, <see cref="SceneShot"/>): one scene at a time per
    /// place, holding the player's input, the camera and the place's minds as it says, with a shot for the camera and a cast it
    /// directs, begun and ended by its owner with the story's triggers, digested and saved with the world. Preview.</para>
    /// <para>1.18.0: the movement interfaces (<see cref="IMover"/>, <see cref="IPathfinder"/>, <see cref="MoverStand"/>): what the
    /// shared services ask of a module's movement, first used by scenes (<see cref="Scenes.Put"/>, <see cref="Scenes.Walk"/>,
    /// <see cref="Scenes.Mover"/>). Preview.</para>
    /// <para>1.19.0: the story as data (<see cref="StoryRules"/>, <see cref="StoryHooks"/>, <see cref="StoryArgs"/>): a module's
    /// story rules read from its JSON (triggers, conditions, effects), with named hooks for the rest. Preview.</para>
    /// <para>1.20.0: dialogue (<see cref="Dialogue"/>, <see cref="DialogueGraph"/>, <see cref="DialogueRun"/>,
    /// <see cref="IDialogueRules"/>, <see cref="DialogueRules"/>): conversations as events of lines, replies, jumps and pauses, one
    /// at a time per place, stepped on the module's clock and telling the story as they go, with a module's rules for who speaks
    /// and how long a step lasts; digested and saved with the world. Preview.</para>
    /// <para>1.21.0: inventories (<see cref="Inventories"/>, <see cref="ContainerShape"/>, <see cref="ItemStack"/>,
    /// <see cref="ItemPlace"/>, <see cref="IContainerRules"/>, <see cref="ContainerRules"/>): items placed in containers' slots,
    /// grids and lists, one order across a container, the story told as items are taken and placed, and a module's rules for
    /// footprints, fits, finding a place and joining the order; saved with the world. Preview.</para>
    /// <para>1.22.0: placing an item by a game's own rules (<see cref="Inventories.Place"/>): a game that keeps its inventories
    /// itself reports them to the platform, unchecked (the Classic game's characters).</para>
    /// <para>1.23.0: orders (<see cref="Orders"/>, <see cref="Order"/>, <see cref="OrderDone"/>, <see cref="OrderRule"/>): what a
    /// seat asks of the game, applied at the start of the next tick by the module's rules, reported as taken (what a recording
    /// keeps), sent to a host from a player's machine, and saved with the world. Preview.</para>
    /// <para>1.24.0: the host services (<see cref="Hosting.IWindow"/>, <see cref="Hosting.IHostClock"/>,
    /// <see cref="Hosting.IKeyboard"/>, <see cref="Hosting.IPointer"/>, <see cref="Hosting.IClipboard"/>,
    /// <see cref="Hosting.IDeveloperHost"/>), with the window's request, its modes and settings, the scripted input's keys and the
    /// neutral input's events moved into the API. Preview.</para>
    /// <para>1.25.0: the 1.1 look's data in the API (the Classic snapshot, <c>Presentation.Classic</c>; the draw list and its
    /// geometry, <c>Interface</c>): what a module fills in and the platform draws. Preview.</para>
    /// <para>1.26.0: the 1.1 look as a service (<c>IClassicLook</c>: its picture, a place shown, a screen with no world), and what
    /// goes over a frame as data (<c>ClassicOver</c>). Preview.</para>
    /// <para>2.0.0: one loop for every module. The program steps every game's world as its time policy says, and a
    /// module's own loop (<c>ILoopModule</c>, <c>IGameLoop</c>, <c>LoopContext</c>, <c>HostFrame</c>, <c>LoopResult</c>) is gone;
    /// what a game asks of the program goes through its door (<c>IProgram</c>, preview). A new major: a module built for 1.x is
    /// refused.</para>
    /// <para>2.1.0: the network as a service (<c>INetwork</c>): a transport opened for a game (<c>INetPeer</c>, its
    /// connections <c>INetConnection</c>, its events, channels and counts), the tape's interface and the wire's rules, the connector
    /// seam (<c>IConnector</c>) and the wire's limits. Preview.</para>
    /// <para>2.2.0: the rest of a game's host through the door: opening the 1.1 look (<c>IClassicLooks</c>,
    /// <c>LookAsk</c>), the speakers (<c>ISpeakers</c>) with the sound output's types (<c>AudioOutput</c>, <c>AudioFormat</c>,
    /// <c>IAudioSource</c>, <c>IAudioDevice</c>), and what the window receives (<c>IWindow.Heard</c>). Preview.</para>
    /// <para>2.3.0: what the game reads from the platform as data: a player module's layer, its kinds, its code and
    /// the interface actions (<c>PlayerModuleLayer</c>, <c>PackKinds</c>, <c>ModuleCode</c>, <c>InterfaceAction</c>), the port taken
    /// (<c>PortTakenException</c>) and the window modes' names (<c>WindowModes</c>). Preview.</para>
    /// <para>2.4.0: the platform's own services a game asks for at the door: movies (<c>IFilms</c>,
    /// <c>FFmpegFound</c>), streamer mode (<c>IStreamerMode</c>), setup (<c>IGameSetup</c>, <c>CarriedFile</c>,
    /// <c>ImportedGame</c>), the release (<c>IRelease</c>), password proof (<c>INetwork.Proof</c>, <c>INetwork.Proves</c>), the
    /// window's grip (<c>IWindow.GripShown</c>, <c>IWindow.GripOver</c>, <c>WindowGrip</c>) and the window's section
    /// (<c>WindowKeys.Section</c>). Preview.</para>
    /// <para>2.5.0: the rest of what the Classic game asks of the platform: screens over a game's own interface
    /// (<c>IScreensOver</c>), the player's modules (<c>IPlayerModules</c>), streamer mode saved or not and started
    /// (<c>IStreamerMode.Set</c>, <c>Begin</c>), and as data the overlay font (<c>OverlayFont</c>), the secret switches
    /// (<c>SecretSwitches</c>), the frame keys (<c>FrameKeys</c>) and the read-only window settings
    /// (<c>ReadOnlyWindowSettings</c>). Preview.</para>
    /// <para>2.6.0: withdrawing a game's own string tables (<c>IStrings.Withdraw</c>), so the Classic game's go into the program's
    /// strings run by run. Preview.</para>
    /// <para>2.7.0: a game that writes its own save file starts the manifest with its saves and has a save checked there
    /// (<c>ISaves.NewManifest</c>, <c>ISaves.Check</c>, <c>SaveCheck</c>); the manifest's part, sections folder and text are in the
    /// API (<c>SaveManifest.Part</c>, <c>SectionsFolder</c>, <c>PartOf</c>, <c>Write</c>, <c>Read</c>), so the Classic game's saves
    /// use it. Preview.</para>
    /// <para>2.8.0: the level's space as a game asks for it: <c>ISpace</c> (rays, sweeps, overlaps and
    /// push-out, the floor, a triangle's corners, normal, surface and material, the marks, ladders, places, exits and anchors),
    /// <c>INavigation</c> (the nearest walkable point, routes, random reachable points), <c>SpaceSurface</c> and the space's data
    /// types (<c>CollisionHit</c>, <c>Capsule</c>, <c>SweepMath</c>, <c>Ladder</c>, <c>TurnedBox</c>, <c>LevelExit</c>,
    /// <c>PlaceKind</c>, <c>LevelAnchor</c>, <c>NoClimbArea</c>, <c>HoldsArea</c>). Preview.</para>
    /// <para>2.9.0: the modern look's data: the frame the Reimagined game hands the renderer
    /// (<c>FrameView</c>, <c>ViewPoint</c>, <c>DrawnCharacter</c>, the reticle's answer and target), the skinned model's data
    /// (<c>SkinnedModel</c>, <c>SkinVertex</c>, <c>BoneInfo</c>, <c>BoneTransform</c>, <c>Skeleton</c>, <c>ModelPart</c>), the
    /// cursors, the combat log, the developer overlays' marks (<c>AwarenessMark</c> and <c>AwarenessEdge</c>, <c>DrawnVolume</c>,
    /// <c>ReachMoves</c> and <c>ReachMark</c>, <c>SwingTrailKind</c> and <c>SwingTrailLine</c>, <c>SwingArcQuad</c>,
    /// <c>BlowCueMark</c>) with the enums they use (<c>Awareness</c>, <c>BodyRegion</c>, <c>PointerVerb</c>), and the recording's
    /// module (<c>TapeModule</c>). Preview.</para>
    /// <para>2.10.0: actions and bindings: the bindings model (<c>InputSourceKind</c>,
    /// <c>InputSource</c>, <c>BindingNames</c>, <c>BindingTable</c>) and what a game's Controls page lists (<c>ActionRow</c>,
    /// <c>ControlsActions</c>: its main actions in order, a second group under its own heading, and those it doesn't list).
    /// Preview.</para>
    /// <para>2.11.0: a game's own options on the Controls page: <c>IControlsOptions</c> (the game's
    /// screen file placed where the page's "options" part is, its values written into the page's data and read back, and its own
    /// defaults for the page's Defaults button). Preview.</para>
    /// <para>2.12.0: what the Reimagined game's library read from the platform itself: <c>IOneOneFiles</c> (the
    /// player's 1.1 install by the original game's paths, as the platform's install reader gives it), <c>NavAgent</c> and the
    /// navigation agent, mixed cells and the ledge filter, <c>IKeptState</c> (a service's state saved with the world),
    /// <c>World.AddLateService</c> (a service the digest never reads, added once the world is built), <c>KeptJson</c>,
    /// <c>TextureHalving</c>, <c>CanonicalJson</c> and <c>ContentHash</c>. Preview.</para>
    /// <para>2.13.0: the settled parts (2.0's release): what two of the three reference games use, and what those parts take
    /// and give (79 types and three members: the world, its slots, places, timers and lasting ids, the story, scenes, dialogue,
    /// inventories, the module's door, screens, saves and strings), no longer marked preview. The mark now names the parts most
    /// likely to change; no part is guaranteed.</para>
    /// <para>2.14.0: opening the modern look: <c>IModernLooks</c> (the platform renderer, created on the
    /// host's window, or with none at the run's size, by the first game that asks), <c>IModernLook</c> (a level package loaded and
    /// streamed, a <c>FrameView</c> drawn with the screens over it, the picture's size and position, a screenshot),
    /// <c>ModernLookAsk</c> and <c>PeopleSkinningAsk</c>. Preview.</para>
    /// <para>2.15.0: the actions the player's bindings make from the input: <c>IActions</c> (each
    /// tick's held actions and each frame's presses, the pointer's position, the look, the camera's swing and the fly view's turn).
    /// Preview.</para>
    /// <para>2.16.0: a game's part of the program's pause menu and Controls page: <c>IGameControls</c> (the
    /// actions the page lists, the game's own options placed in it, what the game does with them on OK, a note), for a game whose
    /// manifest asks for the program's menus (<c>"menus": "program"</c>). Also: a level opened as a game asks for it:
    /// <c>ILevelSpaces</c> (a package, or a ground built in code, opened as an <c>ISpace</c>), <c>LevelStarts</c> (a level's starts,
    /// found by number or name), <c>BuiltInGround</c> (their names), <c>LevelPlaces</c> and <c>LevelPlace</c> (a level's places,
    /// <c>ISpace.Places</c>), <c>INavigation.Polygons</c> and <c>Ladder.OnFace</c>; a module's data overrides
    /// (<c>DataOverride</c>, <c>DataOverrideOp</c>, <c>JsonPointer</c>, <c>DataOverrides</c>: a scenario's edits to a module's data
    /// by JSON pointer); a world game's saves (<c>ISaves.Replace</c>, <c>KeepWorld</c>, <c>Write</c>, <c>Read</c>;
    /// <c>SavePlayed</c>); frame systems (<c>WorldBuilder.FrameSystem</c>, <c>World.Frame</c>, <c>World.HasFrameSystems</c>: what a
    /// world of fixed ticks draws once per shown frame on the one loop); <c>WorldBuilder.AfterBuild</c> (what a module does with the
    /// world once it is built); <c>WorldBuilder.StepEndSystem</c> (what reads a finished step); and <c>IProgram.Restart</c> (a game
    /// started again in the same window, as loading another setup's save requires). Preview.</para>
    /// <para>2.17.0 (the platform's 2.2.0; everything added since 2.1.0 shipped 2.16.0): controllers in the neutral input
    /// (<see cref="LoopInputKind.ControlDown"/>, <see cref="LoopInputKind.ControlUp"/>, <see cref="LoopInputKind.ControlAxis"/>,
    /// <see cref="LoopInputKind.ControlAdded"/>, <see cref="LoopInputKind.ControlRemoved"/>; <see cref="LoopControl"/>,
    /// <see cref="LoopInput.IsControl"/>): a gamepad's buttons, sticks and triggers by standard names, and a joystick's buttons, axes
    /// and hats by number; and what is plugged in, <c>Hosting.IControllers</c> and <see cref="LoopController"/> (its kind of pad,
    /// <see cref="LoopControllerFamily"/>, its name, GUID and make, and the inputs it has), and the keyboards, <c>Hosting.IKeyboards</c>
    /// and <see cref="LoopKeyboard"/>. A level's moving parts: <c>SpaceMover</c>, <c>SpaceMoverPart</c>, <c>SpaceMoverClip</c>,
    /// <c>LevelMovers</c> and <c>LevelMoversSystem</c> (the parts moved on the world's ticks, their states kept and saved),
    /// <c>ISpace.Movers</c> and <c>ISpace.MoverParts</c>, <c>MovingSpace</c> (a part solid where it is) and <c>ShutWays</c> (routes
    /// kept off a shut way), and <c>FrameView.MoverPoses</c>. A game's loading screen: <c>GameStart.Loading</c>,
    /// <c>ILoadingSteps</c> and <c>GameLoading</c>. A save written on a worker (<c>ISaves.WriteSoon</c>), and a texture's pixels
    /// let go and read again (<c>TextureImage.ReleasePixels</c>, <c>Reload</c>, <c>PixelsHeld</c>). Preview.</para>
    /// </remarks>
    public static readonly ModuleVersion Version = new(2, 17, 0);

    /// <summary>
    /// Returns why a module built for <paramref name="builtFor"/> can't run on this platform, or null when it can. It can when it
    /// has the same major and isn't a newer minor than this platform (a newer minor may use something this platform doesn't have).
    /// </summary>
    public static string? Refuses(ModuleVersion builtFor) =>
        builtFor.Major != Version.Major
            ? $"it was built for platform API {builtFor}, and this platform is {Version} (another major: incompatible)"
            : builtFor.Minor > Version.Minor
                ? $"it was built for platform API {builtFor}, a newer minor than this platform's {Version}"
                : null;
}
