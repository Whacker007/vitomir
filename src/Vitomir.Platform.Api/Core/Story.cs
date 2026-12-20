// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// A trigger being raised (<see cref="Story.Raise"/>): its kind, named and namespaced by the module that raises it
/// (<c>tactical:sighted</c>, <c>platform:state.changed</c>), the place it happens in, who it is about, and up to one word and four
/// numbers for the kind to use.
/// </summary>
/// <param name="Kind">Its kind, named and namespaced by the module that raises it.</param>
/// <param name="Place">The place it happens in.</param>
public readonly record struct Trigger(string Kind, PlaceId Place)
{
    /// <summary>Who or what it is about, or none.</summary>
    public EntityId Subject { get; init; } = EntityId.None;

    /// <summary>A second entity it names (who clicked, who struck), or none.</summary>
    public EntityId Other { get; init; } = EntityId.None;

    /// <summary>A word for the kind to use (such as the name of a state that changed), or null.</summary>
    public string? Word { get; init; }

    /// <summary>Four numbers for the kind to use.</summary>
    public double A { get; init; }

    /// <inheritdoc cref="A"/>
    public double B { get; init; }

    /// <inheritdoc cref="A"/>
    public double C { get; init; }

    /// <inheritdoc cref="A"/>
    public double D { get; init; }
}

/// <summary>
/// The platform's story model: triggers and the story's state.
/// <para><b>Triggers.</b> A module registers what a kind of trigger does (<see cref="On"/>; any number of handlers per kind, run in
/// the order registered) and raises one when the thing happens (<see cref="Raise"/>). Its handlers run immediately, inside the
/// place's scope (<see cref="PlaceScopes.Enter"/>), so anything they do (set a timer, raise another trigger) belongs to that place,
/// and triggers a handler raises run inside it, nested, the way a script engine's callbacks do. Anything that should happen a
/// phase later belongs in the world's event queues (<see cref="EventQueue{T}"/>), not here.</para>
/// <para><b>The story's state.</b> Named flags, numbers and words, each name namespaced by its module
/// (<c>reimagined:met_anezka</c>). A change raises <see cref="StateChanged"/> in the current place, with the name as its word. The
/// state is saved with the world and is part of its digest. A module whose story lives in its own scripts (the Classic game) keeps
/// it there instead.</para>
/// <para>A world with places registers this (<c>WorldBuilder.Service(new Story(scopes))</c>).</para>
/// </summary>
public sealed class Story(PlaceScopes places) : IDigestedService, IKeptState
{
    /// <summary>The kind raised when a state's value changes (the state's name is the trigger's word).</summary>
    public const string StateChanged = "platform:state.changed";

    /// <summary>How deep triggers may nest before a raise is refused (to stop a handler that raises itself forever).</summary>
    public const int MaxDepth = 256;

    readonly Dictionary<string, List<Action<Trigger>>> handlers = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, Value> state = new(StringComparer.Ordinal);

    /// <summary>How deeply the currently running triggers are nested (0 when none are running).</summary>
    public int Depth { get; private set; }

    /// <summary>Adds a handler for <paramref name="kind"/>; it runs after the handlers registered before it.</summary>
    public void On(string kind, Action<Trigger> handler)
    {
        ArgumentException.ThrowIfNullOrEmpty(kind);
        ArgumentNullException.ThrowIfNull(handler);
        if (!handlers.TryGetValue(kind, out var list)) handlers[kind] = list = [];
        list.Add(handler);
    }

    /// <summary>Returns whether anything handles <paramref name="kind"/>.</summary>
    public bool Handles(string kind) => handlers.ContainsKey(kind);

    /// <summary>
    /// Raises <paramref name="trigger"/>: runs its kind's handlers immediately, in order, inside its place's scope. Returns how many
    /// ran (0 when nothing handles it).
    /// </summary>
    public int Raise(in Trigger trigger)
    {
        if (!handlers.TryGetValue(trigger.Kind, out var list)) return 0;
        if (Depth >= MaxDepth) throw new InvalidOperationException($"triggers nested {MaxDepth} deep at \"{trigger.Kind}\"");
        Depth++;
        try
        {
            using var _ = places.Enter(trigger.Place);
            // A handler registered while this runs waits for the next raise.
            int count = list.Count;
            for (int i = 0; i < count; i++) list[i](trigger);
            return count;
        }
        finally { Depth--; }
    }

    // ---- the story's state ---------------------------------------------------------------------------------

    enum Kind : byte { Flag, Number, Word }

    readonly record struct Value(Kind Kind, double Number, string? Word);

    /// <summary>Every state's name, in order.</summary>
    public IReadOnlyList<string> Names => [.. state.Keys];

    /// <summary>Returns whether <paramref name="name"/> has a value.</summary>
    public bool Has(string name) => state.ContainsKey(name);

    /// <summary>Returns a flag's value (false when unset).</summary>
    public bool Flag(string name) => state.TryGetValue(name, out var v) && v.Kind == Kind.Flag && v.Number != 0;

    /// <summary>Returns a number's value (0 when unset).</summary>
    public double Number(string name) => state.TryGetValue(name, out var v) && v.Kind == Kind.Number ? v.Number : 0;

    /// <summary>Returns a word's value (null when unset).</summary>
    public string? Word(string name) => state.TryGetValue(name, out var v) && v.Kind == Kind.Word ? v.Word : null;

    /// <summary>Sets a flag.</summary>
    public void SetFlag(string name, bool value) => Put(name, new Value(Kind.Flag, value ? 1 : 0, null));

    /// <summary>Sets a number.</summary>
    public void SetNumber(string name, double value) => Put(name, new Value(Kind.Number, value, null));

    /// <summary>Sets a word.</summary>
    public void SetWord(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Put(name, new Value(Kind.Word, 0, value));
    }

    /// <summary>Removes a state (which also counts as a change when it had a value).</summary>
    public void Clear(string name)
    {
        if (state.Remove(name)) Raise(new Trigger(StateChanged, places.Current) { Word = name });
    }

    void Put(string name, Value value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (state.TryGetValue(name, out var was) && was == value) return;
        state[name] = value;
        Raise(new Trigger(StateChanged, places.Current) { Word = name });
    }

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(state.Count);
        foreach (var (name, v) in state)
        {
            hash.Add(name.Length);
            hash.Add(name);
            hash.Add((int)v.Kind);
            hash.Add(BitConverter.DoubleToInt64Bits(v.Number));
            hash.Add(v.Word?.Length ?? -1);
            if (v.Word is { } word) hash.Add(word);
        }
    }

    JsonNode IKeptState.Keep() => new JsonArray([.. state.Select(kv => (JsonNode)new JsonArray(
        kv.Key, kv.Value.Kind.ToString().ToLowerInvariant(),
        kv.Value.Kind == Kind.Word ? JsonValue.Create(kv.Value.Word) : JsonValue.Create(kv.Value.Number)))]);

    void IKeptState.Restore(JsonNode kept)
    {
        state.Clear();
        foreach (var e in kept.AsArray())
        {
            var a = e!.AsArray();
            string name = a[0]!.GetValue<string>();
            state[name] = a[1]!.GetValue<string>() switch
            {
                "flag" => new Value(Kind.Flag, a[2]!.GetValue<double>(), null),
                "number" => new Value(Kind.Number, a[2]!.GetValue<double>(), null),
                "word" => new Value(Kind.Word, 0, a[2]!.GetValue<string>()),
                var k => throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"a story state \"{name}\" of an unknown kind \"{k}\"")),
            };
        }
    }
}
