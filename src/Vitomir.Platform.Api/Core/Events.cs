// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Core;

internal interface IEventQueue
{
    void TurnOver();
}

/// <summary>
/// A typed, ordered queue of events. An event published during a tick can be read for the rest of that tick (by later phases) and
/// throughout the next tick (by earlier ones), and then it is gone. So every system that reads each tick sees every event once,
/// whichever phase it runs in. Events stay in the order they were published.
/// </summary>
public sealed class EventQueue<T> : IEventQueue where T : struct
{
    // Room for a few events per tick from the start, so the first tick that publishes one doesn't grow the list mid-game (the
    // per-tick allocation tests count that growth).
    List<T> current = new(4), previous = new(4);

    /// <summary>
    /// Publishes an event this tick; systems read it this tick and the next (<see cref="ThisTick"/>, <see cref="LastTick"/>).
    /// </summary>
    public void Publish(in T e) => current.Add(e);

    /// <summary>This tick's events so far.</summary>
    public IReadOnlyList<T> ThisTick => current;

    /// <summary>Last tick's events.</summary>
    public IReadOnlyList<T> LastTick => previous;

    /// <summary>Last tick's events, then this tick's, in order.</summary>
    public IEnumerable<T> All => previous.Concat(current);

    void IEventQueue.TurnOver()
    {
        (previous, current) = (current, previous);
        current.Clear();
    }
}
