// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Data for the modern look: what a game passes the platform to draw each frame.
using System.Numerics;
using Vitomir.Platform.Combat;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Perception;

namespace Vitomir.Platform.Presentation;

/// <summary>
/// One observer as the developer's awareness overlay draws it (<c>--show-awareness</c>, the action <c>awareness</c>): the point over
/// its head where its mark goes (none, ?, ! or a red !, by its rung), its feet, the direction it faces, its cone's half-angle, how far
/// it can see a running body in the open from where it stands (m; the cone is drawn faintly on the ground to that distance), and
/// whether it keeps the peace.
/// </summary>
[Preview]
public readonly record struct AwarenessMark(Vector3 OverHead, Vector3 Feet, float Yaw, float HalfAngle, float Sight, Awareness Level, bool Keeper);

/// <summary>
/// A segment of the outline of a level area that perception reads (for the awareness overlay): from and to (on the ground, a few
/// centimeters above it), and whether the area conceals (a <c>conceal</c> key) or has its own light (a <c>light</c> key).
/// </summary>
[Preview]
public readonly record struct AwarenessEdge(Vector3 From, Vector3 To, bool Conceal);

/// <summary>
/// One hit volume as the overlay draws it: the capsule's ends and radius in the world, its region (which sets its color), and whether
/// it was struck a moment ago (<c>StruckVolumes</c>: drawn white and thicker). A shield's edges and the mark of a blow on the level
/// are drawn the same way, as thin capsules.
/// </summary>
[Preview]
public readonly record struct DrawnVolume(Vector3 A, Vector3 B, float Radius, BodyRegion Region, bool Struck = false);

/// <summary>
/// The moves that start at a lip (<see cref="ReachMark"/>), each drawn in the color the proving ground paints an obstacle for that
/// move (the legend in <c>tools/platform/proving-ground/make_course.py</c>). A lip can carry more than one at once: what a jump tap
/// does there on the ground, what a sprint does, and what the tap's jump does in the air (every move at an obstacle is now a tap's).
/// </summary>
[Flags]
[Preview]
public enum ReachMoves : ushort
{
    None = 0,
    /// <summary>A jump tap, close and moving toward it, hops onto it (yellow, the course's "stop").</summary>
    Hop = 1,
    /// <summary>Moving fast into it clears it automatically (orange): a sprint vaults over it, or a run steps over it.</summary>
    Hurdle = 2,
    /// <summary>A tap vaults over it (blue).</summary>
    Vault = 4,
    /// <summary>A tap climbs onto it (blue).</summary>
    ClimbOnto = 8,
    /// <summary>A tap mantles onto it (purple).</summary>
    Mantle = 16,
    /// <summary>A tap grabs it; holding forward or jump at the end of the grab pulls up, and holding nothing hangs (red).</summary>
    Grab = 32,
    /// <summary>A lip the hands can hold but no move reaches: just too high (dark gray, faint).</summary>
    Out = 64,
    /// <summary>A ladder's foot or top: using it there puts the body on the ladder (lime, the course's "ladder").</summary>
    Ladder = 128,
    /// <summary>
    /// A run or a sprint vaults it automatically using the vault clips (light orange; the player's body, with the run's own vault on):
    /// a thin obstacle in their height bands, which the sprint vault's orange no longer covers. A walk still needs a tap (its blue is
    /// shown next to it).
    /// </summary>
    RunVault = 256,
}

/// <summary>
/// One mark of the reach highlight: the moves that start at a lip, a short line along it from <paramref name="A"/> to
/// <paramref name="B"/> (meters, world; already lifted slightly above the top and out from the face so it is visible rather than
/// buried in the edge), the face's outward normal (horizontal), and the lip's height above the ground the body would stand on in
/// front of it.
/// </summary>
[Preview]
public readonly record struct ReachMark(ReachMoves Moves, Vector3 A, Vector3 B, Vector3 Normal, float Height)
{
    public Vector3 Middle => (A + B) * 0.5f;
}

/// <summary>The kind of a line in the swing trail, which decides how the picture draws it.</summary>
[Preview]
public enum SwingTrailKind
{
    /// <summary>A segment of the blade tip's path through the active window.</summary>
    Tip,
    /// <summary>The blade itself (guard to tip) at one of the swept positions, drawn lighter, every few positions.</summary>
    Blade,
    /// <summary>The reticle's world point when the blow began (a point: <see cref="SwingTrailLine.A"/> = <see cref="SwingTrailLine.B"/>).</summary>
    Reticle,
    /// <summary>The point on the tip's path nearest the reticle's ray (a point).</summary>
    Nearest,
    /// <summary>The miss: from that point to the ray's point nearest it.</summary>
    Miss,
    /// <summary>An arrow's shaft, from its head back along its heading (<c>Combat.Arrow</c>), in flight or stuck; drawn in a world with a bow regardless of the trail's switch.</summary>
    Arrow,
    /// <summary>The bow's forecast path, the arc the drawn arrow would fly if loosed now (<c>Combat.BowForecast</c>; <c>showPath</c>).</summary>
    BowPath,
    /// <summary>Where the drawn arrow would land if loosed now (a point; <c>showImpact</c>).</summary>
    BowImpact,
    /// <summary>A shot's real path, kept for a few seconds next to the forecast it was loosed on (<c>showPath</c>).</summary>
    BowFlown,
}

/// <summary>One line (or, when A = B, one point) of the swing trail to draw, and how much of it is left (1 is new, 0 is gone).</summary>
[Preview]
public readonly record struct SwingTrailLine(Vector3 A, Vector3 B, SwingTrailKind Kind, float Fade);

/// <summary>One quad of the arc's ribbon to draw: its four corners (mid-blade then tip, at two positions) and their brightness (0 to 1).</summary>
[Preview]
public readonly record struct SwingArcQuad(Vector3 MidA, Vector3 TipA, Vector3 MidB, Vector3 TipB, float A, float B, bool Mark = false);
