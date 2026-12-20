// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>A light's clearance</b> (Vitomir's own; a request of the levels' about a fixture's own parts in its light's shadow):
/// nothing within a light's clearance casts into its shadow cube. On the GPU, a light a metre over a floor with a 10 cm pan
/// 5 cm under it (its shadow two metres across) and a plate 40 cm under it off to the side: without a clearance the floor
/// under the light is dark; with 10 cm the pan casts nothing and the floor is lit, while the plate outside the clearance
/// still throws its shadow.
/// </summary>
[Collection("headless")]
public class ModernLightClearanceTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    static void Quad(GltfScene s, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var t = new Vector4(Vector3.Normalize(b - a), 1);
        var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M, });
        s.Min = Vector3.Min(s.Min, Vector3.Min(a, c) * M); s.Max = Vector3.Max(s.Max, Vector3.Max(a, c) * M);
    }

    [Fact]
    public void Nothing_within_a_lights_clearance_casts_its_shadow_and_what_lies_beyond_still_does()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var room = new GltfScene();
        room.Materials.Add(new GltfMaterial { Name = "stuff", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
        Quad(room, new(-3, -3, 0), new(3, -3, 0), new(3, 3, 0), new(-3, 3, 0));
        Quad(room, new(-0.05f, -0.05f, 0.95f), new(0.05f, -0.05f, 0.95f), new(0.05f, 0.05f, 0.95f), new(-0.05f, 0.05f, 0.95f));   // the pan
        Quad(room, new(0.25f, 0.25f, 0.6f), new(0.45f, 0.25f, 0.6f), new(0.45f, 0.45f, 0.6f), new(0.25f, 0.45f, 0.6f));            // the plate
        var eye = new FreeCamera { Position = new Vector3(0, -2.2f, 2.4f) * M, Yaw = 90, Pitch = -45 };
        const int W = 320, H = 240;
        (float Under, float Plate, float Open) Look(float clear)
        {
            var settings = new ModernSettings
            {
                SunElevation = 40, SunIntensity = 0.0001f, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false,
                SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = false,
                LightShadows = 1, LightShadowResolution = 512,
            };
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            scene.Lights.Add(new ModernPointLight(new Vector3(0, 0, 1.0f) * M, Vector3.One * 0.8f, 6 * M, Clear: clear * M));
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            var pixels = renderer.RenderToImage(scene, eye, W, H);
            var vp = ModernRenderer.ViewProjection(eye, (float)W / H);
            float At(Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), vp);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
            }
            // Under the light (in the pan's shadow, clear of the plate's), in the plate's shadow (0.625 to 1.125 m out on
            // both axes; the pan's reaches a metre), and the floor as far from the light, clear of the plate's.
            return (At(new(-0.3f, -0.3f, 0)), At(new(0.85f, 0.85f, 0)), At(new(-0.85f, 0.85f, 0)));
        }
        var none = Look(0f);
        var clear = Look(0.1f);
        Assert.True(none.Under < 0.1f * clear.Under, $"without a clearance, under the light {none.Under:0.0} against {clear.Under:0.0}");
        Assert.True(clear.Under > 20f, $"with one the floor under the light is lit: {clear.Under:0.0}");
        Assert.True(clear.Plate < 0.1f * clear.Open, $"the plate beyond the clearance still shadows: {clear.Plate:0.0} against the open floor's {clear.Open:0.0}");
        Assert.True(none.Plate < 0.1f * clear.Open, $"and did without one: {none.Plate:0.0}");
    }
}
