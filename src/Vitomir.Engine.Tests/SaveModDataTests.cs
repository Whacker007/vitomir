// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Save;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **What a mod's scripts change that a save must keep** (1.2.0, found by the story sweep's save check over Age of
/// Redemption's 124 scenes): a body a script resized (1.1's thing record keeps the whole collision block, radius and height
/// with the shape), and a thing of the place riding a party member (1.1 keeps the party in the place's own list, so such a
/// link is one like any other). Each is saved, written, read and loaded as the game does it (<see cref="SaveTests"/>).
/// </summary>
public partial class SaveTests
{
    [Fact]
    public void A_body_a_script_resized_comes_back_that_size_and_one_it_did_not_as_built()
    {
        using var files = Install.Open();
        var g = Start(files);
        var resized = g.Place.Things.First(t => t.Actor is not null && !ReferenceEquals(t, g.Place.Player!.Thing));
        var left = g.Place.Things.First(t => t.Actor is not null && !ReferenceEquals(t, g.Place.Player!.Thing) && !ReferenceEquals(t, resized));
        float leftRadius = left.Radius, leftHeight = left.Height;
        // What `SetCollideRadius` and `SetCollideHeight` do.
        resized.Radius = 7.5f;
        resized.Height = 11f;
        resized.BodySizeSet = true;
        string resizedId = ThingIds.Of(g.Place, resized)!, leftId = ThingIds.Of(g.Place, left)!;

        var save = SaveCapture.Take(g.Place, g.Session);
        var world = save.World[save.Header.Location];
        Assert.Equal(7.5f, world.Things[resizedId].CollideRadius);
        Assert.Equal(11f, world.Things[resizedId].CollideHeight);
        Assert.Null(world.Things[leftId].CollideRadius);                 // as built: nothing written

        var back = Load(files, SaveArchive.Read(Write(save))).Place;
        var again = back.Things.Single(t => ThingIds.Of(back, t) == resizedId);
        Assert.Equal((7.5f, 11f, true), (again.Radius, again.Height, again.BodySizeSet));
        var other = back.Things.Single(t => ThingIds.Of(back, t) == leftId);
        Assert.Equal((leftRadius, leftHeight, false), (other.Radius, other.Height, other.BodySizeSet));
    }

    [Fact]
    public void A_thing_of_the_place_riding_a_party_member_is_still_riding_after_a_load()
    {
        using var files = Install.Open();
        var g = Start(files);
        var christof = g.Place.Player!.Thing;
        var rider = g.Place.Place("potionHealth", christof.Position + new Vector3(0, 0, 40), Vector3.Zero, christof.Sector)!;
        Assert.True(Attachments.Attach(christof, rider, -1, new Vector3(0, 0, 40), Matrix4x4.Identity, 1));
        string riderId = ThingIds.Of(g.Place, rider)!;

        var save = SaveCapture.Take(g.Place, g.Session);
        Assert.Contains(save.Party.Members[0].Attachments ?? [], a => a.Child == riderId);

        var back = Load(files, SaveArchive.Read(Write(save))).Place;
        var lead = back.Player!.Thing;
        var riding = Assert.Single(lead.Attachments, a => ThingIds.Of(back, a.Child) == riderId);
        Assert.Same(lead, riding.Child.AttachedTo);
    }
}
