// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>The heat haze</b> (Vitomir's own; ModernHaze.hlsl): the plumes drawn are those in reach and in view, the nearest sixteen; on the
/// GPU a plume bends the picture behind it and nothing beyond its edge, one behind a wall bends nothing, and with the setting off
/// the picture is as without a plume.
/// </summary>
[Collection("headless")]
public class ModernHeatHazeTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    [Fact]
    public void The_plumes_drawn_are_the_nearest_in_reach_and_in_view()
    {
        var eye = new FreeCamera { Position = Vector3.Zero, Yaw = 90, Pitch = 0 };   // looking along +y
        var planes = ModernMath.FrustumPlanes(ModernRenderer.ViewProjection(eye, 16f / 9f));
        var sources = new List<ModernHazeSource>
        {
            new(new Vector3(0, 10, -1) * M, 0.4f * M, 1.8f * M, 1f),     // ahead
            new(new Vector3(0, -10, -1) * M, 0.4f * M, 1.8f * M, 1f),    // behind
            new(new Vector3(0, 70, -1) * M, 0.4f * M, 1.8f * M, 1f),     // beyond reach
            new(new Vector3(0, 5, -1) * M, 0.4f * M, 1.8f * M, 0f),      // out
            new(new Vector3(1, 4, -1) * M, 0.4f * M, 1.8f * M, 0.5f),    // nearer, ahead
        };
        var chosen = new List<(float, int)>();
        Assert.Equal(2, ModernRenderer.HazeChosen(sources, eye.Position, planes, chosen));
        Assert.Equal([4, 0], chosen.Select(c => c.Item2));
        for (int i = 0; i < 30; i++) sources.Add(new(new Vector3(0, 20 + i, -1) * M, 0.4f * M, 1.8f * M, 1f));
        Assert.Equal(ModernRenderer.HazeMost, ModernRenderer.HazeChosen(sources, eye.Position, planes, chosen));
        Assert.Equal([4, 0, 5, 6], chosen.Take(4).Select(c => c.Item2));
    }

    [Fact]
    public void On_the_GPU_a_plume_bends_the_picture_behind_it_and_nothing_beyond_its_edge_nor_behind_a_wall()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        const int W = 320, H = 240;
        var eye = new FreeCamera { Position = new Vector3(0, 0, 1.2f) * M, Yaw = 90, Pitch = 0 };
        byte[] Look(ModernHazeSource? plume, bool on = true, float wallAt = 4f)
        {
            // A wall of narrow upright stripes, light and dark, four metres ahead: a bend across shows at once.
            var room = new GltfScene();
            room.Materials.Add(new GltfMaterial { Name = "light", BaseColorFactor = new Vector4(0.9f, 0.9f, 0.9f, 1), EmissiveFactor = new Vector3(0.9f), EmissiveStrength = 1, MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
            room.Materials.Add(new GltfMaterial { Name = "dark", BaseColorFactor = new Vector4(0.05f, 0.05f, 0.05f, 1), MetallicFactor = 0, RoughnessFactor = 1, DoubleSided = true });
            for (int i = -40; i < 40; i++)
            {
                float x0 = i * 0.05f, x1 = x0 + 0.05f;
                Quad(room, i & 1, new(x0, wallAt, -1), new(x1, wallAt, -1), new(x1, wallAt, 4), new(x0, wallAt, 4));
            }
            var settings = new ModernSettings
            {
                SunElevation = 40, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
                Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = false, LightShadows = 0, HeatHaze = on,
            };
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            if (plume is { } p) scene.Haze.Add(p);
            scene.HazeSeconds = 1.25;
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            return renderer.RenderToImage(scene, eye, W, H);
        }
        var plain = Look(null);
        var flame = new ModernHazeSource(new Vector3(0, 2f, 0.3f) * M, 0.45f * M, 1.8f * M, 1f);
        var bent = Look(flame);
        // The plume's rectangle on the picture, from its box's corners, and how many pixels inside and outside it changed.
        var vp = ModernRenderer.ViewProjection(eye, (float)W / H);
        int x0 = W, x1 = 0, y0 = H, y1 = 0;
        for (int k = 0; k < 8; k++)
        {
            var c = new Vector3((k & 1) == 0 ? -0.45f : 0.45f, (k & 2) == 0 ? 1.55f : 2.45f, (k & 4) == 0 ? 0.3f : 2.1f);
            var q = Vector4.Transform(new Vector4(c * M, 1), vp);
            int x = (int)((q.X / q.W * 0.5f + 0.5f) * W), y = (int)((0.5f - q.Y / q.W * 0.5f) * H);
            (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
        }
        int inside = 0, outside = 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int o = (y * W + x) * 4;
                bool differs = Math.Abs(plain[o] - bent[o]) + Math.Abs(plain[o + 1] - bent[o + 1]) + Math.Abs(plain[o + 2] - bent[o + 2]) > 6;
                if (!differs) continue;
                if (x >= x0 - 2 && x <= x1 + 2 && y >= y0 - 2 && y <= y1 + 2) inside++; else outside++;
            }
        Assert.True(inside > 100, $"the plume bends the stripes behind it: {inside} pixels changed in its {x1 - x0} × {y1 - y0}");
        Assert.Equal(0, outside);
        // Behind the wall (the wall at 1.5 m, the plume at 2 m): nothing; and with the setting off, nothing.
        Assert.Equal(Look(null, wallAt: 1.5f), Look(flame, wallAt: 1.5f));
        Assert.Equal(plain, Look(flame, on: false));
    }

    static void Quad(GltfScene s, int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var t = new Vector4(Vector3.Normalize(b - a), 1);
        var vs = new[] { a, b, c, d }.Select(p => new ModernVertex { Position = p * M, Normal = n, Tangent = t, Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = Vector3.Min(a, c) * M, Max = Vector3.Max(a, c) * M, });
        s.Min = Vector3.Min(s.Min, Vector3.Min(a, c) * M); s.Max = Vector3.Max(s.Max, Vector3.Max(a, c) * M);
    }
}
