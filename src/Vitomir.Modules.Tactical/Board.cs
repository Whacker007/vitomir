// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Text.Json.Nodes;
using Vitomir.Platform.Core;
using Vitomir.Platform.Saves;

namespace Vitomir.Modules.Tactical;

/// <summary>A token's step: stay, or one cell in one of four directions.</summary>
public enum Step : byte
{
    Wait,
    North,
    East,
    South,
    West,
}

/// <summary>A token on the board: its cell, its side and its initiative in the round's order (higher goes first).</summary>
public struct Token
{
    public int X;
    public int Y;
    public int Side;
    public int Initiative;

    /// <summary>Whether the token is resting (its steps wait until its rest timer ends the rest).</summary>
    public bool Resting;
}

/// <summary>Two tokens of different sides that came within sight of each other, and the round it happened in.</summary>
public readonly record struct Sighting(long Round, PersistentId First, PersistentId Second);

/// <summary>
/// The board: the tactical game's state alongside its tokens' components, and its rules. Each token is an entity with a
/// <see cref="Token"/> and a lasting name in the <see cref="Space"/> name space; its queue of steps is kept here under that name,
/// so it survives anything that changes the entity's slot. Every <see cref="RoundTicks"/> ticks the round ends: each token that
/// isn't resting takes its next step, in initiative order (then by name), into a free cell on the board. Then every pair of tokens
/// from different sides within <see cref="SightCells"/> cells of each other (in any direction, a diagonal counting as one) that
/// hadn't seen each other before is a <see cref="Sighting"/>, and with <see cref="PauseOnSighting"/> the game's clock stops (when
/// the world's time is in rounds) until the player starts it again. A rest is a timer owned by the board's place, so only the
/// board's own step runs it. All of this is in the world's digest, and in the save as the module's own section
/// (<c>tactical:board</c>); the tokens themselves, their names and the rest timers are in the world's section.
/// </summary>
public sealed class Board : IDigestedService, ISaveSection
{
    /// <summary>The name space of the tokens' lasting names.</summary>
    public const string Space = "tactical:board";

    /// <summary>The kind of timer that ends a token's rest.</summary>
    public const string RestEnds = "tactical.rest-ends";

    /// <summary>The trigger raised on each new sighting: the two tokens, and the round as its first number.</summary>
    public const string Sighted = "tactical:sighted";

    readonly World world;
    readonly PersistentIds ids;
    readonly PlaceScopes places;
    readonly Timers timers;
    readonly Story? story;
    readonly uint space;
    readonly SortedDictionary<ulong, List<Step>> queues = [];
    readonly SortedSet<(ulong, ulong)> seen = [];
    readonly List<Sighting> sightings = [];

    public Board(World world, PersistentIds ids, PlaceScopes places, Timers timers, int width, int height, int roundTicks, int sightCells,
                 Story? story = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(roundTicks, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(sightCells);
        this.world = world;
        this.ids = ids;
        this.places = places;
        this.timers = timers;
        this.story = story;
        Width = width;
        Height = height;
        RoundTicks = roundTicks;
        SightCells = sightCells;
        space = ids.Space(Space);
        Place = places.Place(Space);
        timers.On(RestEnds, (w, timer) =>
        {
            var e = ids.Find(PersistentId.FromPacked((ulong)timer.Data));
            if (!e.IsNone) w.Get<Token>(e).Resting = false;
        });
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>The ticks in a round (the world's 120 a second).</summary>
    public int RoundTicks { get; }

    /// <summary>How far a token sees, in cells.</summary>
    public int SightCells { get; }

    /// <summary>The board's place, which owns its timers.</summary>
    public PlaceId Place { get; }

    /// <summary>Whether a new sighting stops the game's clock at the round's end.</summary>
    public bool PauseOnSighting { get; set; }

    /// <summary>Rounds resolved so far.</summary>
    public long Rounds { get; private set; }

    /// <summary>Every sighting so far, in order.</summary>
    public IReadOnlyList<Sighting> Sightings => sightings;

    /// <summary>Puts a token on a free cell and gives it a lasting name.</summary>
    public PersistentId Put(int x, int y, int side, int initiative)
    {
        if (!OnBoard(x, y)) throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is off the {Width} by {Height} board");
        if (!Occupant(x, y).IsNone) throw new InvalidOperationException($"({x}, {y}) has a token already");
        var e = world.Create();
        world.Set(e, new Token { X = x, Y = y, Side = side, Initiative = initiative });
        var id = ids.Assign(e, space);
        queues[id.Packed] = [];
        TokenPut?.Invoke(id, e);
        return id;
    }

    /// <summary>Called when a token is put on the board, with its lasting name and its entity (the module gives it its pack).</summary>
    public event Action<PersistentId, EntityId>? TokenPut;

    /// <summary>Returns a token's current state.</summary>
    public Token Of(PersistentId token) => world.Get<Token>(Entity(token));

    /// <summary>Queues steps for a token, taken one per round.</summary>
    public void Give(PersistentId token, params Step[] steps)
    {
        _ = Entity(token);
        queues[token.Packed].AddRange(steps);
    }

    /// <summary>Returns the steps a token still has to take.</summary>
    public IReadOnlyList<Step> Queued(PersistentId token) => queues.TryGetValue(token.Packed, out var q) ? q : [];

    /// <summary>Rests a token for <paramref name="rounds"/> rounds: it takes no step until its timer, set in the board's place, ends the rest.</summary>
    public void Rest(PersistentId token, int rounds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rounds, 1);
        var e = Entity(token);
        world.Get<Token>(e).Resting = true;
        using var scope = places.Enter(Place);   // the board's timer, whatever place the world is in when the player asks
        timers.Set(RestEnds, (long)rounds * RoundTicks, (long)token.Packed);
    }

    /// <summary>Returns whether <paramref name="entity"/> is one of the board's tokens and is resting now (false for none or anything else).</summary>
    public bool Resting(EntityId entity) => !entity.IsNone && world.Alive(entity) && world.Has<Token>(entity) && world.Get<Token>(entity).Resting;

    /// <summary>Returns the lasting name of the token that <paramref name="entity"/> is, or none.</summary>
    public PersistentId NameOf(EntityId entity) => entity.IsNone || !world.Alive(entity) || !world.Has<Token>(entity) ? PersistentId.None : ids.Of(entity);

    /// <summary>Runs the board's system once a tick: its place's due timers, then the round, on the round's last tick.</summary>
    public void Tick(World w)
    {
        timers.Step(Place);
        if ((w.Tick + 1) % RoundTicks == 0) Resolve(w);
    }

    void Resolve(World w)
    {
        Rounds++;
        var order = new List<(EntityId Entity, PersistentId Id, int Initiative)>();
        var store = w.Store<Token>();
        var entities = store.Entities;
        for (int i = 0; i < entities.Length; i++)
            order.Add((entities[i], ids.Of(entities[i]), store.Data[i].Initiative));
        order.Sort((a, b) => a.Initiative != b.Initiative ? b.Initiative.CompareTo(a.Initiative) : a.Id.Packed.CompareTo(b.Id.Packed));

        foreach (var (e, id, _) in order)
        {
            ref var t = ref w.Get<Token>(e);
            if (t.Resting) continue;
            var q = queues[id.Packed];
            if (q.Count == 0) continue;
            var step = q[0];
            q.RemoveAt(0);
            var (x, y) = step switch
            {
                Step.North => (t.X, t.Y + 1),
                Step.East => (t.X + 1, t.Y),
                Step.South => (t.X, t.Y - 1),
                Step.West => (t.X - 1, t.Y),
                _ => (t.X, t.Y),
            };
            if ((x, y) != (t.X, t.Y) && OnBoard(x, y) && Occupant(x, y).IsNone) (t.X, t.Y) = (x, y);
        }

        bool fresh = false;
        order.Sort((a, b) => a.Id.Packed.CompareTo(b.Id.Packed));
        for (int i = 0; i < order.Count; i++)
            for (int j = i + 1; j < order.Count; j++)
            {
                var a = w.Get<Token>(order[i].Entity);
                var b = w.Get<Token>(order[j].Entity);
                if (a.Side == b.Side || Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) > SightCells) continue;
                if (!seen.Add((order[i].Id.Packed, order[j].Id.Packed))) continue;
                sightings.Add(new Sighting(Rounds, order[i].Id, order[j].Id));
                fresh = true;
                // The story receives it right away, in the board's place (the story's model).
                story?.Raise(new Trigger(Sighted, Place) { Subject = order[i].Entity, Other = order[j].Entity, A = Rounds });
            }
        if (fresh && PauseOnSighting && w.Time is RoundsTime rounds) rounds.Pause();
    }

    public string Name => "tactical:board";
    public int Version => 1;
    public bool Optional => false;

    /// <summary>Raised after a save is loaded into the board.</summary>
    public event Action? Loaded;

    public string Save() => new JsonObject
    {
        ["rounds"] = Rounds,
        ["pauseOnSighting"] = PauseOnSighting,
        ["queues"] = new JsonArray([.. queues.Select(q => (JsonNode)new JsonObject
        {
            ["token"] = q.Key.ToString(CultureInfo.InvariantCulture),
            ["steps"] = new JsonArray([.. q.Value.Select(st => (JsonNode)st.ToString())]),
        })]),
        ["seen"] = new JsonArray([.. seen.Select(p => (JsonNode)new JsonArray(p.Item1.ToString(CultureInfo.InvariantCulture), p.Item2.ToString(CultureInfo.InvariantCulture)))]),
        ["sightings"] = new JsonArray([.. sightings.Select(x => (JsonNode)new JsonArray(x.Round, x.First.Packed.ToString(CultureInfo.InvariantCulture), x.Second.Packed.ToString(CultureInfo.InvariantCulture)))]),
    }.ToJsonString();

    public void Load(string json, int version)
    {
        var root = JsonNode.Parse(json)!;
        static ulong U(JsonNode? n) => ulong.Parse(n!.GetValue<string>(), CultureInfo.InvariantCulture);
        Rounds = root["rounds"]!.GetValue<long>();
        PauseOnSighting = root["pauseOnSighting"]!.GetValue<bool>();
        queues.Clear();
        foreach (var q in root["queues"]!.AsArray())
            queues[U(q!["token"])] = [.. q["steps"]!.AsArray().Select(st => Enum.Parse<Step>(st!.GetValue<string>()))];
        seen.Clear();
        foreach (var p in root["seen"]!.AsArray()) seen.Add((U(p![0]), U(p[1])));
        sightings.Clear();
        foreach (var x in root["sightings"]!.AsArray())
            sightings.Add(new Sighting(x![0]!.GetValue<long>(), PersistentId.FromPacked(U(x[1])), PersistentId.FromPacked(U(x[2]))));
        Loaded?.Invoke();
    }

    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(Rounds);
        foreach (var (id, q) in queues)
        {
            hash.Add(id);
            hash.Add(q.Count);
            foreach (var s in q) hash.Add((int)s);
        }
        hash.Add(seen.Count);
        foreach (var (a, b) in seen) { hash.Add(a); hash.Add(b); }
    }

    bool OnBoard(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    EntityId Occupant(int x, int y)
    {
        var store = world.Store<Token>();
        for (int i = 0; i < store.Count; i++)
            if (store.Data[i].X == x && store.Data[i].Y == y) return store.Entities[i];
        return EntityId.None;
    }

    /// <summary>The board's tokens by their lasting names, in the order they were placed (their names' numbers).</summary>
    public IReadOnlyList<PersistentId> Tokens
    {
        get
        {
            var store = world.Store<Token>();
            var found = new List<PersistentId>(store.Count);
            for (int i = 0; i < store.Count; i++) found.Add(ids.Of(store.Entities[i]));
            found.Sort((a, b) => a.Number.CompareTo(b.Number));
            return found;
        }
    }

    /// <summary>Returns a token's entity.</summary>
    public EntityId Entity(PersistentId token)
    {
        var e = ids.Find(token);
        return e.IsNone ? throw new ArgumentException($"no token is named {token}", nameof(token)) : e;
    }
}
