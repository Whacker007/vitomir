// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Assets;

using Vitomir.Platform.Modules;
namespace Vitomir.Platform.Presentation;

/// <summary>
/// Where the picture is seen from: the eye in meters, its yaw and pitch (radians; yaw counterclockwise from +X seen from above, pitch
/// positive upward), the vertical field of view in degrees, and the near plane in meters (0 for the renderer's default; first person
/// draws with <c>FirstPersonView.NearPlane</c>).
/// </summary>
[Preview]
public readonly record struct ViewPoint(Vector3 Eye, float Yaw, float Pitch, float FieldOfViewDegrees, float NearPlane = 0f)
{
    public Vector3 Forward => Core.DetMath.Direction(Yaw, Pitch);
}

/// <summary>
/// One character to draw: its model, where it stands (a world matrix, row vectors) and its skin matrices (per bone: inverse bind ×
/// the posed bone, in model space), already posed, with anything hidden from this view (the viewer's own head and neck in first
/// person) collapsed.
/// </summary>
[Preview]
public sealed class DrawnCharacter
{
    public required SkinnedModel Model { get; init; }
    public required Matrix4x4 World { get; set; }
    public required Matrix4x4[] Skin { get; init; }
    /// <summary>
    /// The skin used to cast the character's shadow when the picture hides part of it (the viewer's own body in first person: head and
    /// neck hidden, shadow whole), or null when the shadow is cast with <see cref="Skin"/>.
    /// </summary>
    public Matrix4x4[]? ShadowSkin { get; set; }
    /// <summary>The entity, for picking and diagnostics.</summary>
    public ulong Entity { get; init; }
}

/// <summary>What the reticle is on (nothing, the level, or a thing), the point and distance, and, once hit volumes exist, the body part.</summary>
[Preview]
public readonly record struct ReticleAnswer(ReticleTarget Kind, ulong Entity, Vector3 Point, float Distance, string? Name, string? Part, bool Blocked)
{
    public static ReticleAnswer Nothing => new(ReticleTarget.Nothing, 0, default, 0, null, null, false);
}

[Preview]
public enum ReticleTarget { Nothing, Level, Person, Thing }

/// <summary>
/// Everything the renderer draws for one frame, built by the program from the simulation's last two snapshots (design principle
/// 6): the view, the characters, the reticle, the time of day, and a line of diagnostics. The level itself is given to the renderer
/// once, when it is loaded.
/// </summary>
[Preview]
public sealed class FrameView
{
    public ViewPoint View { get; set; }
    public List<DrawnCharacter> Characters { get; } = [];
    public ReticleAnswer Reticle { get; set; } = ReticleAnswer.Nothing;
    /// <summary>Whether the reticle is drawn (direct mode with the pointer captured).</summary>
    public bool ShowReticle { get; set; } = true;
    /// <summary>What using the reticle's target would do; for talk, the reticle shows the person's name under it.</summary>
    public Cameras.PointerVerb ReticleVerb { get; set; }
    /// <summary>
    /// The freed pointer's cursor (null while the pointer is captured or a menu has it), drawn instead of the system's: 1.1's art via
    /// <see cref="Cursors"/>, <see cref="Cursors.Units"/> interface units square.
    /// </summary>
    public PointerCursor? Cursor { get; set; }
    /// <summary>The player's interface scale (75% to 150%), for the cursor's size.</summary>
    public float InterfaceScale { get; set; } = 1f;
    /// <summary>Hours since midnight for the sky and the sun, 0 to 24 (the level's own time when null).</summary>
    public float? TimeOfDay { get; set; }
    /// <summary>
    /// The state of each of the level's lights a player can put out and light (Vitomir's own; the world's <c>LevelFixtures.States</c>),
    /// by the fixture's index in the level's manifest, an index into its states; empty, or −1 for one, for its start at the hour.
    /// </summary>
    public List<int> FixtureStates { get; } = [];
    /// <summary>
    /// The pose of each part of the level's movers (Vitomir's own; the world's <c>LevelMovers.Poses</c>), by the part's index in the level's
    /// manifest: its change from where the level places it, on row vectors in meters in the level's frame (the identity at rest); empty
    /// for a level without movers.
    /// </summary>
    public List<Matrix4x4> MoverPoses { get; } = [];
    /// <summary>Simulation seconds at this frame (for animated materials, clouds, water).</summary>
    public double Seconds { get; set; }
    /// <summary>A line drawn in a corner (build, frame time, sandbox warning), or null.</summary>
    public string? StatusLine { get; set; }
    /// <summary>A banner that must be seen (the rules sandbox), or null.</summary>
    public string? Banner { get; set; }
    /// <summary>
    /// The reach highlight's marks (<c>ReachHighlight</c>; empty when it is off): lines along the lips around the player where a move
    /// would start, drawn in the world, depth-tested, in the proving ground's colors.
    /// </summary>
    public List<ReachMark> Reach { get; } = [];

    /// <summary>
    /// The awareness overlay's marks (<c>AwarenessView</c>; empty when it is off): a mark over each observer's head showing its
    /// awareness, and its cone drawn faintly on the ground. Presentation only.
    /// </summary>
    public List<AwarenessMark> Awareness { get; } = [];

    /// <summary>
    /// The awareness overlay's area outlines (<c>AwarenessView.Areas</c>; empty when it is off): each light and concealment area of the
    /// level outlined on the ground. Presentation only.
    /// </summary>
    public List<AwarenessEdge> AwarenessAreas { get; } = [];

    /// <summary>
    /// The hit volume overlay (<c>HitVolumeView</c>; empty when it is off): every character's capsules on its pose as the picture draws
    /// it, shown as wire outlines over the body, colored by region. Presentation only.
    /// </summary>
    public List<DrawnVolume> HitVolumes { get; } = [];

    /// <summary>
    /// The developer window's lines in the world (<see cref="Hosting.IDebugDraw"/>; empty when there are none), collected by the game for
    /// this frame and depth-tested against the scene, so they never draw over what they are behind. Presentation only.
    /// </summary>
    [Preview]
    public List<Hosting.DebugLine> DebugLines { get; } = [];

    /// <summary>
    /// The flurry cue (<c>Combat.BlowCues</c>): a short flash at the struck point for each extra blow a Celerity swing carried,
    /// staggered so k blows read as k, and drawn over everything. Presentation only.
    /// </summary>
    public List<Combat.BlowCueMark> Cues { get; } = [];

    /// <summary>
    /// The swing trail (<c>SwingTrails</c>; empty when it is off): each recent swing's tip path and, lighter, the blade as contact swept
    /// it, plus the reticle's point and the tip's closest pass to the reticle's ray, drawn over everything. Presentation only.
    /// </summary>
    public List<SwingTrailLine> SwingTrail { get; } = [];

    /// <summary>
    /// The swing arc (<c>SwingArcs</c>; empty when it is off or there is no blow to show): the next blow's blade from its middle to its
    /// tip, quad by quad, where it can hit someone before the body, with each corner's brightness (0 to 1) highest at the strike mark.
    /// Drawn translucent, at opacity <see cref="SwingArcOpacity"/>. Presentation only.
    /// </summary>
    public List<SwingArcQuad> SwingArc { get; } = [];

    /// <summary>The swing arc's opacity (the setting <c>swingArcOpacity</c>, 0 to 1): the opacity of its brightest part.</summary>
    public float SwingArcOpacity { get; set; }

    /// <summary>
    /// The reticle's opacity, 0 to 1 (<i>"we might dim it substantially while the weapon is drawn"</i>): the setting
    /// <c>meleeReticleOpacity</c> while a melee weapon or the fists are out (except while a power is asking for its target), and 1
    /// otherwise (<c>ReticleLook</c>). It applies to the dot, the cross and their rim alike.
    /// </summary>
    public float ReticleOpacity { get; set; } = 1f;

    /// <summary>
    /// The combat log window (<see cref="Presentation.CombatLog"/>; null when it is off): the session's last lines about the fight,
    /// drawn in a corner according to its settings, each faded by its strength at <see cref="Seconds"/>. Presentation only.
    /// </summary>
    public CombatLog? CombatLog { get; set; }
}
