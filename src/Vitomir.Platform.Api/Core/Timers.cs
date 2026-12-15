// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>One timer: who owns it, when it is due, what kind it is (its handler) and its data.</summary>
/// <param name="Id">Its number, unique in the world.</param>
/// <param name="Place">The place it belongs to.</param>
/// <param name="DueTick">The world tick it is due at.</param>
/// <param name="Kind">Its kind: the name its handler is registered under.</param>
/// <param name="Data">A number for its handler to use.</param>
public readonly record struct PlaceTimer(long Id, PlaceId Place, long DueTick, string Kind, long Data);

/// <summary>What a timer on a place's clock carries: its owner, the owner's own number for it, and four numbers.</summary>
/// <param name="Owner">Its owner (an entity's or a module's own number).</param>
/// <param name="Id">The owner's own number for it.</param>
/// <param name="A">A number for the handler.</param>
/// <param name="B">A number for the handler.</param>
/// <param name="C">A number for the handler.</param>
/// <param name="D">A number for the handler.</param>
public readonly record struct TimerArgs(long Owner, long Id, double A = 0, double B = 0, double C = 0, double D = 0);

/// <summary>
/// A timer on a place's own clock (<see cref="Timers.SetAt"/>): due at a time in seconds on the clock the module keeps for the place,
/// rather than at a world tick. Its kind names it for saves and the log; its module takes it when it is due
/// (<see cref="Timers.TakeDue"/>).
/// </summary>
/// <param name="Id">Its number, unique in the world.</param>
/// <param name="Place">The place whose own clock it is set on.</param>
/// <param name="Due">When it is due, in seconds on that clock.</param>
/// <param name="Kind">Its kind: the name its module's handler uses.</param>
/// <param name="Args">What it carries.</param>
public readonly record struct ClockTimer(long Id, PlaceId Place, double Due, string Kind, TimerArgs Args);

/// <summary>
/// Timers owned by places. A timer belongs to the place that is current when it is set (<see cref="PlaceScopes.Current"/>) and runs
/// only when that place is stepped (<see cref="Step"/>), inside that place's scope. A timer never runs in another place's step,
/// and a place that isn't stepped keeps its timers waiting. What a timer does is defined by its kind's handler, registered by name
/// before the world runs (<see cref="On"/>), so a timer is plain data that can be saved, sent and digested as is. A world with
/// places registers this (<c>WorldBuilder.Service(new Timers(builder.Peek, scopes))</c>); it is part of the world's digest.
/// </summary>
public sealed class Timers(World world, PlaceScopes places) : IDigestedService, IKeptState
{
    JsonNode IKeptState.Keep() => new JsonObject
    {
        ["nextId"] = nextId,
        ["pending"] = new JsonArray([.. pending.Values.Select(t => (JsonNode)new JsonObject
        {
            ["id"] = t.Id, ["place"] = t.Place.Number, ["due"] = t.DueTick, ["kind"] = t.Kind, ["data"] = t.Data,
        })]),
        ["clocked"] = new JsonArray([.. clocked.Select(t => (JsonNode)new JsonObject
        {
            ["id"] = t.Id, ["place"] = t.Place.Number, ["due"] = t.Due, ["kind"] = t.Kind, ["owner"] = t.Args.Owner, ["of"] = t.Args.Id,
            ["args"] = new JsonArray(t.Args.A, t.Args.B, t.Args.C, t.Args.D),
        })]),
    };

    void IKeptState.Restore(JsonNode state)
    {
        pending.Clear();
        nextId = state["nextId"]!.GetValue<long>();
        foreach (var t in state["pending"]!.AsArray())
        {
            var timer = new PlaceTimer(t!["id"]!.GetValue<long>(), new PlaceId(t["place"]!.GetValue<uint>()), t["due"]!.GetValue<long>(),
                t["kind"]!.GetValue<string>(), t["data"]!.GetValue<long>());
            if (!handlers.ContainsKey(timer.Kind)) throw new InvalidDataException($"a saved timer is of the kind \"{timer.Kind}\", which nothing handles in this game");
            pending.Add((timer.DueTick, timer.Id), timer);
        }
        clocked.Clear();
        foreach (var t in state["clocked"]?.AsArray() ?? [])                  // none in a save from before clocked timers
        {
            var a = t!["args"]!.AsArray();
            clocked.Add(new ClockTimer(t["id"]!.GetValue<long>(), new PlaceId(t["place"]!.GetValue<uint>()), t["due"]!.GetValue<double>(),
                t["kind"]!.GetValue<string>(), new TimerArgs(t["owner"]!.GetValue<long>(), t["of"]!.GetValue<long>(),
                    a[0]!.GetValue<double>(), a[1]!.GetValue<double>(), a[2]!.GetValue<double>(), a[3]!.GetValue<double>())));
        }
    }

    readonly Dictionary<string, Action<World, PlaceTimer>> handlers = new(StringComparer.Ordinal);
    readonly List<ClockTimer> clocked = [];
    readonly SortedDictionary<(long Due, long Id), PlaceTimer> pending = [];
    long nextId;

    /// <summary>Sets the handler that runs timers of <paramref name="kind"/>; one per kind.</summary>
    public void On(string kind, Action<World, PlaceTimer> handler)
    {
        ArgumentException.ThrowIfNullOrEmpty(kind);
        ArgumentNullException.ThrowIfNull(handler);
        if (!handlers.TryAdd(kind, handler)) throw new InvalidOperationException($"the timer kind \"{kind}\" has a handler already");
    }

    /// <summary>
    /// Sets a timer of <paramref name="kind"/> due <paramref name="ticks"/> from now (0 for the place's next step), owned by the
    /// current place. A kind with no handler is refused, so no timer can be set that nothing would run.
    /// </summary>
    public PlaceTimer Set(string kind, long ticks, long data = 0)
    {
        if (!handlers.ContainsKey(kind)) throw new InvalidOperationException($"no handler for the timer kind \"{kind}\"");
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        var timer = new PlaceTimer(++nextId, places.Current, world.Tick + ticks, kind, data);
        pending.Add((timer.DueTick, timer.Id), timer);
        return timer;
    }

    /// <summary>Cancels a timer of either kind; returns false when it has already run or was never set.</summary>
    public bool Cancel(long id)
    {
        foreach (var (key, t) in pending)
            if (t.Id == id) { pending.Remove(key); return true; }
        return clocked.RemoveAll(t => t.Id == id) > 0;
    }

    /// <summary>
    /// Sets a timer due at <paramref name="due"/> seconds on the clock its module keeps for the current place, which owns it. Timers
    /// on a place's clock are kept in the order they are set.
    /// </summary>
    public ClockTimer SetAt(string kind, double due, TimerArgs args)
    {
        ArgumentException.ThrowIfNullOrEmpty(kind);
        var timer = new ClockTimer(++nextId, places.Current, due, kind, args);
        clocked.Add(timer);
        return timer;
    }

    /// <summary>Returns the timers on the clock of <paramref name="place"/>, in the order they were set.</summary>
    public IReadOnlyList<ClockTimer> Clocked(PlaceId place) => [.. clocked.Where(t => t.Place == place)];

    /// <summary>Returns how many timers <paramref name="place"/> has on its clock.</summary>
    public int ClockedCount(PlaceId place) => clocked.Count(t => t.Place == place);

    /// <summary>
    /// Takes the first due timer of <paramref name="place"/> at <paramref name="now"/> on its clock (due at or before then): the
    /// soonest, and among timers due at the same moment, the newest set (<paramref name="newestFirst"/>, a module's rule: the original
    /// game puts a new timer in front of others due at the same time) or else the oldest. Returns false when none is due.
    /// </summary>
    public bool TakeDue(PlaceId place, double now, bool newestFirst, out ClockTimer timer)
    {
        int at = -1;
        for (int i = 0; i < clocked.Count; i++)
        {
            var t = clocked[i];
            if (t.Place != place || t.Due > now) continue;
            if (at < 0 || (newestFirst ? t.Due <= clocked[at].Due : t.Due < clocked[at].Due)) at = i;
        }
        if (at < 0) { timer = default; return false; }
        timer = clocked[at];
        clocked.RemoveAt(at);
        return true;
    }

    /// <summary>Cancels every timer on the clock of <paramref name="place"/> that <paramref name="which"/> selects; returns how many.</summary>
    public int CancelWhere(PlaceId place, Func<ClockTimer, bool> which) => clocked.RemoveAll(t => t.Place == place && which(t));

    /// <summary>Returns the timers waiting for <paramref name="place"/>, in the order they will run.</summary>
    public IReadOnlyList<PlaceTimer> Waiting(PlaceId place) => [.. pending.Values.Where(t => t.Place == place)];

    /// <summary>
    /// Runs the due timers of <paramref name="place"/> (due at or before the world's tick), ordered by due tick and then by when they
    /// were set, each in the place's scope. A timer that a handler sets and that is already due runs in the same step.
    /// </summary>
    public int Step(PlaceId place)
    {
        int ran = 0;
        using var scope = places.Enter(place);
        while (true)
        {
            PlaceTimer? next = null;
            foreach (var t in pending.Values)
            {
                if (t.DueTick > world.Tick) break;
                if (t.Place == place) { next = t; break; }
            }
            if (next is not { } timer) return ran;
            pending.Remove((timer.DueTick, timer.Id));
            handlers[timer.Kind](world, timer);
            ran++;
        }
    }

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(nextId);
        foreach (var t in pending.Values)
        {
            hash.Add(t.Id); hash.Add(t.Place.Number); hash.Add(t.DueTick); hash.Add(t.Kind); hash.Add(t.Data);
        }
        foreach (var t in clocked)
        {
            hash.Add(t.Id); hash.Add(t.Place.Number); hash.Add(BitConverter.DoubleToInt64Bits(t.Due)); hash.Add(t.Kind);
            hash.Add(t.Args.Owner); hash.Add(t.Args.Id);
            hash.Add(BitConverter.DoubleToInt64Bits(t.Args.A)); hash.Add(BitConverter.DoubleToInt64Bits(t.Args.B));
            hash.Add(BitConverter.DoubleToInt64Bits(t.Args.C)); hash.Add(BitConverter.DoubleToInt64Bits(t.Args.D));
        }
    }
}
