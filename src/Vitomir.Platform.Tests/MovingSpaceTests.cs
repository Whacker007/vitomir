// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Tests;

/// <summary>
/// <b>A level's moving parts are solid where they are</b> (Vitomir's own; a request of the levels'): a floor, a door's leaf one meter
/// wide turning a quarter about its hinge, and a lid lying over a hole. Shut, the leaf stops a ray and a body walking through the
/// doorway, and pushes out a body standing in it; open, both go through, and it stops what comes at it where it now stands, the moment
/// the world has moved it. Its triangles are numbered after the level's, solid and not walked on, of its part's material, never
/// climbed; the lid is a floor a body stands on over the level's own. A game asks whether a body is in the way of a part's next pose.
/// </summary>
public class MovingSpaceTests
{
    static float[] Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
        [a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.X, c.Y, c.Z, a.X, a.Y, a.Z, c.X, c.Y, c.Z, d.X, d.Y, d.Z];

    static float[] Turning(float quarter)
    {
        var poses = new List<float>();
        for (int i = 0; i <= 30; i++)
        {
            var m = Matrix4x4.CreateRotationZ(i / 30f * quarter);
            poses.AddRange([m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, m.M41, m.M42, m.M43]);
        }
        return [.. poses];
    }

    /// <summary>A floor at 0 (with a hole from 3 to 4 along X), a leaf from the hinge at the origin to (1, 0), two meters tall, and a lid over the hole at 0.1.</summary>
    static (MovingSpace Space, LevelMovers Movers, int LevelTriangles) Make()
    {
        Vector3[] v = [new(-5, -5, 0), new(3, -5, 0), new(3, 5, 0), new(-5, 5, 0), new(4, -5, 0), new(8, -5, 0), new(8, 5, 0), new(4, 5, 0)];
        var level = CollisionWorld.FromTriangles(v, [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7]);
        var leaf = new SpaceMoverPart(0, "leaf", [Turning(MathF.PI / 2)], Quad(new(0, 0, 0), new(1, 0, 0), new(1, 0, 2), new(0, 0, 2))) { Material = 7 };
        var lid = new SpaceMoverPart(1, "lid", [Turning(0)], Quad(new(3, -1, 0.1f), new(4, -1, 0.1f), new(4, 1, 0.1f), new(3, 1, 0.1f)));
        var movers = new LevelMovers(
            [new SpaceMover("door", "turn", ["shut", "open"], "shut", "shut", "shut") { Clips = [new SpaceMoverClip("open", "shut", "open", 1f)], Parts = [0] },
             new SpaceMover("lid", "turn", ["shut", "open"], "shut", "shut", "shut") { Clips = [new SpaceMoverClip("open", "shut", "open", 1f)], Parts = [1] }],
            [leaf, lid]);
        movers.Start(night: false);
        return (new MovingSpace(level, movers), movers, ((ISpace)level).Triangles);
    }

    [Fact]
    public void A_shut_leaf_stops_a_ray_and_its_triangles_are_numbered_after_the_levels()
    {
        var (space, _, levelTriangles) = Make();
        ISpace s = space;
        Assert.Equal(levelTriangles + 4, s.Triangles);
        var hit = s.Ray(new Vector3(0.5f, -1, 1), Vector3.UnitY, 5f);
        Assert.NotNull(hit);
        Assert.Equal(1f, hit.Value.Distance, 4);
        Assert.Equal(0, space.PartOf(hit.Value.Triangle));
        Assert.InRange(hit.Value.Triangle, space.FirstTriangle(0), space.FirstTriangle(0) + 1);
        Assert.Equal(-1, space.PartOf(0));
        Assert.Equal(7, s.Material(hit.Value.Triangle));
        Assert.Equal(SpaceSurface.Solid, s.Surface(hit.Value.Triangle) & (SpaceSurface.Solid | SpaceSurface.Walk));
        Assert.Equal(1f, MathF.Abs(s.Normal(hit.Value.Triangle).Y), 4);
        Assert.True(s.NoClimb(hit.Value.Triangle, hit.Value.Point));
        Assert.False(s.NoStand(hit.Value.Triangle));
        Assert.Equal(ushort.MaxValue, s.Material(space.FirstTriangle(1)));                    // the lid's stuff is not known
        Assert.Null(s.Ray(new Vector3(2f, -1, 1), Vector3.UnitY, 5f));                         // past the leaf's end: nothing
    }

    [Fact]
    public void Open_the_leaf_lets_a_body_through_the_doorway_and_stops_what_comes_at_it_where_it_stands_now()
    {
        var (space, movers, _) = Make();
        ISpace s = space;
        var body = Capsule.OfBody(new Vector3(0.5f, -1.5f, 0.01f), 0.3f, 1.8f);
        var shut = s.CapsuleSweep(body, Vector3.UnitY, 3f);
        Assert.NotNull(shut);
        Assert.Equal(1.2f, shut.Value.Distance, 2);                                            // its front 0.3 m short of the leaf
        movers.Work(0, "open", 0);
        movers.Step(0.5f, 15);                                                                 // half way: a leaf at 45° across the way
        Assert.NotNull(s.CapsuleSweep(body, Vector3.UnitY, 3f));
        movers.Step(0.6f, 33);                                                                 // open: the leaf along +Y from the hinge
        Assert.Equal("open", movers.StateName(0));
        Assert.Null(s.CapsuleSweep(body with { Lower = body.Lower + new Vector3(0.1f, 0, 0) }, Vector3.UnitY, 3f));
        var side = s.Ray(new Vector3(-1, 0.5f, 1), Vector3.UnitX, 5f);
        Assert.NotNull(side);
        Assert.Equal(1f, side.Value.Distance, 4);
        Assert.Equal(1f, MathF.Abs(s.Normal(side.Value.Triangle).X), 4);
    }

    [Fact]
    public void A_body_in_a_shut_leaf_is_pushed_out_and_a_lid_is_a_floor_over_the_levels_own()
    {
        var (space, _, _) = Make();
        ISpace s = space;
        var inside = Capsule.OfBody(new Vector3(0.5f, 0.1f, 0.01f), 0.3f, 1.8f);
        Assert.True(s.Penetration(inside, SpaceSurface.Solid, out int deepest) > 0.1f);
        Assert.Equal(0, space.PartOf(deepest));
        var pushed = inside;
        var moved = s.Depenetrate(ref pushed, 0.01f);
        Assert.True(moved.Y > 0.15f, $"pushed {moved}");
        Assert.Equal(0f, s.Penetration(pushed, SpaceSurface.Solid, out _), 3);
        // The lid: walked on (it faces up), the floor nearest the height asked about.
        Assert.Equal(0.1f, s.Floor(3.5f, 0f, 0.5f, 1f)!.Value, 4);
        Assert.Equal(0f, s.Floor(2f, 0f, 0.5f, 1f)!.Value, 4);
        Assert.Equal(SpaceSurface.Walk, s.Surface(space.FirstTriangle(1)) & SpaceSurface.Walk);
    }

    [Fact]
    public void A_game_is_told_whether_a_body_is_in_the_way_of_a_parts_next_pose()
    {
        var (space, movers, _) = Make();
        var inTheArc = Capsule.OfBody(new Vector3(0.6f, 0.6f, 0.01f), 0.3f, 1.8f);            // where the leaf passes as it opens
        var clear = Capsule.OfBody(new Vector3(-1.5f, 1.5f, 0.01f), 0.3f, 1.8f);
        movers.Work(0, "open", 0);
        var halfway = movers.PoseIfAt(0, 0.5f);
        Assert.True(space.PartMeets(0, halfway, inTheArc));
        Assert.False(space.PartMeets(0, halfway, clear));
        Assert.False(space.PartMeets(0, Matrix4x4.Identity, inTheArc));                        // shut, it is clear of the body
        Assert.False(space.PartMeets(1, Matrix4x4.Identity, inTheArc));
    }
}
