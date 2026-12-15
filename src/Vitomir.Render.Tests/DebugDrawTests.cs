// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Classic;
using Vitomir.Platform.Hosting;

namespace Vitomir.Render.Tests;

/// <summary>
/// The developer window's drawing in the world (IDebugDraw): the shapes' lines, the frame's most, and the Classic game's projection of
/// a line, cut where it passes behind the eye and at the world's rows. None needs a GPU.
/// </summary>
public class DebugDrawTests
{
    static readonly Vector4 White = Vector4.One;

    [Fact]
    public void The_shapes_are_the_lines_they_should_be_and_a_frame_keeps_at_most_its_most()
    {
        var list = new DebugDrawList();
        list.Box(Vector3.Zero, Vector3.One, White);
        Assert.Equal(12, list.Lines.Count);                                       // a box's twelve edges
        Assert.All(list.Lines, l => Assert.Equal(1f, Vector3.Distance(l.From, l.To), 3));
        list.Clear();
        list.Box(Vector3.Zero, Vector3.One, White, Matrix4x4.CreateTranslation(10, 0, 0));
        Assert.All(list.Lines, l => Assert.InRange(l.From.X, 10f, 11f));          // turned and placed
        list.Clear();
        list.Circle(new Vector3(5, 5, 5), 2f, Vector3.UnitZ, White, 12);
        Assert.Equal(12, list.Lines.Count);
        Assert.All(list.Lines, l => Assert.Equal(2f, Vector3.Distance(l.From, new Vector3(5, 5, 5)), 3));
        Assert.All(list.Lines, l => Assert.Equal(5f, l.From.Z, 3));               // square to its axis
        list.Clear();
        list.Cylinder(Vector3.Zero, 1f, 3f, Vector3.UnitZ, White, 8);
        Assert.Equal(8 + 8 + 4, list.Lines.Count);
        list.Clear();
        list.Outline([Vector3.Zero, Vector3.UnitX, Vector3.UnitY], White);
        Assert.Equal(3, list.Lines.Count);
        Assert.Equal(Vector3.Zero, list.Lines[^1].To);                             // closed
        list.Label(Vector3.Zero, "here", White);
        Assert.Single(list.Labels);
        list.Clear();
        for (int i = 0; i < DebugDrawList.MostLines + 5; i++) list.Line(Vector3.Zero, Vector3.One, White);
        Assert.Equal((DebugDrawList.MostLines, 5), (list.Lines.Count, list.Dropped));
        list.Clear();
        Assert.Equal((0, 0, 0), (list.Lines.Count, list.Labels.Count, list.Dropped));
    }

    [Fact]
    public void A_line_is_cut_where_it_passes_behind_the_eye_and_at_the_world_s_rows()
    {
        // Looking along +Y from the origin, Z up, onto a picture of 1280 by 720.
        var view = Matrix4x4.CreateLookAt(Vector3.Zero, new Vector3(0, 1, 0), Vector3.UnitZ);
        var vp = view * Matrix4x4.CreatePerspectiveFieldOfView(1f, 16f / 9f, 1f, 5000f);
        // Ahead, crossing the middle: drawn, through the center.
        Assert.True(DebugDrawLayer.Segment(new Vector3(-50, 500, 0), new Vector3(50, 500, 0), vp, 1280, 720, out var a, out var b));
        Assert.InRange((a.Y + b.Y) / 2f, 355f, 365f);
        Assert.True(a.X < 640f && b.X > 640f);
        // From ahead to behind the eye: cut, not thrown to a plausible place; both ends in the picture.
        Assert.True(DebugDrawLayer.Segment(new Vector3(0, 500, -20), new Vector3(0, -500, -20), vp, 1280, 720, out a, out b));
        foreach (var p in (ReadOnlySpan<Vector2>)[a, b])
        {
            Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y));
            Assert.InRange(p.X, 0f, 1280f);
            Assert.InRange(p.Y, 0f, 720f);
        }
        // Wholly behind, or wholly off to one side: nothing.
        Assert.False(DebugDrawLayer.Segment(new Vector3(-50, -500, 0), new Vector3(50, -500, 0), vp, 1280, 720, out _, out _));
        Assert.False(DebugDrawLayer.Segment(new Vector3(9000, 500, 0), new Vector3(9500, 500, 0), vp, 1280, 720, out _, out _));
        // Across the whole width and beyond: cut at the picture's sides.
        Assert.True(DebugDrawLayer.Segment(new Vector3(-5000, 500, 0), new Vector3(5000, 500, 0), vp, 1280, 720, out a, out b));
        Assert.Equal(0f, MathF.Min(a.X, b.X), 2);
        Assert.Equal(1280f, MathF.Max(a.X, b.X), 2);
        // With the world in the top 600 rows (the status bar below), a line down through the bar stops at row 600.
        Assert.True(DebugDrawLayer.Segment(new Vector3(0, 500, 0), new Vector3(0, 500, -5000), vp, 1280, 600, out a, out b));
        Assert.Equal(600f, MathF.Max(a.Y, b.Y), 2);
    }
}
