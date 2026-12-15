// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// One thing riding another: the attachment code, all three of its functions.
using System.Numerics;
using Microsoft.Extensions.Logging;
using Vitomir.Engine.Diagnostics;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// The 64-byte record the attach pushes on the parent's list: the child, the flags
/// it was attached with, the bone (or −1 for the parent's own transform), and the child's
/// transform relative to the attach point.
/// </summary>
public sealed class Attachment(WorldThing child, uint flags, int bone, Matrix4x4 relative)
{
    public WorldThing Child { get; } = child;
    public uint Flags { get; } = flags;
    public int Bone { get; } = bone;
    public Matrix4x4 Relative { get; } = relative;
}

/// <summary>
/// What rides a thing (Vitomir's own), most recently attached first: the parent's list of <see cref="Attachment"/>s as 1.1 keeps
/// it, read and changed as a list. While the thing has an entity the list is a chain in the game's platform world (the
/// thing's <see cref="ThingRide.First"/>, each rider's <see cref="ThingRide.Next"/>, each rider holding its own record), and
/// each <see cref="Attachment"/> read from it is made afresh; while it has none, the list is its own. A rider is a thing with
/// an entity in the same world as its parent: the world's check holds it, and one asked for otherwise is let go with a line
/// in the log rather than kept in a way the world cannot hold.
/// </summary>
public sealed class Riders : IEnumerable<Attachment>
{
    readonly WorldThing owner;
    readonly List<Attachment> own = [];

    internal Riders(WorldThing owner) => this.owner = owner;

    /// <summary>A ride the world cannot hold, let go and logged.</summary>
    internal static void Unkept(string what) =>
        Diag.For("Vitomir.World").LogWarning("a ride the world cannot hold was let go: {What}, with no entity on one side", what);

    /// <summary>How many ride it.</summary>
    public int Count
    {
        get
        {
            if (owner.RideStores is not { } s) return own.Count;
            int n = 0;
            for (var e = s.Ride.Get(owner.Entity).First; Listed(s, e); e = s.Ride.Get(e).Next) n++;
            return n;
        }
    }

    /// <summary>The <paramref name="index"/>-th rider's record.</summary>
    public Attachment this[int index] =>
        (uint)index < (uint)Count ? this.ElementAt(index) : throw new ArgumentOutOfRangeException(nameof(index));

    public IEnumerator<Attachment> GetEnumerator()
    {
        if (owner.RideStores is not { } s)
        {
            foreach (var a in own) yield return a;
            yield break;
        }
        for (var e = s.Ride.Get(owner.Entity).First; Listed(s, e); e = s.Ride.Get(e).Next)
        {
            var r = s.Ride.Get(e);
            yield return new Attachment(s.ThingOf(e)!, r.Flags, r.Bone, r.Relative);
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The first rider's place on the list that matches, or −1.</summary>
    public int FindIndex(Predicate<Attachment> match)
    {
        int i = 0;
        foreach (var a in this)
        {
            if (match(a)) return i;
            i++;
        }
        return -1;
    }

    /// <summary>A rider put at the end of the list (a load's order).</summary>
    public void Add(Attachment a) => Insert(Count, a);

    /// <summary>A rider put at <paramref name="index"/> (an attach puts it first).</summary>
    public void Insert(int index, Attachment a)
    {
        if (owner.RideStores is not { } s) { own.Insert(index, a); return; }
        if ((uint)index > (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
        var child = a.Child;
        if (!ReferenceEquals(child.RideStores, s) || !s.Ride.Get(child.Entity).ListedBy.IsNone)
        {
            Unkept($"{child.Template} (GUID {child.Guid}) on {owner.Template} (GUID {owner.Guid})'s list");
            return;
        }
        ref var c = ref s.Ride.Get(child.Entity);
        (c.Flags, c.Bone, c.Relative, c.ListedBy) = (a.Flags, a.Bone, a.Relative, owner.Entity);
        ref var head = ref s.Ride.Get(owner.Entity);
        if (index == 0) { c.Next = head.First; head.First = child.Entity; return; }
        var before = head.First;
        for (int i = 1; i < index; i++) before = s.Ride.Get(before).Next;
        ref var b = ref s.Ride.Get(before);
        (c.Next, b.Next) = (b.Next, child.Entity);
    }

    /// <summary>The rider at <paramref name="index"/> taken off the list.</summary>
    public void RemoveAt(int index)
    {
        if (owner.RideStores is not { } s) { own.RemoveAt(index); return; }
        if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
        ref var head = ref s.Ride.Get(owner.Entity);
        EntityId gone;
        if (index == 0) { gone = head.First; head.First = s.Ride.Get(gone).Next; }
        else
        {
            var before = head.First;
            for (int i = 1; i < index; i++) before = s.Ride.Get(before).Next;
            ref var b = ref s.Ride.Get(before);
            gone = b.Next;
            b.Next = s.Ride.Get(gone).Next;
        }
        ref var g = ref s.Ride.Get(gone);
        (g.ListedBy, g.Next) = (EntityId.None, EntityId.None);
    }

    /// <summary>Every rider taken off the list.</summary>
    public void Clear()
    {
        if (owner.RideStores is not { } s) { own.Clear(); return; }
        ref var head = ref s.Ride.Get(owner.Entity);
        var e = head.First;
        head.First = EntityId.None;
        while (Listed(s, e))
        {
            ref var r = ref s.Ride.Get(e);
            var next = r.Next;
            (r.ListedBy, r.Next) = (EntityId.None, EntityId.None);
            e = next;
        }
    }

    static bool Listed(ThingStores s, EntityId e) => !e.IsNone && s.Ride.Has(e);

    /// <summary>
    /// Its entity just given: what it rides and its own list, which it kept itself, go into the world. A pointer at a thing
    /// with no entity there is let go (<see cref="Unkept"/>); none has been met in play.
    /// </summary>
    internal void HandTo(ThingStores s, ref WorldThing? attachedTo)
    {
        if (attachedTo is { } on)
        {
            if (ReferenceEquals(on.RideStores, s)) s.Ride.Get(owner.Entity).Parent = on.Entity;
            else Unkept($"{owner.Template} (GUID {owner.Guid}) riding {on.Template} (GUID {on.Guid})");
            attachedTo = null;
        }
        if (own.Count == 0) return;
        var kept = own.ToArray();
        own.Clear();
        foreach (var a in kept) Add(a);
    }

    /// <summary>
    /// Its entity about to go: what it rides and its list come back to it as things. Only read here, so that every leaving
    /// thing reads its rides before any is let off the world's lists (<see cref="LetOff"/>). Returns what it rides.
    /// </summary>
    internal WorldThing? TakeBack(ThingStores s)
    {
        var all = this.ToArray();
        own.Clear();
        own.AddRange(all);
        return s.ThingOf(s.Ride.Get(owner.Entity).Parent);
    }

    /// <summary>
    /// A leaving entity let off the world's lists, after every leaving thing has read its rides back: its riders off its list,
    /// and it off the list it is on.
    /// </summary>
    internal static void LetOff(ThingStores s, EntityId self)
    {
        ref var r = ref s.Ride.Get(self);
        var e = r.First;
        r.First = EntityId.None;
        while (Listed(s, e))
        {
            ref var c = ref s.Ride.Get(e);
            var next = c.Next;
            (c.ListedBy, c.Next) = (EntityId.None, EntityId.None);
            e = next;
        }
        if (Listed(s, r.ListedBy))
        {
            ref var head = ref s.Ride.Get(r.ListedBy);
            if (head.First == self) head.First = r.Next;
            else
                for (var b = head.First; Listed(s, b); b = s.Ride.Get(b).Next)
                    if (s.Ride.Get(b).Next == self) { s.Ride.Get(b).Next = r.Next; break; }
        }
        (r.ListedBy, r.Next) = (EntityId.None, EntityId.None);
    }
}

/// <summary>
/// Attaching, keeping up, and letting go. The flags are the engine's own: bit 0 is
/// read only when the child is let go, and bits 12 to 15 each *skip* a step of the attach.
/// </summary>
public static class Attachments
{
    /// <summary>`ATTACH_FLAG_AUTOREMOVE`: when the child is let go, it is destroyed.</summary>
    public const uint AutoRemove = 0x1;
    /// <summary>Leave the child where it is instead of snapping it onto the attach point.</summary>
    public const uint KeepPlace = 0x1000;
    /// <summary>Keep the relative rotation instead of resetting it to none.</summary>
    public const uint KeepRotation = 0x2000;
    /// <summary>Ignore the offset.</summary>
    public const uint NoOffset = 0x4000;
    /// <summary>Ignore the Euler angles.</summary>
    public const uint NoEuler = 0x8000;

    /// <summary>
    /// The attach. Refused for a child that already rides something and for a bone
    /// the parent's skeleton has not got. With nothing skipped — the scripts pass 1, which skips
    /// nothing — the child is snapped onto the attach point, the offset is turned into the attach
    /// point's frame and added, the relative rotation is reset and then rebuilt from
    /// <paramref name="euler"/>, which the script native fills from the child's own orientation.
    /// The child's matrix is then set to the parent's own, and it keeps up from the
    /// next frame on (<see cref="Update"/>).
    /// </summary>
    public static bool Attach(WorldThing parent, WorldThing child, int bone, Vector3 offset, Matrix4x4 euler, uint flags)
    {
        if (child.AttachedTo is not null || ReferenceEquals(parent, child)) return false;
        if (bone != -1 && (parent.Animation is not { } animation || (uint)bone >= (uint)animation.BoneCount)) return false;

        // The attach point at creation: the parent's matrix, or the bone's posed matrix as the
        // skeleton holds it (model space, and not multiplied by the parent's; with the
        // snap below that makes no difference to the relative transform, which is all it feeds).
        var at = bone == -1 ? parent.World : parent.Animation!.BoneMatrix(bone);
        var childWorld = (flags & KeepPlace) == 0 ? at : child.World;
        if ((flags & NoOffset) == 0) childWorld.Translation += Vector3.TransformNormal(offset, at);
        Matrix4x4.Invert(at, out var inverse);
        var relative = childWorld * inverse;
        var keep = relative.Translation;
        if ((flags & KeepRotation) == 0) relative = Matrix4x4.CreateTranslation(keep);
        if ((flags & NoEuler) == 0) { relative = euler; relative.Translation = keep; }

        parent.Attachments.Insert(0, new Attachment(child, flags, bone, relative));   // pushed on the front
        child.AttachedTo = parent;
        Place(child, parent.World, parent);
        return true;
    }

    /// <summary>
    /// The per-frame update: a thing riding nothing walks its children, each
    /// child is put at `attach point × relative`, and then its own children follow it — so a chain
    /// follows a bone as one. The attach point is the parent's matrix, or the bone's current posed
    /// matrix carried into the world by the parent's.
    /// </summary>
    public static void Update(WorldThing root)
    {
        if (root.AttachedTo is not null || root.Attachments.Count == 0) return;
        Follow(root);
    }

    static void Follow(WorldThing parent)
    {
        foreach (var a in parent.Attachments.ToArray())
        {
            var at = a.Bone == -1 || parent.Animation is not { } animation
                ? parent.World
                : animation.BoneMatrix(a.Bone) * Matrix4x4.CreateScale(parent.Scale) * parent.World;
            Place(a.Child, a.Relative * at, parent);
            if (a.Child.Attachments.Count > 0) Follow(a.Child);
        }
    }

    /// <summary>
    /// Puts a child at a world matrix. The engine keeps the child in the right sector as it goes,
    /// when the parent is in a world (the sector placing then the world's add, whose carry-over can say
    /// `exited`) — and does <b>no region test</b>: a rider does not move itself,
    /// so nothing else tests it either, and a torch carried into a region is not heard entering it.
    /// Earlier, Vitomir put the child through <see cref="Location.Move"/>, `SetPosition`'s whole
    /// work, region test included.
    /// </summary>
    static void Place(WorldThing child, Matrix4x4 world, WorldThing parent)
    {
        child.Orientation = WorldThing.OrientationOf(world);
        child.Position = world.Translation;
        if (parent.Place is { } place && child.InWorld) TrackMoves.Refile(place, child, pivot: false);
    }

    /// <summary>
    /// The child is let go and is a free thing again where it stands — or, attached with
    /// <see cref="AutoRemove"/>, it is destroyed. False when it was not riding this parent.
    /// </summary>
    public static bool Detach(WorldThing parent, WorldThing child)
    {
        if (!ReferenceEquals(child.AttachedTo, parent)) return false;
        int i = parent.Attachments.FindIndex(a => ReferenceEquals(a.Child, child));
        if (i < 0) return false;
        var record = parent.Attachments[i];
        parent.Attachments.RemoveAt(i);
        child.AttachedTo = null;
        if ((record.Flags & AutoRemove) != 0) child.Place?.Remove(child);
        return true;
    }

    /// <summary>
    /// The detach-all, from the destroy: every child is let go, and those attached with
    /// <see cref="AutoRemove"/> go with the parent.
    /// </summary>
    public static void DetachAll(WorldThing parent)
    {
        if (parent.Attachments.Count == 0) return;
        var all = parent.Attachments.ToArray();
        parent.Attachments.Clear();
        foreach (var a in all)
        {
            a.Child.AttachedTo = null;
            if ((a.Flags & AutoRemove) != 0) a.Child.Place?.Remove(a.Child);
        }
    }

    /// <summary>The <paramref name="index"/>-th thing riding a parent, or null.</summary>
    public static WorldThing? Nth(WorldThing parent, int index) =>
        index >= 0 && index < parent.Attachments.Count ? parent.Attachments[index].Child : null;
}
