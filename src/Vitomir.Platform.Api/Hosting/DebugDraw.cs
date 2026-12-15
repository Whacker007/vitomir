// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Hosting;

/// <summary>
/// Drawing in the world for the developer window (through the services door, in developer mode
/// only): lines and labels in the drawing game's own world space, for one frame. Anything can add them (a game's overlays, a
/// modder's module, a page's row). The game that draws the frame takes them after drawing its world and draws them over the
/// picture (the Classic game projects them with the camera it drew with); then they are gone. To keep a line on screen, add it
/// every frame. Colors are red, green, blue and alpha from 0 to 1.
/// </summary>
[Preview]
public interface IDebugDraw
{
    /// <summary>Draws a line from <paramref name="from"/> to <paramref name="to"/> this frame.</summary>
    void Line(Vector3 from, Vector3 to, Vector4 colour);

    /// <summary>Draws text centered on <paramref name="at"/> this frame.</summary>
    void Label(Vector3 at, string text, Vector4 colour);
}

/// <summary>One line of a frame's drawing in the world.</summary>
[Preview]
public readonly record struct DebugLine(Vector3 From, Vector3 To, Vector4 Colour);

/// <summary>One label of a frame's drawing in the world.</summary>
[Preview]
public readonly record struct DebugLabel(Vector3 At, string Text, Vector4 Colour);

/// <summary>
/// A frame's drawing in the world (the program's <see cref="IDebugDraw"/>): what was added since the drawing game last took it. At
/// most <see cref="MostLines"/> lines and <see cref="MostLabels"/> labels per frame; anything beyond that is skipped and counted
/// (<see cref="Dropped"/>), so an overlay drawn over a whole level can't stall the frame.
/// </summary>
[Preview]
public sealed class DebugDrawList : IDebugDraw
{
    /// <summary>The most lines per frame (more than any overlay a page offers needs: the navigation mesh within reach is about 20,000).</summary>
    public const int MostLines = 100_000;

    /// <summary>The most labels per frame.</summary>
    public const int MostLabels = 2_000;

    readonly List<DebugLine> lines = [];
    readonly List<DebugLabel> labels = [];

    /// <summary>The lines added since the last <see cref="Clear"/>.</summary>
    public IReadOnlyList<DebugLine> Lines => lines;

    /// <summary>The labels added since the last <see cref="Clear"/>.</summary>
    public IReadOnlyList<DebugLabel> Labels => labels;

    /// <summary>The lines and labels skipped since the last <see cref="Clear"/> (beyond <see cref="MostLines"/> or <see cref="MostLabels"/>).</summary>
    public int Dropped { get; private set; }

    /// <inheritdoc/>
    public void Line(Vector3 from, Vector3 to, Vector4 colour)
    {
        if (lines.Count >= MostLines) { Dropped++; return; }
        lines.Add(new DebugLine(from, to, colour));
    }

    /// <inheritdoc/>
    public void Label(Vector3 at, string text, Vector4 colour)
    {
        if (labels.Count >= MostLabels) { Dropped++; return; }
        labels.Add(new DebugLabel(at, text ?? "", colour));
    }

    /// <summary>Clears everything added (called by the drawing game once it has drawn them).</summary>
    public void Clear()
    {
        lines.Clear();
        labels.Clear();
        Dropped = 0;
    }
}

/// <summary>Shapes drawn with <see cref="IDebugDraw"/> lines: a box, a circle, a sphere, a cylinder, a closed outline, a cross.</summary>
[Preview]
public static class DebugDrawShapes
{
    /// <summary>Draws a box's twelve edges, from its smallest corner to its largest, rotated and placed by <paramref name="transform"/> (none: as given).</summary>
    public static void Box(this IDebugDraw draw, Vector3 min, Vector3 max, Vector4 colour, Matrix4x4? transform = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        Span<Vector3> c = stackalloc Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
            c[i] = transform is { } t ? Vector3.Transform(corner, t) : corner;
        }
        for (int i = 0; i < 8; i++)
            for (int bit = 1; bit < 8; bit <<= 1)
                if ((i & bit) == 0) draw.Line(c[i], c[i | bit], colour);
    }

    /// <summary>Draws a circle of <paramref name="radius"/> around <paramref name="centre"/>, perpendicular to <paramref name="axis"/>, in <paramref name="segments"/> lines.</summary>
    public static void Circle(this IDebugDraw draw, Vector3 centre, float radius, Vector3 axis, Vector4 colour, int segments = 24)
    {
        ArgumentNullException.ThrowIfNull(draw);
        segments = Math.Max(3, segments);
        var n = axis.LengthSquared() > 1e-12f ? Vector3.Normalize(axis) : Vector3.UnitZ;
        var u = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
        var v = Vector3.Cross(n, u);
        var last = centre + u * radius;
        for (int i = 1; i <= segments; i++)
        {
            float a = i * MathF.Tau / segments;
            var next = centre + (u * MathF.Cos(a) + v * MathF.Sin(a)) * radius;
            draw.Line(last, next, colour);
            last = next;
        }
    }

    /// <summary>Draws a sphere as its three great circles, perpendicular to the axes.</summary>
    public static void Sphere(this IDebugDraw draw, Vector3 centre, float radius, Vector4 colour, int segments = 24)
    {
        draw.Circle(centre, radius, Vector3.UnitZ, colour, segments);
        draw.Circle(centre, radius, Vector3.UnitX, colour, segments);
        draw.Circle(centre, radius, Vector3.UnitY, colour, segments);
    }

    /// <summary>Draws an upright cylinder standing on <paramref name="foot"/>: its two rims along <paramref name="up"/> and four sides.</summary>
    public static void Cylinder(this IDebugDraw draw, Vector3 foot, float radius, float height, Vector3 up, Vector4 colour, int segments = 16)
    {
        ArgumentNullException.ThrowIfNull(draw);
        var n = up.LengthSquared() > 1e-12f ? Vector3.Normalize(up) : Vector3.UnitZ;
        var top = foot + n * height;
        draw.Circle(foot, radius, n, colour, segments);
        draw.Circle(top, radius, n, colour, segments);
        var u = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
        var v = Vector3.Cross(n, u);
        foreach (var side in (ReadOnlySpan<Vector3>)[u, v, -u, -v])
            draw.Line(foot + side * radius, top + side * radius, colour);
    }

    /// <summary>Draws a closed outline through <paramref name="corners"/>, joining the last back to the first.</summary>
    public static void Outline(this IDebugDraw draw, ReadOnlySpan<Vector3> corners, Vector4 colour)
    {
        ArgumentNullException.ThrowIfNull(draw);
        for (int i = 0; i < corners.Length; i++)
            draw.Line(corners[i], corners[(i + 1) % corners.Length], colour);
    }

    /// <summary>Draws a small cross of three lines along the axes, <paramref name="size"/> across, at <paramref name="at"/>.</summary>
    public static void Cross(this IDebugDraw draw, Vector3 at, float size, Vector4 colour)
    {
        ArgumentNullException.ThrowIfNull(draw);
        float h = size / 2f;
        draw.Line(at - new Vector3(h, 0, 0), at + new Vector3(h, 0, 0), colour);
        draw.Line(at - new Vector3(0, h, 0), at + new Vector3(0, h, 0), colour);
        draw.Line(at - new Vector3(0, 0, h), at + new Vector3(0, 0, h), colour);
    }
}
