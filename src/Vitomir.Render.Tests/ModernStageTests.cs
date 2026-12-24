// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>A frame's stages measured</b> (Vitomir's own; a request of the levels': where a slow place's frame goes;
/// <see cref="ModernRenderer.MeasureNext"/>): the next frame is drawn once more stage by stage, each waited for, and said in one line;
/// the frame drawn after it is the frame that would have been drawn without the measure.
/// </summary>
[Collection("headless")]
public unsafe class ModernStageTests(Headless h)
{
    const int W = 160, H = 90;
    const float M = Vitomir.Formats.L2.L2Manifest.EngineUnitsPerMetre;

    /// <summary>A grey floor 20 m square with a box on it, of one material.</summary>
    static GltfScene Floor()
    {
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "stone", BaseColorFactor = new Vector4(0.5f, 0.5f, 0.5f, 1), MetallicFactor = 0, RoughnessFactor = 0.8f });
        var v = new List<ModernVertex>(); var idx = new List<uint>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            uint o = (uint)v.Count;
            foreach (var p in new[] { a, b, c, d }) v.Add(new ModernVertex { Position = p * M, Normal = n, Tangent = new Vector4(Vector3.Normalize(b - a), 1), Color = 0xffffffffu });
            idx.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]);
        }
        Quad(new(-10, -10, 0), new(10, -10, 0), new(10, 10, 0), new(-10, 10, 0));
        Quad(new(-1, -1, 2), new(1, -1, 2), new(1, 1, 2), new(-1, 1, 2));
        Quad(new(-1, -1, 0), new(1, -1, 0), new(1, -1, 2), new(-1, -1, 2));
        var min = new Vector3(-10, -10, 0) * M; var max = new Vector3(10, 10, 2) * M;
        s.Primitives.Add(new GltfPrimitive { Name = "floor", Vertices = [.. v], Indices = [.. idx], Material = 0, Min = min, Max = max });
        s.Min = min; s.Max = max;
        return s;
    }

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -8, 3) * M, Yaw = 90, Pitch = -15 };

    [Fact]
    public void The_next_frame_is_measured_stage_by_stage_and_the_frame_after_it_is_unchanged()
    {
        var settings = new ModernSettings { SsrSteps = 0, Taa = false };   // nothing that reads the frame before: the frames compare exactly
        using var scene = new ModernScene(h.Gpu!, Floor());
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        var plain = renderer.RenderToImage(scene, Eye, W, H);
        Assert.Empty(renderer.LastStages);
        string? said = null;
        renderer.MeasureNext(line => said = line);
        var after = renderer.RenderToImage(scene, Eye, W, H);
        Assert.Equal(plain, after);                                                      // the frame on the screen as without the measure
        Assert.NotNull(said);
        var names = renderer.LastStages.Select(s => s.Name).ToList();
        Assert.Equal(["lights", "sun shadows", "light shadows", "detail, air and probes", "depth and normals", "clouds", "ambient occlusion",
                      "sun shafts", "reflections", "surfaces, sky and the seen-through", "heat haze", "temporal anti-aliasing", "bloom, tone and the last filter"], names);
        Assert.All(renderer.LastStages, s => Assert.True(s.GpuMs >= 0 && s.ProcessorMs >= 0, $"{s}"));
        Assert.StartsWith($"frame stages at {W}x{H}, the GPU's ms (the processor's): lights ", said);
        Assert.Contains("ms on the GPU", said);
        Assert.Contains("; the costliest: ", said);
        Assert.Contains($"{renderer.LastDrawn} of {scene.Draws.Count} draws in view, {renderer.LastLights} lights; the sun's casters by cascade, near to far: ", said);
        // The sun's casters, one per cascade: the floor and its box (six triangles, none cut out) in each cascade that meets them.
        Assert.Equal(settings.Cascades, renderer.LastCasters.Count);
        Assert.All(renderer.LastCasters, c => Assert.True(c.Draws <= 1 && c.Triangles == 6 * c.Draws && c.CutTriangles == 0, $"{c}"));
        Assert.Contains(renderer.LastCasters, c => c.Draws == 1);
        // Asked once, measured once.
        said = null;
        renderer.RenderToImage(scene, Eye, W, H);
        Assert.Null(said);
    }

    [Fact]
    public void A_measured_frames_line_names_its_costliest_stages()
    {
        var line = ModernRenderer.StagesLine([new("lights", 0.1, 0.2), new("sun shadows", 0.3, 9.5), new("surfaces", 1.2, 20.25), new("post", 0.1, 1.0)],
                                             2560, 1440, 148, 225, 26);
        Assert.Equal("frame stages at 2560x1440, the GPU's ms (the processor's): lights 0.2 (0.1), sun shadows 9.5 (0.3), surfaces 20.3 (1.2), post 1.0 (0.1); "
                   + "in all 31.0 ms on the GPU, 1.7 on the processor; the costliest: surfaces 20.3, sun shadows 9.5, post 1.0; 148 of 225 draws in view, 26 lights", line);
    }

    [Fact]
    public void A_measured_frames_line_says_the_suns_casters_by_cascade()
    {
        var line = ModernRenderer.StagesLine([new("sun shadows", 0.3, 7.7)], 2560, 1440, 158, 236, 26,
                                             [new(1, 12_000, 0), new(40, 1_250_000, 312_500), new(0, 0, 0)]);
        Assert.EndsWith("158 of 236 draws in view, 26 lights; the sun's casters by cascade, near to far: 1 draw of 12,000 triangles (0 % cut out), "
                      + "40 draws of 1.25 M triangles (25 % cut out), 0 draws of 0 triangles (0 % cut out)", line);
    }
}
