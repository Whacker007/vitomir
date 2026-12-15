// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Interface;

/// <summary>
/// How a run of letters is styled (the outline, the dark shadow and the glow of the selected item are a style the renderer draws
/// from the distance field, not painted pictures). Widths and offsets are in ems of the run, so a style looks the same at every
/// size; a color with alpha 0 means none.
/// </summary>
[Preview]
public readonly record struct TextLook(Rgba Outline, float OutlineEm, Rgba Shadow, Vector2 ShadowEm, float ShadowSoftEm, Rgba Glow, float GlowEm)
{
    /// <summary>No outline, no shadow, no glow.</summary>
    public static readonly TextLook Plain = new(default, 0f, default, Vector2.Zero, 0f, default, 0f);
}

/// <summary>The kind of one entry in a <see cref="DrawList"/>.</summary>
[Preview]
public enum DrawKind : byte
{
    /// <summary>A solid rectangle (<see cref="DrawCommand.Rect"/>, <see cref="DrawCommand.Colour"/>).</summary>
    Solid = 0,
    /// <summary>A run of letters in one face: <see cref="DrawCommand.Text"/> with its baseline's left end at <see cref="DrawCommand.Pen"/>, <see cref="DrawCommand.Size"/> pixels per em.</summary>
    Text = 1,
    /// <summary>From here on, clips to <see cref="DrawCommand.Rect"/> (intersected with the previous clip).</summary>
    PushClip = 2,
    /// <summary>Restores the clip from before the last <see cref="PushClip"/>.</summary>
    PopClip = 3,
    /// <summary>
    /// From here on, sets the 2D space the kinds below are placed in (<see cref="DrawList.Spaces"/>[<see cref="DrawCommand.Item"/>]):
    /// 1.1's 640x480 sheet, y up, stretched or fitted to the picture.
    /// </summary>
    Space = 4,
    /// <summary>Part of a picture, by id, drawn onto a quad in the space, tinted (<see cref="DrawList.Images"/>[<see cref="DrawCommand.Item"/>]).</summary>
    Image = 5,
    /// <summary>A run of 1.1's bitmap (NFD) letters by font id, optionally clipped to a box (<see cref="DrawList.GlyphRuns"/>[<see cref="DrawCommand.Item"/>]).</summary>
    Glyphs = 6,
    /// <summary>A run of Vitomir's distance-field lettering in the space, by face id (<see cref="DrawList.LetterRuns"/>[<see cref="DrawCommand.Item"/>]).</summary>
    Letters = 7,
    /// <summary>A 3D model drawn into a viewport of the picture, from a snapshot scene by id (<see cref="DrawList.Models"/>[<see cref="DrawCommand.Item"/>]).</summary>
    Model = 8,
    /// <summary>
    /// Part of a picture by id (sent once through <see cref="DrawList.Resources"/>), drawn onto a rectangle of the picture's pixels,
    /// y down like a screen's other kinds, and tinted (<see cref="DrawList.Pictures"/>[<see cref="DrawCommand.Item"/>]). Used for a
    /// look's art (the launcher's kit), clipped by the current clip.
    /// </summary>
    Picture = 9,
}

/// <summary>
/// A picture drawn onto a rectangle of the picture's pixels (<see cref="DrawKind.Picture"/>): its top left (<see cref="X"/>,
/// <see cref="Y"/>, y down) and size, the part of the picture as texture coordinates (v = 0 at its top), and the tint it is
/// multiplied by.
/// </summary>
[Preview]
public readonly record struct PictureQuad(int Picture, float X, float Y, float W, float H, float U0, float V0, float U1, float V1, Rgba Tint);

/// <summary>
/// One entry in a <see cref="DrawList"/>, in the picture's pixels. A text run's alignment is already resolved into its pen (where
/// its baseline starts), so the renderer only places each glyph at <c>pen + box × size</c>, spaced by its advance times the size.
/// <see cref="Align"/> records how it was set, for tests and for a future right-to-left script. The kinds 1.1's interface adds
/// (<see cref="DrawKind.Space"/> onward) keep their fields in the list's own tables, and <see cref="Item"/> is the entry's index in
/// its kind's table.
/// </summary>
[Preview]
public readonly record struct DrawCommand(DrawKind Kind, PixelRect Rect, Rgba Colour, string? Text, FaceId Face, float Size,
                                          Vector2 Pen, TextAlign Align, TextLook Look, int Item = 0);

/// <summary>A line's horizontal alignment in its box.</summary>
[Preview]
public enum TextAlign : byte { Start = 0, Centre = 1, End = 2 }

/// <summary>
/// What a screen leaves to draw, in order from back to front: solid rectangles, runs of letters, and clip rectangles for the
/// scrolling areas (the renderer turns them into scissor rectangles). Reused from frame to frame.
/// <para>1.1's interface also draws through it: pictures by id, 1.1's bitmap letters and Vitomir's distance-field lettering in its
/// own 2D space, and 3D model inserts. Their pictures, fonts, faces and scenes are sent once through <see cref="Resources"/>
/// (DrawList.Classic.cs).</para>
/// </summary>
[Preview]
public sealed partial class DrawList
{
    readonly List<DrawCommand> commands = [];

    /// <summary>The picture's size the list was made for, in pixels.</summary>
    public int Width { get; private set; }
    public int Height { get; private set; }

    public IReadOnlyList<DrawCommand> Commands => commands;
    public int Count => commands.Count;

    public void Begin(int width, int height)
    {
        Clear();
        (Width, Height) = (width, height);
    }

    /// <summary>Sets the picture's size, keeping the list's contents (for an emitter's own start).</summary>
    public void SizeTo(int width, int height) => (Width, Height) = (width, height);

    /// <summary>Empties the list (keeping its size); anything unread in <see cref="Resources"/> stays.</summary>
    public void Clear()
    {
        commands.Clear();
        spaces.Clear();
        images.Clear();
        glyphRuns.Clear();
        letterRuns.Clear();
        models.Clear();
        modelDraws.Clear();
        chars.Clear();
        pictures.Clear();
    }

    public void Solid(PixelRect r, Rgba colour)
    {
        if (r.Empty || colour.A <= 0f) return;
        commands.Add(new DrawCommand(DrawKind.Solid, r, colour, null, FaceId.Book, 0f, default, TextAlign.Start, default));
    }

    public void Text(string text, FaceId face, float size, Vector2 pen, Rgba colour, TextLook look, TextAlign align = TextAlign.Start)
    {
        if (text.Length == 0 || size <= 0f) return;
        commands.Add(new DrawCommand(DrawKind.Text, default, colour, text, face, size, pen, align, look));
    }

    /// <summary>Adds part of a picture (sent by id through <see cref="Resources"/>) drawn onto a rectangle of pixels, y down (<see cref="DrawKind.Picture"/>).</summary>
    public void Picture(in PictureQuad quad)
    {
        if (quad.W <= 0f || quad.H <= 0f || quad.Tint.A <= 0f) return;
        commands.Add(new DrawCommand(DrawKind.Picture, default, quad.Tint, null, FaceId.Book, 0f, default, TextAlign.Start, default, pictures.Count));
        pictures.Add(quad);
    }

    readonly List<PictureQuad> pictures = [];

    /// <summary>The pictures' quads (<see cref="DrawKind.Picture"/>).</summary>
    public IReadOnlyList<PictureQuad> Pictures => pictures;

    public void PushClip(PixelRect r) => commands.Add(new DrawCommand(DrawKind.PushClip, r, default, null, FaceId.Book, 0f, default, TextAlign.Start, default));

    public void PopClip() => commands.Add(new DrawCommand(DrawKind.PopClip, default, default, null, FaceId.Book, 0f, default, TextAlign.Start, default));

    /// <summary>
    /// Appends <paramref name="other"/>'s entries after this list's own, so they draw on top: used for what the framework's screens
    /// draw (rectangles, words and clips), so the HUD and the open screens reach the renderer as one list. An entry of any other kind
    /// (a picture, 1.1's sheet) is refused, naming it; those lists go to the renderer as they are.
    /// </summary>
    public void Append(DrawList other)
    {
        foreach (var c in other.commands)
        {
            if (c.Kind is not (DrawKind.Solid or DrawKind.Text or DrawKind.PushClip or DrawKind.PopClip))
                throw new InvalidOperationException($"a draw list's {c.Kind} entry cannot be appended to another list (only rectangles, words and clips)");
            commands.Add(c);
        }
    }

    /// <summary>Returns every text run's words, in order (for tests and logs).</summary>
    public IEnumerable<string> Texts()
    {
        foreach (var c in commands) if (c.Kind == DrawKind.Text) yield return c.Text!;
    }
}
