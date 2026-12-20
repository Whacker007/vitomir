// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Modules;

/// <summary>A module's name and versions.</summary>
/// <param name="Id">The module's id.</param>
/// <param name="Version">Its version.</param>
/// <param name="FormulaVersion">The version of its formulae (its rules' numbers), which a trace carries.</param>
public sealed record ModuleInfo(string Id, string Version, string FormulaVersion);

/// <summary>
/// The stamp every trace carries (the rules package's <c>ModuleStamp</c>): which module and profile
/// decided, which version of its formulae, and whether it ran as non-shipping research (the sandbox).
/// </summary>
/// <param name="ModuleId">The module that decided.</param>
/// <param name="ProfileId">The profile it decided under.</param>
/// <param name="FormulaVersion">The version of its formulae.</param>
/// <param name="NonshippingResearch">Whether it ran as non-shipping research (the sandbox).</param>
/// <param name="ConfigHash">The hash of the configuration it ran with.</param>
public sealed record ModuleStamp(string ModuleId, string ProfileId, string FormulaVersion, bool NonshippingResearch, string ConfigHash);

/// <summary>
/// Thrown when a module refuses to run (design principle 8: fail closed) because its configuration names something it won't run
/// with, such as an unresolved value in a shipping profile, a sandbox that isn't switched on, or a malformed file. Every reason is
/// listed.
/// </summary>
public sealed class ModuleRefusedException(string moduleId, IReadOnlyList<string> reasons)
    : Exception($"module {moduleId} refused to start: {string.Join("; ", reasons)}")
{
    /// <summary>The module that refused.</summary>
    public string ModuleId { get; } = moduleId;
    /// <summary>Every reason it refused.</summary>
    public IReadOnlyList<string> Reasons { get; } = reasons;

    /// <summary>What the player can do about it, shown by the program after the reasons (the loader names the switches the module's manifest declares); empty for none.</summary>
    public string Hint { get; init; } = "";
}

/// <summary>
/// What the loader gives a module before it registers: its data and assets, read by id through the registry
/// (<see cref="IModuleAssets"/>: its own ids, its dependencies' and the original game's; never a path), the switches and profile it
/// was started with, and the platform's services (<see cref="Services"/>). A module reads only by id, so an override can stand in
/// for any of its files.
/// </summary>
public sealed class ModuleConfigContext
{
    /// <summary>The module's view of the assets: <c>Assets.Own("profiles/x")</c> is <c>&lt;its id&gt;:profiles/x</c>.</summary>
    public required IModuleAssets Assets { get; init; }

    /// <summary>The switches given on the command line that its manifest declares (for example <c>sandbox</c>).</summary>
    public IReadOnlySet<string> Switches { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The profile asked for by name, or null for the module's default.</summary>
    public string? Profile { get; init; }

    /// <summary>The platform's shared services, asked for by type (<see cref="IServices"/>).</summary>
    public IServices Services { get; init; } = ServiceSet.Empty;
}

/// <summary>
/// A game module: the rules of one game on the platform. It reads and checks its own
/// data in <see cref="Configure"/> (throwing <see cref="ModuleRefusedException"/> to refuse), then adds its
/// components, systems, events and services to the world in <see cref="Register"/>. It never draws and
/// never references the renderer.
/// </summary>
public interface IModule
{
    /// <summary>
    /// The module's id and version, as its manifest names them (the loader checks they agree), and its formula version.
    /// </summary>
    ModuleInfo Info { get; }

    /// <summary>Reads and validates the module's data; throws <see cref="ModuleRefusedException"/> to refuse.</summary>
    void Configure(ModuleConfigContext context);

    /// <summary>The stamp of the configuration <see cref="Configure"/> settled on.</summary>
    ModuleStamp Stamp { get; }

    /// <summary>
    /// A line the program must show on screen while the module runs as configured (the Reimagined module's research sandbox uses
    /// it), or null. The program knows a module only through this interface.
    /// </summary>
    string? Banner => null;

    /// <summary>
    /// Registers the module's component stores, events, services and systems with the world being built, after every module
    /// it depends on.
    /// </summary>
    void Register(WorldBuilder world);
}

/// <summary>
/// Builds a <see cref="World"/>. The platform's services and every module register their component stores, events, services and
/// systems here, then <see cref="Build"/> fixes the schedule. Registration order is the digest's order, so it must itself be fixed:
/// the program registers the platform first, then the modules in the game's order.
/// </summary>
public sealed class WorldBuilder
{
    readonly World world;
    readonly List<Action<World>> afterBuild = [];
    bool built;

    /// <summary>
    /// Creates a builder for a new world whose random streams are seeded from <paramref name="seed"/>. The people hooks are its
    /// first service.
    /// </summary>
    public WorldBuilder(ulong seed)
    {
        world = new World(seed);
        People = new PeopleHooks();
        world.AddService(People);
    }

    /// <summary>The hooks modules use to dress the people the program creates (also registered as a world service).</summary>
    public PeopleHooks People { get; }

    /// <summary>The platform's shared services, asked for by type (<see cref="IServices"/>). The program sets them.</summary>
    public IServices Services { get; init; } = ServiceSet.Empty;

    /// <summary>
    /// Registers the component type <typeparamref name="T"/>. Its store is part of the world's digest unless <paramref
    /// name="digested"/> is false (state used only for the picture).
    /// </summary>
    public WorldBuilder Component<T>(bool digested = true) where T : struct
    {
        Check();
        world.AddStore(new Store<T>(digested));
        return this;
    }

    /// <summary>
    /// Registers the event type <typeparamref name="T"/> with its queue (<see cref="World.Events{T}"/>), which turns over every tick.
    /// </summary>
    public WorldBuilder Event<T>() where T : struct
    {
        Check();
        world.AddService(new EventQueue<T>());
        return this;
    }

    /// <summary>
    /// Registers <paramref name="service"/> as the world's service of type <typeparamref name="T"/>. An <see cref="IDigestedService"/>
    /// is part of the digest, in registration order.
    /// </summary>
    public WorldBuilder Service<T>(T service) where T : class
    {
        Check();
        world.AddService(service);
        return this;
    }

    /// <summary>Sets the game's time policy (<see cref="ITimePolicy"/>). Without one, the world uses whole ticks (<see cref="FixedTime"/>).</summary>
    public WorldBuilder UseTime(ITimePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        Check();
        world.Time = policy;
        return this;
    }

    /// <summary>
    /// Registers a system to run every tick in <paramref name="phase"/>, placed by <paramref name="order"/> and then by its
    /// <paramref name="name"/>, which must be unique.
    /// </summary>
    public WorldBuilder System(Phase phase, int order, string name, ISystem system)
    {
        Check();
        world.Schedule.Add(phase, order, name, system);
        return this;
    }

    /// <summary>Registers a system made from a delegate (<see cref="System(Phase, int, string, ISystem)"/>).</summary>
    public WorldBuilder System(Phase phase, int order, string name, Action<World> run) =>
        System(phase, order, name, new DelegateSystem(run));

    /// <summary>
    /// Registers a frame system. The program's loop runs it once per shown frame, after that frame's steps, ordered by
    /// <paramref name="order"/> and then by <paramref name="name"/>, which must be unique among frame systems. It is for what a game
    /// with fixed ticks draws or plays between ticks (<see cref="World.Frame"/>). It never runs inside a step and must not change
    /// anything the digest holds (otherwise a recording replayed at another frame rate would differ).
    /// </summary>
    [Preview]
    public WorldBuilder FrameSystem(int order, string name, ISystem system)
    {
        Check();
        if (world.FrameSystems.Any(f => f.Name == name)) throw new InvalidOperationException($"a frame system named {name} is registered twice");
        world.FrameSystems.Add((order, name, system));
        return this;
    }

    /// <summary>Registers a frame system made from a delegate (<see cref="FrameSystem(int, string, ISystem)"/>).</summary>
    [Preview]
    public WorldBuilder FrameSystem(int order, string name, Action<World> run) => FrameSystem(order, name, new DelegateSystem(run));

    /// <summary>
    /// Registers a step-end system. It runs at the very end of every step, after the step's doomed entities are
    /// removed and its tick is counted (<see cref="World.Step"/>), ordered by <paramref name="order"/> and then by
    /// <paramref name="name"/>, which must be unique among step-end systems. It is for reading a finished step (a log of what it
    /// said, a trace) and must not change anything the digest holds.
    /// </summary>
    [Preview]
    public WorldBuilder StepEndSystem(int order, string name, ISystem system)
    {
        Check();
        if (world.StepEndSystems.Any(f => f.Name == name)) throw new InvalidOperationException($"a step-end system named {name} is registered twice");
        world.StepEndSystems.Add((order, name, system));
        return this;
    }

    /// <summary>Registers a step-end system made from a delegate (<see cref="StepEndSystem(int, string, ISystem)"/>).</summary>
    [Preview]
    public WorldBuilder StepEndSystem(int order, string name, Action<World> run) => StepEndSystem(order, name, new DelegateSystem(run));

    /// <summary>
    /// Runs <paramref name="act"/> on the world once it is built, before its first step: for work a module does on
    /// the world as a whole (such as the people a session adds). Actions run in the order they were added.
    /// </summary>
    [Preview]
    public WorldBuilder AfterBuild(Action<World> act)
    {
        ArgumentNullException.ThrowIfNull(act);
        Check();
        afterBuild.Add(act);
        return this;
    }

    /// <summary>The world as registered so far, for a service that needs it before the build.</summary>
    public World Peek => world;

    /// <summary>Returns the world with its systems and frame systems sorted into run order. Nothing more can be registered afterwards.</summary>
    public World Build()
    {
        Check();
        built = true;
        _ = world.Schedule.Order;
        world.OrderFrameSystems();
        foreach (var act in afterBuild) act(world);
        return world;
    }

    /// <summary>The systems in their run order, for diagnostics and tests.</summary>
    public static IReadOnlyList<string> RunOrder(World world) =>
        [.. world.Schedule.Order.Select(e => $"{e.Phase}/{e.Order}/{e.Name}")];

    void Check()
    {
        if (built) throw new InvalidOperationException("the world is already built");
    }
}
