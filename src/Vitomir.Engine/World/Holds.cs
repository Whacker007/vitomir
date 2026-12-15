// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The scripts' holds on a Classic thing (Vitomir's own, since 2.0; Q279 (b)): a list of 1.1's, newest first, kept in the game's
// platform world as one entity per hold while the thing has an entity, and by the thing itself while it has none.
using System.Collections;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// The scripts' holds on a thing (<see cref="WorldThing.Captures"/>), newest first. While the thing has an entity each hold
/// is an entity of the game's platform world with a <see cref="ThingHold"/> (the thing, the next hold, the script and what it
/// called the capture), the first named by the thing's <see cref="ThingLists"/>; while it has none the thing keeps them itself,
/// handed over as its entity is made and taken back as it goes, as the rest of its state is. What the game does with them is as
/// before: a script holds a thing once (taking it again only changes its capture's id), and a new hold goes first, so of several
/// scripts holding the same thing the newest hears its events first.
/// </summary>
public sealed class Holds : IEnumerable<WorldThing.Capture>
{
    readonly WorldThing owner;
    readonly List<WorldThing.Capture> own = [];

    internal Holds(WorldThing owner) => this.owner = owner;

    /// <summary>How many scripts hold it.</summary>
    public int Count
    {
        get
        {
            if (owner.ListStores is not { } s) return own.Count;
            int n = 0;
            for (var e = s.Lists.Get(owner.Entity).FirstHold; !e.IsNone; e = s.Holds.Get(e).Next) n++;
            return n;
        }
    }

    /// <summary>The holds, newest first.</summary>
    public IEnumerator<WorldThing.Capture> GetEnumerator()
    {
        if (owner.ListStores is not { } s)
        {
            foreach (var c in own) yield return c;
            yield break;
        }
        for (var e = s.Lists.Get(owner.Entity).FirstHold; !e.IsNone;)
        {
            var h = s.Holds.Get(e);
            yield return new WorldThing.Capture(h.Script, h.Id);
            e = h.Next;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// A script's hold taken (`Codex.CaptureThing`): a script that holds it already only has its capture's id changed, and a new
    /// hold goes first.
    /// </summary>
    internal void Take(int script, int id)
    {
        if (owner.ListStores is not { } s)
        {
            int held = own.FindIndex(c => c.Script == script);
            if (held >= 0) own[held] = new WorldThing.Capture(script, id);
            else own.Insert(0, new WorldThing.Capture(script, id));
            return;
        }
        for (var e = s.Lists.Get(owner.Entity).FirstHold; !e.IsNone; e = s.Holds.Get(e).Next)
            if (s.Holds.Get(e).Script == script)
            {
                s.Holds.Get(e).Id = id;
                return;
            }
        var made = s.NewHold(owner.Entity, s.Lists.Get(owner.Entity).FirstHold, script, id);
        s.Lists.Get(owner.Entity).FirstHold = made;
    }

    /// <summary>Every hold <paramref name="match"/> says, let go, the rest kept in their order; how many went.</summary>
    public int RemoveAll(Predicate<WorldThing.Capture> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (owner.ListStores is not { } s) return own.RemoveAll(match);
        int gone = 0;
        var before = EntityId.None;
        for (var e = s.Lists.Get(owner.Entity).FirstHold; !e.IsNone;)
        {
            var h = s.Holds.Get(e);
            if (match(new WorldThing.Capture(h.Script, h.Id)))
            {
                if (before.IsNone) s.Lists.Get(owner.Entity).FirstHold = h.Next;
                else s.Holds.Get(before).Next = h.Next;
                s.LetGo(s.Holds, e);
                gone++;
            }
            else before = e;
            e = h.Next;
        }
        return gone;
    }

    /// <summary>Every hold let go (its thing deleted).</summary>
    public void Clear() => RemoveAll(static _ => true);

    /// <summary>The holds it kept move into records of <paramref name="into"/> for its new <paramref name="entity"/>.</summary>
    internal void HandTo(ThingStores into, EntityId entity)
    {
        var next = EntityId.None;
        for (int i = own.Count - 1; i >= 0; i--) next = into.NewHold(entity, next, own[i].Script, own[i].Id);
        into.Lists.Get(entity).FirstHold = next;
        own.Clear();
    }

    /// <summary>The holds come back from <paramref name="from"/>'s records (its <paramref name="entity"/> about to go), the records let go.</summary>
    internal void TakeBack(ThingStores from, EntityId entity)
    {
        own.Clear();
        for (var e = from.Lists.Get(entity).FirstHold; !e.IsNone;)
        {
            var h = from.Holds.Get(e);
            own.Add(new WorldThing.Capture(h.Script, h.Id));
            from.LetGo(from.Holds, e);
            e = h.Next;
        }
        from.Lists.Get(entity).FirstHold = EntityId.None;
    }
}
