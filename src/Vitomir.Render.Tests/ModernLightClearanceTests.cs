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
/// still throws its shadow. A wall torch's clearance reaching past its wall lets the light through that wall, unless the layout
/// gives the wall's plane: then only what is on the light's side of it is left out.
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

    [Fact]
    public void A_wall_torchs_clearance_given_its_walls_plane_leaves_out_its_holder_and_not_the_wall()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        // A floor, a wall at x 0 facing +x, the torch's light 0.42 m off it at 1.8 m up, and its holder's arm out from the wall 20 cm,
        // half a metre under the flame (its shadow a wedge down the wall under it). A clearance of 0.84 m reaches the arm and past the wall.
        var room = new GltfScene();
        room.Materials.Add(new GltfMaterial { Name = "stuff", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
        Quad(room, new(-3, -3, 0), new(3, -3, 0), new(3, 3, 0), new(-3, 3, 0));
        Quad(room, new(0, -3, 0), new(0, 3, 0), new(0, 3, 3), new(0, -3, 3));                                                     // the wall
        Quad(room, new(0, -0.08f, 1.3f), new(0.2f, -0.08f, 1.3f), new(0.2f, 0.08f, 1.3f), new(0, 0.08f, 1.3f));                  // the arm
        var front = new FreeCamera { Position = new Vector3(2.5f, 0, 1.5f) * M, Yaw = 180, Pitch = -5 };
        var behind = new FreeCamera { Position = new Vector3(-2.5f, 0, 1.6f) * M, Yaw = 0, Pitch = -35 };
        const int W = 320, H = 240;
        var settings = new ModernSettings
        {
            SunElevation = 40, SunIntensity = 0.0001f, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false,
            SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = false,
            LightShadows = 1, LightShadowResolution = 512,
        };
        // One scene and one renderer, the light changed between looks (a renderer made right after another was let go can be
        // handed the old one's targets by the driver, so each look here keeps to the same renderer): its cube is drawn again
        // whenever its clearance or its plane changes.
        using var scene = new ModernScene(h.Gpu!, room);
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        (float Plated, float Beside, float Behind, float WallOnly) Look(float clear, Vector4 plane)
        {
            scene.Lights.Clear();
            scene.Lights.Add(new ModernPointLight(new Vector3(0.42f, 0, 1.8f) * M, Vector3.One * 0.8f, 6 * M, Clear: clear * M,
                                                  ClearPlane: ModernPointLight.PlaneInUnits(plane, M)));
            float At(FreeCamera eye, Vector3 p)
            {
                var pixels = renderer.RenderToImage(scene, eye, W, H);
                var c = Vector4.Transform(new Vector4(p * M, 1), ModernRenderer.ViewProjection(eye, (float)W / H));
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                Assert.InRange(x, 1, W - 2); Assert.InRange(y, 1, H - 2);
                int o = (y * W + x) * 4;
                return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
            }
            // The wall in the arm's shadow (its ray from the light meets the arm 16 cm out), the wall beside it, the floor behind
            // the wall where a ray from the light through the wall within the clearance comes down (the arm on that ray too), and
            // the floor behind where such a ray misses the arm (the wall alone in its way).
            return (At(front, new(0, 0, 1.0f)), At(front, new(0, 0.6f, 1.0f)), At(behind, new(-0.84f, 0, 0)), At(behind, new(-0.84f, 0.5f, 0)));
        }
        var walled = Look(0.84f, new Vector4(1, 0, 0, 0));     // the clearance and the wall's plane: the arm nothing, the wall as ever
        var through = Look(0.84f, default);                    // the clearance alone: the arm casts nothing, nor does the wall
        var held = Look(0f, default);                          // no clearance: the arm shadows the wall, the wall the floor behind
        var again = Look(0.84f, new Vector4(1, 0, 0, 0));      // the plane again, after the others: the same as the first
        var away = Look(0.84f, new Vector4(-1, 0, 0, 0));      // the plane turned round: nothing on the light's side is left out
        var high = Look(0.84f, new Vector4(0, 0, 1, -1.25f));  // a level plane 1.25 m up: the arm above it left out, the wall's crossing below it casting
        var drawn = renderer.PointShadowsLastDrawn;
        string all = $"{h.Gpu!.Driver}: held {held}, through {through}, walled {walled}, again {again}, away {away}, high {high}; "
                   + $"the cube last drawn with {string.Join(" ", drawn.Clears)} and {string.Join(" ", drawn.Planes)}, drawn {drawn.Passes} times";
        Assert.True(held.Plated < 0.3f * held.Beside, $"the arm shadows the wall without a clearance; {all}");
        Assert.True(held.Behind < 3f && held.WallOnly < 3f, $"and the wall keeps the light from the floor behind it; {all}");
        Assert.True(through.Plated > 0.7f * through.Beside, $"within the clearance the arm casts nothing; {all}");
        Assert.True(through.Behind > 10f && through.WallOnly > 10f, $"but the light gets through the wall; {all}");
        Assert.True(walled.Plated > 0.7f * walled.Beside, $"with the wall's plane the arm still casts nothing; {all}");
        Assert.True(walled.Behind < 3f && walled.WallOnly < 3f, $"and the wall casts as ever; {all}");
        Assert.Equal(walled, again);
        Assert.True(away.Plated < 0.3f * away.Beside && away.Behind < 3f && away.WallOnly < 3f, $"with the plane turned round all casts; {all}");
        Assert.True(high.Plated > 0.7f * high.Beside && high.WallOnly < 3f, $"with a level plane the arm above it casts nothing, the wall below it casts; {all}");
    }
}
