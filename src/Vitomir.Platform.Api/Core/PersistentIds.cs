// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// An entity's lasting name: the same across trips between places, saves and loads, and on every machine in a network game, whereas
/// its <see cref="EntityId"/> is only this run's slot. It is a <see cref="Space"/> (a named range, such as a module's party or a
/// place's objects) plus a <see cref="Number"/> in it. Given out by <see cref="PersistentIds"/>.
/// </summary>
/// <param name="Space">The named range it is in.</param>
/// <param name="Number">Its number in that range.</param>
public readonly record struct PersistentId(uint Space, uint Number)
{
    /// <summary>No lasting name.</summary>
    public static PersistentId None => default;

    /// <summary>Whether this is <see cref="None"/>.</summary>
    public bool IsNone => Space == 0;

    /// <summary>The id as one number, for saves and the network, with the space in the high half.</summary>
    public ulong Packed => ((ulong)Space << 32) | Number;

    /// <summary>Returns the id a <see cref="Packed"/> number stands for.</summary>
    public static PersistentId FromPacked(ulong packed) => new((uint)(packed >> 32), (uint)packed);

    /// <summary>Returns the id as traces write it: <c>p</c>, its space in hex, a dot and its number, or <c>none</c>.</summary>
    public override string ToString() => IsNone ? "none" : $"p{Space:x8}.{Number}";

    /// <summary>Returns the number for a space's name: FNV-1a (32-bit) of its UTF-8 bytes, the same on every machine.</summary>
    public static uint SpaceOf(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        uint h = 2166136261;
        foreach (byte b in Encoding.UTF8.GetBytes(name)) { h ^= b; h *= 16777619; }
        return h;
    }
}

/// <summary>
/// The world's lasting names (<see cref="PersistentId"/>): which spaces exist, the next number in each, and which live entity holds
/// which id. A world that needs them registers one (<c>WorldBuilder.Service(new PersistentIds(builder.Peek))</c>); it is part of the
/// world's digest. A number is never given out twice in its space, even after its entity is gone.
/// </summary>
public sealed class PersistentIds(World world) : IDigestedService, IKeptState
{
    JsonNode IKeptState.Keep() => new JsonObject
    {
        ["spaces"] = new JsonArray([.. spaces.Select(kv => (JsonNode)new JsonObject { ["number"] = kv.Key, ["name"] = kv.Value, ["last"] = last[kv.Key] })]),
        ["held"] = new JsonArray([.. byId.Where(kv => world.Alive(kv.Value)).OrderBy(kv => kv.Key.Packed)
            .Select(kv => (JsonNode)new JsonArray(kv.Key.Packed.ToString(CultureInfo.InvariantCulture), kv.Value.Packed.ToString(CultureInfo.InvariantCulture)))]),
    };

    void IKeptState.Restore(JsonNode state)
    {
        spaces.Clear(); last.Clear(); byId.Clear(); byEntity.Clear();
        foreach (var s in state["spaces"]!.AsArray())
        {
            uint number = s!["number"]!.GetValue<uint>();
            spaces[number] = s["name"]!.GetValue<string>();
            last[number] = s["last"]!.GetValue<uint>();
        }
        foreach (var h in state["held"]!.AsArray())
        {
            var id = PersistentId.FromPacked(ulong.Parse(h![0]!.GetValue<string>(), CultureInfo.InvariantCulture));
            var e = EntityId.FromPacked(ulong.Parse(h[1]!.GetValue<string>(), CultureInfo.InvariantCulture));
            byId[id] = e;
            byEntity[e] = id;
        }
    }

    readonly SortedDictionary<uint, string> spaces = [];
    readonly SortedDictionary<uint, uint> last = [];
    readonly Dictionary<PersistentId, EntityId> byId = [];
    readonly Dictionary<EntityId, PersistentId> byEntity = [];

    /// <summary>
    /// Returns the space with that name, registering it the first time. Two names that hash to the same number are refused, naming
    /// both (rename one), so a space is never shared by accident.
    /// </summary>
    public uint Space(string name)
    {
        uint number = PersistentId.SpaceOf(name);
        if (number == 0) throw new ArgumentException($"the space name \"{name}\" comes to 0, which means no space; choose another name", nameof(name));
        if (spaces.TryGetValue(number, out var held))
        {
            if (held != name) throw new InvalidOperationException($"the space names \"{held}\" and \"{name}\" come to the same number ({number:x8}); rename one");
            return number;
        }
        spaces[number] = name;
        last[number] = 0;
        return number;
    }

    /// <summary>Returns the name of a registered space, or null.</summary>
    public string? NameOf(uint space) => spaces.TryGetValue(space, out var n) ? n : null;

    /// <summary>Gives a live entity the next number in a registered space.</summary>
    public PersistentId Assign(EntityId entity, uint space)
    {
        CheckSpace(space);
        CheckFree(entity);
        var id = new PersistentId(space, ++last[space]);
        Hold(entity, id);
        return id;
    }

    /// <summary>
    /// Gives a live entity an id it already had (read from a save, or sent by the host). The id's space must be registered and no
    /// live entity may hold the id; the space's next number moves past it.
    /// </summary>
    public void Bind(EntityId entity, PersistentId id)
    {
        if (id.IsNone) throw new ArgumentException("no id to bind", nameof(id));
        CheckSpace(id.Space);
        CheckFree(entity);
        if (byId.TryGetValue(id, out var holder) && world.Alive(holder))
            throw new InvalidOperationException($"{id} is held by {holder}");
        if (id.Number > last[id.Space]) last[id.Space] = id.Number;
        Hold(entity, id);
    }

    /// <summary>
    /// Takes a live entity's id away so it can be given another (<see cref="Bind"/>), for when a game renames one of its objects or
    /// passes its name to another entity. The number stays used in its space (<see cref="Assign"/> never gives it out again), and the
    /// id can be bound again. Returns false when the entity held none.
    /// </summary>
    public bool Release(EntityId entity)
    {
        if (!byEntity.Remove(entity, out var id)) return false;
        if (byId.TryGetValue(id, out var holder) && holder == entity) byId.Remove(id);
        return true;
    }

    /// <summary>Returns the live entity holding an id, or <see cref="EntityId.None"/>.</summary>
    public EntityId Find(PersistentId id) => byId.TryGetValue(id, out var e) && world.Alive(e) ? e : EntityId.None;

    /// <summary>Returns a live entity's id, or <see cref="PersistentId.None"/>.</summary>
    public PersistentId Of(EntityId entity) =>
        world.Alive(entity) && byEntity.TryGetValue(entity, out var id) ? id : PersistentId.None;

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        foreach (var (number, name) in spaces) { hash.Add(number); hash.Add(name); hash.Add(last[number]); }
        foreach (var (id, e) in byId.Where(kv => world.Alive(kv.Value)).OrderBy(kv => kv.Key.Packed))
        {
            hash.Add(id.Packed);
            hash.Add(e.Packed);
        }
    }

    void CheckSpace(uint space)
    {
        if (!spaces.ContainsKey(space)) throw new InvalidOperationException($"the space {space:x8} is not registered (ask for it by name first)");
    }

    void CheckFree(EntityId entity)
    {
        if (!world.Alive(entity)) throw new InvalidOperationException($"{entity} is not alive");
        if (byEntity.TryGetValue(entity, out var had)) throw new InvalidOperationException($"{entity} already has the id {had}");
    }

    void Hold(EntityId entity, PersistentId id)
    {
        if (byId.TryGetValue(id, out var old)) byEntity.Remove(old);
        byId[id] = entity;
        byEntity[entity] = id;
    }
}
