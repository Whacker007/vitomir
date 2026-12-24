// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>The far sun cascades kept between their turns</b> (Vitomir's own; <see cref="ModernSettings.FarCascadeEvery"/>): at 1 every
/// cascade is drawn every frame; at 2 a far cascade drawn a frame before is kept on its off turn while the view still lies inside
/// it, and the picture is the same as when every cascade is drawn; a view turned away from it draws them all again.
/// </summary>
[Collection("headless")]
public class ModernFarCascadeTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    [Fact]
    public void A_far_cascade_kept_on_its_off_turn_gives_the_same_picture_and_a_turned_view_draws_them_all()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        const int W = 320, H = 180;
        // A floor 300 m long with posts along it, near and far, so every cascade has a shadow to keep.
        var room = Room();
        var eye = new FreeCamera { Position = new Vector3(0, -5, 2f) * M, Yaw = 90, Pitch = -6 };
        var turned = new FreeCamera { Position = eye.Position, Yaw = 0, Pitch = -6 };
        (byte[] Second, int Kept, byte[] Turned, int KeptTurned) Frames(int every)
        {
            var settings = new ModernSettings
            {
                SunAzimuth = 200, SunElevation = 35, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false,
                SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, LightShadows = 0,
                Cascades = 4, FarCascadeEvery = every,
            };
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            renderer.RenderToImage(scene, eye, W, H);
            var second = renderer.RenderToImage(scene, eye, W, H);
            int kept = renderer.LastCascadesKept;
            renderer.RenderToImage(scene, eye, W, H);
            var away = renderer.RenderToImage(scene, turned, W, H);
            return (second, kept, away, renderer.LastCascadesKept);
        }
        var each = Frames(1);
        var kept = Frames(2);
        Assert.Equal(0, each.Kept);
        Assert.Equal(1, kept.Kept);                         // the second frame keeps one far cascade, on its off turn
        Assert.Equal(each.Second, kept.Second);            // and the picture is the same
        Assert.Equal(0, kept.KeptTurned);                   // turned away, the view leaves the kept maps: all drawn again
        Assert.Equal(each.Turned, kept.Turned);
    }

    static GltfScene Room()
    {
        var room = new GltfScene();
        room.Materials.Add(new GltfMaterial { Name = "floor", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
        Quad(room, 0, new(-40, -10, 0), new(40, -10, 0), new(40, 300, 0), new(-40, 300, 0));
        foreach (float y in new[] { 3f, 10f, 25f, 60f, 120f, 200f })
            Box(room, 0, new(-0.5f, y, 0), new(0.5f, y + 1, 3 + y / 20));
        return room;
    }

    static void Quad(GltfScene s, int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var t = new Vector4(Vector3.Normalize(b - a), 1);
        var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = Vector3.Min(Vector3.Min(a, b), Vector3.Min(c, d)) * M, Max = Vector3.Max(Vector3.Max(a, b), Vector3.Max(c, d)) * M, });
        s.Min = Vector3.Min(s.Min, Vector3.Min(Vector3.Min(a, b), Vector3.Min(c, d)) * M); s.Max = Vector3.Max(s.Max, Vector3.Max(Vector3.Max(a, b), Vector3.Max(c, d)) * M);
    }

    static void Box(GltfScene s, int material, Vector3 lo, Vector3 hi)
    {
        Vector3 P(float x, float y, float z) => new(x, y, z);
        Quad(s, material, P(lo.X, lo.Y, hi.Z), P(hi.X, lo.Y, hi.Z), P(hi.X, hi.Y, hi.Z), P(lo.X, hi.Y, hi.Z));
        Quad(s, material, P(lo.X, lo.Y, lo.Z), P(hi.X, lo.Y, lo.Z), P(hi.X, lo.Y, hi.Z), P(lo.X, lo.Y, hi.Z));
        Quad(s, material, P(hi.X, lo.Y, lo.Z), P(hi.X, hi.Y, lo.Z), P(hi.X, hi.Y, hi.Z), P(hi.X, lo.Y, hi.Z));
        Quad(s, material, P(hi.X, hi.Y, lo.Z), P(lo.X, hi.Y, lo.Z), P(lo.X, hi.Y, hi.Z), P(hi.X, hi.Y, hi.Z));
        Quad(s, material, P(lo.X, hi.Y, lo.Z), P(lo.X, lo.Y, lo.Z), P(lo.X, lo.Y, hi.Z), P(lo.X, hi.Y, hi.Z));
    }
}
