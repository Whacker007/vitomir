// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Render;

/// <summary>Minimal PNG writer and reader (RGBA8, no filtering) for screenshots and sweeps.</summary>
public static class Png
{
    /// <summary>Any PNG's bytes decoded to RGBA8, top row first (the formats' decoder: every color type, depth and interlace); null when they are not one.</summary>
    public static byte[]? Decode(ReadOnlySpan<byte> bytes, out int width, out int height) => Vitomir.Formats.Png.PngDecoder.Decode(bytes, out width, out height);

    /// <summary>A still or a screenshot written as a PNG (the formats' writer, <see cref="Vitomir.Formats.Png.PngFile.Write"/>).</summary>
    public static void Write(string path, int width, int height, ReadOnlySpan<byte> rgba) => Vitomir.Formats.Png.PngFile.Write(path, width, height, rgba);

    /// <summary>
    /// Reads a PNG this writer produced: 8-bit RGBA, no interlacing, every row unfiltered.
    /// Returns null for anything else, since nothing here needs a general decoder.
    /// </summary>
    public static byte[]? Read(string path, out int width, out int height) => Vitomir.Formats.Png.PngFile.Read(path, out width, out height);
}
