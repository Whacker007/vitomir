// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Render.Tests;

/// <summary>
/// The rooms in the light probes (Vitomir's own; <see cref="ModernProbeRoom"/>):
/// a surface inside an interior reads the probes where all eight round the point stand in the
/// room's own air, a surface in the street is left alone, and the doorway's reveals slide from one to the other.
/// The shader's <c>ProbeRoomPoint</c> is the same arithmetic.
/// </summary>
public class ModernProbeRoomTests
{
    const float Spacing = 1.5f;

    /// <summary>A room 8 m by 6 m by 5 m with its corner at (10, 20, 0), square to the grid.</summary>
    static readonly ModernProbeRoom Square = new(new Vector3(10, 20, 0), 0f, new Vector3(8, 6, 5));

    [Fact]
    public void A_levels_interiors_are_its_rooms_and_other_areas_are_not()
    {
        var areas = new List<L2Area>
        {
            new() { Name = "smithy", Kind = L2Area.Interior, Box = new L2AreaBox { Origin = [10, 20, 0], RotZ = 0.5f, Size = [8, 6, 5] } },
            new() { Name = "market", Kind = "sound", Box = new L2AreaBox { Origin = [0, 0, 0], Size = [40, 40, 10] } },
        };
        var room = Assert.Single(ModernProbeRoom.From(areas));
        Assert.Equal((new Vector3(10, 20, 0), 0.5f, new Vector3(8, 6, 5)), (room.Origin, room.RotZ, room.Size));
        Assert.Empty(ModernProbeRoom.From(null));
        var many = Enumerable.Range(0, 25).Select(i => new L2Area { Name = $"r{i}", Box = new L2AreaBox { Origin = [i * 10, 0, 0], Size = [4, 4, 3] } }).ToList();
        Assert.Equal(25, ModernProbeRoom.From(many).Count);                  // every interior (a church has two dozen)
        Assert.Equal("smithy", ModernProbeRoom.From(areas)[0].Name);
    }

    /// <summary>
    /// The rooms a frame carries are those nearest the eye: with only a level's first four carried, St Thomas'
    /// north aisle (its eighth interior) read the street's probes through its 1.2 m wall, a lit strip along the wall's foot.
    /// </summary>
    [Fact]
    public void The_frame_carries_the_rooms_nearest_the_eye_and_the_first_holding_a_surface_takes_it()
    {
        var rooms = Enumerable.Range(0, 25).Select(i => new ModernProbeRoom(new Vector3(i * 10, 0, 0), 0f, new Vector3(4, 4, 3), $"r{i}")).ToList();
        var eye = new Vector3(201, 1, 1);                                         // inside r20
        var near = ModernProbeRoom.Nearest(rooms, eye);
        Assert.Equal(ModernProbeRoom.Most, near.Count);
        Assert.Equal(["r20", "r19", "r21"], near.Take(3).Select(r => r.Name));      // nearest first; of two as near, the level's order
        Assert.DoesNotContain(near, r => r.Name == "r0");
        Assert.Equal(0f, rooms[20].Distance(eye));
        Assert.Equal(6f, rooms[21].Distance(new Vector3(204, 1, 1)), 4);           // r21 from 210: 6 m

        // A floor by r20's wall reads inside r20; the street beside it is left alone.
        var floor = new Vector3(200.1f, 2f, 0f);
        var read = ModernProbeRoom.ReadThrough(near, floor, floor + new Vector3(0, 0, 0.75f), Spacing, out int which);
        Assert.Equal("r20", near[which].Name);
        Assert.Equal(new Vector3(201.5f, 2f, 1.5f), read);
        var street = new Vector3(196f, 2f, 0f);
        Assert.Equal(street + Vector3.UnitZ, ModernProbeRoom.ReadThrough(near, street, street + Vector3.UnitZ, Spacing, out which));
        Assert.Equal(-1, which);

        // Nested boxes (an aisle inside its nave's): the first carried that holds the surface takes it.
        var nave = new ModernProbeRoom(new Vector3(0, 0, 0), 0f, new Vector3(20, 40, 18), "nave");
        var aisle = new ModernProbeRoom(new Vector3(14, 0, 0), 0f, new Vector3(6, 40, 7), "aisle");
        var inAisle = new Vector3(19.9f, 10f, 0.1f);
        ModernProbeRoom.ReadThrough([nave, aisle], inAisle, inAisle + new Vector3(0, 0, 0.75f), Spacing, out which);
        Assert.Equal(0, which);
        Assert.True(aisle.Holds(inAisle) && nave.Holds(inAisle));
    }

    [Fact]
    public void A_floor_at_a_walls_foot_reads_a_whole_spacing_inside_the_room()
    {
        // The floor 10 cm from the wall at x = 10, read half a spacing up: without the room it would stand between
        // a probe in the street and one indoors.
        var surface = new Vector3(10.1f, 23f, 0f);
        var read = Square.Read(surface, surface + new Vector3(0, 0, 0.75f), Spacing);
        Assert.Equal(new Vector3(11.5f, 23f, 1.5f), read);
        // Every probe round the read point (the grid's cell it is in, wherever the grid's lines fall) is in the box.
        foreach (float phase in new[] { 0f, 0.4f, 0.9f, 1.3f })
            for (int axis = 0; axis < 3; axis++)
            {
                float v = read[axis], lo = MathF.Floor((v - phase) / Spacing) * Spacing + phase, hi = lo + Spacing;
                float min = Square.Origin[axis], max = min + Square.Size[axis];
                Assert.True(lo >= min - 1e-4f && (hi <= max + 1e-4f || v == lo), $"axis {axis}, phase {phase}: {lo}..{hi} outside {min}..{max}");
            }
    }

    [Fact]
    public void The_middle_of_a_room_reads_where_it_is_and_the_street_is_left_alone()
    {
        var middle = new Vector3(14f, 23f, 2.5f);
        Assert.Equal(middle + new Vector3(0, 0.75f, 0), Square.Read(middle, middle + new Vector3(0, 0.75f, 0), Spacing));
        // The outer face of a 0.42 m wall and the cobbles before it: outside the rise, untouched.
        var wall = new Vector3(14f, 19.58f, 1.5f);
        Assert.Equal(wall - new Vector3(0, 0.75f, 0), Square.Read(wall, wall - new Vector3(0, 0.75f, 0), Spacing));
        var street = new Vector3(14f, 17f, 0f);
        Assert.Equal(street + new Vector3(0, 0, 0.75f), Square.Read(street, street + new Vector3(0, 0, 0.75f), Spacing));
    }

    [Fact]
    public void A_floor_over_a_room_and_a_walls_outer_face_within_the_rise_are_the_outsides()
    {
        // The East Gate's winch room (a request of the levels'): its box 3.44 m high from 9 m, the deck over it at 12.5 m, 6 cm above
        // the box's top. The deck faces up, out through the top: it reads the street's probes, half a spacing over it.
        var winch = new ModernProbeRoom(new Vector3(-39f, -317.2f, 9f), 0f, new Vector3(8f, 6.9f, 3.44f), "winch_room");
        var deck = new Vector3(-37.3f, -310.6f, 12.5f);
        var up = deck + new Vector3(0, 0, 0.75f);
        Assert.True(winch.Holds(deck));                                         // within the rise over the box
        Assert.True(winch.FacesOut(deck, Vector3.UnitZ));
        Assert.Equal(up, winch.Read(deck, up, Spacing));
        Assert.Equal(up, ModernProbeRoom.ReadThrough([winch], deck, up, Spacing, out int which));
        Assert.Equal(-1, which);
        // The room's own floor and its ceiling's underside stay the room's; so does the threshold in a doorway (beyond a side
        // face, facing up) and a reveal (facing along the wall).
        var floor = new Vector3(-35f, -314f, 9f);
        Assert.False(winch.FacesOut(floor, Vector3.UnitZ));
        Assert.False(winch.FacesOut(new Vector3(-35f, -314f, 12.44f), -Vector3.UnitZ));
        Assert.False(winch.FacesOut(new Vector3(-35f, -317.3f, 9f), Vector3.UnitZ));
        Assert.False(winch.FacesOut(new Vector3(-35f, -317.3f, 10f), Vector3.UnitX));
        // A wall's outer face within the rise, facing out; a ceiling under the room, facing down out of its floor.
        Assert.True(winch.FacesOut(new Vector3(-35f, -317.3f, 10f), -Vector3.UnitY));
        Assert.True(winch.FacesOut(new Vector3(-35f, -314f, 8.9f), -Vector3.UnitZ));
        // Turned rooms turn the normal with them: half round, the box's top is still up and its foot side is +y.
        var turned = new ModernProbeRoom(new Vector3(0, 0, 0), MathF.PI, new Vector3(4, 4, 3));
        Assert.True(turned.FacesOut(new Vector3(-2f, 0.1f, 1f), Vector3.UnitY));
        Assert.False(turned.FacesOut(new Vector3(-2f, 0.1f, 1f), -Vector3.UnitY));
    }

    [Fact]
    public void A_roofs_outer_face_in_its_rooms_box_is_the_outsides_and_its_underside_reads_under_the_slope()
    {
        // A gallery 6 m square and 11.2 m high under a hip from 5 m up at 45° (a request of the levels': the slopes inside the box).
        var gallery = new ModernProbeRoom(new Vector3(100, 200, 23), 0f, new Vector3(6, 6, 11.2f), "gallery",
                                          new L2AreaRoof { Eaves = 5, Pitch = 45 });
        // The roof's outer face 0.5 m in from the north side, 0.1 m over the slope (5.5 m up there): it faces up and out north.
        var face = new Vector3(103, 205.5f, 23 + 5.6f);
        var outward = Vector3.Normalize(new Vector3(0, 1, 1));
        Assert.True(gallery.Holds(face));
        Assert.True(gallery.FacesOut(face, outward));
        var lifted = face + outward * 0.75f;
        Assert.Equal(lifted, gallery.Read(face, lifted, Spacing));
        // The same roof's underside, 0.1 m under the slope, faces down into the room: the room's, its read point held a spacing
        // under the slope (straight down, by a spacing over the cosine) and inside the sides.
        var under = new Vector3(103, 205.5f, 23 + 5.4f);
        Assert.False(gallery.FacesOut(under, -outward));
        var held = gallery.Read(under, under - outward * 0.75f, Spacing);
        var q = held - gallery.Origin;
        Assert.True(gallery.Roof!.Depth(q, gallery.Size) >= Spacing - 1e-3f, $"held {held}: {gallery.Roof.Depth(q, gallery.Size)} under the slope");
        Assert.InRange(q.Y, Spacing, 6 - Spacing);
        // Without the roof the same point is held only inside the box, under a spacing from the slope: the filter reaches the
        // sky's probes over it.
        var boxed = gallery with { Roof = null };
        Assert.True(gallery.Roof.Depth(boxed.Read(under, under - outward * 0.75f, Spacing) - gallery.Origin, gallery.Size) < Spacing - 0.2f);
        // A point a metre over the slope is a metre outside the room.
        Assert.Equal(1f, gallery.Distance(new Vector3(103, 205.5f, 23 + 5.5f) + outward), 3);
        Assert.False(gallery.Holds(new Vector3(103, 205.5f, 23 + 5.5f) + outward));
    }

    [Fact]
    public void A_doorways_reveal_slides_from_the_streets_point_to_the_rooms()
    {
        // The threshold half way through the wall (0.2 m outside the box, half the rise): half way between.
        var sill = new Vector3(14f, 20f - ModernProbeRoom.Rise / 2, 0f);
        var lifted = sill + new Vector3(0, 0, 0.75f);
        var held = new Vector3(14f, 21.5f, 1.5f);
        var read = Square.Read(sill, lifted, Spacing);
        Assert.Equal(Vector3.Lerp(lifted, held, 0.5f).Y, read.Y, 4);
        Assert.Equal(Vector3.Lerp(lifted, held, 0.5f).Z, read.Z, 4);
        Assert.Equal(held, Square.Read(new Vector3(14f, 20f, 0f), new Vector3(14f, 20f, 0.75f), Spacing));
    }

    [Fact]
    public void A_turned_room_and_a_small_one_keep_their_read_points_inside()
    {
        // Turned half round (the Old Town's smithy): the box runs back from its corner along -x and -y.
        var turned = new ModernProbeRoom(new Vector3(-3.92f, 16.7078f, 0.05f), MathF.PI, new Vector3(8.16f, 6.16f, 5.85f));
        var foot = new Vector3(-8f, 16.6f, 0.05f);                       // the floor just inside the door's wall
        var read = turned.Read(foot, foot + new Vector3(0, 0, 0.75f), Spacing);
        Assert.Equal(-8f, read.X, 3);
        Assert.Equal(16.7078f - 1.5f, read.Y, 3);
        Assert.Equal(1.55f, read.Z, 3);
        // A room narrower than two spacings reads on its middle plane.
        var closet = new ModernProbeRoom(Vector3.Zero, 0f, new Vector3(2f, 2f, 2.4f));
        Assert.Equal(new Vector3(1f, 1f, 1.2f), closet.Read(new Vector3(0.1f, 0.3f, 0f), new Vector3(0.1f, 0.3f, 0.75f), Spacing));
    }
}
