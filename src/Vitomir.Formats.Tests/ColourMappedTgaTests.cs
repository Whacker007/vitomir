// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Formats.Tests;

/// <summary>
/// **A colour-mapped TGA** (a mod's: Chronicles of the Damned ships six) reads as the picture its maker drew: an index a pixel into
/// its palette. 1.1's reader takes such a file's palette and indices for 32-bit pixels (Q165: Vitomir shows the picture instead).
/// </summary>
public class ColourMappedTgaTests
{
    /// <summary>A 2x2 picture of a three-colour palette (blue, green, red, as the file holds them), 8-bit indices, bottom row first.</summary>
    static byte[] Mapped(bool rle, int first = 0)
    {
        var file = new List<byte> { 0, 1, (byte)(rle ? 9 : 1), (byte)first, 0, 3, 0, 24, 0, 0, 0, 0, 2, 0, 2, 0, 8, 0 };
        file.AddRange([0, 0, 255, 0, 255, 0, 255, 0, 0]);                                   // red, green, blue
        byte[] indices = [(byte)(first + 2), (byte)(first + 2), (byte)(first + 0), (byte)(first + 1)];
        if (!rle) file.AddRange(indices);
        else file.AddRange([0x81, indices[0], 0x01, indices[2], indices[3]]);               // a run of two, then two as they are
        return [.. file];
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 16)]
    public void A_colour_mapped_picture_reads_each_pixel_from_its_palette(bool rle, int first)
    {
        var tga = TgaImage.Read(Mapped(rle, first));
        Assert.Equal(2, tga.Width);
        Assert.False(tga.HasAlpha);
        Assert.Equal<byte>([255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 0, 255, 255], tga.Rgba);    // top: red, green; bottom: blue, blue
    }
}
