// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Classic;
using Vitomir.Formats;

namespace Vitomir.Modules.Classic.Tests;

/// <summary>
/// The Overlays page's regions (the developer window, Vitomir's own): a region's brush is drawn by its outline, the edges where its faces
/// turn or where only one face has the edge, never the diagonals that split a flat face into triangles.
/// </summary>
public sealed class RegionOverlayTests
{
    static NsdBrushModel Brush(Vector3[] corners, ushort[] faces) => new()
    {
        Vertices = [.. corners.Select(c => new NodVertex(c, Vector3.UnitZ, Vector2.Zero, 1f, 0))],
        Indices = faces,
        Groups = [new NodMeshGroup(0, new byte[12], faces.Length / 3, corners.Length, corners.Length, 0, 0, 0)],
        BoundsMin = corners.Aggregate(Vector3.Min),
        BoundsMax = corners.Aggregate(Vector3.Max),
    };

    [Fact]
    public void A_box_brush_is_drawn_by_its_twelve_edges()
    {
        Vector3[] c = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)];
        ushort[] faces =
        [
            0, 2, 1, 0, 3, 2,   // bottom
            4, 5, 6, 4, 6, 7,   // top
            0, 1, 5, 0, 5, 4,   // front
            1, 2, 6, 1, 6, 5,   // right
            2, 3, 7, 2, 7, 6,   // back
            3, 0, 4, 3, 4, 7,   // left
        ];
        var edges = ClassicGame.HullEdges(Brush(c, faces));
        Assert.Equal(12, edges.Length);
        // Every edge runs along one axis: no face's diagonal.
        Assert.All(edges, e => Assert.Equal(2, new[] { e.Item1.X == e.Item2.X, e.Item1.Y == e.Item2.Y, e.Item1.Z == e.Item2.Z }.Count(same => same)));
    }

    [Fact]
    public void An_open_quad_is_drawn_by_its_four_sides()
    {
        Vector3[] c = [new(0, 0, 0), new(2, 0, 0), new(2, 3, 0), new(0, 3, 0)];
        var edges = ClassicGame.HullEdges(Brush(c, [0, 1, 2, 0, 2, 3]));
        Assert.Equal(4, edges.Length);
    }
}
