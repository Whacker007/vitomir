// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The advanced graphics page's rows on the 1.1 look (2.0, Q326; Vitomir's own): each changes a place's picture, and with none the picture is
// the one 1.1 drew.
using System.Numerics;
using Vitomir.Engine.World;

namespace Vitomir.Render.Tests;

[Collection("headless")]
public class GraphicsRowsFrameTests(Headless h)
{
    void Ready() => Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");

    [Fact]
    public void Each_row_changes_the_1_1_look_s_picture_and_with_none_it_is_as_drawn_before()
    {
        Ready();
        const int W = 320, H = 180;
        var gpu = h.Gpu!;
        var place = Location.Load(h.Files!, "P1_MON1", scene: "MON1_8_2", player: "Christof");
        using var frame = new FrameRenderer(gpu, place);
        var camera = new FreeCamera { Position = new Vector3(1414f, -902.5f, -104.4f), Yaw = 90f, Pitch = -14f };
        try
        {
            _ = Headless.Shoot(frame, W, H, camera);
            var plain = Headless.Shoot(frame, W, H, camera);
            Assert.Equal((W, H), (frame.Drawn.LastWorldSize.Width, frame.Drawn.LastWorldSize.Height));

            gpu.PictureScale = 0.5f;
            var half = Headless.Shoot(frame, W, H, camera);
            Assert.Equal((W / 2, H / 2, W, H), frame.Drawn.LastWorldSize);   // the world at half, the picture its own size
            Assert.Equal(W * H * 4, half.Length);
            Assert.NotEqual(plain, half);
            gpu.PictureScale = 2f;
            var twice = Headless.Shoot(frame, W, H, camera);
            Assert.Equal((W * 2, H * 2), (frame.Drawn.LastWorldSize.Width, frame.Drawn.LastWorldSize.Height));
            Assert.NotEqual(plain, twice);
            gpu.PictureScale = 1f;

            if (gpu.SupportedSamples(4) > 1)   // a device that draws no multisampling draws none (the row said in the log)
            {
                gpu.WorldSamples = 4;
                Assert.NotEqual(plain, Headless.Shoot(frame, W, H, camera));
                gpu.WorldSamples = 1;
            }
            if (Vitomir.Platform.Render.Classic.OcclusionPass.Readable(gpu))   // a device that cannot read the depth back draws none (said once)
            {
                gpu.WorldOcclusion = 2;
                Assert.NotEqual(plain, Headless.Shoot(frame, W, H, camera));
                gpu.WorldOcclusion = 0;
            }
            gpu.WorldAnisotropy = 16f;
            Assert.NotEqual(plain, Headless.Shoot(frame, W, H, camera));
            gpu.WorldAnisotropy = 1f;
            gpu.PictureFxaa = true;
            Assert.NotEqual(plain, Headless.Shoot(frame, W, H, camera));
            gpu.PictureFxaa = false;
            gpu.PictureSharpen = 1f;
            Assert.NotEqual(plain, Headless.Shoot(frame, W, H, camera));
            gpu.PictureSharpen = 0f;

            Assert.Equal(plain, Headless.Shoot(frame, W, H, camera));   // every row back to none: the picture as before
        }
        finally
        {
            (gpu.WorldAnisotropy, gpu.WorldSamples, gpu.PictureScale, gpu.PictureFxaa, gpu.PictureSharpen) = (1f, 1, 1f, false, 0f);
            (gpu.WorldOcclusion, gpu.PictureBloom) = (0, 0f);
        }
    }
}
