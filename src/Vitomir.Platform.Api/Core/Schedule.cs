// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Core;

/// <summary>
/// The phases of a tick, in the order they run. The platform and every module put their systems into these; within a phase,
/// systems are ordered by their order number, then by name.
/// </summary>
public enum Phase
{
    /// <summary>Turns the tick's recorded actions into intents (where the controlled body wants to go and what it wants to do).</summary>
    Input,
    /// <summary>AI and the modules' decisions: where everyone else wants to go and what they want to do.</summary>
    Think,
    /// <summary>Admits or refuses actions and advances their phases (prepare, active, recover).</summary>
    Act,
    /// <summary>Moves bodies through the level.</summary>
    Move,
    /// <summary>Sweeps blows and missiles and finds overlaps: the evidence of what hit what.</summary>
    Contact,
    /// <summary>Applies the modules' rules to the evidence.</summary>
    Resolve,
    /// <summary>Who sees and hears whom.</summary>
    Perceive,
    /// <summary>Cameras, the reticle, cleanup, and the snapshot for the picture.</summary>
    Post,
}

/// <summary>A system: one pass over the world in its phase, every tick.</summary>
public interface ISystem
{
    /// <summary>Runs the system's pass over <paramref name="world"/>, once per tick in its phase.</summary>
    void Run(World world);
}

/// <summary>A system made from a delegate.</summary>
public sealed class DelegateSystem(Action<World> run) : ISystem
{
    /// <summary>Runs the delegate over <paramref name="world"/>.</summary>
    public void Run(World world) => run(world);
}

/// <summary>The systems of a world, sorted once into their run order.</summary>
internal sealed class Schedule
{
    readonly List<Entry> entries = [];
    Entry[] order = [];
    bool dirty = true;

    internal readonly record struct Entry(Phase Phase, int Order, string Name, ISystem System);

    public void Add(Phase phase, int order, string name, ISystem system)
    {
        if (entries.Any(e => e.Name == name)) throw new InvalidOperationException($"a system named {name} is registered twice");
        entries.Add(new Entry(phase, order, name, system));
        dirty = true;
    }

    public IReadOnlyList<Entry> Order
    {
        get
        {
            if (dirty)
            {
                order = [.. entries.OrderBy(e => e.Phase).ThenBy(e => e.Order).ThenBy(e => e.Name, StringComparer.Ordinal)];
                dirty = false;
            }
            return order;
        }
    }

    public void Run(World world)
    {
        _ = Order;                                        // sorts once after a registration
        var run = order;                                  // the array itself: no enumerator allocated per tick
        for (int i = 0; i < run.Length; i++) run[i].System.Run(world);
    }

    /// <summary>Runs the systems as <see cref="Run(World)"/> does, each one's time added to its name in <paramref name="times"/> (ms).</summary>
    public void Run(World world, Dictionary<string, double> times)
    {
        _ = Order;
        var run = order;
        for (int i = 0; i < run.Length; i++)
        {
            long begun = System.Diagnostics.Stopwatch.GetTimestamp();
            run[i].System.Run(world);
            Add(times, run[i].Name, begun);
        }
    }

    /// <summary>The time since <paramref name="begun"/> added to <paramref name="name"/>'s in <paramref name="times"/> (ms).</summary>
    internal static void Add(Dictionary<string, double> times, string name, long begun)
    {
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
        times[name] = times.TryGetValue(name, out double had) ? had + ms : ms;
    }
}
