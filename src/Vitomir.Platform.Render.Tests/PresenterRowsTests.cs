// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The picture's rows of the advanced graphics page as the presenter draws them (2.0, Q326): the 1.1 look's bloom and FXAA before the
/// brightness curve and contrast-adaptive sharpening with it, each changing a picture with edges; with none the picture is the one it was.
/// </summary>
public sealed unsafe class PresenterRowsTests
{
    [Fact]
    public void FXAA_sharpening_and_bloom_change_a_picture_with_edges_and_with_none_it_is_as_before()
    {
        var gpu = Stills.Device();
        using var presenter = new Presenter(gpu);
        const int W = 64, H = 64;
        var scene = presenter.SceneTarget(W, H);
        var px = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                byte v = (byte)(x > y + 7 ? 200 : 60);                    // a diagonal edge, stair-stepped
                if (((x / 4) + (y / 4)) % 2 == 0) v = (byte)(v + 30);     // and a fine pattern on both sides
                int i = (y * W + x) * 4;
                (px[i], px[i + 1], px[i + 2], px[i + 3]) = (v, v, v, 255);
            }
        gpu.UpdateTexture(scene, W, H, px);
        byte[] Shot()
        {
            var target = gpu.CreateTarget(W, H, gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET);
            var cmd = SDL_AcquireGPUCommandBuffer(gpu.Device);
            presenter.Present(cmd, target);
            SDL_SubmitGPUCommandBuffer(cmd);
            var got = gpu.Download(target, W, H);
            SDL_ReleaseGPUTexture(gpu.Device, target);
            return got;
        }
        var plain = Shot();
        presenter.Fxaa = true;
        var smoothed = Shot();
        Assert.NotEqual(plain, smoothed);
        presenter.Fxaa = false;
        presenter.Sharpen = 1f;
        var sharpened = Shot();
        Assert.NotEqual(plain, sharpened);
        presenter.Sharpen = 0f;
        presenter.Bloom = 1f;
        var bloomed = Shot();
        Assert.NotEqual(plain, bloomed);
        // The glow brightens the dark side by the bright one (its edge, 200 against 60) and never darkens a pixel.
        int brighter = 0;
        for (int i = 0; i < plain.Length; i += 4)
        {
            Assert.True(bloomed[i] >= plain[i] - 1, $"pixel {i / 4} darkened by the bloom");
            if (bloomed[i] > plain[i] + 2) brighter++;
        }
        Assert.True(brighter > W * 2, $"only {brighter} pixels brightened");
        presenter.Bloom = 0f;
        Assert.Equal(plain, Shot());
    }
}
