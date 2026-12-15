// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Formats;

/// <summary>
/// TGA image decoded to RGBA8, rows top-down. The game ships uncompressed true-color (24/32-bit)
/// and one 8-bit grayscale texture; run-length and color-mapped variants are read too for mods.
/// </summary>
public sealed class TgaImage
{
    public int Width { get; init; }
    public int Height { get; init; }
    /// <summary>R, G, B, A bytes per pixel; row 0 is the top of the image.</summary>
    public byte[] Rgba { get; init; } = [];
    /// <summary>Whether the file carried an alpha channel (32-bit).</summary>
    public bool HasAlpha { get; init; }

    public static TgaImage Read(byte[] data, string name = "<tga>")
    {
        var r = new BinReader(data, name);
        int idLength = r.U8(), colorMapType = r.U8(), imageType = r.U8();
        int mapFirst = r.U16(), mapLength = r.U16(), mapBits = r.U8();
        r.Skip(4);                                     // x/y origin
        int w = r.U16(), h = r.U16(), bpp = r.U8(), desc = r.U8();
        bool mapped = imageType is 1 or 9;
        bool rle = imageType is 9 or 10 or 11;
        bool grey = imageType is 3 or 11;
        if (imageType is not (1 or 2 or 3 or 9 or 10 or 11)) throw r.Error($"TGA image type {imageType} not supported");
        if (mapped ? colorMapType != 1 || bpp is not (8 or 16) || mapBits is not (15 or 16 or 24 or 32)
                   : grey ? bpp != 8 : bpp is not (24 or 32))
            throw r.Error($"TGA {bpp} bpp not supported for type {imageType}");
        r.Skip(idLength);
        // **A color-mapped TGA** (Vitomir's own, Q165: a mod's, Chronicles of the Damned's six): an index a pixel into a palette.
        // 1.1's reader looks at neither the map's type nor the image's and takes such a file's palette and indices for 32-bit
        // pixels, scrambled; Vitomir shows the picture its maker drew. A palette in a true-color file is skipped, as the format says.
        byte[]? palette = null;
        if (colorMapType == 1)
        {
            int entry = (mapBits + 7) / 8;
            var raw = r.Bytes(mapLength * entry);
            if (mapped)
            {
                palette = new byte[mapLength * 4];
                for (int i = 0; i < mapLength; i++) Colour(raw.AsSpan(i * entry, entry), palette.AsSpan(i * 4, 4), mapBits);
            }
        }
        int bytesPer = bpp / 8, count = w * h;
        var src = new byte[count * bytesPer];
        if (!rle) r.Bytes(src.Length).CopyTo(src, 0);
        else
        {
            int i = 0;
            while (i < src.Length)
            {
                int header = r.U8(), n = (header & 0x7f) + 1;
                if (i + n * bytesPer > src.Length) throw r.Error("TGA run overruns the image");
                if ((header & 0x80) != 0)
                {
                    var px = r.Bytes(bytesPer);
                    for (int k = 0; k < n; k++, i += bytesPer) px.CopyTo(src, i);
                }
                else { r.Bytes(n * bytesPer).CopyTo(src, i); i += n * bytesPer; }
            }
        }
        bool topDown = (desc & 0x20) != 0, rightToLeft = (desc & 0x10) != 0;
        bool alpha = false;
        var rgba = new byte[count * 4];
        for (int y = 0; y < h; y++)
        {
            int sy = topDown ? y : h - 1 - y;
            for (int x = 0; x < w; x++)
            {
                int sx = rightToLeft ? w - 1 - x : x;
                int s = (sy * w + sx) * bytesPer, d = (y * w + x) * 4;
                if (palette is not null)
                {
                    int index = (bytesPer == 2 ? src[s] | src[s + 1] << 8 : src[s]) - mapFirst;
                    if ((uint)index < (uint)mapLength) palette.AsSpan(index * 4, 4).CopyTo(rgba.AsSpan(d, 4));
                    else rgba[d + 3] = 255;                                         // an index past the palette: black
                    alpha |= rgba[d + 3] != 255;
                }
                else if (grey) { rgba[d] = rgba[d + 1] = rgba[d + 2] = src[s]; rgba[d + 3] = 255; }
                else
                {
                    rgba[d] = src[s + 2]; rgba[d + 1] = src[s + 1]; rgba[d + 2] = src[s];
                    rgba[d + 3] = bytesPer == 4 ? src[s + 3] : (byte)255;
                }
            }
        }
        return new TgaImage { Width = w, Height = h, Rgba = rgba, HasAlpha = mapped ? mapBits == 32 && alpha : !grey && bpp == 32 };
    }

    /// <summary>One palette entry (15, 16, 24 or 32 bits, blue first) as R, G, B, A.</summary>
    static void Colour(ReadOnlySpan<byte> e, Span<byte> rgba, int bits)
    {
        if (bits is 15 or 16)
        {
            int v = e[0] | e[1] << 8;
            rgba[0] = (byte)((v >> 10 & 31) * 255 / 31); rgba[1] = (byte)((v >> 5 & 31) * 255 / 31); rgba[2] = (byte)((v & 31) * 255 / 31);
            rgba[3] = 255;
            return;
        }
        rgba[0] = e[2]; rgba[1] = e[1]; rgba[2] = e[0];
        rgba[3] = bits == 32 ? e[3] : (byte)255;
    }

    /// <summary>
    /// A picture as the file 1.1's own interface art is: uncompressed, 32 bits a pixel with its alpha, bottom
    /// row first (Vitomir's own: what the interface art tool writes).
    /// <paramref name="rgba"/> is R, G, B, A with row 0 the top, as <see cref="Rgba"/> is.
    /// </summary>
    public static byte[] Write(int width, int height, ReadOnlySpan<byte> rgba)
    {
        if (width is <= 0 or > 65535 || height is <= 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(width), $"a TGA of {width}x{height} cannot be written");
        if (rgba.Length < width * height * 4) throw new ArgumentException($"{rgba.Length} bytes is not a {width}x{height} picture", nameof(rgba));
        var data = new byte[18 + width * height * 4];
        data[2] = 2;
        data[12] = (byte)width; data[13] = (byte)(width >> 8);
        data[14] = (byte)height; data[15] = (byte)(height >> 8);
        data[16] = 32; data[17] = 8;
        for (int y = 0; y < height; y++)
        {
            int s = (height - 1 - y) * width * 4, d = 18 + y * width * 4;
            for (int x = 0; x < width; x++, s += 4, d += 4)
                (data[d], data[d + 1], data[d + 2], data[d + 3]) = (rgba[s + 2], rgba[s + 1], rgba[s], rgba[s + 3]);
        }
        return data;
    }
}
