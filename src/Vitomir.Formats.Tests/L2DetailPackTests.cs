// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats.L2;

namespace Vitomir.Formats.Tests;

/// <summary>
/// A detail map's pictures packed into a layer (Vitomir's own; <see cref="L2DetailPack"/>): the normal's X and Y as
/// the picture has them, the roughness and the lightness each relative to the picture's own average (128 for it), a picture
/// left out as no change; the layer's size the longest side, a power of two within bounds; the mips averaged down to a texel.
/// </summary>
public class L2DetailPackTests
{
    static L2DetailPack.Picture Picture(int w, int h, Func<int, int, (byte R, byte G, byte B)> at)
    {
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (r, g, b) = at(x, y);
                int o = (y * w + x) * 4;
                rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
            }
        return new L2DetailPack.Picture(rgba, w, h);
    }

    [Fact]
    public void A_layer_holds_the_normal_as_it_is_and_the_roughness_and_lightness_relative_to_their_averages()
    {
        var normal = Picture(4, 4, (x, y) => (200, 60, 255));
        var rough = Picture(4, 4, (x, y) => ((byte)(x < 2 ? 50 : 150), 0, 0));          // mean 100: half on the left, one and a half on the right
        var colour = Picture(4, 4, (x, y) => x < 2 ? ((byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0));   // mean lightness ½
        var layer = L2DetailPack.Pack(normal, rough, colour, 4);
        int Left(int k) => layer[(1 * 4 + 0) * 4 + k];
        int Right(int k) => layer[(1 * 4 + 3) * 4 + k];
        Assert.Equal((200, 60), (Left(0), Left(1)));
        Assert.Equal((64, 192), (Left(2), Right(2)));
        Assert.Equal((255, 0), (Left(3), Right(3)));                                    // twice the average, clamped; none
        var none = L2DetailPack.Pack(null, null, null, 2);
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(L2DetailPack.Neutral.ToArray(), none[(i * 4)..(i * 4 + 4)]));
    }

    [Fact]
    public void A_picture_is_resampled_to_the_layer_wrapping_round_as_it_tiles()
    {
        var flat = Picture(2, 1, (x, y) => (100, 0, 0));                                  // one value: its own average everywhere
        var layer = L2DetailPack.Pack(null, flat, null, 8);
        Assert.All(Enumerable.Range(0, 64), i => Assert.Equal(128, layer[i * 4 + 2]));
        // Columns of 0 and 200 (mean 100) at four texels across: the first texel takes a quarter of the last column, wrapping
        // round (50, so 64), as the last takes a quarter of the first (150, so 192).
        var stripes = Picture(2, 2, (x, y) => ((byte)(x == 0 ? 0 : 200), 0, 0));
        var big = L2DetailPack.Pack(null, stripes, null, 4);
        Assert.Equal(64, big[(0 * 4 + 0) * 4 + 2]);
        Assert.Equal(192, big[(0 * 4 + 3) * 4 + 2]);
    }

    [Fact]
    public void The_layers_size_is_the_longest_side_a_power_of_two_within_bounds_and_the_mips_reach_one_texel()
    {
        Assert.Equal(512, L2DetailPack.SizeFor([new(new byte[300 * 4], 300, 1), new(new byte[4], 1, 1)]));
        Assert.Equal(L2DetailPack.MaxSize, L2DetailPack.SizeFor([new(new byte[4096 * 4], 4096, 1)]));
        Assert.Equal(L2DetailPack.MinSize, L2DetailPack.SizeFor([]));
        var layer = new byte[4 * 4 * 4];
        for (int i = 0; i < 16; i++) layer[i * 4] = (byte)(i % 2 == 0 ? 0 : 200);
        var mips = L2DetailPack.Mips(layer, 4);
        Assert.Equal([64, 16, 4], mips.Select(m => m.Length).ToArray());
        Assert.Equal(100, mips[1][0]);
        Assert.Equal(100, mips[2][0]);
    }
}
