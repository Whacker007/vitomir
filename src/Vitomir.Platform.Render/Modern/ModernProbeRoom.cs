// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernProbeRoom.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own: a room in the light probes' grid. The
/// probes stand 1.5 m apart and are read with a trilinear filter, and a house wall is 0.4 m thick: a floor at a
/// wall's foot indoors would take most of its light from the probe in the street on the wall's other side, and a
/// room would be lit as the street is. So each interior of the level (<see cref="L2Area"/>, kind
/// <see cref="L2Area.Interior"/>) is a room: a surface inside its box reads the probes at a point held a whole
/// spacing inside the box's faces (<see cref="Read"/>), where all eight probes round the point stand in the
/// room's own air. Over a wall's thickness outside the box (<see cref="Rise"/>: the doorway's reveals, the
/// threshold) the point slides from the street's to the room's. The shader does the same
/// (<c>ProbeRoomPoint</c> in <c>Shaders/ModernProbes.hlsli</c>) from the <see cref="Most"/> rooms nearest the eye in
/// the frame's constants (<see cref="Nearest"/>), the first that holds a surface taking it (<see cref="ReadThrough"/>);
/// this is its model and its test. Every interior of a level is a room: a church has two dozen, and with only the
/// first four carried the rest were lit through their outer walls by the street's probes.
/// </summary>
internal readonly record struct ModernProbeRoom(Vector3 Origin, float RotZ, Vector3 Size, string Name = "", L2AreaRoof? Roof = null)
{
    /// <summary>The most rooms a frame carries (Vitomir's own): those nearest the eye (<see cref="Nearest"/>).</summary>
    public const int Most = 16;
    /// <summary>The distance outside a room's box over which a surface's read point slides into the room, meters (Vitomir's own: a wall's thickness).</summary>
    public const float Rise = 0.4f;

    /// <summary>A level's interiors as rooms, every one, in the level's order.</summary>
    public static List<ModernProbeRoom> From(IReadOnlyList<L2Area>? areas) =>
        [.. (areas ?? []).Where(a => a.Kind == L2Area.Interior && a.Box.Sound)
            .Select(a => new ModernProbeRoom(new Vector3(a.Box.Origin[0], a.Box.Origin[1], a.Box.Origin[2]), a.Box.RotZ,
                                             new Vector3(a.Box.Size[0], a.Box.Size[1], a.Box.Size[2]), a.Name,
                                             a.Roof is { Sound: true } roof ? roof : null))];

    /// <summary>
    /// The rooms a frame carries: the <paramref name="most"/> nearest <paramref name="eye"/> (a room holding it is 0 away),
    /// nearest first and, of rooms as near, in the level's order; meters.
    /// </summary>
    public static List<ModernProbeRoom> Nearest(IReadOnlyList<ModernProbeRoom> rooms, Vector3 eye, int most = Most) =>
        [.. rooms.Select((r, i) => (Room: r, At: i, Away: r.Distance(eye))).OrderBy(x => x.Away).ThenBy(x => x.At)
            .Take(most).Select(x => x.Room)];

    /// <summary>Returns how far <paramref name="p"/> is outside the box (and above its roof's slopes), meters; 0 inside it.</summary>
    public float Distance(Vector3 p)
    {
        var q = ToRoom(p);
        var outside = Vector3.Max(Vector3.Max(-q, q - Size), Vector3.Zero);
        return MathF.Max(outside.Length(), Roof is { } roof ? -roof.Depth(q, Size) : 0f);
    }

    /// <summary>How deep <paramref name="q"/> (the room's own frame) is inside the box and under its roof's slopes; negative outside.</summary>
    float Inside(Vector3 q)
    {
        var inside = Vector3.Min(q, Size - q);
        float depth = MathF.Min(inside.X, MathF.Min(inside.Y, inside.Z));
        return Roof is { } roof ? MathF.Min(depth, roof.Depth(q, Size)) : depth;
    }

    /// <summary>
    /// The read point through <paramref name="rooms"/> in their order, as the shader's loop: the first room whose box (with
    /// its <see cref="Rise"/>) holds <paramref name="surface"/> takes it; none, <paramref name="lifted"/>. <paramref name="room"/>
    /// is its index, or −1.
    /// </summary>
    public static Vector3 ReadThrough(IReadOnlyList<ModernProbeRoom> rooms, Vector3 surface, Vector3 lifted, float spacing, out int room)
    {
        for (room = 0; room < rooms.Count; room++)
            if (rooms[room].Holds(surface) && !rooms[room].FacesOut(surface, lifted - surface)) return rooms[room].Read(surface, lifted, spacing);
        room = -1;
        return lifted;
    }

    /// <summary>Returns whether the box, with its <see cref="Rise"/> round it, holds <paramref name="surface"/>.</summary>
    public bool Holds(Vector3 surface) => Inside(ToRoom(surface)) / Rise + 1f > 0f;

    /// <summary>
    /// Whether a surface beyond one of the box's faces faces out through it (<paramref name="normal"/> any length): a floor or a
    /// roof over the room, a ceiling under it, a house's outer wall. Such a surface is the outside's, even within the
    /// <see cref="Rise"/>, which is for what lies in a wall's thickness and faces along it or up (a doorway's reveals, its
    /// threshold). Without it, the East Gate's deck 6 cm over the winch room's box read the room's dark probes and showed black
    /// by day under open sky (a request of the levels').
    /// </summary>
    public bool FacesOut(Vector3 surface, Vector3 normal)
    {
        var q = ToRoom(surface);
        float c = MathF.Cos(RotZ), s = MathF.Sin(RotZ);
        var n = new Vector3(c * normal.X + s * normal.Y, -s * normal.X + c * normal.Y, normal.Z);
        const float along = 1e-4f;
        for (int axis = 0; axis < 3; axis++)
            if ((q[axis] < 0f && n[axis] < -along) || (q[axis] > Size[axis] && n[axis] > along)) return true;
        // Above a roof's slope and facing out through it (the roof's own outer face, inside the box): the outside's too.
        return Roof is { } roof && roof.Depth(q, Size) < 0f && Vector3.Dot(n, roof.Outward(q, Size)) > along;
    }

    Vector3 ToRoom(Vector3 p)
    {
        float c = MathF.Cos(RotZ), s = MathF.Sin(RotZ);
        var d = p - Origin;
        return new Vector3(c * d.X + s * d.Y, -s * d.X + c * d.Y, d.Z);
    }

    /// <summary>
    /// Where the probes are read for a surface's point <paramref name="surface"/> whose read point (the surface's
    /// lifted off along its normal) is <paramref name="lifted"/>, the probes <paramref name="spacing"/> apart;
    /// all meters. A surface further outside the box than <see cref="Rise"/> keeps <paramref name="lifted"/>.
    /// </summary>
    public Vector3 Read(Vector3 surface, Vector3 lifted, float spacing)
    {
        if (FacesOut(surface, lifted - surface)) return lifted;
        float t = Math.Clamp(Inside(ToRoom(surface)) / Rise + 1f, 0f, 1f);
        if (t <= 0) return lifted;
        float c = MathF.Cos(RotZ), s = MathF.Sin(RotZ);
        float k = spacing * (MathF.Abs(c) + MathF.Abs(s));       // a turned room: a spacing along each of the grid's axes
        var shrink = Vector3.Min(new Vector3(k, k, spacing), Size * 0.5f);
        var r = Vector3.Clamp(ToRoom(lifted), shrink, Size - shrink);
        // Under a roof, held a spacing under its slopes too, straight down (never below the floor's own hold).
        if (Roof is { } roof)
        {
            float cos = MathF.Cos(roof.Pitch * MathF.PI / 180f);
            float under = roof.Depth(r, Size) - spacing;
            if (under < 0f) r.Z = MathF.Max(r.Z + under / cos, shrink.Z);
        }
        var held = Origin + new Vector3(c * r.X - s * r.Y, s * r.X + c * r.Y, r.Z);
        return Vector3.Lerp(lifted, held, t);
    }
}
