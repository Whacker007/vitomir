// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>The height map kept</b> (Vitomir's own): the scene seen from above for the sky's occlusion is drawn again only when
/// something under it changed. On the GPU, a floor, a wall and a moving block: the second frame from the same place keeps the
/// map and draws the picture a renderer drawing it every frame draws; a camera moved a few meters draws it again, and so does
/// the block moved, and moved back, while a frame with nothing changed keeps it.
/// </summary>
[Collection("headless")]
public class ModernHeightMapKeepTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    static void Box(GltfScene s, Vector3 lo, Vector3 hi, int mover = 0)
    {
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            var t = new Vector4(Vector3.Normalize(b - a), 1);
            var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
            s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M, Mover = mover });
        }
        var (x0, y0, z0, x1, y1, z1) = (lo.X, lo.Y, lo.Z, hi.X, hi.Y, hi.Z);
        Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), Vector3.UnitZ);
        Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), -Vector3.UnitY);
        Quad(new(x1, y1, z0), new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1), Vector3.UnitY);
        Quad(new(x0, y1, z0), new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), -Vector3.UnitX);
        Quad(new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1), Vector3.UnitX);
        s.Min = Vector3.Min(s.Min, lo * M); s.Max = Vector3.Max(s.Max, hi * M);
    }

    [Fact]
    public void The_height_map_is_drawn_again_only_when_its_square_or_a_caster_in_it_changes_and_the_picture_is_the_same()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "stone", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 0.9f });
        Box(s, new(-6, -6, -0.1f), new(6, 6, 0));
        Box(s, new(1, -3, 0), new(1.4f, 3, 4));                       // a wall
        Box(s, new(-1.5f, -0.5f, 0), new(-0.5f, 0.5f, 1), mover: 1);  // a block that moves
        var settings = new ModernSettings
        {
            SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, Volumetric = false, SsrSteps = 0, Fxaa = false,
            Taa = false, MacroVariation = false, Shadows = false, AmbientOcclusion = true, SkyOcclusion = true,
        };
        using var scene = new ModernScene(h.Gpu!, s);
        using var kept = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        using var every = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat) { KeepHeightMap = false };
        var eye = new FreeCamera { Position = new Vector3(-4, -3, 2.5f) * M, Yaw = 35, Pitch = -25 };
        const int W = 160, H = 120;

        kept.RenderToImage(scene, eye, W, H);
        every.RenderToImage(scene, eye, W, H);
        Assert.Equal((1, 0), kept.HeightMaps);
        // The same place: kept, and the picture is the one drawn with the map drawn again.
        var second = kept.RenderToImage(scene, eye, W, H);
        Assert.Equal((1, 1), kept.HeightMaps);
        Assert.Equal(every.RenderToImage(scene, eye, W, H), second);
        Assert.Equal((2, 0), every.HeightMaps);
        // The camera a few meters on: the square moves, drawn again; back, again (another square).
        var on = new FreeCamera { Position = eye.Position + new Vector3(3, 0, 0) * M, Yaw = eye.Yaw, Pitch = eye.Pitch };
        kept.RenderToImage(scene, on, W, H);
        Assert.Equal((2, 1), kept.HeightMaps);
        kept.RenderToImage(scene, eye, W, H);
        Assert.Equal((3, 1), kept.HeightMaps);
        // The block raised: drawn again; the same pose next frame, kept; back at rest, drawn again.
        scene.MoverPose(1, Matrix4x4.CreateTranslation(new Vector3(0, 0, 0.5f) * M));
        var raised = kept.RenderToImage(scene, eye, W, H);
        Assert.Equal((4, 1), kept.HeightMaps);
        Assert.Equal(raised, kept.RenderToImage(scene, eye, W, H));
        Assert.Equal((4, 2), kept.HeightMaps);
        scene.MoverPose(1, Matrix4x4.Identity);
        kept.RenderToImage(scene, eye, W, H);
        Assert.Equal((5, 2), kept.HeightMaps);
    }
}
