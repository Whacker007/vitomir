// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The developer window's drawing in the world, on the 1.1 look (2.0, Q331; Vitomir's own): the frame's lines and labels (IDebugDraw)
// projected with the camera the world was drawn with and laid onto the finished frame as the diagnostic overlay's flat quads,
// in its plain font, so nothing of it can be taken for the game's own. Drawn through walls (no depth), cut at the eye and at
// the world's rows (the status bar's rows stay the bar's).
using System.Numerics;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Classic;

/// <summary>
/// The frame's drawing in the world (<see cref="DebugDrawList"/>), over the Classic game's picture: the game's own overlays added
/// first (<see cref="Views"/>), then every line and label projected and laid out, then the list cleared for the next frame.
/// </summary>
public sealed class DebugDrawLayer : IFrameLayer
{
    /// <summary>The frame's lines and labels (the program's, in developer mode; none: nothing is drawn).</summary>
    public DebugDrawList? List { get; set; }

    /// <summary>The game's own overlays, added to the list each frame before it is drawn (the camera the frame was drawn with).</summary>
    public Action<IDebugDraw, FreeCamera>? Views { get; set; }

    /// <summary>How many of the window's rows the world was drawn into, from the top (<see cref="WatchLayer.WorldRows"/>'s reason).</summary>
    public Func<int, int>? WorldRows { get; set; }

    /// <summary>The overlay it lays its quads into (its own: the watch's is laid out apart).</summary>
    public Overlay Overlay { get; } = new();

    /// <summary>The lines drawn in the last frame, and those passed over (past the list's most).</summary>
    public (int Drawn, int Dropped) Last { get; private set; }

    public void Emit(ClassicOver into, int width, int height, ClassicFrame? frame, FreeCamera camera, Simulation sim)
    {
        if (List is not { } list || width <= 0 || height <= 0) return;
        Views?.Invoke(list, camera);
        if (list.Lines.Count == 0 && list.Labels.Count == 0) { Last = (0, list.Dropped); list.Clear(); return; }
        int rows = Math.Clamp(WorldRows?.Invoke(height) ?? height, 1, height);
        var viewProj = camera.View * PlaceFrame.WorldViewport(camera, width, height, rows, camera.Far);
        Overlay.Begin(width, height);
        Overlay.Scale = height >= 1000 ? 2 : 1;
        float lineWidth = Math.Max(1f, height / 720f * 1.5f);
        int drawn = 0;
        foreach (var line in list.Lines)
            if (Segment(line.From, line.To, viewProj, width, rows, out var a, out var b))
            {
                Overlay.Segment(a, b, lineWidth, new Tint(line.Colour.X, line.Colour.Y, line.Colour.Z, line.Colour.W));
                drawn++;
            }
        foreach (var label in list.Labels)
            if (WatchOverlay.Project(label.At, viewProj, width, rows, out var at) && at.Y >= 0 && at.Y < rows)
            {
                float w = Overlay.Measure(label.Text);
                Overlay.Panel(at.X - w / 2f, at.Y - Overlay.CellHeight / 2f, [label.Text],
                              new Tint(label.Colour.X, label.Colour.Y, label.Colour.Z, label.Colour.W));
            }
        Last = (drawn, list.Dropped);
        list.Clear();
        into.Overlay(Overlay.Quads);
    }

    /// <summary>How near the eye a line is cut, in clip space's w (in front of the camera by this much).</summary>
    const float Near = 1e-2f;

    /// <summary>
    /// A world line as the picture's pixels, from the top left of the world's rows: cut where it passes behind the eye (in clip space,
    /// before the divide, so a line through the camera does not land somewhere plausible) and to the rectangle of
    /// <paramref name="width"/> × <paramref name="rows"/>. False when nothing of it is in sight.
    /// </summary>
    public static bool Segment(Vector3 from, Vector3 to, Matrix4x4 viewProj, int width, int rows, out Vector2 a, out Vector2 b)
    {
        a = b = default;
        var ca = Vector4.Transform(new Vector4(from, 1f), viewProj);
        var cb = Vector4.Transform(new Vector4(to, 1f), viewProj);
        if (ca.W < Near && cb.W < Near) return false;
        if (ca.W < Near) ca = Vector4.Lerp(ca, cb, (Near - ca.W) / (cb.W - ca.W));
        else if (cb.W < Near) cb = Vector4.Lerp(cb, ca, (Near - cb.W) / (ca.W - cb.W));
        a = Screen(ca, width, rows);
        b = Screen(cb, width, rows);
        return Clip(ref a, ref b, width, rows);
    }

    static Vector2 Screen(Vector4 clip, int width, int rows) =>
        new((clip.X / clip.W * 0.5f + 0.5f) * width, (0.5f - clip.Y / clip.W * 0.5f) * rows);

    /// <summary>The line cut to the rectangle from (0, 0) to (<paramref name="width"/>, <paramref name="rows"/>) (Liang and Barsky's).</summary>
    static bool Clip(ref Vector2 a, ref Vector2 b, float width, float rows)
    {
        float t0 = 0f, t1 = 1f;
        var d = b - a;
        if (!Edge(-d.X, a.X, ref t0, ref t1) || !Edge(d.X, width - a.X, ref t0, ref t1)
            || !Edge(-d.Y, a.Y, ref t0, ref t1) || !Edge(d.Y, rows - a.Y, ref t0, ref t1)) return false;
        var start = a;
        if (t1 < 1f) b = start + d * t1;
        if (t0 > 0f) a = start + d * t0;
        return true;

        static bool Edge(float p, float q, ref float t0, ref float t1)
        {
            if (MathF.Abs(p) < 1e-9f) return q >= 0f;
            float t = q / p;
            if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }
    }
}
