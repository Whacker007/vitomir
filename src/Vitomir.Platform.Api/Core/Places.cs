// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// A place in the game's world (a level, an interior, a district), named once and given the same number on every run and machine:
/// FNV-1a (32-bit) of its name, in the space <c>places</c> (<see cref="PersistentId"/>).
/// </summary>
/// <param name="Number">FNV-1a (32-bit) of the place's name in the space <c>places</c>.</param>
public readonly record struct PlaceId(uint Number)
{
    /// <summary>The persistent space that place ids belong to.</summary>
    public static uint Space => PersistentId.SpaceOf("places");

    /// <summary>The place's id as a persistent id, for saves and the network.</summary>
    public PersistentId Persistent => new(Space, Number);

    /// <summary>Returns the place as traces write it: <c>place</c> followed by its number in hex.</summary>
    public override string ToString() => $"place {Number:x8}";
}

/// <summary>
/// Which place the world is working in now. Anything a place owns (its timers, its scripts' calls, its conversations) runs with
/// that place current, and nothing belonging to one place runs in another's step: a service is always called in some place's
/// scope. A world with one place works in <see cref="Default"/> throughout. A world with places registers this
/// (<c>WorldBuilder.Service(new PlaceScopes())</c>); it is part of the world's digest.
/// </summary>
public sealed class PlaceScopes : IDigestedService, IKeptState
{
    JsonNode IKeptState.Keep() => new JsonObject
    {
        ["names"] = new JsonArray([.. names.Values.Select(n => (JsonNode)n)]),
        ["current"] = Current.Number,
    };

    void IKeptState.Restore(JsonNode state)
    {
        foreach (var n in state["names"]!.AsArray()) Place(n!.GetValue<string>());
        uint current = state["current"]!.GetValue<uint>();
        if (!names.ContainsKey(current)) throw new InvalidDataException($"the save's current place {current:x8} is not one of its places");
        Current = new PlaceId(current);
    }

    readonly SortedDictionary<uint, string> names = [];

    /// <summary>Creates the game's places, with the default place created and current.</summary>
    public PlaceScopes()
    {
        Default = Place("default");
        Current = Default;
    }

    /// <summary>The place of a world that has only one.</summary>
    public PlaceId Default { get; }

    /// <summary>The place whose scope the world is in now.</summary>
    public PlaceId Current { get; private set; }

    /// <summary>Returns the place with that name, registering it the first time; two names that hash to the same number are refused, naming both.</summary>
    public PlaceId Place(string name)
    {
        uint number = PersistentId.SpaceOf(name);
        if (names.TryGetValue(number, out var held))
        {
            if (held != name) throw new InvalidOperationException($"the place names \"{held}\" and \"{name}\" come to the same number ({number:x8}); rename one");
            return new PlaceId(number);
        }
        names[number] = name;
        return new PlaceId(number);
    }

    /// <summary>Returns the name of a registered place, or null.</summary>
    public string? NameOf(PlaceId place) => names.TryGetValue(place.Number, out var n) ? n : null;

    /// <summary>Works in <paramref name="place"/> until the returned scope is disposed, then returns to the previous place.</summary>
    public Scope Enter(PlaceId place)
    {
        if (!names.ContainsKey(place.Number)) throw new InvalidOperationException($"{place} is not registered");
        var before = Current;
        Current = place;
        return new Scope(this, before);
    }

    /// <summary>A place's scope, ended by <see cref="Dispose"/>.</summary>
    public readonly struct Scope : IDisposable
    {
        readonly PlaceScopes owner;
        readonly PlaceId before;

        internal Scope(PlaceScopes owner, PlaceId before) { this.owner = owner; this.before = before; }

        /// <summary>Ends the scope, making the previous place current again.</summary>
        public void Dispose()
        {
            if (owner is not null) owner.Current = before;
        }
    }

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        foreach (var (number, name) in names) { hash.Add(number); hash.Add(name); }
        hash.Add(Current.Number);
    }
}
