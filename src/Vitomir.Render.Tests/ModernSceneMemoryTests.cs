// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.Png;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>A glTF scene's pictures sent up as they are decoded</b> (Vitomir's own; a request of the levels': a 400 MB level's still ran a
/// 6 GB machine out of memory with every picture decoded at once). A picture the reader left in its file is decoded when the
/// scene sends it up and not kept, and draws the same as one decoded at reading; a cap on a picture's side halves it until
/// it fits, drawn as the mean of what it was.
/// </summary>
[Collection("headless")]
public class ModernSceneMemoryTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    [Fact]
    public void Halving_a_picture_takes_the_mean_of_each_four_and_drops_an_odd_last_row_and_column()
    {
        // 5 × 3: two columns of pairs and a fifth, two rows and a third.
        var rgba = new byte[5 * 3 * 4];
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 5; x++)
                for (int c = 0; c < 4; c++) rgba[(y * 5 + x) * 4 + c] = (byte)(x * 40 + y * 20 + c);
        int w = 5, hh = 3;
        var half = ModernScene.Halve(rgba, ref w, ref hh);
        Assert.Equal((2, 1), (w, hh));
        // The first texel: the mean of (0,0), (1,0), (0,1), (1,1): 0, 40, 20, 60 → 30 (rounded), plus the channel.
        Assert.Equal([30, 31, 32, 33, 110, 111, 112, 113], half);
    }

    [Fact]
    public void A_picture_left_in_its_file_draws_as_one_decoded_at_reading_and_a_capped_one_as_its_mean()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        // A 64-texel picture of four coloured quarters on a floor seen from above.
        const int S = 64;
        var pixels = new byte[S * S * 4];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int o = (y * S + x) * 4;
                (pixels[o], pixels[o + 1], pixels[o + 2], pixels[o + 3]) = (x < S / 2, y < S / 2) switch
                {
                    (true, true) => ((byte)220, (byte)40, (byte)40, (byte)255),
                    (false, true) => ((byte)40, (byte)200, (byte)40, (byte)255),
                    (true, false) => ((byte)40, (byte)40, (byte)220, (byte)255),
                    _ => ((byte)230, (byte)230, (byte)230, (byte)255),
                };
            }
        var file = Path.Combine(Path.GetTempPath(), $"vitomir-scene-memory-{Guid.NewGuid():N}.png");
        PngFile.Write(file, S, S, pixels);
        try
        {
            var png = File.ReadAllBytes(file);
            GltfScene Room(bool deferred)
            {
                var s = new GltfScene();
                s.Images.Add(deferred
                    ? new GltfImage { Name = "quarters", Width = S, Height = S, Encoded = () => png }
                    : new GltfImage { Name = "quarters", Width = S, Height = S, Rgba = [.. pixels] });
                s.Textures.Add(new GltfTexture(0, true, true));
                s.Materials.Add(new GltfMaterial
                {
                    Name = "floor", BaseColorFactor = Vector4.One, MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true,
                    BaseColorTexture = new GltfTextureSlot(0, 0),
                });
                var corners = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) };
                var uvs = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
                var vs = corners.Select((p, i) => new ModernVertex { Position = p * M, Normal = Vector3.UnitZ, Tangent = new Vector4(1, 0, 0, 1), Uv0 = uvs[i], Color = 0xffffffff }).ToArray();
                s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = new Vector3(-1, -1, 0) * M, Max = new Vector3(1, 1, 0) * M });
                s.Min = new Vector3(-1, -1, 0) * M; s.Max = new Vector3(1, 1, 0) * M;
                return s;
            }
            var eye = new FreeCamera { Position = new Vector3(0, -0.01f, 2.2f) * M, Yaw = 90, Pitch = -89.5f };
            byte[] Draw(bool deferred, int cap)
            {
                var settings = new ModernSettings
                {
                    SunElevation = 70, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
                    Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = false, LightShadows = 0,
                };
                var room = Room(deferred);
                using var scene = new ModernScene(h.Gpu!, room, maxTexture: cap);
                if (deferred) Assert.Null(room.Images[0].Rgba);   // decoded to be sent, not kept
                using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
                return renderer.RenderToImage(scene, eye, 160, 120);
            }
            var eager = Draw(false, 0);
            var left = Draw(true, 0);
            Assert.Equal(eager, left);
            // Capped at one texel a side: the floor drawn in one colour all over, about the mean of the four quarters'.
            var capped = Draw(true, 1);
            int At(int x, int y) => (y * 160 + x) * 4;
            int[] quarters = [At(60, 40), At(100, 40), At(60, 80), At(100, 80)];
            Assert.NotEqual(eager[quarters[0]..(quarters[0] + 3)], eager[quarters[3]..(quarters[3] + 3)]);   // the quarters show
            for (int c = 0; c < 3; c++)
            {
                float mean = (float)quarters.Average(q => eager[q + c]);
                Assert.All(quarters, q => Assert.InRange((float)capped[q + c], mean - 45, mean + 45));
                Assert.All(quarters, q => Assert.InRange(capped[q + c], capped[quarters[0] + c] - 2, capped[quarters[0] + c] + 2));
            }
        }
        finally { File.Delete(file); }
    }
}
