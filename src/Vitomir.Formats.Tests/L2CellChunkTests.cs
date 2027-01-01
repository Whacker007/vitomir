// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;

namespace Vitomir.Formats.Tests;

/// <summary>
/// A cell level's chunks (Vitomir's own): <c>COLL</c>, <c>LITE</c>,
/// <c>MESH</c> and <c>NAVM</c> come back from their bytes as they went in, and a collision chunk whose
/// tree or triangles point outside it, or of a version this build does not know, is refused.
/// </summary>
public class L2CellChunkTests
{
    static L2Collision Tiny() => new()
    {
        Vertices = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 2)],
        Indices = [0, 1, 2, 0, 2, 3],
        Surfaces = [L2Surface.Solid | L2Surface.Walk, L2Surface.Solid],
        Materials = [0, 3],
        Nodes = [new(new(0, 0, 0), new(1, 1, 2), 2, 0), new(new(0, 0, 0), new(1, 1, 0), 0, 1), new(new(0, 0, 0), new(1, 1, 2), 1, 1)],
    };

    [Fact]
    public void A_collision_chunk_comes_back_triangle_for_triangle_and_node_for_node()
    {
        var back = L2Collision.Decode(Tiny().Encode());
        Assert.Equal(Tiny().Vertices, back.Vertices);
        Assert.Equal(Tiny().Indices, back.Indices);
        Assert.Equal(Tiny().Surfaces, back.Surfaces);
        Assert.Equal(Tiny().Materials, back.Materials);
        Assert.Equal(Tiny().Nodes, back.Nodes);
        Assert.Equal(2, back.Triangles);
    }

    [Fact]
    public void A_collision_chunk_that_points_outside_itself_or_is_from_the_future_is_refused()
    {
        var wrongVertex = Tiny();
        var bad = new L2Collision { Vertices = wrongVertex.Vertices, Indices = [0, 1, 9, 0, 2, 3], Surfaces = wrongVertex.Surfaces,
                                    Materials = wrongVertex.Materials, Nodes = wrongVertex.Nodes };
        Assert.Throws<NodFormatException>(() => L2Collision.Decode(bad.Encode()));
        var wrongNode = new L2Collision { Vertices = wrongVertex.Vertices, Indices = wrongVertex.Indices, Surfaces = wrongVertex.Surfaces,
                                          Materials = wrongVertex.Materials, Nodes = [new(Vector3.Zero, Vector3.One, 0, 5)] };
        Assert.Throws<NodFormatException>(() => L2Collision.Decode(wrongNode.Encode()));
        var future = Tiny().Encode() with { Version = 2 };
        Assert.Throws<NodFormatException>(() => L2Collision.Decode(future));
    }

    [Fact]
    public void Lights_a_mesh_reference_and_a_navigation_tile_come_back_as_written()
    {
        var lights = new List<L2Light> { new("torch00", L2Light.Point, new(1, 2, 3), new(1, 0.5f, 0.25f), 2, 8), new("", 0, default, default, 0, 0) };
        Assert.Equal(lights, L2LightChunk.Decode(L2LightChunk.Encode(lights)));
        // Lights that all cast shadows keep version 1 and its bytes; a candle that casts none makes it version 2.
        Assert.Equal(L2LightChunk.Version1, L2LightChunk.Encode(lights).Version);
        // The count, then each light: its name (two bytes and its letters), kind, position and color, intensity and range.
        Assert.Equal(4 + (2 + 7 + 4 + 24 + 8) + (2 + 0 + 4 + 24 + 8), L2LightChunk.Encode(lights).Payload.Length);
        var candles = new List<L2Light> { lights[0], new("candle01", L2Light.Point, new(4, 5, 6), new(1, 0.8f, 0.5f), 0.3f, 2, Shadows: false) };
        var written = L2LightChunk.Encode(candles);
        Assert.Equal(L2LightChunk.Version2, written.Version);
        Assert.Equal(candles, L2LightChunk.Decode(written));
        // A lamp whose own chains and bowl cast none of its shadow (a clearance) makes it version 3: the flags, then the meters.
        var lamps = new List<L2Light> { lights[0], candles[1], new("lamp02", L2Light.Point, new(7, 8, 9), new(1, 0.7f, 0.4f), 1.2f, 6, Clear: 0.15f) };
        var clear = L2LightChunk.Encode(lamps);
        Assert.Equal(L2LightChunk.Version3, clear.Version);
        Assert.Equal(lamps, L2LightChunk.Decode(clear));
        Assert.Equal(written.Payload.Length + (2 + 6 + 4 + 24 + 8 + 4) + 3 * 4, clear.Payload.Length);
        // A flame of its own size (its shadow's softness) makes it version 4: the flags, the clearance, then the size.
        var sized = new List<L2Light> { lights[0], candles[1], lamps[2], new("cresset03", L2Light.Point, new(1, 1, 4), new(1, 0.6f, 0.3f), 2.5f, 9, Size: 0.25f) };
        var withSize = L2LightChunk.Encode(sized);
        Assert.Equal(L2LightChunk.Version4, withSize.Version);
        Assert.Equal(sized, L2LightChunk.Decode(withSize));
        Assert.Equal(clear.Payload.Length + (2 + 9 + 4 + 24 + 8 + 4 + 4) + 4 * 4, withSize.Payload.Length);   // the new light, then each one's size
        // Version 5: a wall torch's clearance's plane (the wall it is fixed to), written for every light once one has it.
        List<L2Light> planed = [.. sized, new("walltorch04", L2Light.Point, new(2, 3, 1.8f), new(1, 0.6f, 0.3f), 2f, 8, Clear: 0.84f, Size: 0.05f,
                                              ClearPlane: new Vector4(0, 1, 0, -3.42f))];
        var withPlane = L2LightChunk.Encode(planed);
        Assert.Equal(L2LightChunk.Version5, withPlane.Version);
        Assert.Equal(planed, L2LightChunk.Decode(withPlane));
        Assert.Equal(withSize.Payload.Length + (2 + 11 + 4 + 24 + 8 + 4 + 4 + 4) + 5 * 16, withPlane.Payload.Length);
        Assert.Equal([false, false, false, false, true], L2LightChunk.Decode(withPlane).Select(l => l.HasClearPlane));
        Assert.Throws<NodFormatException>(() => L2LightChunk.Decode(written with { Version = 5 }));

        var mesh = new L2Mesh { Asset = "assets/street.glb", Draws = [new("glb_ground", 100, new(-1, -2, -3), new(4, 5, 6))] };
        var meshBack = L2Mesh.Decode(mesh.Encode());
        Assert.Equal(mesh.Asset, meshBack.Asset);
        Assert.Equal(mesh.Draws, meshBack.Draws);

        var nav = new L2NavMesh { AgentRadius = 0.25f, AgentHeight = 1.7f, AgentClimb = 0.4f, MaxSlope = 45, CellSize = 0.15f, CellHeight = 0.05f, Tile = [1, 2, 3, 4, 5] };
        var navBack = L2NavMesh.Decode(nav.Encode());
        Assert.Equal((nav.AgentRadius, nav.AgentHeight, nav.AgentClimb, nav.MaxSlope, nav.CellSize, nav.CellHeight),
                     (navBack.AgentRadius, navBack.AgentHeight, navBack.AgentClimb, navBack.MaxSlope, navBack.CellSize, navBack.CellHeight));
        Assert.Equal(nav.Tile, navBack.Tile);
    }
}
