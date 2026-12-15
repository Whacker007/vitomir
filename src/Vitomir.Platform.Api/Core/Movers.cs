// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// A module's movement, as the shared services use it (the platform's movement interface). A scene puts its cast on their marks
/// and walks them there (<see cref="Scenes.Put"/>, <see cref="Scenes.Walk"/>); later, a conversation stops its talkers and a host
/// moves its players. Each world has one mover, the module's own or the platform's (registered as <c>IMover</c>), and how it moves
/// is up to the module: the platform's walks its bodies along its own routes, and the Classic game's orders the original game's
/// walkers the way its scripts do. Positions, marks and facings use the world's own units and axes (meters for the platform, 1.1
/// units for the Classic game). A facing is a direction in the ground plane, not an angle, so no angle convention is assumed. An
/// actor stays under the mover's orders until it is freed (<see cref="Free"/>); its own mind gives it no orders meanwhile.
/// </summary>
public interface IMover
{
    /// <summary>
    /// Puts <paramref name="actor"/> at <paramref name="at"/> facing <paramref name="facing"/>, stopping any walk. Returns false when
    /// it isn't an actor this mover moves (or it is dead).
    /// </summary>
    bool Put(EntityId actor, Vector3 at, Vector2 facing);

    /// <summary>
    /// Starts <paramref name="actor"/> walking (or running, with <paramref name="run"/>) to <paramref name="mark"/> by the route its
    /// own movement finds. Returns false when it can't: no such actor, a dead one, or no route there.
    /// </summary>
    bool Walk(EntityId actor, Vector3 mark, bool run);

    /// <summary>Stops <paramref name="actor"/> where it stands. Returns false when it isn't an actor this mover moves.</summary>
    bool Stop(EntityId actor);

    /// <summary>
    /// Returns <paramref name="actor"/> to its own mind: the mover's orders no longer hold (a walk under way may finish or be
    /// replaced, depending on the module's movement).
    /// </summary>
    void Free(EntityId actor);

    /// <summary>Gets where <paramref name="actor"/> stands, which way it faces and whether it is walking; returns false when it isn't an actor this mover moves.</summary>
    bool TryStand(EntityId actor, out MoverStand stand);
}

/// <summary>Where an actor stands (<see cref="IMover.TryStand"/>): its position, the way it faces (a unit direction in the ground plane) and whether it is walking.</summary>
/// <param name="Position">Where it stands, in the world's units.</param>
/// <param name="Facing">The way it faces: a unit direction in the ground plane.</param>
/// <param name="Walking">Whether it is walking.</param>
public readonly record struct MoverStand(Vector3 Position, Vector2 Facing, bool Walking);

/// <summary>
/// A module's pathfinding, as the shared services use it (the platform's pathfinding interface): the route one of the module's
/// walkers would take between two points in a place, or none. Each world has one pathfinder, the module's own or the platform's
/// (registered as <c>IPathfinder</c>): the platform's uses its level's navigation mesh, and the Classic game's uses the original
/// game's walk map. Positions are in the world's own units.
/// </summary>
public interface IPathfinder
{
    /// <summary>
    /// Finds the route from <paramref name="from"/> to <paramref name="to"/> in <paramref name="place"/>. <paramref name="corners"/>
    /// is cleared, then filled with the points to walk through after <paramref name="from"/>, ending at <paramref name="to"/> (or,
    /// when the module's movement ends a walk on the nearest ground instead, at that point). Returns false, with no corners, when
    /// there is no route.
    /// </summary>
    bool TryRoute(PlaceId place, Vector3 from, Vector3 to, List<Vector3> corners);
}
