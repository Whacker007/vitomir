// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Anim;
using Vitomir.Formats;

namespace Vitomir.Engine.World;

/// <summary>
/// A thing in the world, as the engine and the scripts see it at run time: the scene's placement
/// plus the state that changes while the game runs. The scene's own record (<see cref="NsdThing"/>)
/// stays as it was loaded; this is what scripts read and write through the CodexThing natives.
/// </summary>
public sealed class WorldThing
{
    /// <summary>Its place in the scene's thing list, which is how CODEXPARAMS refer to it. The player's, which follows the
    /// scene's own, moves on when a chapter swap changes how many the chapter has (ChapterSwap.cs).</summary>
    public required int Index { get; set; }
    /// <summary>
    /// What scripts call it: its number from the game's one counter (<see cref="ThingGuids"/>), from 1,
    /// so 0 means "no thing". Set when a place numbers it or a load gives it back (<see cref="Location.Rekey"/>).
    /// </summary>
    public required int Guid { get; set; }

    /// <summary>
    /// Its entity in the game's platform world (<see cref="PlatformWorld"/>; Vitomir's own): given as a place's GUID table first holds it,
    /// gone (<see cref="Vitomir.Platform.Core.EntityId.None"/>) once none does.
    /// </summary>
    public Vitomir.Platform.Core.EntityId Entity { get; internal set; } = Vitomir.Platform.Core.EntityId.None;
    public required NsdThing Scene { get; init; }
    public required string Template { get; init; }
    public ThingType Type { get; init; }
    /// <summary>The sector it sits in, or −1. It changes when the thing moves.</summary>
    public long Sector
    {
        get => stores is { } s ? s.Placements.Get(Entity).Sector : sector;
        set { if (stores is { } s) s.Placements.Get(Entity).Sector = value; else sector = value; }
    }

    // The state that has moved into the game's platform world (Vitomir's own): kept here while the thing has no entity, and in its
    // entity's components while it has one (HandTo, TakeBack), so the properties read either: where it is
    // (ThingPlacement), its flags (ThingFlagWord), how it moves (ThingPhysics), its body's size and shape (ThingShape) and its
    // model and how it is drawn (ThingLook, its model's file and motion set the world's words), where it came from and when it
    // goes (ThingOrigin), its kind's words (ThingKindWords) and its sound (ThingSound, its foley file a word); which regions it
    // is in goes with where it is.
    Vector3 position, orientation;
    long sector;
    uint flags;
    uint moveType, physicsFlags;
    Vector3 velocity, rotVelocity, appliedDeltaV;
    float gravity = 200f, restitution = 1f, lastImpactSpeed;
    bool audible;
    float radius, height;
    bool bodySizeSet;
    CollideShape collide;
    Vector3 boxMin, boxMax;
    string model = "", motionSet = "", description = "";
    uint modelFlags, renderFlags;
    int spawnedBy, madeByEffect, propOwner, expireAt;
    uint state, regionFlags, projectileFlags, projectileDamageType, inRegions;
    float containerHealth, projectileRange = 100f;
    int projectileDamage = 10;
    string foley = "";
    int soundType = 1, mouthBusyUntil, mouthChannel, movingSound;
    bool walking, finalized, unsurfaced;
    float frame;
    ThingMotion? motion;
    ThingStores? stores;

    /// <summary>
    /// The thing's state moves into its entity's components (its entity just given). <paramref name="rides"/> false leaves
    /// its ride component as it is: a journey's crossing moves those itself (<see cref="PlatformWorld.Cross"/>).
    /// </summary>
    internal void HandTo(ThingStores into, bool rides = true)
    {
        into.Placements.Set(Entity, new ThingPlacement
        {
            Position = position, Orientation = orientation, Sector = sector, InRegions = inRegions,
        });
        into.Flags.Set(Entity, new ThingFlagWord { Flags = flags });
        into.Physics.Set(Entity, new ThingPhysics
        {
            MoveType = moveType, PhysicsFlags = physicsFlags, Velocity = velocity, RotVelocity = rotVelocity,
            Gravity = gravity, Restitution = restitution, AppliedDeltaV = appliedDeltaV,
            LastImpactSpeed = lastImpactSpeed, Audible = audible, Unsurfaced = unsurfaced,
        });
        into.Shape.Set(Entity, new ThingShape
        {
            Radius = radius, Height = height, BodySizeSet = bodySizeSet, Collide = collide, BoxMin = boxMin, BoxMax = boxMax,
        });
        into.Look.Set(Entity, new ThingLook
        {
            Model = into.Names.Of(model), MotionSet = into.Names.Of(motionSet), ModelFlags = modelFlags, RenderFlags = renderFlags,
            Description = into.Names.Of(description),
        });
        into.Origin.Set(Entity, new ThingOrigin
        {
            SpawnedBy = spawnedBy, MadeByEffect = madeByEffect, PropOwner = propOwner, ExpireAt = expireAt, Finalized = finalized,
        });
        into.Words.Set(Entity, new ThingKindWords
        {
            State = state, RegionFlags = regionFlags, ContainerHealth = containerHealth, ProjectileFlags = projectileFlags,
            ProjectileDamageType = projectileDamageType, ProjectileDamage = projectileDamage, ProjectileRange = projectileRange,
        });
        into.Sound.Set(Entity, new ThingSound
        {
            Foley = into.Names.Of(foley), SoundType = soundType, MouthBusyUntil = mouthBusyUntil, MouthChannel = mouthChannel,
            MovingSound = movingSound, Walking = walking,
        });
        into.Track.Set(Entity, TrackOf(frame, trackerAngles, motion));
        into.Lists.Set(Entity, ThingLists.None);
        holds?.HandTo(into, Entity);
        effects?.HandTo(into, Entity);
        if (Fx is { } fx) fx.Bind(into, Entity);
        else into.Fx.Remove(Entity);
        if (rides)
        {
            into.Ride.Set(Entity, ThingRide.None);
            stores = into;
            Attachments.HandTo(into, ref attachedTo);
        }
        stores = into;
    }

    /// <summary>
    /// The thing's state comes back from its entity's components (its entity about to go). <paramref name="rides"/> false leaves
    /// its ride component in the store, for a journey's crossing.
    /// </summary>
    internal void TakeBack(bool rides = true)
    {
        if (stores is not { } s) return;
        if (rides) attachedTo = Attachments.TakeBack(s);
        ref var p = ref s.Placements.Get(Entity);
        (position, orientation, sector, inRegions) = (p.Position, p.Orientation, p.Sector, p.InRegions);
        flags = s.Flags.Get(Entity).Flags;
        ref var m = ref s.Physics.Get(Entity);
        (moveType, physicsFlags, velocity, rotVelocity) = (m.MoveType, m.PhysicsFlags, m.Velocity, m.RotVelocity);
        (gravity, restitution, appliedDeltaV) = (m.Gravity, m.Restitution, m.AppliedDeltaV);
        (lastImpactSpeed, audible, unsurfaced) = (m.LastImpactSpeed, m.Audible, m.Unsurfaced);
        ref var b = ref s.Shape.Get(Entity);
        (radius, height, bodySizeSet, collide, boxMin, boxMax) = (b.Radius, b.Height, b.BodySizeSet, b.Collide, b.BoxMin, b.BoxMax);
        ref var l = ref s.Look.Get(Entity);
        (model, motionSet, modelFlags, renderFlags) = (s.Names.Text(l.Model), s.Names.Text(l.MotionSet), l.ModelFlags, l.RenderFlags);
        description = s.Names.Text(l.Description);
        ref var o = ref s.Origin.Get(Entity);
        (spawnedBy, madeByEffect, propOwner, expireAt, finalized) = (o.SpawnedBy, o.MadeByEffect, o.PropOwner, o.ExpireAt, o.Finalized);
        ref var w = ref s.Words.Get(Entity);
        (state, regionFlags, containerHealth, projectileFlags) = (w.State, w.RegionFlags, w.ContainerHealth, w.ProjectileFlags);
        (projectileDamageType, projectileDamage, projectileRange) = (w.ProjectileDamageType, w.ProjectileDamage, w.ProjectileRange);
        ref var u = ref s.Sound.Get(Entity);
        (foley, soundType, mouthBusyUntil, mouthChannel) = (s.Names.Text(u.Foley), u.SoundType, u.MouthBusyUntil, u.MouthChannel);
        (movingSound, walking) = (u.MovingSound, u.Walking);
        ref var k = ref s.Track.Get(Entity);
        (frame, trackerAngles, motion) = (k.Frame, k.TrackerSet ? k.TrackerAngles : null, MotionOf(k));
        Fx?.Unbind();
        Captures.TakeBack(s, Entity);
        effects?.TakeBack(s, Entity);
        stores = null;
    }

    /// <summary>Whether its state is its entity's components now.</summary>
    internal bool KeptInWorld => stores is not null;

    /// <summary>
    /// The place it is in — the engine's `pWorld`, which every thing carries and
    /// which the placement sets and the teardown tests. Null for a thing that has never been in a
    /// world. Having it here is what lets anything that happens *to* a thing — a death that leaves
    /// a skeleton, a crate that drops its contents — reach the world without being handed it.
    /// </summary>
    public Location? Place { get; set; }

    /// <summary>THING_FLAG_*, from the template's tag 7 and then whatever scripts set.</summary>
    public uint Flags
    {
        get => stores is { } s ? s.Flags.Get(Entity).Flags : flags;
        set { if (stores is { } s) s.Flags.Get(Entity).Flags = value; else flags = value; }
    }
    /// <summary>The string id its description comes from (tag 82); scripts swap it for state, e.g. a locked door's "_L".</summary>
    public string DescriptionId
    {
        get => stores is { } s ? s.Names.Text(s.Look.Get(Entity).Description) : description;
        set { if (stores is { } s) s.Look.Get(Entity).Description = s.Names.Of(value); else description = value; }
    }
    /// <summary>The script attached to it, or empty.</summary>
    public string Script { get; init; } = "";

    public Vector3 Position
    {
        get => stores is { } s ? s.Placements.Get(Entity).Position : position;
        set { if (stores is { } s) s.Placements.Get(Entity).Position = value; else position = value; }
    }
    /// <summary>Degrees, as the scene stores it.</summary>
    public Vector3 Orientation
    {
        get => stores is { } s ? s.Placements.Get(Entity).Orientation : orientation;
        set { if (stores is { } s) s.Placements.Get(Entity).Orientation = value; else orientation = value; }
    }

    /// <summary>
    /// Turn to look at a point, on the level — the engine's face-point, which is one call to
    /// the look-at.
    ///
    /// <b>It is instant, and it is yaw only.</b> The caller passes the target's x and y with *the
    /// thing's own z* (it reads its own z rather than the point's), so the direction is
    /// level however far above or below the target is; and the look-at writes the thing's 3 × 4
    /// matrix outright rather than turning towards it over time. Row 1 of that matrix is set to the
    /// normalized direction — the row that holds the model's <b>local +Y</b> — which is the other half
    /// of the statement in <see cref="World.Player.Facing"/> that a thing with no turn on it faces
    /// +Y. Rebuilding all three rows levels the thing, so any pitch or roll it had goes.
    ///
    /// A zero-length direction leaves the thing exactly as it was: the look-at compares the length
    /// against zero and returns before touching the matrix.
    /// </summary>
    public void Face(Vector3 point)
    {
        float dx = point.X - Position.X, dy = point.Y - Position.Y;
        if (dx == 0f && dy == 0f) return;
        Orientation = new Vector3(0f, 0f, Player.Wrap(MathF.Atan2(-dx, dy) * (180f / MathF.PI)));
    }

    /// <summary>Turn to look at another thing, which is what every combat caller of the face-point does.</summary>
    public void Face(WorldThing other) => Face(other.Position);

    /// <summary>
    /// The poses it can move between: doors, lifts and pivots are authored as keyframes. A script
    /// may give a thing that has none with <c>AllocateFrames</c>, so this is not fixed at load.
    /// </summary>
    public NsdKeyframe[] Keyframes { get; set; } = [];
    /// <summary>How the thing's model is scaled (tag 235), and its render flags (tag 10).</summary>
    public float Scale { get; init; } = 1f;
    /// <summary>
    /// The model's own flags (`MODELFLAGS`, tag 10, kept on the model): how it
    /// is lit — <c>PRE LIT</c> 0x1, <c>FULLY LIT</c> 0x2, <c>CONSTANT LIT</c> 0x4 — and the engine's
    /// own bits above those. Not what a script's <c>SetRenderFlags</c> reaches: that is
    /// <see cref="RenderFlags"/>.
    /// </summary>
    public uint ModelFlags
    {
        get => stores is { } s ? s.Look.Get(Entity).ModelFlags : modelFlags;
        set { if (stores is { } s) s.Look.Get(Entity).ModelFlags = value; else modelFlags = value; }
    }

    /// <summary>
    /// `THING_RENDERFLAG_*` (`THINGRENDERFLAGS`, tag 8): <c>HALO</c> 0x1,
    /// <c>DON'T RENDER</c> 0x2, <c>DROP SHADOW</c> 0x4, <c>FULL SHADOW</c> 0x8, <c>FLUORO HALO</c>
    /// 0x10, <c>TWINKLE</c> 0x20, <c>SORT RENDER</c> 0x40, <c>REFLECTION ONLY</c> 0x80,
    /// <c>RECREATE</c> 0x100 (the SDK's `noteditordata.txt`). Scripts turn them on and off with
    /// `SetRenderFlags` and `ClearRenderFlags`, which is how a thing is made
    /// invisible. The draw returns at once for <c>DON'T RENDER</c>, and skips the model
    /// and everything attached to it for <c>REFLECTION ONLY</c> — which is also the bit the
    /// first-person look puts on the character whose eyes it looks through.
    /// </summary>
    public uint RenderFlags
    {
        get => stores is { } s ? s.Look.Get(Entity).RenderFlags : renderFlags;
        set { if (stores is { } s) s.Look.Get(Entity).RenderFlags = value; else renderFlags = value; }
    }

    /// <summary>Whether the draw leaves this thing's model out: <c>DON'T RENDER</c> or <c>REFLECTION ONLY</c>.</summary>
    public bool ModelHidden => (RenderFlags & (0x2u | 0x80u)) != 0;

    /// <summary>
    /// How the thing moves (`MOVETYPE`, tag 78). It is <b>not</b> fixed at placement:
    /// `CodexThing.SetMoveType` writes this word outright, and that is how a script
    /// turns a plain prop into something its keyframes can carry. Four kinds, and each of them
    /// gates a different half of the engine:
    ///
    /// <list type="bullet">
    /// <item><see cref="MoveNone"/> — it does not move on its own at all.</item>
    /// <item><see cref="MoveWalker"/> — a character on the walk graph.</item>
    /// <item><see cref="MoveTrack"/> — keyframes. <see cref="MoveToFrame"/> and
    /// <see cref="RotatePivot"/> both refuse anything else.</item>
    /// <item><see cref="MovePhysics"/> — velocity and gravity. Every physics native tests this
    /// first and answers zero or false for anything else, so a door or a prop simply has none.</item>
    /// </list>
    /// </summary>
    public uint MoveType
    {
        get => stores is { } s ? s.Physics.Get(Entity).MoveType : moveType;
        set { if (stores is { } s) s.Physics.Get(Entity).MoveType = value; else moveType = value; }
    }

    /// <summary>It does not move itself (`THING_MOVE_NONE`).</summary>
    public const uint MoveNone = 0;
    /// <summary>A character the walker drives (`THING_MOVE_WALK`). See <see cref="Player"/>.</summary>
    public const uint MoveWalker = 1;
    /// <summary>The kind of <see cref="MoveType"/> that travels between its <see cref="Keyframes"/>.</summary>
    public const uint MoveTrack = 2;
    /// <summary>The kind of <see cref="MoveType"/> that has velocity and physics flags.</summary>
    public const uint MovePhysics = 3;

    /// <summary>The highest <see cref="MoveType"/> the engine knows; `SetMoveType` rejects anything above it.</summary>
    public const uint MoveKinds = 4;

    /// <summary>
    /// `THING_PHYS_*`, for a <see cref="MovePhysics"/> thing. <see cref="Physics"/>
    /// integrates these: bit <see cref="Physics.Gravity"/> makes the thing fall, and bit
    /// <see cref="Physics.Asleep"/> stops it being stepped at all. Switching a thing to
    /// <see cref="MovePhysics"/> clears the whole word, so a physics thing does not fall
    /// until something says so.
    /// </summary>
    public uint PhysicsFlags
    {
        get => stores is { } s ? s.Physics.Get(Entity).PhysicsFlags : physicsFlags;
        set { if (stores is { } s) s.Physics.Get(Entity).PhysicsFlags = value; else physicsFlags = value; }
    }

    /// <summary>Its velocity and rotational velocity. See <see cref="PhysicsFlags"/>.</summary>
    public Vector3 Velocity
    {
        get => stores is { } s ? s.Physics.Get(Entity).Velocity : velocity;
        set { if (stores is { } s) s.Physics.Get(Entity).Velocity = value; else velocity = value; }
    }
    /// <inheritdoc cref="Velocity"/>
    public Vector3 RotVelocity
    {
        get => stores is { } s ? s.Physics.Get(Entity).RotVelocity : rotVelocity;
        set { if (stores is { } s) s.Physics.Get(Entity).RotVelocity = value; else rotVelocity = value; }
    }

    /// <summary>
    /// How hard this thing is pulled down, in units per second squared. <b>200 is the
    /// engine's own default</b>, written when a thing becomes <see cref="MovePhysics"/> (and
    /// again when the move type is set). It is a per-thing number: there is no global gravity constant anywhere in
    /// 1.1, and the *direction* is a hard-coded unit vector (<see cref="Physics.Down"/>)
    /// that no data file can change.
    ///
    /// The same offset is the walker's destination Z while a thing is `MOVETYPE 1` — the walk refuses
    /// outright unless the move kind is 1 — so that block of fields is a discriminated
    /// union on the move kind. Vitomir keeps them as separate fields, which changes nothing
    /// observable; but anything reading these offsets out of a save or a network packet has to know
    /// which reading applies.
    /// </summary>
    public float Gravity
    {
        get => stores is { } s ? s.Physics.Get(Entity).Gravity : gravity;
        set { if (stores is { } s) s.Physics.Get(Entity).Gravity = value; else gravity = value; }
    }

    /// <summary>
    /// How bouncy it is — the `e` in the contact impulse. <b>1.0</b> when a thing becomes
    /// <see cref="MovePhysics"/>, which is a perfectly elastic bounce before the 0.8 damping.
    /// </summary>
    public float Restitution
    {
        get => stores is { } s ? s.Physics.Get(Entity).Restitution : restitution;
        set { if (stores is { } s) s.Physics.Get(Entity).Restitution = value; else restitution = value; }
    }

    /// <summary>
    /// The change in velocity gravity made <b>this frame</b> — a delta-v, not an
    /// acceleration, which is the shape a reimplementation naturally gets wrong. The collide sweep
    /// subtracts a fraction of it back off on a contact, so it has to be the same quantity.
    /// </summary>
    public Vector3 AppliedDeltaV
    {
        get => stores is { } s ? s.Physics.Get(Entity).AppliedDeltaV : appliedDeltaV;
        set { if (stores is { } s) s.Physics.Get(Entity).AppliedDeltaV = value; else appliedDeltaV = value; }
    }

    /// <summary>
    /// The speed along the surface normal at the last contact, and whether that contact was loud
    /// enough to be heard (`vn &lt; -10`). The engine picks the sound from the surface's own
    /// material; Vitomir has no sound system, so this is what a test and the journal read instead.
    /// </summary>
    public float LastImpactSpeed
    {
        get => stores is { } s ? s.Physics.Get(Entity).LastImpactSpeed : lastImpactSpeed;
        set { if (stores is { } s) s.Physics.Get(Entity).LastImpactSpeed = value; else lastImpactSpeed = value; }
    }
    /// <inheritdoc cref="LastImpactSpeed"/>
    public bool Audible
    {
        get => stores is { } s ? s.Physics.Get(Entity).Audible : audible;
        set { if (stores is { } s) s.Physics.Get(Entity).Audible = value; else audible = value; }
    }
    /// <summary>
    /// When the character's current line ends, on the game clock, and the channel it
    /// is on. A voice-flagged sound on a character is refused until then, and
    /// a death stops that channel. Written whenever a line starts.
    /// </summary>
    public int MouthBusyUntil
    {
        get => stores is { } s ? s.Sound.Get(Entity).MouthBusyUntil : mouthBusyUntil;
        set { if (stores is { } s) s.Sound.Get(Entity).MouthBusyUntil = value; else mouthBusyUntil = value; }
    }
    /// <inheritdoc cref="MouthBusyUntil"/>
    public int MouthChannel
    {
        get => stores is { } s ? s.Sound.Get(Entity).MouthChannel : mouthChannel;
        set { if (stores is { } s) s.Sound.Get(Entity).MouthChannel = value; else mouthChannel = value; }
    }

    /// <summary>
    /// The thing's foley file (template tag 6, `FOLEY`, a `.nag` in `misc/Foley`), which is what it
    /// sounds like: its footsteps, its swings, its voice. Empty for none. `SetFoley` changes it.
    /// </summary>
    public string Foley
    {
        get => stores is { } s ? s.Names.Text(s.Sound.Get(Entity).Foley) : foley;
        set { if (stores is { } s) s.Sound.Get(Entity).Foley = s.Names.Of(value); else foley = value; }
    }

    /// <summary>
    /// What it sounds like when struck (template tag 110, `SOUNDTYPE`): flesh, stone, metal, leather,
    /// cloth, mail, magic, kevlar, wood or bone — picked as the <c>hit…</c> event on a blow. A thing
    /// whose template says nothing is <b>stone</b> (the constructor writes 1).
    /// </summary>
    public int SoundType
    {
        get => stores is { } s ? s.Sound.Get(Entity).SoundType : soundType;
        set { if (stores is { } s) s.Sound.Get(Entity).SoundType = value; else soundType = value; }
    }

    /// <summary>The NOD model it draws as (tag 4), or empty when it has an inline brush model or none.</summary>
    public string Model
    {
        get => stores is { } s ? s.Names.Text(s.Look.Get(Entity).Model) : model;
        set { if (stores is { } s) s.Look.Get(Entity).Model = s.Names.Of(value); else model = value; }
    }

    /// <summary>
    /// What this thing rides, or null. See <see cref="World.Attachments"/>. While it has an entity, its entity's
    /// <see cref="ThingRide.Parent"/>: a ride is between two things that both have entities (the world's check holds it), and
    /// one asked of a thing with none is let go with a line in the log.
    /// </summary>
    public WorldThing? AttachedTo
    {
        get => stores is { } s ? (s.Ride.Get(Entity).Parent is { IsNone: false } on ? s.ThingOf(on) : null) : attachedTo;
        set
        {
            if (stores is not { } s) { attachedTo = value; return; }
            if (value is not null && !ReferenceEquals(value.stores, s))
            {
                Riders.Unkept($"{Template} (GUID {Guid}) to ride {value.Template} (GUID {value.Guid})");
                return;
            }
            s.Ride.Get(Entity).Parent = value?.Entity ?? Vitomir.Platform.Core.EntityId.None;
        }
    }
    WorldThing? attachedTo;

    /// <summary>What rides this thing, most recently attached first (<see cref="Riders"/>).</summary>
    public Riders Attachments => riders ??= new Riders(this);
    Riders? riders;

    /// <summary>The stores its rides are in, or null: <see cref="Riders"/>'s way in.</summary>
    internal ThingStores? RideStores => stores;
    /// <summary>How wide it is (tag 13, `thing+0x100`), which is what keeps a walker clear of it. A script may change it (`SetCollideRadius`).</summary>
    public float Radius
    {
        get => stores is { } s ? s.Shape.Get(Entity).Radius : radius;
        set { if (stores is { } s) s.Shape.Get(Entity).Radius = value; else radius = value; }
    }
    /// <summary>How tall its body is (tag 14, `thing+0x108`) — what a <see cref="CollideShape.Cylinder"/> rises by. A script may change it (`SetCollideHeight`).</summary>
    public float Height
    {
        get => stores is { } s ? s.Shape.Get(Entity).Height : height;
        set { if (stores is { } s) s.Shape.Get(Entity).Height = value; else height = value; }
    }
    /// <summary>
    /// Vitomir's own: whether a script has changed <see cref="Radius"/> or <see cref="Height"/> (`SetCollideRadius`,
    /// `SetCollideHeight`), so a save keeps them — 1.1's thing record keeps the whole collision block they are in.
    /// </summary>
    public bool BodySizeSet
    {
        get => stores is { } s ? s.Shape.Get(Entity).BodySizeSet : bodySizeSet;
        set { if (stores is { } s) s.Shape.Get(Entity).BodySizeSet = value; else bodySizeSet = value; }
    }
    /// <summary>
    /// How near a character must come to touch it (tag 234, `PROXRADIUS`, the tag setter's case
    /// 0xea, a negative value taken as 0) — what a `THING_FLAG_PROXIMITYTRIGGER` asks with
    /// (<see cref="Proximity"/>), not its <see cref="Radius"/>.
    /// </summary>
    public float ProxRadius { get; init; }
    /// <summary>
    /// The body it presents to collision (tag 12). Scripts can change it: CodexThing.SetCollideType.
    /// </summary>
    public CollideShape Collide
    {
        get => stores is { } s ? s.Shape.Get(Entity).Collide : collide;
        set { if (stores is { } s) s.Shape.Get(Entity).Collide = value; else collide = value; }
    }
    /// <summary>
    /// Its model's bounding box, which is the body a <see cref="CollideShape.Box"/> thing has. The
    /// engine copies it out of the model when the thing is finalized, and only then — so a thing
    /// made a box later by a script keeps whatever box it was built with, which for anything else
    /// is none.
    /// </summary>
    public Vector3 BoxMin
    {
        get => stores is { } s ? s.Shape.Get(Entity).BoxMin : boxMin;
        set { if (stores is { } s) s.Shape.Get(Entity).BoxMin = value; else boxMin = value; }
    }
    /// <inheritdoc cref="BoxMin"/>
    public Vector3 BoxMax
    {
        get => stores is { } s ? s.Shape.Get(Entity).BoxMax : boxMax;
        set { if (stores is { } s) s.Shape.Get(Entity).BoxMax = value; else boxMax = value; }
    }
    /// <summary>
    /// The motion set its template names (tag 9): which animation it plays for what. A shape change
    /// swaps it (<see cref="Rpg.ShapeShift"/>).
    /// </summary>
    public string MotionSet
    {
        get => stores is { } s ? s.Names.Text(s.Look.Get(Entity).MotionSet) : motionSet;
        set { if (stores is { } s) s.Look.Get(Entity).MotionSet = s.Names.Of(value); else motionSet = value; }
    }

    /// <summary>
    /// `DROPITEM` (tag 115): an item a character or a container <b>holds</b>, not one it scatters.
    /// The generic setter stores it in one field on a character and another
    /// on a container, and both are read at the same kind of moment — the character's death
    /// and the container's opening — which make the item and <b>give it to</b>
    /// the holder. 13 of the 14 templates that carry one are characters: the bosses and
    /// their signature items, LeComte's monocle, Ahzra's dagger, Etrius's blood ring.
    ///
    /// <b>What happens to it</b>: at the death or the opening the
    /// engine makes the item and puts it <b>on the floor beside</b> the character or the container
    /// (the loot drop into the `SpawnThingNear` placer), and a thing with a DROPITEM rolls no treasure —
    /// the one wins over the other. That is `Rpg.Loot`. The destroy drops nothing: it is
    /// <see cref="DestroyTemplate"/>'s moment, not this field's.
    /// </summary>
    public string DropItem { get; init; } = "";

    /// <summary>
    /// `TREASURECLASS` (tag 92): which class of `misc/game.ntt` the thing rolls when it dies or is
    /// opened, 0 for none. The setter keeps it only for a
    /// <see cref="ThingType.Actor"/> and a <see cref="ThingType.Container"/>
    /// — a party member (<see cref="ThingType.Player"/>) never has one. <b>A scene's own
    /// tag overrides the template's</b>, and for containers that is the usual case: 618 placed
    /// chests and barrels carry a class of their own, the progression bands by level.
    /// </summary>
    public int TreasureClass { get; init; }

    /// <summary>
    /// `DESTROY_TEMPLATE` (tag 117 — the tag setter's `case 0x75`, for any thing): what it
    /// <b>turns into</b> when it is destroyed. The remove spawns it at the dying thing's
    /// position and, when the dier was a <see cref="ThingType.Container"/>, gives it a ten-second
    /// life and a fade. Only four templates carry one, and all four are containers: the two plain
    /// barrels break into `_container_barrel1_destroyed`, and the two volatile ones — a barrel and a
    /// hazmat drum — turn into <b>explosions</b>.
    /// </summary>
    public string DestroyTemplate { get; init; } = "";

    /// <summary>
    /// `CONTAINER_HEALTH` (tag 116), a container's own hit points. The container's setter
    /// stores it and, <b>when it is above zero, marks the container breakable</b> — bit 1 of
    /// <see cref="State"/> — which is what turns the click from *open* into *attack*. Thirteen
    /// shipped containers have 0 and open; three have 1 and break at a touch; one has 20.
    /// </summary>
    public float ContainerHealth
    {
        get => stores is { } s ? s.Words.Get(Entity).ContainerHealth : containerHealth;
        set { if (stores is { } s) s.Words.Get(Entity).ContainerHealth = value; else containerHealth = value; }
    }

    /// <summary>
    /// Who is carrying it, for an item, weapon or armor — which the engine's own
    /// assert calls `pItem->pOwner`. A spawn from a carried thing happens at the owner instead
    /// (<see cref="Location.Spawn"/>).
    ///
    /// Null means nobody's inventory holds it, which for a thing that is also
    /// <see cref="InWorld"/> means it is lying on the floor.
    /// </summary>
    public WorldThing? Owner { get; set; }

    /// <summary>
    /// A <b>prop's owner</b> — a field of a prop (type 2; the same word is an actor's second flags), the GUID
    /// of whoever it is: a teleporter's end is given its creator's, the thing-made message
    /// carries it to the players' machines, and a network game's rollover names it
    /// (the rollover's prop branch; <see cref="PropOwners"/>). 0 is nobody's.
    /// </summary>
    public int PropOwner
    {
        get => stores is { } s ? s.Origin.Get(Entity).PropOwner : propOwner;
        set { if (stores is { } s) s.Origin.Get(Entity).PropOwner = value; else propOwner = value; }
    }

    /// <summary>
    /// Who has it on their cursor — `pItem->pHolder`, the partner of
    /// <see cref="Owner"/>. The engine checks the owner first and falls back to this one wherever
    /// it asks "whose is this" (the drop order's gate, the network transfer), and
    /// The inventory's hold writes it as it puts an item in a hand.
    ///
    /// It is the same relationship <see cref="Actor.Held"/> states from the other end; both exist
    /// because the engine keeps both, and <see cref="Rpg.Ground"/> is what keeps them in step.
    /// </summary>
    public WorldThing? Holder { get; set; }

    /// <summary>
    /// What it *is*, for a <see cref="ThingType.Item"/>, <see cref="ThingType.Weapon"/> or
    /// <see cref="ThingType.Armor"/> — and <b>an item is a thing</b>, which is the whole point.
    ///
    /// In the original there is one object: `rpgItem` is a `simThing` of one of those three types,
    /// and whether it is in the world or in a pack is nothing but whether its world is set
    /// (<see cref="InWorld"/>). A save says the same thing from the other side: every carried item
    /// in `!main.nsg` is a <b>thing record</b> with its own GUID, with the item block appended.
    /// So picking something up is not a conversion, it is an unlink from
    /// the world and a link into an inventory; the object never changes.
    ///
    /// Null on anything that is not one of those three types, and null on an
    /// <see cref="Rpg.Item"/> made without a world behind it — which a test fixture may do and the
    /// game never does.
    /// </summary>
    public Rpg.Item? Item { get; set; }

    /// <summary>
    /// Whether it is <b>in the world</b>: the engine's `pWorld`, which is exactly what
    /// `simThing::RemoveFromWorld` clears and what every "is it really there" test in
    /// the engine reads. A carried item, an item on the cursor and a destroyed thing are all out of
    /// the world; only the first two still exist.
    /// </summary>
    public bool InWorld => Place is not null && !Removed;

    /// <summary>
    /// Who made it, for a thing that was spawned rather than placed — the GUID the engine writes
    /// onto a new <see cref="ThingType.Projectile"/> and onto a new
    /// <see cref="ThingType.Explosion"/>. It is how a fireball knows whose
    /// kill it was, and it is written for those two types and no others.
    /// </summary>
    public int SpawnedBy
    {
        get => stores is { } s ? s.Origin.Get(Entity).SpawnedBy : spawnedBy;
        set { if (stores is { } s) s.Origin.Get(Entity).SpawnedBy = value; else spawnedBy = value; }
    }

    /// <summary>
    /// Vitomir's own: the GUID of the effect whose script made this thing (<see cref="EffectMade"/>), for a thing no
    /// save keeps (<see cref="Flag.SaveNever"/>) — a discipline's pad, its trail — or 0. 1.1 keeps no such
    /// record: the effect's script holds the thing's GUID and nothing holds the effect's. A save writes it with
    /// the effect (<c>Save.LoadedEffects</c>), which is how a load (the repair <c>loadedeffects</c>) knows
    /// what to make again.
    /// </summary>
    public int MadeByEffect
    {
        get => stores is { } s ? s.Origin.Get(Entity).MadeByEffect : madeByEffect;
        set { if (stores is { } s) s.Origin.Get(Entity).MadeByEffect = value; else madeByEffect = value; }
    }

    /// <summary>
    /// `PROJ_*`, for a <see cref="ThingType.Projectile"/>. <b>The same word an actor
    /// keeps its `THING_AF_*` in</b> — the field is a union on the thing's type, which is why
    /// each reading has its own table and why three flags once
    /// looked dead. No shipped script ever calls `SetProjectileFlags`, so these come entirely from
    /// the template.
    /// </summary>
    public uint ProjectileFlags
    {
        get => stores is { } s ? s.Words.Get(Entity).ProjectileFlags : projectileFlags;
        set { if (stores is { } s) s.Words.Get(Entity).ProjectileFlags = value; else projectileFlags = value; }
    }

    /// <summary>
    /// A region's own flags (tag 91, <c>CodexRegion.SetRegionFlags</c>). Bit
    /// <see cref="Regions.NoTracking"/> stops it reporting anybody coming or going.
    /// </summary>
    public uint RegionFlags
    {
        get => stores is { } s ? s.Words.Get(Entity).RegionFlags : regionFlags;
        set { if (stores is { } s) s.Words.Get(Entity).RegionFlags = value; else regionFlags = value; }
    }

    /// <summary>
    /// Which of its sector's regions this thing is inside, a bit for each by its
    /// place in the sector's region list. See <see cref="Regions"/>.
    /// </summary>
    public uint InRegions
    {
        get => stores is { } s ? s.Placements.Get(Entity).InRegions : inRegions;
        set { if (stores is { } s) s.Placements.Get(Entity).InRegions = value; else inRegions = value; }
    }

    /// <summary>
    /// What a projectile is worth (tag 85) — and it is <b>not</b> a number of hit points but
    /// a <b>dice pool</b>: the damage path rolls `floor(value / 10)` dice of 1–10 and adds
    /// `rand01 x (value - 10 x that)` for the remainder. So `PROJECT_DAMAGE 40` is
    /// four d10, 4 to 40, averaging 22 — the tabletop pool, written as a tenfold integer.
    /// <b>10 when the template names none</b>: the projectile's constructor writes 10 before
    /// the tags are applied — which only `woodGib` among the shipped projectiles
    /// relies on (its `_gibs` parent names none either), so a flying wood chip is one d10 (the
    /// A comparison with 1.1; it was 0 until then).
    /// </summary>
    public int ProjectileDamage
    {
        get => stores is { } s ? s.Words.Get(Entity).ProjectileDamage : projectileDamage;
        set { if (stores is { } s) s.Words.Get(Entity).ProjectileDamage = value; else projectileDamage = value; }
    }

    /// <summary>Which kind of damage it does (tag 86). `PROJ_BULLET` rewrites it in flight.</summary>
    public uint ProjectileDamageType
    {
        get => stores is { } s ? s.Words.Get(Entity).ProjectileDamageType : projectileDamageType;
        set { if (stores is { } s) s.Words.Get(Entity).ProjectileDamageType = value; else projectileDamageType = value; }
    }

    /// <summary>
    /// How far it reaches (tag 136), <b>1,000 units on nearly every shipped template</b>, and
    /// 128 on the molotov. It is the length of the hitscan's ray, and for a projectile that really
    /// flies it is the distance after which it gives up — that second use is not built.
    /// </summary>
    public float ProjectileRange
    {
        get => stores is { } s ? s.Words.Get(Entity).ProjectileRange : projectileRange;
        set { if (stores is { } s) s.Words.Get(Entity).ProjectileRange = value; else projectileRange = value; }
    }

    /// <summary>
    /// The template it spawns when it detonates (tag 128), or empty. 114 of the 155
    /// shipped projectiles have none and simply vanish.
    /// </summary>
    public string ExplosionTemplate { get; init; } = "";

    /// <summary>
    /// Whether it has left the world. The engine unlinks a removed thing from its sector and frees
    /// it; here it is taken out of the location's list and flagged, so anything still holding a
    /// reference can tell.
    /// </summary>
    public bool Removed { get; set; }

    /// <summary>
    /// Whether the thing's once-only finalize has run (bit <c>0x10000000</c>):
    /// the spawn transform, the launch and the born-with effects. A thing that leaves the world and
    /// comes back — a dropped sword, a party member returning to a place — does not get them twice.
    /// Set through <see cref="Finish"/>.
    /// </summary>
    public bool Finalized
    {
        get => stores is { } s ? s.Origin.Get(Entity).Finalized : finalized;
        private set { if (stores is { } s) s.Origin.Get(Entity).Finalized = value; else finalized = value; }
    }

    /// <summary>
    /// The spawn transform: the finalize's first act is to copy the live
    /// matrix here (twelve words copied from the transform), so its
    /// translation row is <b>where the thing was when it came into the world</b>.
    ///
    /// That is the "home" the AI measures from — the pedestrian's <c>wanderRadius</c> (read
    /// directly) and the searcher's walk back to its post (the think copies it
    /// into the mind and looks up the walk node under it). Once this tree
    /// believed nothing ever wrote that row, because every write at that offset
    /// 0x80 belongs to another struct — the write is a block copy with no offset in it. But
    /// play in 1.1 says otherwise (guards go back to their posts) and the finalize was where it was.
    ///
    /// Before the finalize it answers the scene's placement, which is what it will be.
    /// </summary>
    public Vector3 SpawnPosition => spawnPosition ?? Scene.Position;
    /// <summary>The spawn transform's turn, in degrees — what a guard turns back to at its post.</summary>
    public Vector3 SpawnOrientation => spawnOrientation ?? Scene.Orientation;
    Vector3? spawnPosition, spawnOrientation;

    /// <summary>
    /// The finalize's once-only bookkeeping: record the spawn transform and mark it
    /// done. Returns false when it had already run.
    /// </summary>
    public bool Finish()
    {
        if (Finalized) return false;
        Finalized = true;
        spawnPosition = Position;
        spawnOrientation = Orientation;
        return true;
    }

    /// <summary>
    /// The finalize as a load does it: the spawn transform a save kept (1.1 writes it
    /// as the thing record's second matrix), rather than where the thing stands now — so a guard
    /// loaded mid-chase still walks back to its post.
    /// </summary>
    public void Rehome(Vector3 home, Vector3 homeOrientation)
    {
        Finalized = true;
        spawnPosition = home;
        spawnOrientation = homeOrientation;
    }

    /// <summary>
    /// What a save calls a thing that was <b>made</b> while the game ran — <c>P1_OLDT~12</c> — set
    /// when it is made (<see cref="Save.ThingIds"/>). Null for a thing the scene placed, whose name
    /// comes from its placement instead.
    /// </summary>
    public string? SaveId { get; set; }
    /// <summary>What it is playing, when it has a skeleton and a motion set that can drive it.</summary>
    public ThingAnimation? Animation { get; set; }

    /// <summary>
    /// An action the engine plays at a moment Vitomir has no animation to play it on yet — a mode
    /// and a rate for the action channel, played by whoever makes the animation and then cleared.
    /// The one user is a START HIDDEN character lying down (<see cref="Ai.Minds.Hide"/>): the engine
    /// builds a character's mind after its model, and Vitomir builds minds first.
    /// </summary>
    public (int Mode, float Rate)? Waiting { get; set; }
    /// <summary>
    /// Its character state, when it is one — a THING_TYPE_ACTOR or _PLAYER. This is what every
    /// CodexActor native reads and writes, and what <c>Codex.IsActorGuid</c> answers about.
    /// </summary>
    public Actor? Actor { get; set; }

    /// <summary>
    /// What is currently happening to it — the engine's own list. Everything carries
    /// one, because an item can be enchanted as readily as a character can be cursed. <b>Kept in the game's platform world</b>
    /// while the thing has an entity (since 2.0): each effect an entity of the world's, linked to the next
    /// (<see cref="ThingEffect"/>), the effect a view on it.
    /// </summary>
    public Rpg.Effects Effects => effects ??= new Rpg.Effects(this);
    Rpg.Effects? effects;

    /// <summary>
    /// How far the frame has faded this thing for being in the way of the camera (Vitomir's own, presentation only;
    /// <see cref="World.SeeThrough"/>): 0 solid, 1 as clear as it goes. Written once a frame by the decision, read by the
    /// picture and by the pointer, which passes over a thing drawn faded. Always 0 with see-through off.
    /// </summary>
    public float SeeThroughLevel { get; internal set; }

    /// <summary>
    /// The model's alpha: 1 opaque. The MODELALPHA effect writes it
    /// (Cloak of Shadows, Mist Form …), and `SetAlpha` ramps it; a revive puts it back to 1.
    /// Setting it outright is the alpha set with no ramp, which also stops a ramp in progress.
    /// </summary>
    public float ModelAlpha
    {
        get => Fx?.Alpha ?? 1f;
        set { if (value != 1f || Fx is not null) Model3D.SetAlpha(value, 0f); }
    }

    /// <summary>
    /// The model's scale multiplier, from MODELSCALE and `SetScale` — one number when it
    /// is uniform. Setting it is the recompute's call: the scale set with a ramp of 0, which lands on the
    /// next model update.
    /// </summary>
    public float ModelScale
    {
        get => Fx?.Scale.X ?? 1f;
        set { if (value != 1f || Fx is not null) Model3D.SetScale(value, 0f); }
    }

    /// <summary>
    /// The render model's own animated state — alpha, scale, shell and the animation freeze
    /// (`ModelFx`) — made the first time anything asks for it, so the thousands of things that never
    /// fade carry nothing. While the thing has an entity its numbers are the entity's <see cref="ThingFx"/>.
    /// </summary>
    public ModelFx? Fx { get; private set; }

    /// <summary><see cref="Fx"/>, made on demand (and given to the thing's entity when it has one).</summary>
    public ModelFx Model3D
    {
        get
        {
            if (Fx is { } fx) return fx;
            Fx = fx = new ModelFx();
            if (stores is { } s) fx.Bind(s, Entity);
            return fx;
        }
    }

    /// <summary>
    /// Another model's state in place of this one's — a shape change shelving the old model object
    /// and giving it back (<see cref="Rpg.ShapeShift"/>); null is a fresh model's. The one shelved keeps its numbers
    /// itself; the one given back becomes the entity's.
    /// </summary>
    internal void ResetFx(ModelFx? fx = null)
    {
        if (ReferenceEquals(Fx, fx)) return;
        Fx?.Unbind();
        Fx = fx;
        if (stores is not { } s) return;
        if (fx is not null) fx.Bind(s, Entity);
        else s.Fx.Remove(Entity);
    }

    /// <summary>
    /// Which of its model's named shapes are hidden, on its own instance and each sub-model slot
    /// (<see cref="NamedShapes"/>). Null until its geometry goes in.
    /// </summary>
    public NamedShapes.State? Shapes { get; set; }

    /// <summary>
    /// The mind driving this thing, or null for anything that does not
    /// think. Set when <see cref="Ai.Minds"/> builds one.
    /// </summary>
    public Ai.Mind? Mind { get; set; }

    /// <summary>
    /// The walker a <b>script</b> gave this thing, for a character with no AI mind of its own.
    ///
    /// In the engine a walker is part of the thing, not of the AI: `SendActorToPos` does
    /// the guid lookup, checks the type and the health, finds the ground, and then calls the walk
    /// straight on the thing (the walk called on the thing itself) with <b>no mind anywhere in the path</b>.
    /// Vitomir's grew the other way round — the walker hung off the mind — so a character the scene
    /// places without an AI file could not be walked at all. The convent's archbishop is one:
    /// `CNVT_3_3` sends him to his second keyframe and he stood where he was.
    ///
    /// <see cref="Location.WalkerFor"/> makes one on demand and the simulation advances it; a thing
    /// with a mind uses the mind's, and the steered character uses the world's.
    /// </summary>
    public Player? Walker { get; set; }

    /// <summary>
    /// Made at run time, and so standing on no surface yet (no cached surface). Entering the
    /// world copies the matrix, links the sector and finalizes; nothing in it looks for
    /// the ground. The surface is found by the first step or by a move order, which
    /// looks before it walks. A script's walk does not — `SendActorToPos`
    /// calls the walker straight, and the walker with no surface walks <b>straight at the point</b>
    /// (the walk skips the search). That is the barrel rat's first dash in 1.1: one
    /// heading from the barrel to where its script sent it, across a gap in the floor. Read when the
    /// thing's walker is made (<see cref="Player.Settle"/>).
    /// </summary>
    public bool Unsurfaced
    {
        get => stores is { } s ? s.Physics.Get(Entity).Unsurfaced : unsurfaced;
        set { if (stores is { } s) s.Physics.Get(Entity).Unsurfaced = value; else unsurfaced = value; }
    }

    /// <summary>
    /// Whichever walker moves this thing now, without making one: its mind's, the steered
    /// character's, or one a script made (<see cref="Walker"/>). What the engine's calls to the
    /// locomotion chooser reach, since there the walker is part of the thing.
    /// </summary>
    public Player? Locomotion =>
        Mind?.Walker ?? Walker ?? (Place?.Player is { } steered && ReferenceEquals(steered.Thing, this) ? steered : null);

    /// <summary>
    /// When the engine throws this thing away, on the millisecond clock; 0 means
    /// never. The thing tick destroys anything whose time has come, which is how a
    /// corpse, a gib, a particle and a spent effect all leave.
    /// </summary>
    public int ExpireAt
    {
        get => stores is { } s ? s.Origin.Get(Entity).ExpireAt : expireAt;
        set { if (stores is { } s) s.Origin.Get(Entity).ExpireAt = value; else expireAt = value; }
    }
    /// <summary>True when scripts may treat it as a character.</summary>
    public bool IsActor => Actor is not null;

    /// <summary>
    /// The transform the scene placed it at, which is the one its geometry was built with. A thing
    /// that has moved is drawn by the difference between this and <see cref="World"/>.
    /// </summary>
    public Matrix4x4 Base => Transform(Scene.Position, Scene.Orientation);
    /// <summary>Where it is now.</summary>
    public Matrix4x4 World => Transform(Position, Orientation);
    /// <summary>
    /// Just the way it is turned — the engine's own thing matrix, which carries no scale: a thing's
    /// MODELSCALE is set on its render model instead, so a shrunken crate
    /// still collides at full size. This is the frame a <see cref="CollideShape.Box"/> is measured
    /// in.
    /// </summary>
    public Matrix4x4 Rotation
    {
        get
        {
            var o = Orientation * (MathF.PI / 180f);
            return Matrix4x4.CreateRotationY(o.Y) * Matrix4x4.CreateRotationX(o.X) * Matrix4x4.CreateRotationZ(o.Z);
        }
    }
    /// <summary>
    /// The Euler degrees that produce a rotation — the inverse of <see cref="Rotation"/>, and so in
    /// the same Y, then X, then Z order.
    ///
    /// <b>Vitomir's own, and only because Vitomir's shape differs.</b> The engine keeps a 3 × 4 matrix on every thing
    /// and copies it about wholesale; Vitomir keeps a position and three angles, so anything that
    /// arrives as a matrix — a posed bone, say, which is what the gib spray launches from — has to
    /// be turned back into angles. The matrix that comes back out is the one that went in; what is
    /// lost is only which of several Euler triples was meant, and at the poles (a pitch of ±90°,
    /// where the yaw and the roll become the same turn) the roll is given to the yaw.
    ///
    /// Any scale is divided out first: a thing's MODELSCALE rides along in <see cref="World"/> and
    /// would otherwise be read as rotation.
    /// </summary>
    public static Vector3 OrientationOf(Matrix4x4 m)
    {
        var xa = Vector3.Normalize(new Vector3(m.M11, m.M12, m.M13));
        var ya = Vector3.Normalize(new Vector3(m.M21, m.M22, m.M23));
        var za = Vector3.Normalize(new Vector3(m.M31, m.M32, m.M33));
        if (!float.IsFinite(xa.X) || !float.IsFinite(ya.X) || !float.IsFinite(za.X)) return Vector3.Zero;

        const float r2d = 180f / MathF.PI;
        float sinPitch = Math.Clamp(ya.Z, -1f, 1f);
        float pitch = MathF.Asin(sinPitch);
        // cos(pitch) is what both of the other two angles are read through, so when it vanishes they
        // stop being distinguishable and the roll is folded into the yaw.
        if (MathF.Abs(sinPitch) > 0.999999f)
            return new Vector3(pitch, MathF.Atan2(za.X, xa.X), 0f) * r2d;
        return new Vector3(pitch, MathF.Atan2(-xa.Z, za.Z), MathF.Atan2(-ya.X, ya.Y)) * r2d;
    }

    /// <summary>
    /// True while it is somewhere other than where the scene put it. Worked out from where it is
    /// rather than remembered, because a thing moves for more reasons than its keyframes: the
    /// player walks, and a script may set a position outright.
    /// </summary>
    public bool Moved => Position != Scene.Position || Orientation != Scene.Orientation;

    /// <summary>
    /// What it is doing, if it is moving. While it has an entity, its <see cref="ThingTrack"/>'s move: each read makes the
    /// record afresh, so a change to one read is kept only by setting it back (<see cref="Advance"/> does).
    /// </summary>
    public ThingMotion? Motion
    {
        get => stores is { } s ? MotionOf(s.Track.Get(Entity)) : motion;
        private set
        {
            if (stores is not { } s) { motion = value; return; }
            ref var k = ref s.Track.Get(Entity);
            k = TrackOf(k.Frame, k.TrackerSet ? k.TrackerAngles : null, value);
        }
    }

    /// <summary>Whether a move is in flight (<see cref="Motion"/> not null), asked without making the record.</summary>
    public bool Moving => stores is { } s ? s.Track.Get(Entity).Moving : motion is not null;

    static ThingTrack TrackOf(float frame, Vector3? tracker, ThingMotion? m) => new()
    {
        Frame = frame, TrackerAngles = tracker ?? default, TrackerSet = tracker is not null,
        Moving = m is not null, MoveFrame = m?.Frame ?? 0,
        FromPosition = m?.FromPosition ?? default, ToPosition = m?.ToPosition ?? default,
        FromOrientation = m?.FromOrientation ?? default, ToOrientation = m?.ToOrientation ?? default,
        Pivot = m?.Pivot ?? default, Pivoted = m?.Pivot is not null,
        Duration = m?.Duration ?? 0f, Elapsed = m?.Elapsed ?? 0f, Rate = m?.Rate ?? 0f, Rated = m?.Rate is not null,
    };

    static ThingMotion? MotionOf(in ThingTrack k) => !k.Moving ? null
        : new ThingMotion(k.MoveFrame, k.FromPosition, k.ToPosition, k.FromOrientation, k.ToOrientation,
                          k.Pivoted ? k.Pivot : null, k.Duration) { Elapsed = k.Elapsed, Rate = k.Rated ? k.Rate : null };

    Matrix4x4 Transform(Vector3 position, Vector3 orientationDegrees)
    {
        var o = orientationDegrees * (MathF.PI / 180f);
        return Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationY(o.Y) * Matrix4x4.CreateRotationX(o.X)
               * Matrix4x4.CreateRotationZ(o.Z) * Matrix4x4.CreateTranslation(position);
    }

    /// <summary>
    /// CodexThing.MoveToFrame: travel to a keyframe's pose at <paramref name="speed"/> units a
    /// second. Returns false when there is no such keyframe, as the original's does — and also
    /// when the thing is not <see cref="MoveTrack"/>, which is the gate the worker opens with
    /// move kind 2 or it fails) and which the native reports, because it
    /// answers <c>setne al</c> on the worker's result.
    /// </summary>
    public bool MoveToFrame(int frame, float speed)
    {
        if (MoveType != MoveTrack) return false;
        if (frame < 0 || frame >= Keyframes.Length) return false;
        var key = Keyframes[frame];
        float distance = Vector3.Distance(Position, key.Position);
        // **Already there: nothing happens, and the answer is yes** (a zero length
        // returns 1 before anything is set). No move, no noise — and no `arrived` either, which a
        // script waiting on one does not get.
        if (distance == 0f) return true;
        // **A speed of 0 or less**: the engine keeps the rate, the speed over the distance,
        // and each frame adds the frame's share of it to how far along the thing is,
        // arriving at 1. So at 0 it never arrives — it stands, `moving` for ever
        // — and below 0 it runs backwards, away from the keyframe, for ever. Only a script's mover
        // given no speed can ask it (Vitomir arrived at once).
        bool wasMoving = Motion is not null;
        // The turn is measured from the tracker's own angles (the keyframe's orientation
        // less the tracker's), not from how the thing is placed or turned (<see cref="TrackerAngles"/>).
        Motion = speed > 0
            ? new ThingMotion(frame, Position, key.Position, TrackerAngles, key.Orientation, null, distance / speed)
            : new ThingMotion(frame, Position, key.Position, TrackerAngles, key.Orientation, null, 0f) { Rate = speed / distance };
        // The noises: a thing that was standing still starts its `moving` loop, if it
        // has none going already, and every move — even one that interrupts another — says
        // `startmove`.
        if (!wasMoving && MovingSound == 0) MovingSound = Audio.Noise.Foley(this, Audio.FoleyEvent.Moving);
        Audio.Noise.Foley(this, Audio.FoleyEvent.StartMove);
        return true;
    }

    /// <summary>
    /// The channel a track move's <c>moving</c> loop is on, stopped when the move
    /// arrives. A move that is stopped short (<see cref="StopMoving"/>) leaves it running, as the
    /// engine does: nothing but an arrival stops it.
    /// </summary>
    public int MovingSound
    {
        get => stores is { } s ? s.Sound.Get(Entity).MovingSound : movingSound;
        set { if (stores is { } s) s.Sound.Get(Entity).MovingSound = value; else movingSound = value; }
    }

    /// <summary>Whether it was walking last frame — the engine's "moving" bit, as the footfall noises see it.</summary>
    public bool Walking
    {
        get => stores is { } s ? s.Sound.Get(Entity).Walking : walking;
        set { if (stores is { } s) s.Sound.Get(Entity).Walking = value; else walking = value; }
    }

    /// <summary>
    /// CodexThing.RotatePivot: swing about a keyframe. The keyframe's position is the hinge and its
    /// orientation is how far to turn — a <em>delta</em>, which is why RotateAlways can call this
    /// over and over and keep turning, and why PivotDoor closes itself by passing a negative
    /// duration to turn the same amount back.
    /// </summary>
    public bool RotatePivot(int frame, float duration)
    {
        if (frame < 0 || frame >= Keyframes.Length) return false;
        // **Two ways to answer true having done nothing**, both the original's and both easy to
        // mistake for a bug. A duration of exactly zero returns before the worker is even called,
        // so a script that asks for an instant swing gets no swing and no `arrived`;
        // and the native answers `mov al, 1` unconditionally after the call, so a thing
        // that is not <see cref="MoveTrack"/> is refused by the worker while the script
        // is told it worked. MoveToFrame, sitting right beside it, reports that same refusal.
        if (duration == 0f || MoveType != MoveTrack) return true;
        var key = Keyframes[frame];
        var turn = duration < 0 ? -key.Orientation : key.Orientation;
        var pivot = key.Position;
        var to = Rotate(Position - pivot, turn) + pivot;
        Motion = new ThingMotion(frame, Position, to, Orientation, Orientation + turn, pivot, MathF.Abs(duration));
        // A swing says `startmove` and has no loop.
        Audio.Noise.Foley(this, Audio.FoleyEvent.StartMove);
        return true;
    }

    /// <summary>
    /// Moves it on by one frame of game time. Returns the keyframe it has just reached, or −1.
    /// <paramref name="moved"/> is told once the new pose is set, every frame (where the engine
    /// re-finds the sector, <see cref="TrackMoves"/>), and <paramref name="arrived"/> on the frame the
    /// keyframe is reached — the owning scripts' <c>arrived</c>.
    ///
    /// <b>The scripts hear the arrival before the noise stops</b> (for a straight
    /// move and for a swing): the frame is recorded, the moving bits cleared, `arrived` called,
    /// and only then — and only <b>if nothing has set it moving again</b> — does the
    /// `moving` loop stop and the thing say `stopmove`. So a mover whose `arrived` sends it straight
    /// on to its next keyframe (the conveyers, the particle movers, the sewer's electric plate) keeps
    /// one loop going the whole way and says only the next leg's `startmove`. Earlier, Vitomir
    /// stopped the loop and said `stopmove` first, and started a new loop for the next leg.
    /// </summary>
    public int Advance(float seconds, Action? moved = null, Action<int>? arrived = null)
    {
        if (Motion is not { } m) return -1;
        m.Elapsed += seconds;
        Motion = m;                                                         // the record is the track's: its time kept
        float t = m.Rate is { } rate ? MathF.Min(m.Elapsed * rate, 1f)             // No floor
                : m.Duration > 0 ? Math.Clamp(m.Elapsed / m.Duration, 0f, 1f) : 1f;
        Orientation = Vector3.Lerp(m.FromOrientation, m.ToOrientation, t);
        Position = m.Pivot is { } pivot
            ? Rotate(m.FromPosition - pivot, (m.ToOrientation - m.FromOrientation) * t) + pivot
            : Vector3.Lerp(m.FromPosition, m.ToPosition, t);
        // The tracker's angles follow: a move's are the angles it has turned to; a swing's
        // are the turn so far alone, not added to anything — 1.1's own, kept.
        TrackerAngles = m.Pivot is null ? Orientation : (m.ToOrientation - m.FromOrientation) * t;
        if (t < 1f) { moved?.Invoke(); return -1; }
        Position = m.Pivot is null ? m.ToPosition : Position;
        Orientation = m.ToOrientation;
        TrackerAngles = m.Pivot is null ? m.ToOrientation : m.ToOrientation - m.FromOrientation;
        Motion = null;
        moved?.Invoke();
        arrived?.Invoke(m.Frame);
        // Arrived: unless `arrived` set it moving again, the loop stops and the
        // thing says `stopmove`.
        if (Motion is not null) return m.Frame;
        if (MovingSound != 0) { Place?.Audio?.Mixer.Stop(MovingSound); MovingSound = 0; }
        Audio.Noise.Foley(this, Audio.FoleyEvent.StopMove);
        return m.Frame;
    }

    /// <summary>
    /// The tracker's angles, which a track move turns from and
    /// which the tracker's step builds the thing's frame from while it moves. Every
    /// constructor seeds them from <b>keyframe 0's orientation</b> when the thing is
    /// <see cref="MoveTrack"/> and has keyframes — the scene's load, the registration,
    /// the spawns and the money bag
    /// — and nothing else writes them but the tracker itself: not the placed
    /// orientation, not a script's `SetOrientation` — and a load puts back what a save kept (1.1 writes
    /// them with the rest of the tracker's 0x90 bytes, and reads them back;
    /// `Save.TrackSave`). So a tracker placed or turned away from keyframe
    /// 0's orientation snaps to it as its first move begins (558 of the 559 shipped things with
    /// keyframes are placed at keyframe 0's; a stone in `STE1_21_1` is 35 degrees off). Until then
    /// Vitomir turned from the placed orientation (gap 6 of a comparison with 1.1). Seeded lazily here
    /// (Vitomir's own): unset, it is keyframe 0's, which is what every 1.1 constructor writes; Vitomir's saves
    /// keep them when set, as 1.1's do.
    /// </summary>
    public Vector3 TrackerAngles
    {
        get => TrackerAnglesSet ?? (MoveType == MoveTrack && Keyframes.Length > 0 ? Keyframes[0].Orientation : Vector3.Zero);
        set
        {
            if (stores is not { } s) { trackerAngles = value; return; }
            ref var k = ref s.Track.Get(Entity);
            (k.TrackerAngles, k.TrackerSet) = (value, true);
        }
    }

    Vector3? trackerAngles;

    /// <summary>The tracker's angles when something has set them — null while they are still keyframe 0's (a save's question).</summary>
    public Vector3? TrackerAnglesSet =>
        stores is { } s ? (s.Track.Get(Entity) is { TrackerSet: true } k ? k.TrackerAngles : null) : trackerAngles;

    /// <summary>
    /// A move a save kept, put back under way (1.1 reads the tracker's 0x90 bytes back, and
    /// the move goes on from where it was). No noise: the `moving` loop is not restarted, as nothing
    /// in the record keeps a channel.
    /// </summary>
    public void ResumeMotion(ThingMotion motion) => Motion = motion;

    /// <summary>
    /// CodexThing.Stop for a <see cref="MoveTrack"/> thing: it stops where it is, and `arrived`
    /// never comes. The engine does not cancel the motion so much as switch it off — the native
    /// clears bit 0 of the physics word, the bit the track move sets when it starts — and
    /// the half-open door stays half open with its destination frame still recorded. Dropping
    /// <see cref="Motion"/> is the same thing seen from outside: no more movement, no keyframe
    /// reached, and <see cref="Advance"/> answers −1 from here on.
    /// </summary>
    public void StopMoving() => Motion = null;

    /// <summary>Rotates a vector by euler degrees, in the order the scene's own transform uses.</summary>
    static Vector3 Rotate(Vector3 v, Vector3 degrees)
    {
        var o = degrees * (MathF.PI / 180f);
        return Vector3.Transform(v, Matrix4x4.CreateRotationY(o.Y) * Matrix4x4.CreateRotationX(o.X)
                                    * Matrix4x4.CreateRotationZ(o.Z));
    }

    /// <summary>Which keyframe it is at, fractional while it moves.</summary>
    public float Frame
    {
        get => stores is { } s ? s.Track.Get(Entity).Frame : frame;
        set { if (stores is { } s) s.Track.Get(Entity).Frame = value; else frame = value; }
    }

    /// <summary>
    /// A per-type state word, whose meaning depends on what the thing is. For a
    /// <b>container</b> bit 0 is *already opened* (`Rpg.Container.Opened`); for a <b>character</b> the
    /// same word is `ACTOR_FLAGS` and lives on <see cref="Actor.Flags"/> instead. Only the
    /// container reading is used here. It is the first of the type-specific words each save record
    /// writes at this offset: a region's own, its only one (its own writer and reader); the
    /// first of a prop's two; the first of a container's three
    /// (their own writer and reader) — the rest of those words are not split out beyond
    /// <see cref="ContainerHealth"/>.
    /// </summary>
    public uint State
    {
        get => stores is { } s ? s.Words.Get(Entity).State : state;
        set { if (stores is { } s) s.Words.Get(Entity).State = value; else state = value; }
    }

    /// <summary>
    /// The scripts that have taken control of it (`Codex.CaptureThing`), each with the id it
    /// passed — which it gets back as the third argument of every callback this thing fires.
    ///
    /// <b>A list, because the engine's is one</b>: more
    /// than one script may capture the same thing, and each of them hears its events separately.
    /// This is how the game's doors are built — `DoorSwitchPivot` sits on the *door* and captures
    /// the *switch*, so clicking a lever with no script of its own reaches the door's script —
    /// and it is not a corner: <b>177 of the 465 shipped classes call `CaptureThing`</b>, more than
    /// implement `clicked` themselves. Every capture record is also on its *capturing script's* own
    /// list, so the engine can walk either side; when a thing goes it drops every capture here,
    /// and when a script goes it drops every capture it holds, wherever it holds it
    /// — both by unlinking each record from both lists at once. Vitomir keeps
    /// only this side as a plain list: a destroyed thing's list simply goes with it, and a destroyed
    /// script's holds are dropped by scanning every thing's list instead of walking a list of its own. <b>Kept in the game's
    /// platform world</b> while the thing has an entity (since 2.0): each hold an entity of the world's, linked to the next
    /// (<see cref="Holds"/>, <see cref="ThingHold"/>).
    /// </summary>
    public Holds Captures => holds ??= new Holds(this);
    Holds? holds;

    /// <summary>The stores its lists are in, or null: <see cref="Holds"/>' way in.</summary>
    internal ThingStores? ListStores => stores;

    /// <summary>
    /// A script's `CaptureThing` on this thing: a script that already holds it only has
    /// its capture id changed — there is never a second hold — and a new hold goes on the <b>front</b>
    /// of the list, so of several scripts holding the same thing the newest hears its
    /// `clicked`, `killed`, `entered` and `arrived` first.
    /// </summary>
    public void TakeHold(int script, int id) => Captures.Take(script, id);

    /// <summary>One script's hold on a thing. See <see cref="Captures"/>.</summary>
    /// <param name="Script">The capturing script's own GUID.</param>
    /// <param name="Id">What that script called this capture, and gets back in the callback.</param>
    public readonly record struct Capture(int Script, int Id);

    public bool Has(uint flag) => (Flags & flag) != 0;

    /// <summary>THING_FLAG_* values the engine and the scripts share (Codex.java).</summary>
    public static class Flag
    {
        public const uint SaveNever = 0x1, SaveSuspend = 0x2, SaveSetModified = 0x4, SaveAlways = 0x8,
                          NoReflection = 0x10, Emitter = 0x20, NoHighlight = 0x40, DynaLight = 0x80,
                          NoNetSync = 0x100, DisableCollide = 0x200, ProximityTrigger = 0x400,
                          StaticShadows = 0x800, NoRegionTrigger = 0x1000, VisBlock = 0x2000,
                          CameraBlock = 0x4000, NoScatter = 0x8000, Secret = 0x10000, TopSecret = 0x20000,
                          Silent = 0x40000, BlockSelect = 0x80000, Teleport = 0x100000, NoStDelete = 0x200000,
                          Animating = 0x800000, Remove = 0x1000000, Targetted = 0x2000000,
                          SoundLink = 0x4000000, NoBlock = 0x8000000, Finalized = 0x10000000,
                          Modified = 0x20000000, FramesModified = 0x40000000, EverModified = 0x80000000;
    }
}

/// <summary>A thing on its way somewhere: where it started, where it is going, and how long it takes.</summary>
/// <param name="Pivot">The hinge to swing about, or null for a straight move.</param>
public sealed record ThingMotion(int Frame, Vector3 FromPosition, Vector3 ToPosition,
                                 Vector3 FromOrientation, Vector3 ToOrientation, Vector3? Pivot, float Duration)
{
    public float Elapsed { get; set; }
    /// <summary>
    /// A straight move's share of the way a second when it was asked at a speed of 0 or less — the
    /// speed over the distance, 0 or negative — in place of <see cref="Duration"/>; null
    /// otherwise. The move then never arrives (<see cref="WorldThing.MoveToFrame"/>).
    /// </summary>
    public float? Rate { get; init; }
}
