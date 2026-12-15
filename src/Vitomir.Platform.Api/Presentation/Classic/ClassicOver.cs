// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What goes over a 1.1 frame, in order (formerly the old glue's passes after the presenter; now data the module passes to the 1.1
// look).
using System.Numerics;
using System.Runtime.InteropServices;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation.Classic;

/// <summary>The kind of one item drawn over a frame (<see cref="ClassicOver"/>).</summary>
[Preview]
public enum ClassicOverKind
{
    /// <summary>The game's interface: a draw list, or part of one.</summary>
    List,
    /// <summary>The modules' screens: the interface framework's list, over the game's interface and under its cursor.</summary>
    Screens,
    /// <summary>The camera's fade and flash, from the frame's own <see cref="ClassicFrame.Screen"/> (nothing on a frame with no world).</summary>
    Screen,
    /// <summary>The developer overlay's triangles.</summary>
    Overlay,
}

/// <summary>One item over a frame: its kind, and its list (with the part of it to draw) or the overlay's triangles.</summary>
[Preview]
public readonly record struct ClassicOverItem(ClassicOverKind Kind, DrawList? List, ClassicOverlayQuads? Quads, int From = 0, int To = int.MaxValue);

/// <summary>
/// What goes over a frame, in order: the interface's draw list, the modules' screens, the camera's fade and flash (the frame's own
/// <see cref="ClassicFrame.Screen"/>, drawn after the interface), and the developer overlay's triangles. The module fills it each
/// frame from its passes, after the frame's snapshot, and passes it with the frame to the 1.1 look (<see cref="IClassicLook"/>). The
/// look draws it after the brightness curve, so none of it goes through the curve. It is data only: the look decides which drawer
/// draws each item.
/// </summary>
[Preview]
public sealed class ClassicOver
{
    readonly List<ClassicOverItem> items = [];

    /// <summary>What goes over the frame, in the order drawn.</summary>
    public IReadOnlyList<ClassicOverItem> Items => items;

    /// <summary>How many items go over the frame.</summary>
    public int Count => items.Count;

    /// <summary>Empties it for the next frame.</summary>
    public void Clear() => items.Clear();

    /// <summary>Adds a draw list of the game's interface.</summary>
    public void List(DrawList list) => items.Add(new(ClassicOverKind.List, list, null));

    /// <summary>
    /// Adds part of a draw list, its entries from <paramref name="from"/> up to <paramref name="to"/>: the game's interface split where
    /// the modules' screens go in (under its cursor), with each part drawn as the whole list would draw it.
    /// </summary>
    public void List(DrawList list, int from, int to) => items.Add(new(ClassicOverKind.List, list, null, from, to));

    /// <summary>Adds the modules' screens list (the interface framework's), drawn over what came before.</summary>
    public void Screens(DrawList list) => items.Add(new(ClassicOverKind.Screens, list, null));

    /// <summary>Adds the camera's fade and flash, as the frame describes them.</summary>
    public void Screen() => items.Add(new(ClassicOverKind.Screen, null, null));

    /// <summary>Adds the developer overlay's triangles.</summary>
    public void Overlay(ClassicOverlayQuads quads) => items.Add(new(ClassicOverKind.Overlay, null, quads));
}

/// <summary>One corner of the developer overlay's triangles: pixels from the top left, the position in the font atlas (−1 for a solid box), and the color.</summary>
[Preview]
[StructLayout(LayoutKind.Sequential)]
public struct OverlayVertex
{
    /// <summary>Pixels from the top left.</summary>
    public Vector2 Pos;
    /// <summary>The position in the font atlas (−1 for a solid box).</summary>
    public Vector2 Uv;
    /// <summary>The color.</summary>
    public Vector4 Colour;
}

/// <summary>
/// The developer overlay's frame: its triangles, laid out by the module (what to say and where), for a surface of
/// <see cref="Width"/> × <see cref="Height"/> pixels. The 1.1 look draws them directly onto the finished frame.
/// </summary>
[Preview]
public sealed class ClassicOverlayQuads
{
    /// <summary>The surface's width in pixels.</summary>
    public int Width { get; set; } = 1;
    /// <summary>The surface's height in pixels.</summary>
    public int Height { get; set; } = 1;
    /// <summary>The triangles' corners, three per triangle.</summary>
    public List<OverlayVertex> Vertices { get; } = [];
}
