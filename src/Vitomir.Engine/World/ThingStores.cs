// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// A Classic thing's flags (Vitomir's own): the `THING_FLAG_*` word, from the template's tag 7 and then whatever scripts set, as a
/// component of its entity in the game's platform world. <see cref="WorldThing.Flags"/> reads and writes it while the thing
/// has an entity (see <see cref="ThingPlacement"/> for how the state moves).
/// </summary>
public struct ThingFlagWord
{
    /// <summary>`THING_FLAG_*`.</summary>
    public uint Flags;
}

/// <summary>
/// How a Classic thing moves (Vitomir's own): its move kind and its physics state, as a component of its entity in the game's
/// platform world. <see cref="WorldThing.MoveType"/>, <see cref="WorldThing.PhysicsFlags"/>, <see cref="WorldThing.Velocity"/>,
/// <see cref="WorldThing.RotVelocity"/>, <see cref="WorldThing.Gravity"/>, <see cref="WorldThing.Restitution"/>,
/// <see cref="WorldThing.AppliedDeltaV"/>, <see cref="WorldThing.LastImpactSpeed"/> and <see cref="WorldThing.Audible"/>
/// read and write it while the thing has an entity; each field is described on its property.
/// </summary>
public struct ThingPhysics
{
    /// <summary>`MOVETYPE`: none, walker, track or physics.</summary>
    public uint MoveType;

    /// <summary>`THING_PHYS_*`, for a physics thing.</summary>
    public uint PhysicsFlags;

    /// <summary>Its velocity, and its spin about its own axes.</summary>
    public Vector3 Velocity, RotVelocity;

    /// <summary>How hard it is pulled down (200 by default) and how bouncy it is (1 by default).</summary>
    public float Gravity, Restitution;

    /// <summary>The change in velocity gravity made this frame.</summary>
    public Vector3 AppliedDeltaV;

    /// <summary>The speed along the normal at its last contact, and whether that contact was loud enough to hear.</summary>
    public float LastImpactSpeed;

    /// <inheritdoc cref="LastImpactSpeed"/>
    public bool Audible;

    /// <summary>Whether it was made at run time and stands on no surface yet (<see cref="WorldThing.Unsurfaced"/>).</summary>
    public bool Unsurfaced;
}

/// <summary>
/// A Classic thing's body: its size and shape (Vitomir's own), as a component of its entity in the game's platform world:
/// <see cref="WorldThing.Radius"/>, <see cref="WorldThing.Height"/>, <see cref="WorldThing.BodySizeSet"/>,
/// <see cref="WorldThing.Collide"/>, <see cref="WorldThing.BoxMin"/> and <see cref="WorldThing.BoxMax"/> read and write it while
/// the thing has an entity; each field is described on its property.
/// </summary>
public struct ThingShape
{
    /// <summary>How wide and how tall its body is.</summary>
    public float Radius, Height;

    /// <summary>Whether a script has changed the radius or the height (so a save keeps them).</summary>
    public bool BodySizeSet;

    /// <summary>The body it presents to collision.</summary>
    public CollideShape Collide;

    /// <summary>Its model's bounding box, the body of a box.</summary>
    public Vector3 BoxMin, BoxMax;
}

/// <summary>
/// A Classic thing's model and how it is drawn (Vitomir's own), as a component of its entity in the game's platform world:
/// <see cref="WorldThing.Model"/>, <see cref="WorldThing.MotionSet"/>, <see cref="WorldThing.ModelFlags"/> and
/// <see cref="WorldThing.RenderFlags"/> read and write it while the thing has an entity; each field is described on its
/// property. The model's file and the motion set are words, held as their numbers in the world's <see cref="NameTable"/>
/// (<see cref="ThingStores.Names"/>), so the component stays plain data.
/// </summary>
public struct ThingLook
{
    /// <summary>The model it draws as (tag 4) and the motion set it plays (tag 9), as the world's words.</summary>
    public NameId Model, MotionSet;

    /// <summary>The model's own flags (`MODELFLAGS`) and the render flags scripts set and clear (`THINGRENDERFLAGS`).</summary>
    public uint ModelFlags, RenderFlags;

    /// <summary>The string id its description comes from (tag 82, <see cref="WorldThing.DescriptionId"/>), as a word of the world's.</summary>
    public NameId Description;
}

/// <summary>
/// Where a Classic thing came from and when it goes (Vitomir's own), as a component of its entity in the game's platform world:
/// <see cref="WorldThing.SpawnedBy"/>, <see cref="WorldThing.MadeByEffect"/>, <see cref="WorldThing.PropOwner"/> and
/// <see cref="WorldThing.ExpireAt"/> read and write it while the thing has an entity. GUIDs and the millisecond clock, as
/// the properties describe.
/// </summary>
public struct ThingOrigin
{
    /// <summary>Who made it (a projectile's or explosion's maker), the GUID of the effect whose script made it, and a prop's owner.</summary>
    public int SpawnedBy, MadeByEffect, PropOwner;

    /// <summary>When it is thrown away, on the millisecond clock; 0 never.</summary>
    public int ExpireAt;

    /// <summary>Whether its once-only finalize has run (<see cref="WorldThing.Finalized"/>).</summary>
    public bool Finalized;
}

/// <summary>
/// The words of a Classic thing's kind (Vitomir's own), as a component of its entity: the per-type state word
/// (<see cref="WorldThing.State"/>), a container's health, a region's own flags and a projectile's numbers, each read and
/// written through its property while the thing has an entity. Most things use one or two of them; they keep 1.1's
/// defaults (a projectile 10 and 100) whatever the type.
/// </summary>
public struct ThingKindWords
{
    /// <summary>The per-type state word and a region's own flags.</summary>
    public uint State, RegionFlags;

    /// <summary>A container's own hit points.</summary>
    public float ContainerHealth;

    /// <summary>A projectile's `PROJ_*` flags and its kind of damage.</summary>
    public uint ProjectileFlags, ProjectileDamageType;

    /// <summary>A projectile's damage (a tenfold dice pool).</summary>
    public int ProjectileDamage;

    /// <summary>How far a projectile reaches.</summary>
    public float ProjectileRange;
}

/// <summary>
/// What a Classic thing sounds like and what it is playing (Vitomir's own), as a component of its entity: its foley file (a word,
/// held as its number in the world's <see cref="NameTable"/>), what it sounds like struck, its line's channel and end, a
/// track move's loop, and whether it walked last frame, each read and written through its property while it has an entity.
/// </summary>
public struct ThingSound
{
    /// <summary>Its foley file (`misc/Foley`), as the world's word.</summary>
    public NameId Foley;

    /// <summary>What it sounds like when struck (`SOUNDTYPE`).</summary>
    public int SoundType;

    /// <summary>When its current line ends (game clock) and the channel it is on; a track move's loop's channel.</summary>
    public int MouthBusyUntil, MouthChannel, MovingSound;

    /// <summary>Whether it was walking last frame.</summary>
    public bool Walking;
}

/// <summary>
/// What a Classic thing rides and what rides it (Vitomir's own), as a component of its entity: the first state of a thing that
/// points at other things, so each pointer is an entity of the same world. 1.1's parent keeps a list of 64-byte records, one
/// per rider, most recent first; here the list is a chain through the riders' own components (the parent's
/// <see cref="First"/>, each rider's <see cref="Next"/>), each rider holding its record (<see cref="Flags"/>,
/// <see cref="Bone"/>, <see cref="Relative"/>), so the component stays plain data. What it rides
/// (<see cref="WorldThing.AttachedTo"/>) is kept apart from whose list it is on (<see cref="ListedBy"/>), as the engine keeps
/// the two apart (and the world's check holds them to agree). Read and written through <see cref="WorldThing.AttachedTo"/>
/// and <see cref="WorldThing.Attachments"/> while the thing has an entity.
/// </summary>
public struct ThingRide
{
    /// <summary>What it rides, or none.</summary>
    public EntityId Parent;

    /// <summary>The first thing on its own list of riders (the most recently attached), or none.</summary>
    public EntityId First;

    /// <summary>Whose list of riders it is on, and the one after it there; none and none when it is on no list.</summary>
    public EntityId ListedBy, Next;

    /// <summary>The flags it was attached with and the parent's bone (−1 the parent's own transform).</summary>
    public uint Flags;

    /// <inheritdoc cref="Flags"/>
    public int Bone;

    /// <summary>Its transform relative to the attach point.</summary>
    public Matrix4x4 Relative;

    /// <summary>Riding nothing, ridden by nothing, on no list (an entity id's none is not its default).</summary>
    public static ThingRide None => new()
    {
        Parent = EntityId.None, First = EntityId.None, ListedBy = EntityId.None, Next = EntityId.None, Bone = -1,
        Relative = Matrix4x4.Identity,
    };
}

/// <summary>
/// A Classic thing's track (Vitomir's own), as a component of its entity: which keyframe it is at, the tracker's own angles, and
/// the move in flight (a straight move to a keyframe or a swing about one, <see cref="ThingMotion"/>), read and written through
/// <see cref="WorldThing.Frame"/>, <see cref="WorldThing.TrackerAngles"/> and <see cref="WorldThing.Motion"/> while it has an
/// entity. The arithmetic stays 1.1's (Euler degrees in its order), so this is Classic's own track, the shape the platform's
/// moving parts will share. The keyframes themselves stay on the thing: scene data, replaced whole when a script changes them.
/// </summary>
public struct ThingTrack
{
    /// <summary>Which keyframe it is at, fractional while it moves.</summary>
    public float Frame;

    /// <summary>The tracker's angles, when something has set them (else keyframe 0's).</summary>
    public Vector3 TrackerAngles;

    /// <inheritdoc cref="TrackerAngles"/>
    public bool TrackerSet;

    /// <summary>Whether a move is in flight, and its keyframe.</summary>
    public bool Moving;

    /// <inheritdoc cref="Moving"/>
    public int MoveFrame;

    /// <summary>The move's ends.</summary>
    public Vector3 FromPosition, ToPosition, FromOrientation, ToOrientation;

    /// <summary>A swing's hinge, when it is one.</summary>
    public Vector3 Pivot;

    /// <inheritdoc cref="Pivot"/>
    public bool Pivoted;

    /// <summary>How long it takes and how far it has gone; or, with <see cref="Rated"/>, its share of the way a second.</summary>
    public float Duration, Elapsed, Rate;

    /// <inheritdoc cref="Duration"/>
    public bool Rated;
}

/// <summary>
/// A Classic thing's model state (Vitomir's own), as a component of its entity: the alpha, scale, shell and freeze of its render model
/// with their ramps, read and written through <see cref="ModelFx"/> while the thing has an entity, and only for a thing whose
/// model has ever been asked for them (<see cref="WorldThing.Model3D"/>). The shell's material is a word of the world's.
/// </summary>
public struct ThingFx
{
    /// <summary>The alpha, where its ramp goes and how fast, and whether it runs.</summary>
    public float Alpha, AlphaTarget, AlphaRate;

    /// <inheritdoc cref="Alpha"/>
    public bool AlphaRamping;

    /// <summary>The scale on each axis, its ramp's ends.</summary>
    public Vector3 Scale, ScaleFrom, ScaleTo;

    /// <summary>The scale ramp's rate and how far along it is.</summary>
    public float ScaleRate, ScaleProgress;

    /// <summary>Whether the scale ramp runs, and whether the model is drawn at anything but its own size.</summary>
    public bool ScaleRamping, Scaled;

    /// <summary>Whether there is a shell, and its material.</summary>
    public bool HasShell;

    /// <inheritdoc cref="HasShell"/>
    public NameId Shell;

    /// <summary>The shell's alpha now, and its ramp: from, to, the rate and how far along.</summary>
    public float ShellAlpha, ShellFrom, ShellTo, ShellRate, ShellProgress;

    /// <summary>The shell's flag bits as the model keeps them.</summary>
    public uint ShellFlags;

    /// <summary>Whether the shell's alpha ramps.</summary>
    public bool ShellRamping;

    /// <summary>Whether the animation is frozen.</summary>
    public bool Frozen;

    /// <summary>The effects whose scripts set the shell and the freeze, or 0.</summary>
    public int ShellEffect, FrozenEffect;

    /// <summary>A fresh model's: opaque, its own size, no shell, not frozen.</summary>
    public static ThingFx Fresh => new() { Alpha = 1f, Scale = Vector3.One };
}

/// <summary>
/// A Classic thing's lists (Vitomir's own, since 2.0), as a component of its entity: where its list of the scripts'
/// holds on it begins (<see cref="ThingHold"/>, newest first) and where its list of effects begins and ends
/// (<see cref="ThingEffect"/>, oldest first, appended at the end). Each record of a list is an entity of its own, linked to the
/// next, as a thing's riders are linked by <see cref="ThingRide"/>; read and written through <see cref="WorldThing.Captures"/>
/// and <see cref="WorldThing.Effects"/> while the thing has an entity.
/// </summary>
public struct ThingLists
{
    /// <summary>The newest of the scripts' holds on it, or none.</summary>
    public EntityId FirstHold;

    /// <summary>The first and the last of its effects, or none.</summary>
    public EntityId FirstEffect, LastEffect;

    /// <summary>No list begun (an entity id's none is not its default).</summary>
    public static ThingLists None => new() { FirstHold = EntityId.None, FirstEffect = EntityId.None, LastEffect = EntityId.None };
}

/// <summary>
/// One effect on a Classic thing (<see cref="Rpg.Effect"/>, 1.1's 0x34-byte instance), as a component of an entity of its
/// own: the thing it is on, the next effect on it (a later one) or none, its definition's name as a word of the world's, and its
/// numbers. What an effect has that is not a number stays on the effect, which reads and writes this while its thing has an
/// entity: the definition's row (game data, as a thing's keyframes are), its creator as it was, the item it came from and its
/// script's instance.
/// </summary>
public struct ThingEffect
{
    /// <summary>The thing it is on.</summary>
    public EntityId Owner;

    /// <summary>The next effect on the same thing (applied later), or none.</summary>
    public EntityId Next;

    /// <summary>Its definition's name (`effects.ned`), a word of the world's.</summary>
    public NameId Definition;

    /// <summary>Which of the definition's levels was applied, or −1 for one applied by value.</summary>
    public int Level;

    /// <summary>What it is worth.</summary>
    public float Value;

    /// <summary>When it ends on the game's clock, or 0.</summary>
    public int Until;

    /// <summary>Who applied it, by GUID.</summary>
    public int CreatorGuid;

    /// <summary>Its own GUID.</summary>
    public int Guid;

    /// <summary>The caller's flags and the engine's own bits (folded, counted, spent).</summary>
    public uint Flags;

    /// <summary>The script's own integer and float.</summary>
    public int IntParam;

    /// <inheritdoc cref="IntParam"/>
    public float FloatParam;

    /// <summary>The icon's blink.</summary>
    public float Fade;

    /// <summary>When it next ticks, or 0.</summary>
    public int NextTick;
}

/// <summary>
/// One script's hold on a Classic thing (`Codex.CaptureThing`; <see cref="WorldThing.Capture"/>), as a component of an entity
/// of its own: the thing held, the next hold on it (an older one) or none, the capturing script's GUID and what it called the
/// capture. Made as the hold is taken, or as its thing's entity is made, and let go as the hold is, or as the thing's entity goes.
/// </summary>
public struct ThingHold
{
    /// <summary>The thing held.</summary>
    public EntityId Owner;

    /// <summary>The next hold on the same thing (an older one), or none.</summary>
    public EntityId Next;

    /// <summary>The capturing script's own GUID.</summary>
    public int Script;

    /// <summary>What that script called this capture, which it gets back in every callback.</summary>
    public int Id;
}

/// <summary>
/// The stores of a Classic game's platform world that hold its things' state (Vitomir's own): one each for the kinds moved so far,
/// and the world's words they refer to by number. A thing with an entity keeps the reference, so each of its properties
/// reads its own store directly.
/// </summary>
public sealed class ThingStores(Vitomir.Platform.Core.World world, NameTable names)
{
    /// <summary>The words the components hold by number (a model's file, a motion set).</summary>
    public NameTable Names { get; } = names;

    /// <summary>Where each thing is.</summary>
    public Store<ThingPlacement> Placements { get; } = world.Store<ThingPlacement>();

    /// <summary>Each thing's flags.</summary>
    public Store<ThingFlagWord> Flags { get; } = world.Store<ThingFlagWord>();

    /// <summary>How each thing moves.</summary>
    public Store<ThingPhysics> Physics { get; } = world.Store<ThingPhysics>();

    /// <summary>Each thing's body: its size and shape.</summary>
    public Store<ThingShape> Shape { get; } = world.Store<ThingShape>();

    /// <summary>Each thing's model and how it is drawn.</summary>
    public Store<ThingLook> Look { get; } = world.Store<ThingLook>();

    /// <summary>Where each thing came from and when it goes.</summary>
    public Store<ThingOrigin> Origin { get; } = world.Store<ThingOrigin>();

    /// <summary>The words of each thing's kind.</summary>
    public Store<ThingKindWords> Words { get; } = world.Store<ThingKindWords>();

    /// <summary>What each thing sounds like and what it is playing.</summary>
    public Store<ThingSound> Sound { get; } = world.Store<ThingSound>();

    /// <summary>What each thing rides and what rides it.</summary>
    public Store<ThingRide> Ride { get; } = world.Store<ThingRide>();

    /// <summary>Each thing's track.</summary>
    public Store<ThingTrack> Track { get; } = world.Store<ThingTrack>();

    /// <summary>The model state of each thing whose model has any.</summary>
    public Store<ThingFx> Fx { get; } = world.Store<ThingFx>();

    /// <summary>Where each thing's lists begin.</summary>
    public Store<ThingLists> Lists { get; } = world.Store<ThingLists>();

    /// <summary>The scripts' holds on the things, each an entity of its own (<see cref="WorldThing.Captures"/>).</summary>
    public Store<ThingHold> Holds { get; } = world.Store<ThingHold>();

    /// <summary>The effects on the things, each an entity of its own (<see cref="WorldThing.Effects"/>).</summary>
    public Store<ThingEffect> Effects { get; } = world.Store<ThingEffect>();

    /// <summary>The world whose stores these are: a list's record is made and let go in it.</summary>
    internal Vitomir.Platform.Core.World World { get; } = world;

    /// <summary>
    /// The records let go since the world's last step: their entities are the world's until then (<see cref="Vitomir.Platform.Core.World.Destroy"/>),
    /// their components gone at once.
    /// </summary>
    internal int RecordsLetGo { get; set; }

    /// <summary>A hold on <paramref name="owner"/> made, before <paramref name="next"/>: its entity.</summary>
    internal EntityId NewHold(EntityId owner, EntityId next, int script, int id)
    {
        var e = World.Create();
        Holds.Set(e, new ThingHold { Owner = owner, Next = next, Script = script, Id = id });
        return e;
    }

    /// <summary>An effect's record made with <paramref name="numbers"/>: its entity.</summary>
    internal EntityId NewEffect(in ThingEffect numbers)
    {
        var e = World.Create();
        Effects.Set(e, numbers);
        return e;
    }

    /// <summary>A list's record let go: its component at once, its entity at the world's next step.</summary>
    internal void LetGo<T>(Store<T> store, EntityId record) where T : struct
    {
        store.Remove(record);
        World.Destroy(record);
        RecordsLetGo++;
    }

    /// <summary>The thing an entity is, or null (the game's platform world's own map).</summary>
    public Func<EntityId, WorldThing?> ThingOf { get; init; } = _ => null;
}
