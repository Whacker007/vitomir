// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A place's GUID table, telling the game's platform world what it takes and lets go (Vitomir's own).
using System.Collections;

namespace Vitomir.Engine.World;

/// <summary>
/// A place's GUID table (1.1's GUID hashtable, one per place in Vitomir): a dictionary from GUID to thing that tells the
/// game's platform world (<see cref="ThingGuids.Platform"/>) each thing it takes and lets go, so every thing it holds is an
/// entity there (<see cref="PlatformWorld"/>). A place let go (<see cref="Detach"/>) lets go of all of them and tells it
/// nothing more; its lookups still answer, for scripts finishing with it.
/// </summary>
internal sealed class GuidTable(Location owner) : IEnumerable<KeyValuePair<int, WorldThing>>
{
    readonly Dictionary<int, WorldThing> table = [];
    bool detached;

    PlatformWorld? World => detached ? null : owner.Guids.Platform;

    public int Count => table.Count;

    public Dictionary<int, WorldThing>.ValueCollection Values => table.Values;

    public bool ContainsKey(int guid) => table.ContainsKey(guid);

    public bool TryGetValue(int guid, out WorldThing thing) => table.TryGetValue(guid, out thing!);

    public WorldThing? GetValueOrDefault(int guid) => table.GetValueOrDefault(guid);

    public WorldThing this[int guid]
    {
        get => table[guid];
        set
        {
            if (table.TryGetValue(guid, out var had))
            {
                if (ReferenceEquals(had, value)) return;
                World?.Left(had, guid);
            }
            table[guid] = value;
            World?.Joined(value, guid);
        }
    }

    public bool Remove(int guid) => Remove(guid, out _);

    public bool Remove(int guid, out WorldThing thing)
    {
        if (!table.Remove(guid, out thing!)) return false;
        World?.Left(thing, guid);
        return true;
    }

    /// <summary>The place is let go: every thing it holds leaves the game's world, and nothing more is told.</summary>
    public void Detach()
    {
        if (World is { } world)
            foreach (var (guid, thing) in table) world.Left(thing, guid);
        detached = true;
    }

    public Dictionary<int, WorldThing>.Enumerator GetEnumerator() => table.GetEnumerator();

    IEnumerator<KeyValuePair<int, WorldThing>> IEnumerable<KeyValuePair<int, WorldThing>>.GetEnumerator() => table.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => table.GetEnumerator();
}
