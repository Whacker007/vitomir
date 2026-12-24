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
    /// The things destroyed here and not yet deleted, by GUID (<see cref="Thing"/>). 1.1's destroy flags a thing
    /// (`THING_FLAG_REMOVE`) and its GUID stays in the hashtable until the thing's own next tick deletes it, so a script that
    /// destroys or fires something can still read it straight after: Age of Redemption's guns read their hitscan bullet's
    /// template name for their rate of fire, and spawn their burst's tracker at it, in the call that fired it, which is over
    /// before the fire returns. Letting the GUID go at the destroy made the rate fall back to a second, and the
    /// burst's round timer tied its watchdog and lost (the shooter frozen in its aim). Kept only where scripts run (with
    /// <see cref="Doomed"/> set); let go as the deletion ends (<see cref="Forget"/>) or, for the rest, as the next walk
    /// begins (<see cref="ForgetRemoved"/>). The entity and the thing's place in the world go at the destroy, as before.
    /// </summary>
    readonly Dictionary<int, WorldThing> removing = [];

    /// <summary>The things destroyed and not yet deleted (<see cref="removing"/>).</summary>
    public IReadOnlyCollection<WorldThing> Removing => removing.Values;

    /// <summary>A destroyed thing's GUID let go, its deletion done (unless the number is another's by now).</summary>
    public void Forget(WorldThing thing)
    {
        if (removing.TryGetValue(thing.Guid, out var held) && ReferenceEquals(held, thing)) removing.Remove(thing.Guid);
    }

    /// <summary>Every destroyed thing's GUID let go: the deletions are due (the walk's start).</summary>
    public void ForgetRemoved() => removing.Clear();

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
