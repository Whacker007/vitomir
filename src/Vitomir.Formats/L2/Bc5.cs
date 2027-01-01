// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Formats.L2;

/// <summary>
/// Vitomir's own: a BC5 encoder (two BC4 channels, red then green: a tangent-space normal map's X and Y, its Z rebuilt by the
/// renderer), for the people's normal maps compressed as the game runs. Each 4 × 4 block's channel is its own BC4 block: the
/// channel's highest and lowest values as the two ends (the eight-step form, the first end the higher), each pixel the nearest of
/// the eight (Microsoft, "Block Compression", BC4 and BC5). A block whose channel is one value is written with both ends that value.
/// Quick and plain: the cook's own maps go through its BC5 encoder (<c>TextureCook</c>), whose bytes this does not try to match.
/// </summary>
public static class Bc5
{
    /// <summary>
    /// A whole image (RGBA8, <paramref name="width"/> × <paramref name="height"/>, any size: the edge blocks repeat their last
    /// pixels) as BC5 blocks, left to right, top to bottom, 16 bytes each (red's BC4 block, then green's).
    /// </summary>
    public static byte[] Encode(ReadOnlySpan<byte> rgba, int width, int height)
    {
        int bw = (width + 3) / 4, bh = (height + 3) / 4;
        var output = new byte[bw * bh * 16];
        Span<byte> red = stackalloc byte[16], green = stackalloc byte[16];
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                for (int i = 0; i < 16; i++)
                {
                    int x = Math.Min(width - 1, bx * 4 + (i & 3)), y = Math.Min(height - 1, by * 4 + (i >> 2));
                    int o = (y * width + x) * 4;
                    red[i] = rgba[o];
                    green[i] = rgba[o + 1];
                }
                var block = output.AsSpan((by * bw + bx) * 16, 16);
                Bc4Block(red, block[..8]);
                Bc4Block(green, block[8..]);
            }
        return output;
    }

    /// <summary>One channel's sixteen values into a BC4 block of eight bytes (the eight-step form).</summary>
    public static void Bc4Block(ReadOnlySpan<byte> values, Span<byte> block)
    {
        int hi = 0, lo = 255;
        foreach (byte v in values) { hi = Math.Max(hi, v); lo = Math.Min(lo, v); }
        block[0] = (byte)hi;
        block[1] = (byte)lo;
        ulong bits = 0;
        if (hi > lo)
        {
            // The eight steps: code 0 the high end, 1 the low, 2 to 7 between them from the high end down.
            Span<int> step = stackalloc int[8];
            step[0] = hi; step[1] = lo;
            for (int k = 1; k <= 6; k++) step[k + 1] = ((7 - k) * hi + k * lo + 3) / 7;
            for (int i = 0; i < 16; i++)
            {
                int best = 0, err = int.MaxValue;
                for (int c = 0; c < 8; c++)
                {
                    int e = Math.Abs(step[c] - values[i]);
                    if (e < err) { err = e; best = c; }
                }
                bits |= (ulong)best << (3 * i);
            }
        }
        for (int b = 0; b < 6; b++) block[2 + b] = (byte)(bits >> (8 * b));
    }

    /// <summary>One BC4 block's sixteen values again (the eight-step form, or the six-step one when the first end is not the higher).</summary>
    public static void DecodeBc4(ReadOnlySpan<byte> block, Span<byte> values)
    {
        int a = block[0], b = block[1];
        Span<int> step = stackalloc int[8];
        step[0] = a; step[1] = b;
        if (a > b) for (int k = 1; k <= 6; k++) step[k + 1] = ((7 - k) * a + k * b + 3) / 7;
        else
        {
            for (int k = 1; k <= 4; k++) step[k + 1] = ((5 - k) * a + k * b + 2) / 5;
            step[6] = 0; step[7] = 255;
        }
        ulong bits = 0;
        for (int i = 0; i < 6; i++) bits |= (ulong)block[2 + i] << (8 * i);
        for (int i = 0; i < 16; i++) values[i] = (byte)step[(int)((bits >> (3 * i)) & 7)];
    }
}
