// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Contact shadows</b> (Vitomir's own; a request of the levels' for small-scale shadowing): the presets give none at
/// <c>low</c> and more steps from <c>medium</c> up; on the GPU, a low sun over a 5 cm lip on a floor, with shadow maps too coarse
/// to cast its shadow, leaves the floor just behind the lip darker with contact shadows than without, and the open floor
/// as it was.
/// </summary>
[Collection("headless")]
public class ModernContactShadowTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    [Fact]
    public void The_presets_give_no_contact_shadows_at_low_and_more_steps_from_medium_up()
    {
        var all = Enum.GetValues<ModernQuality>().Select(ModernQualityPreset.For).ToArray();
        Assert.Equal([0, 8, 12, 16], all.Select(p => p.ContactShadowSteps).ToArray());
        var low = new ModernSettings();
        all[0].Apply(low);
        Assert.Equal(0, low.ContactShadowSteps);
        Assert.Equal(8, new ModernSettings().ContactShadowSteps);   // the renderer's defaults are medium's
    }

    static void Box(GltfScene s, Vector3 lo, Vector3 hi, int material)
    {
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            var t = new Vector4(Vector3.Normalize(b - a), 1);
            var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
            s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M });
        }
        var (x0, y0, z0, x1, y1, z1) = (lo.X, lo.Y, lo.Z, hi.X, hi.Y, hi.Z);
        Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), Vector3.UnitZ);    // top
        Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), -Vector3.UnitY);   // the four sides
        Quad(new(x1, y1, z0), new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1), Vector3.UnitY);
        Quad(new(x0, y1, z0), new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), -Vector3.UnitX);
        Quad(new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1), Vector3.UnitX);
        s.Min = Vector3.Min(s.Min, lo * M); s.Max = Vector3.Max(s.Max, hi * M);
    }

    [Fact]
    public void A_low_suns_shadow_of_a_small_lip_shows_behind_it_with_contact_shadows_and_the_open_floor_is_as_it_was()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        ModernSettings Settings(int steps) => new()
        {
            SunAzimuth = 90, SunElevation = 20, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, Volumetric = false, SsrSteps = 0,
            Fxaa = false, MacroVariation = false, AmbientOcclusion = true, SkyOcclusion = false,
            Shadows = true, ShadowResolution = 256, Cascades = 1, ShadowDistance = 400 * M,   // texels far coarser than the lip
            ContactShadowSteps = steps,
        };
        var toSun = Settings(0).ToSun;
        var away = Vector3.Normalize(new Vector3(-toSun.X, -toSun.Y, 0));   // along the floor, away from the sun
        var side = new Vector3(-away.Y, away.X, 0);
        // A 5 cm lip, 10 cm deep across the sun's way and 1.2 m long, on a grey floor; the eye 60 cm off, 40 cm up, looking at it.
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "floor", BaseColorFactor = new Vector4(0.5f, 0.5f, 0.5f, 1), MetallicFactor = 0, RoughnessFactor = 0.9f });
        Box(s, new Vector3(-3, -3, -0.1f), new Vector3(3, 3, 0), 0);
        Vector3 a = -away * 0.05f - side * 0.6f, b = away * 0.05f + side * 0.6f;
        Box(s, Vector3.Min(a, b), Vector3.Max(a, b) + new Vector3(0, 0, 0.05f), 0);
        var behind = away * 0.09f;          // 4 cm behind the lip's far face: its shadow at 20° reaches some 13 cm
        var open = away * 0.09f - away * 0.6f - side * 0.3f;   // the floor on the sun's side, open
        var eyeAt = away * 0.5f + new Vector3(0, 0, 0.4f);
        var look = Vector3.Normalize(-eyeAt + new Vector3(0, 0, 0.0f));
        var eye = new FreeCamera
        {
            Position = eyeAt * M,
            Yaw = MathF.Atan2(look.Y, look.X) * 180f / MathF.PI,
            Pitch = MathF.Asin(look.Z) * 180f / MathF.PI,
        };
        float At(ModernSettings settings, Vector3 p)
        {
            using var scene = new ModernScene(h.Gpu!, s);
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            const int W = 320, H = 240;
            var pixels = renderer.RenderToImage(scene, eye, W, H);
            var c = Vector4.Transform(new Vector4(p * M, 1), ModernRenderer.ViewProjection(eye, (float)W / H));
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
            return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
        }
        float offBehind = At(Settings(0), behind), onBehind = At(Settings(16), behind);
        float offOpen = At(Settings(0), open), onOpen = At(Settings(16), open);
        Assert.True(onBehind < 0.85f * offBehind, $"behind the lip: without {offBehind:0.0}, with {onBehind:0.0}");
        Assert.True(MathF.Abs(onOpen - offOpen) <= 3f, $"the open floor: without {offOpen:0.0}, with {onOpen:0.0}");
    }
}
