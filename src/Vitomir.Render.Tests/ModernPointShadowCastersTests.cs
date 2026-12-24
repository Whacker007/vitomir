// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>What casts into a light's cube</b> (Vitomir's own; the levels' report of a torch's light up a parapet's corner over the walk's
/// boards): a shadowed light's cube is drawn from the scene's casters about the light, in view or not
/// (<see cref="ModernScene.Casters"/>), and drawn again when they change. A streamed level's draws are only the cells in view, and the
/// cubes were drawn once from them: what lay out of view, or was not yet streamed in, or was then a cell's other level of detail,
/// stayed out of the cube (or in it) until the lights that cast changed. On the GPU, a light a metre over a floor with a plate 40 cm
/// under it: the plate kept out of the camera's draws still throws its shadow, and a plate that joins the casters after the first
/// frame throws it from the next.
/// </summary>
[Collection("headless")]
public class ModernPointShadowCastersTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;
    const int W = 320, H = 240;

    static void Quad(GltfScene s, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var t = new Vector4(Vector3.Normalize(b - a), 1);
        var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M, });
        s.Min = Vector3.Min(s.Min, Vector3.Min(a, c) * M); s.Max = Vector3.Max(s.Max, Vector3.Max(a, c) * M);
    }

    /// <summary>A floor, and a plate 0.4 m under a light 1 m over the floor's middle, off to the side (its shadow 0.625 to 1.125 m out).</summary>
    static GltfScene Room()
    {
        var room = new GltfScene();
        room.Materials.Add(new GltfMaterial { Name = "stuff", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
        Quad(room, new(-3, -3, 0), new(3, -3, 0), new(3, 3, 0), new(-3, 3, 0));
        Quad(room, new(0.25f, 0.25f, 0.6f), new(0.45f, 0.25f, 0.6f), new(0.45f, 0.45f, 0.6f), new(0.25f, 0.45f, 0.6f));
        return room;
    }

    static ModernSettings Settings() => new()
    {
        SunElevation = 40, SunIntensity = 0.0001f, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false,
        SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = false,
        LightShadows = 1, LightShadowResolution = 512,
    };

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -2.2f, 2.4f) * M, Yaw = 90, Pitch = -45 };

    /// <summary>The floor's brightness in the plate's shadow and as far from the light out of it.</summary>
    static (float Shade, float Open) Read(byte[] pixels)
    {
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        float At(Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
            return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
        }
        return (At(new(0.85f, 0.85f, 0)), At(new(-0.85f, 0.85f, 0)));
    }

    static void Light(ModernScene scene)
    {
        scene.Lights.Clear();
        scene.Lights.Add(new ModernPointLight(new Vector3(0, 0, 1.0f) * M, Vector3.One * 0.8f, 6 * M));
    }

    [Fact]
    public void A_caster_out_of_the_cameras_draws_still_throws_a_lights_shadow()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        using var scene = new ModernScene(h.Gpu!, Room());
        Light(scene);
        var all = scene.Draws.ToList();
        // As a streamed level's: the camera's draws without the plate (its cell out of view), the casters with it.
        scene.Draws = [all[0]];
        scene.Casters = all;
        using var renderer = new ModernRenderer(h.Gpu!, Settings(), h.Gpu!.ColorFormat);
        var (shade, open) = Read(renderer.RenderToImage(scene, Eye, W, H));
        Assert.True(open > 20f, $"the open floor is lit: {open:0.0}");
        Assert.True(shade < 0.1f * open, $"the plate out of view shadows the floor: {shade:0.0} against the open floor's {open:0.0}");
    }

    [Fact]
    public void A_caster_that_joins_after_the_cube_was_drawn_throws_its_shadow_from_the_next_frame()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        using var scene = new ModernScene(h.Gpu!, Room());
        Light(scene);
        var all = scene.Draws.ToList();
        using var renderer = new ModernRenderer(h.Gpu!, Settings(), h.Gpu!.ColorFormat);
        // The first frame without the plate (its cell not yet streamed in), the next with it, the lights the same.
        scene.Draws = [all[0]];
        scene.Casters = [all[0]];
        var (before, open) = Read(renderer.RenderToImage(scene, Eye, W, H));
        Assert.True(before > 0.5f * open, $"without the plate the floor there is lit: {before:0.0} against {open:0.0}");
        scene.Casters = all;
        var (after, open2) = Read(renderer.RenderToImage(scene, Eye, W, H));
        Assert.True(after < 0.1f * open2, $"with it, its shadow from the next frame: {after:0.0} against the open floor's {open2:0.0}");
        // And out again (a cell let go, or drawn at its other level of detail): the cube follows.
        scene.Casters = [all[0]];
        var (gone, open3) = Read(renderer.RenderToImage(scene, Eye, W, H));
        Assert.True(gone > 0.5f * open3, $"the plate gone, the floor there lit again: {gone:0.0} against {open3:0.0}");
    }
}
