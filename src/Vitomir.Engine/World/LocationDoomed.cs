// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A destroyed thing's scripts, as its deletion reaches them (a comparison with 1.1).
namespace Vitomir.Engine.World;

public sealed partial class Location
{
    /// <summary>
    /// A thing <see cref="Remove"/> has just destroyed, handed to the script layer. The destroy
    /// frees nothing: it sets `THING_FLAG_REMOVE`, and the thing's own next tick
    /// calls its deleting destructor, whose teardown sends its own script and
    /// every script capturing it `destroyed`, drops the holds on it and frees
    /// its script with the script's timers and holds. The engine half only says which
    /// thing; `CodexScenes.Destroyed.cs` does the rest. Null with no scripts.
    /// </summary>
    public Action<WorldThing>? Doomed { get; set; }

    /// <summary>
    /// The thing whose deletion its scripts are hearing about, found by its GUID meanwhile
    /// (<see cref="Thing"/>). 1.1's destroy only flags the thing; the GUID stays registered until the
    /// deleting destructor, and that destructor tells the scripts first — so a script's
    /// `destroyed` still reads the thing it is about. Age of Redemption's arrows depend on it: the
    /// ammo projectile's `destroyed` asks the projectile its owner, walks the owner's
    /// inventory for the bow and triggers it, which is what looses the real arrow. Until then
    /// Vitomir had let the GUID go at the destroy, so the owner came back 0 and every such
    /// shot printed "Firing null weapon" and flew nothing.
    /// </summary>
    WorldThing? deleting;

    /// <summary>
    /// Keeps <paramref name="thing"/> findable by its GUID until the answer is disposed: the span of its
    /// deletion's teardown (<see cref="Doomed"/>). A thing given its GUID again in the meantime wins.
    /// </summary>
    public Deletion Deleting(WorldThing thing)
    {
        var was = deleting;
        deleting = thing;
        return new Deletion(this, was);
    }

    /// <summary>The span of one deletion's teardown; disposing it ends the span.</summary>
    public readonly struct Deletion(Location place, WorldThing? was) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose() => place.deleting = was;
    }
}
