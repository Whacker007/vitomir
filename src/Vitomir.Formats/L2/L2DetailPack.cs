// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A detail map's pictures packed into one layer (Vitomir's own; the levels' request for detail maps).

namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: a detail map's pictures — a tangent-space normal map, a roughness map and perhaps a colour map,
/// as the glTF material's <c>extras.detail</c> names them — packed into one square layer of a level's detail maps, each
/// texel four bytes: the normal's X and Y (its red and green, as the picture has them), the roughness and the lightness.
/// The roughness (the roughness map's red: a grey map) and the lightness (the colour map's luminance) are each taken
/// relative to the picture's own average and stored at 128 for the average (so 64 is half, 255 about twice): a detail map
/// changes the surface's own roughness and colour by its grain without shifting them as a whole, whatever the picture's
/// overall level. A picture left out packs as no change (the flat normal, 128). The cook compresses the layer (BC7, linear,
/// with its mips); the renderer's glTF path uploads it as it is, with <see cref="Mips"/>. Pure.
/// </summary>
public static class L2DetailPack
{
    /// <summary>The largest layer: detail maps are fine grain, and a 1,024 layer is a megabyte in BC7.</summary>
    public const int MaxSize = 1024;
    /// <summary>The smallest layer.</summary>
    public const int MinSize = 16;
    /// <summary>A layer's texel that changes nothing: the flat normal, the roughness and the lightness as they are.</summary>
    public static ReadOnlySpan<byte> Neutral => [128, 128, 128, 128];

    /// <summary>A picture: its RGBA8 texels, row by row, and its size.</summary>
    public readonly record struct Picture(byte[] Rgba, int Width, int Height);

    /// <summary>The layer size for a level's detail maps: their pictures' longest side, a power of two, between <see cref="MinSize"/> and <see cref="MaxSize"/>.</summary>
    public static int SizeFor(IEnumerable<Picture> pictures)
    {
        int longest = pictures.Select(p => Math.Max(p.Width, p.Height)).DefaultIfEmpty(MinSize).Max();
        int size = MinSize;
        while (size < longest && size < MaxSize) size *= 2;
        return size;
    }

    /// <summary>One layer, <paramref name="size"/> square, from the pictures (each resampled to it, wrapping round, as they tile).</summary>
    public static byte[] Pack(Picture? normal, Picture? roughness, Picture? colour, int size)
    {
        var layer = new byte[size * size * 4];
        double roughMean = roughness is { } r ? Mean(r, Rough) : 0, lightMean = colour is { } c ? Mean(c, Light) : 0;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int o = (y * size + x) * 4;
                if (normal is { } n)
                {
                    layer[o] = Byte(Sample(n, u, v, 0));
                    layer[o + 1] = Byte(Sample(n, u, v, 1));
                }
                else layer[o] = layer[o + 1] = 128;
                layer[o + 2] = roughness is { } rp && roughMean > 0 ? Byte(SampleBy(rp, u, v, Rough) / roughMean * 128) : (byte)128;
                layer[o + 3] = colour is { } cp && lightMean > 0 ? Byte(SampleBy(cp, u, v, Light) / lightMean * 128) : (byte)128;
            }
        return layer;
    }

    /// <summary>A layer's mips after the first, each the average of the four texels above it, down to one texel.</summary>
    public static List<byte[]> Mips(byte[] layer, int size)
    {
        var levels = new List<byte[]> { layer };
        for (int s = size; s > 1; s /= 2)
        {
            var above = levels[^1];
            int h = s / 2;
            var next = new byte[h * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < h; x++)
                    for (int k = 0; k < 4; k++)
                    {
                        int a = above[((2 * y) * s + 2 * x) * 4 + k] + above[((2 * y) * s + 2 * x + 1) * 4 + k]
                              + above[((2 * y + 1) * s + 2 * x) * 4 + k] + above[((2 * y + 1) * s + 2 * x + 1) * 4 + k];
                        next[(y * h + x) * 4 + k] = (byte)((a + 2) / 4);
                    }
            levels.Add(next);
        }
        return levels;
    }

    static float Rough(Picture p, int i) => p.Rgba[i];
    /// <summary>A colour's luminance in linear light (its sRGB bytes decoded), 0..255.</summary>
    static float Light(Picture p, int i) =>
        255f * (0.2126f * Linear(p.Rgba[i]) + 0.7152f * Linear(p.Rgba[i + 1]) + 0.0722f * Linear(p.Rgba[i + 2]));
    static float Linear(byte b) { float c = b / 255f; return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f); }

    static double Mean(Picture p, Func<Picture, int, float> f)
    {
        double sum = 0;
        for (int i = 0; i < p.Width * p.Height; i++) sum += f(p, i * 4);
        return sum / Math.Max(1, p.Width * p.Height);
    }

    static float Sample(Picture p, float u, float v, int channel) => SampleBy(p, u, v, (q, i) => q.Rgba[i + channel]);

    /// <summary>The picture's value at (u, v) by <paramref name="f"/>, bilinear, wrapping round.</summary>
    static float SampleBy(Picture p, float u, float v, Func<Picture, int, float> f)
    {
        float fx = u * p.Width - 0.5f, fy = v * p.Height - 0.5f;
        int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy);
        float tx = fx - x0, ty = fy - y0;
        int Wrap(int a, int n) => ((a % n) + n) % n;
        float At(int x, int y) => f(p, (Wrap(y, p.Height) * p.Width + Wrap(x, p.Width)) * 4);
        float top = At(x0, y0) * (1 - tx) + At(x0 + 1, y0) * tx, bottom = At(x0, y0 + 1) * (1 - tx) + At(x0 + 1, y0 + 1) * tx;
        return top * (1 - ty) + bottom * ty;
    }

    static byte Byte(double value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);
}
