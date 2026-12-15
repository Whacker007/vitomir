// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Engine.World;

/// <summary>
/// Where a Classic thing is (Vitomir's own): its position, its turn in degrees as the scene stores it, and the sector it sits in,
/// as a component of its entity in the game's platform world (<see cref="PlatformWorld"/>). The first of a thing's state to
/// move into the world's stores: while the thing has an entity, <see cref="WorldThing.Position"/>,
/// <see cref="WorldThing.Orientation"/> and <see cref="WorldThing.Sector"/> read and write this; while it has none (not yet in
/// any place's GUID table, or let go by all of them), the thing keeps them itself. The numbers are the same either way, so
/// what the game does is as before.
/// </summary>
public struct ThingPlacement
{
    /// <summary>Its position in the place's units.</summary>
    public Vector3 Position;

    /// <summary>Its turn, in degrees (pitch, roll, yaw as the scene stores them).</summary>
    public Vector3 Orientation;

    /// <summary>The sector it sits in, or −1.</summary>
    public long Sector;

    /// <summary>Which of its sector's regions it is inside, a bit for each (<see cref="WorldThing.InRegions"/>).</summary>
    public uint InRegions;
}
