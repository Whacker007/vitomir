// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's movement as the platform's shared services ask it (Vitomir's own).
using System.Numerics;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// The Classic game's mover (<see cref="IMover"/>; Vitomir's own): the platform's shared services (a scene's cast; later a conversation's
/// talkers, a host's players) move the game's characters through 1.1's own walkers, as its scripts do: a walk is
/// <c>SendActorToPos</c>'s (a living character, a point over walkable ground, 1.1's route search, a walk that never gives up), a
/// put is <c>SetPosition</c> and <c>SetOrientation</c>'s through the place's own move. In 1.1's units; a facing is the direction
/// of a heading (+Y at 0, as 1.1's things face). Freeing a character asks nothing of it: its walk goes on as an order of a script's
/// would, and its mind takes it back when the scene lets it go. The game's characters are entities of its platform world
/// (<see cref="PlatformWorld"/>), each in its place (<see cref="WorldThing.Place"/>).
/// </summary>
public sealed class ClassicMover(PlatformWorld world) : IMover
{
    WorldThing? Character(EntityId actor) =>
        world.ThingOf(actor) is { Type: ThingType.Actor or ThingType.Player, Actor: not null, Place: not null } t ? t : null;

    /// <summary>The walker a character already has (the place's player's, its mind's, a script's), made for none.</summary>
    static Player? Has(WorldThing t) =>
        t.Place is { } place && ReferenceEquals(place.Player?.Thing, t) ? place.Player : t.Mind?.Walker ?? t.Walker;

    /// <summary>A facing's 1.1 heading, degrees about +Z, +Y at 0 (<see cref="Player.Facing"/>'s inverse).</summary>
    public static float HeadingOf(Vector2 facing) => MathF.Atan2(-facing.X, facing.Y) * (180f / MathF.PI);

    /// <inheritdoc/>
    public bool Put(EntityId actor, Vector3 at, Vector2 facing)
    {
        if (Character(actor) is not { } t || t.Actor is not { Health: > 0f }) return false;
        Has(t)?.Stop();
        t.Place!.Move(t, at);
        if (facing.LengthSquared() > 1e-12f) t.Orientation = t.Orientation with { Z = HeadingOf(facing) };
        return true;
    }

    /// <inheritdoc/>
    public bool Walk(EntityId actor, Vector3 mark, bool run)
    {
        // SendActorToPos's rules: a character, alive, its walker, ground under the point, then 1.1's route.
        if (Character(actor) is not { } t || t.Actor is not { Health: > 0f }) return false;
        if (t.Place!.WalkerFor(t) is not { } walker) return false;
        int node = GroundFor(walker, mark);
        if (node < 0) return false;
        if (Vector3.Distance(mark, t.Position) < Rules.GameRules.Current.Movement.ArrivedDistance)
        {
            walker.Stop();
            return true;
        }
        return walker.WalkTo(mark, node, run: run, clamp: false, persist: true);
    }

    /// <summary>
    /// The ground a point is on, as <c>SendActorToPos</c> asks for it: the surface the walker stands on if the point is over it, at
    /// whatever height; else a walkable surface below the point by no more than <see cref="SendReach"/>. −1 when there is none.
    /// </summary>
    public static int GroundFor(Player walker, Vector3 to)
    {
        if (walker.Map.IsGround(walker.Node) && walker.Map.Nodes[walker.Node].Contains(new Vector2(to.X, to.Y)))
            return walker.Node;
        return walker.Map.FindUnder(to, SendReach);
    }

    /// <summary>How far below a point its ground may be (<c>SendActorToPos</c>'s).</summary>
    public const float SendReach = 128f;

    /// <inheritdoc/>
    public bool Stop(EntityId actor)
    {
        if (Character(actor) is not { } t) return false;
        Has(t)?.Stop();
        return true;
    }

    /// <inheritdoc/>
    public void Free(EntityId actor) { }

    /// <inheritdoc/>
    public bool TryStand(EntityId actor, out MoverStand stand)
    {
        stand = default;
        if (Character(actor) is not { } t) return false;
        float r = t.Orientation.Z * (MathF.PI / 180f);
        stand = new MoverStand(t.Position, new Vector2(-MathF.Sin(r), MathF.Cos(r)), Has(t)?.Walking ?? false);
        return true;
    }
}

/// <summary>
/// The Classic game's way-finding (<see cref="IPathfinder"/>; Vitomir's own): 1.1's route search over the place's path graph, from the
/// ground under the start to the ground a walk to the end would take (<see cref="ClassicMover.GroundFor"/>'s rule), for a walker as
/// wide as the place's party leader. The route's waypoints, then the end; just the end when the two are on one surface.
/// </summary>
public sealed class ClassicPathfinder(PlatformWorld world) : IPathfinder
{
    /// <summary>How wide a walker the route is for when the place has no leader (1.1 units).</summary>
    public const float DefaultRadius = 16f;

    /// <inheritdoc/>
    public bool TryRoute(PlaceId place, Vector3 from, Vector3 to, List<Vector3> corners)
    {
        corners.Clear();
        if (world.LocationOf(place) is not { Walk: { } map, Paths: { } paths } location) return false;
        int start = map.Find(from), goal = map.FindUnder(to, ClassicMover.SendReach);
        if (start < 0 || goal < 0) return false;
        float radius = location.Player?.Radius ?? DefaultRadius;
        var result = paths.Find(from, start, to, goal, radius, isActor: false, out var route);
        if (result == PathResult.None) return false;
        foreach (var w in route) corners.Add(w.Point);
        corners.Add(to);
        return true;
    }
}
