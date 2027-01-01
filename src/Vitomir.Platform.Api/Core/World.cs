// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// The simulation's world: its entities, the component stores that hold everything about them, its services (the level's space,
/// the random streams, the event queues and so on), and the schedule of systems run every tick. The world steps only in whole ticks
/// of <see cref="TickSeconds"/> and never reads a clock. Built by a <see cref="WorldBuilder"/>.
/// </summary>
public sealed class World
{
    /// <summary>The simulation's rate: 120 ticks per second.</summary>
    public const int TicksPerSecond = 120;

    /// <summary>One tick, in seconds.</summary>
    public const float TickSeconds = 1f / TicksPerSecond;

    readonly List<int> generations = [];
    readonly List<bool> alive = [];
    readonly Stack<int> free = new();
    readonly List<EntityId> doomed = [];
    readonly Dictionary<Type, IStore> stores = [];
    readonly List<IStore> storeOrder = [];
    readonly Dictionary<Type, object> services = [];
    readonly List<IEventQueue> queues = [];
    readonly List<IDigestedService> digestedServices = [];
    internal Schedule Schedule { get; } = new();
    /// <summary>The frame systems (<see cref="WorldBuilder.FrameSystem(int, string, ISystem)"/>), in their run order once built.</summary>
    internal List<(int Order, string Name, ISystem System)> FrameSystems { get; } = [];
    ISystem[] frameRun = [];
    /// <summary>The step-end systems (<see cref="WorldBuilder.StepEndSystem(int, string, ISystem)"/>), in their run order once built.</summary>
    internal List<(int Order, string Name, ISystem System)> StepEndSystems { get; } = [];
    ISystem[] stepEndRun = [];
    string[] stepEndNames = [];

    /// <summary>
    /// While set (Vitomir's own, a developer's measure): each system's time added to its name, in milliseconds, at every step
    /// (the tick's systems and the step's end); null, the default, times nothing. It changes nothing a step does.
    /// </summary>
    [Preview]
    public Dictionary<string, double>? SystemTimes { get; set; }

    internal World(ulong seed)
    {
        Random = new RandomStreams(seed);
    }

    /// <summary>The number of ticks stepped since the world began.</summary>
    public long Tick { get; private set; }

    /// <summary>
    /// Seconds of simulation since the world began, as the time policy counts them (<see cref="ITimePolicy.SecondsAfter"/>): whole
    /// ticks of <see cref="TickSeconds"/>, or the frames' own times under <see cref="FrameTime"/>.
    /// </summary>
    public double Seconds => Time.SecondsAfter(Tick);

    /// <summary>
    /// The world's random streams, one per named purpose, all seeded from the world's seed (<see cref="RandomStreams"/>).
    /// </summary>
    public RandomStreams Random { get; }

    /// <summary>How the game's time passes (<see cref="ITimePolicy"/>): the module's choice when it registers, or else whole ticks.</summary>
    [Vitomir.Platform.Modules.Preview]
    public ITimePolicy Time { get; internal set; } = new FixedTime();

    /// <summary>The number of entities alive now.</summary>
    public int EntityCount => generations.Count - free.Count;

    // ---- entities ----

    /// <summary>
    /// Creates a new entity, alive from now on: a free slot reused with its next generation, or else a new slot.
    /// </summary>
    public EntityId Create()
    {
        if (free.Count > 0)
        {
            int index = free.Pop();
            alive[index] = true;
            return new EntityId(index, generations[index]);
        }
        generations.Add(1);
        alive.Add(true);
        return new EntityId(generations.Count - 1, 1);
    }

    /// <summary>
    /// Returns whether <paramref name="e"/> is alive now: its slot holds its generation and hasn't been destroyed.
    /// </summary>
    public bool Alive(EntityId e) =>
        e.Index >= 0 && e.Index < generations.Count && generations[e.Index] == e.Generation && alive[e.Index];

    /// <summary>
    /// Marks an entity to be destroyed at the end of this tick (after the Post phase), so no system finds a gap while another is
    /// walking a store. Its components are removed and its slot's generation moves on.
    /// </summary>
    public void Destroy(EntityId e)
    {
        if (Alive(e) && !doomed.Contains(e)) doomed.Add(e);
    }

    void Reap()
    {
        foreach (var e in doomed)
        {
            foreach (var s in storeOrder) s.Remove(e);
            generations[e.Index]++;
            alive[e.Index] = false;
            free.Push(e.Index);
        }
        doomed.Clear();
    }

    // ---- components ----

    internal void AddStore<T>(Store<T> store) where T : struct
    {
        if (stores.ContainsKey(typeof(T))) throw new InvalidOperationException($"{typeof(T).Name} is registered twice");
        stores[typeof(T)] = store;
        storeOrder.Add(store);
    }

    /// <summary>Returns the store of a registered component type.</summary>
    public Store<T> Store<T>() where T : struct =>
        stores.TryGetValue(typeof(T), out var s) ? (Store<T>)s : throw new InvalidOperationException($"{typeof(T).Name} is not a registered component");

    /// <summary>Returns whether <paramref name="e"/> has a component of type <typeparamref name="T"/>.</summary>
    public bool Has<T>(EntityId e) where T : struct => Store<T>().Has(e);

    /// <summary>Gets the store of a component type, when the world has registered it (no exception, no allocation).</summary>
    public bool TryStore<T>(out Store<T> store) where T : struct
    {
        if (stores.TryGetValue(typeof(T), out var s)) { store = (Store<T>)s; return true; }
        store = null!;
        return false;
    }

    /// <summary>
    /// Returns the component of type <typeparamref name="T"/> on <paramref name="e"/> by reference; throws when it has none.
    /// </summary>
    public ref T Get<T>(EntityId e) where T : struct => ref Store<T>().Get(e);

    /// <summary>
    /// Gives the living <paramref name="e"/> a component of type <typeparamref name="T"/>, or replaces the one it has, and returns
    /// the stored copy by reference.
    /// </summary>
    public ref T Set<T>(EntityId e, in T value) where T : struct
    {
        if (!Alive(e)) throw new InvalidOperationException($"{e} is not alive");
        return ref Store<T>().Set(e, value);
    }

    /// <summary>
    /// Removes the component of type <typeparamref name="T"/> from <paramref name="e"/> (does nothing when it has none).
    /// </summary>
    public void Remove<T>(EntityId e) where T : struct => Store<T>().Remove(e);

    /// <summary>The registered stores in registration order.</summary>
    public IReadOnlyList<IStore> Stores => storeOrder;

    /// <summary>Returns the world's own state for a save: its tick and every entity slot (generation, alive, the order of free slots).</summary>
    internal (long Tick, int[] Generations, bool[] Alive, int[] Free) KeepEntities()
    {
        if (doomed.Count > 0) throw new InvalidOperationException("a world is saved between its steps, not with entities still to be destroyed");
        return (Tick, [.. generations], [.. alive], [.. free]);
    }

    /// <summary>
    /// Restores what <see cref="KeepEntities"/> returned, with every store emptied (the stores are refilled afterwards, in their saved
    /// order). The services and the schedule stay as the modules registered them.
    /// </summary>
    internal void RestoreEntities(long tick, int[] generations, bool[] alive, int[] free)
    {
        if (generations.Length != alive.Length) throw new InvalidDataException("the save's entity slots disagree");
        foreach (var s in storeOrder)
            foreach (var e in Enumerable.Range(0, this.generations.Count).Select(i => new EntityId(i, this.generations[i])).ToList()) s.Remove(e);
        this.generations.Clear(); this.generations.AddRange(generations);
        this.alive.Clear(); this.alive.AddRange(alive);
        this.free.Clear();
        for (int i = free.Length - 1; i >= 0; i--) this.free.Push(free[i]);   // the stack's top first, as it was kept
        doomed.Clear();
        Tick = tick;
    }

    /// <summary>The digested services, in the order the world digests them.</summary>
    internal IReadOnlyList<IDigestedService> DigestedServices => digestedServices;

    // ---- services ----

    internal void AddService<T>(T service) where T : class
    {
        if (services.ContainsKey(typeof(T))) throw new InvalidOperationException($"service {typeof(T).Name} is registered twice");
        services[typeof(T)] = service;
        if (service is IEventQueue q) queues.Add(q);
        if (service is IDigestedService d) digestedServices.Add(d);
    }

    /// <summary>
    /// Adds a service after the world is built (preview). It must be one the digest never reads, so adding it changes nothing the
    /// world does or saves, such as a trace's receipts and their event queue (the Reimagined game's AI decisions). A digested service
    /// (<see cref="IDigestedService"/>) is refused: only <see cref="WorldBuilder.Service{T}"/> registers those, in digest order.
    /// </summary>
    [Preview]
    public void AddLateService<T>(T service) where T : class
    {
        if (service is IDigestedService) throw new InvalidOperationException($"service {typeof(T).Name} is digested; only the world's builder registers it");
        AddService(service);
    }

    /// <summary>Returns the world's service of type <typeparamref name="T"/>; throws, naming it, when none is registered.</summary>
    public T Service<T>() where T : class =>
        services.TryGetValue(typeof(T), out var s) ? (T)s : throw new InvalidOperationException($"service {typeof(T).Name} is not registered");

    /// <summary>Gets the world's service of type <typeparamref name="T"/>, when one is registered.</summary>
    public bool TryService<T>(out T service) where T : class
    {
        if (services.TryGetValue(typeof(T), out var s)) { service = (T)s; return true; }
        service = null!;
        return false;
    }

    /// <summary>Returns the queue for an event type registered with <see cref="WorldBuilder.Event{T}"/>.</summary>
    public EventQueue<T> Events<T>() where T : struct => Service<EventQueue<T>>();

    // ---- stepping ----

    /// <summary>
    /// Runs one tick: the event queues turn over (last tick's events stay readable for one more tick), every system runs in its phase
    /// and order, the doomed entities are removed, and the tick count advances.
    /// </summary>
    public void Step()
    {
        foreach (var q in queues) q.TurnOver();
        var times = SystemTimes;
        if (times is null) Schedule.Run(this); else Schedule.Run(this, times);
        Reap();
        Tick++;
        var ended = stepEndRun;
        for (int i = 0; i < ended.Length; i++)
        {
            long begun = times is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
            ended[i].Run(this);
            if (times is not null) Schedule.Add(times, stepEndNames[i], begun);
        }
    }

    /// <summary>Whether a module registered a frame system, through which the world draws (or does anything once per shown frame).</summary>
    [Preview]
    public bool HasFrameSystems => FrameSystems.Count > 0;

    /// <summary>
    /// Runs one shown frame's work after the steps that frame took (none, one or several, as the time policy decided): every frame
    /// system, in order (<see cref="WorldBuilder.FrameSystem(int, string, ISystem)"/>). Anything drawn or heard between the world's
    /// ticks (<see cref="ITimePolicy.Between"/>) happens here; nothing here is part of a step or the digest.
    /// </summary>
    [Preview]
    public void Frame()
    {
        var run = frameRun;
        for (int i = 0; i < run.Length; i++) run[i].Run(this);
    }

    /// <summary>Sorts the frame systems into their run order (done by the build).</summary>
    internal void OrderFrameSystems()
    {
        frameRun = [.. FrameSystems.OrderBy(f => f.Order).ThenBy(f => f.Name, StringComparer.Ordinal).Select(f => f.System)];
        var ended = StepEndSystems.OrderBy(f => f.Order).ThenBy(f => f.Name, StringComparer.Ordinal).ToArray();
        stepEndRun = [.. ended.Select(f => f.System)];
        stepEndNames = [.. ended.Select(f => f.Name)];
    }

    /// <summary>
    /// Returns the digest of the world's current simulation state: the tick, every digested store's live entities and bytes, then
    /// every <see cref="IDigestedService"/>'s own state, each in registration order. Two runs from the same start and inputs give the
    /// same digest at every tick, on any machine.
    /// </summary>
    public ulong Digest()
    {
        var h = new Fnv1a64();
        h.Add(Tick);
        foreach (var s in storeOrder)
        {
            if (!s.Digested) continue;
            h.Add(s.ComponentType.FullName ?? s.ComponentType.Name);
            s.Digest(ref h);
        }
        foreach (var d in digestedServices)
        {
            h.Add(d.GetType().FullName ?? d.GetType().Name);
            d.Digest(ref h);
        }
        return h.Value;
    }
}

/// <summary>
/// A service that holds simulation state outside the component stores (data of variable size, such as a module's actor sheets),
/// and so must feed it to the world's digest itself, in a fixed order.
/// </summary>
public interface IDigestedService
{
    /// <summary>Feeds the service's simulation state to the world's digest, always in the same order.</summary>
    void Digest(ref Fnv1a64 hash);
}
