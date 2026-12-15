// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// An order: what a seat asked of the game, as opposed to how its body moved (each tick's input frame). It has a kind in the
/// module's namespace (<c>tactical:give</c>) and its words, in the module's own format (<c>"p1a2b3c4d.1 NNE"</c>). The seat is who
/// asked: 0 for a game played alone or its host, otherwise a player's seat in a network game.
/// </summary>
[Preview]
public readonly record struct Order(int Seat, string Kind, string Words);

/// <summary>An order as the world took it: the tick it was applied at, and why it was refused (null when it was carried out).</summary>
[Preview]
public readonly record struct OrderDone(long Tick, Order Order, string? Refused);

/// <summary>What an order of one kind does to the world: returns null when carried out, or else why it was refused (reported to the seat).</summary>
[Preview]
public delegate string? OrderRule(World world, Order order);

/// <summary>
/// The orders (a world service): the platform's second input stream, alongside each tick's input frame. A module says what each
/// of its kinds of order does (<see cref="On"/>), and anything that asks (a screen's action, a test, a network game's host for one
/// of its players) asks through <see cref="Ask(Order)"/>. Every order is applied at the start of the next tick (the input phase,
/// before any other system), in the order asked, by its kind's rule, which may refuse it with a reason. Each one is reported as it
/// is taken (<see cref="Done"/>): the orders taken, tick by tick, are what a recording of the game keeps, and the world replays from
/// its seed and its orders alone. Waiting orders are part of the world's digest and are saved with the world.
/// <para>
/// A machine whose world isn't the game's own (a player's machine in a network game, whose world is a copy of the host's) sends its
/// own orders elsewhere instead (<see cref="Elsewhere"/>), asking them as its seat (<see cref="Seat"/>).
/// </para>
/// </summary>
[Preview]
public sealed class Orders : IDigestedService, IKeptState
{
    readonly Dictionary<string, OrderRule> rules = new(StringComparer.Ordinal);
    readonly List<Order> waiting = [];

    Orders() { }

    /// <summary>The system's name in the schedule (the input phase, first).</summary>
    public const string SystemName = "platform.orders";

    /// <summary>Creates the orders for the world <paramref name="builder"/> builds and registers them with their system.</summary>
    public static Orders AddTo(WorldBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var made = new Orders();
        builder.Service(made).System(Phase.Input, int.MinValue, SystemName, made.Apply);
        return made;
    }

    /// <summary>This machine's seat, which <see cref="Ask(string, string)"/> asks as (0 when playing alone or hosting).</summary>
    public int Seat { get; set; }

    /// <summary>
    /// Where this machine's own orders go when the world here isn't the game's (on a player's machine, to its host); returns true
    /// when the order was accepted there. Null sends them into this world.
    /// </summary>
    public Func<Order, bool>? Elsewhere { get; set; }

    /// <summary>Sets what an order of <paramref name="kind"/> does, replacing any earlier rule.</summary>
    public void On(string kind, OrderRule rule)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(rule);
        rules[kind] = rule;
    }

    /// <summary>Returns whether an order of <paramref name="kind"/> has a rule.</summary>
    public bool Knows(string kind) => rules.ContainsKey(kind);

    /// <summary>Asks an order as this machine's seat (<see cref="Seat"/>): sent elsewhere (<see cref="Elsewhere"/>), or queued for the next tick.</summary>
    public bool Ask(string kind, string words = "") => Elsewhere is { } away ? away(new Order(Seat, kind, words)) : Ask(new Order(Seat, kind, words));

    /// <summary>Asks an order of this world, queued for the next tick (a host asks its players' orders here, each as its seat). Always returns true.</summary>
    public bool Ask(Order order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(order.Kind);
        ArgumentNullException.ThrowIfNull(order.Words);
        waiting.Add(order);
        return true;
    }

    /// <summary>The orders waiting for the next tick, in the order asked.</summary>
    public IReadOnlyList<Order> Waiting => waiting;

    /// <summary>Raised for each order as the world takes it (carried out or refused), in the order taken.</summary>
    public event Action<OrderDone>? Done;

    /// <summary>
    /// Applies the waiting orders in the order asked, each by its kind's rule (an order of a kind with no rule is refused). An order
    /// asked while they are being applied waits for the following tick.
    /// </summary>
    void Apply(World w)
    {
        if (waiting.Count == 0) return;
        var now = waiting.ToArray();
        waiting.Clear();
        foreach (var order in now)
        {
            string? refused = rules.TryGetValue(order.Kind, out var rule) ? rule(w, order) : $"no rule for the order {order.Kind}";
            Done?.Invoke(new OrderDone(w.Tick, order, refused));
        }
    }

    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(waiting.Count);
        foreach (var o in waiting)
        {
            hash.Add(o.Seat);
            hash.Add(o.Kind);
            hash.Add(o.Words);
        }
    }

    JsonNode IKeptState.Keep() => new JsonArray([.. waiting.Select(o => (JsonNode)new JsonArray(o.Seat, o.Kind, o.Words))]);

    void IKeptState.Restore(JsonNode state)
    {
        waiting.Clear();
        foreach (var o in state.AsArray())
            waiting.Add(new Order(o![0]!.GetValue<int>(), o[1]!.GetValue<string>(), o[2]!.GetValue<string>()));
    }

    /// <summary>Returns an order as one line of text (as a recording writes it): the seat, the kind, and the words.</summary>
    public static string Line(Order order) =>
        order.Seat.ToString(CultureInfo.InvariantCulture) + " " + order.Kind + (order.Words.Length > 0 ? " " + order.Words : "");

    /// <summary>Reads an order back from its line (<see cref="Line"/>); returns null when it can't be read.</summary>
    public static Order? FromLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var parts = line.Split(' ', 3);
        if (parts.Length < 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int seat) || parts[1].Length == 0)
            return null;
        return new Order(seat, parts[1], parts.Length > 2 ? parts[2] : "");
    }
}
