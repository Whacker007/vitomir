// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.LevelCook;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using static SDL.SDL3;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>A fixture lit and out, in the picture</b> (Vitomir's own; a request of the levels', stage 1): a small level cooked here, a floor with a
/// lamp over it, the lamp's light and its flame (a small box, the fixture's part) drawn through <see cref="CellStreamScene"/> by
/// night. Lit, the floor under it is lit and the flame is drawn; out, the floor is dark and the flame is gone. Asserts what the
/// change must show, not the exact picture, so it holds on any device.
/// </summary>
[Collection("headless")]
public unsafe class CellFixtureFrameTests(Headless h)
{
    const int W = 320, H = 180;
    const float M = L2Manifest.EngineUnitsPerMetre;

    static L2Vertex Vertex(Vector3 p, Vector3 n, uint colour) => new() { Position = p, Normal = n, Tangent = new(1, 0, 0, 1), Uv0 = new(p.X, p.Y), Color = colour };

    /// <summary>A flat square facing up, of a vertex colour (RGBA8, R in the lowest byte).</summary>
    static CookMesh Quad(string name, int material, Vector3 min, Vector3 max, uint colour = 0xffffffff, int part = 0)
    {
        var v = new[] { new Vector3(min.X, min.Y, max.Z), new(max.X, min.Y, max.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z) };
        return new CookMesh(name, material, [.. v.Select(p => Vertex(p, Vector3.UnitZ, colour))], [0, 1, 2, 0, 2, 3], part);
    }

    static string Cook(string root)
    {
        var package = L2Package.PathFor(root, "fixtureframe");
        var floor = Quad("floor", 0, new(-6, -6, 0), new(6, 6, 0));
        var flame = Quad("lamp_flame", 1, new(2.4f, -0.6f, 0), new(3.6f, 0.6f, 0.4f), colour: 0xffff0000, part: 1);   // blue, 0.4 m up
        CellCook.Cook(new CellCookInput
        {
            Name = "fixtureframe", Vertices = [.. floor.Vertices.Select(v => v.Position * M)], Indices = [.. floor.Indices.Select(i => (int)i)],
            TriangleMaterials = new int[2], Materials = ["ground", "flame"], Ground = m => m == "ground", Passable = _ => false,
            Meshes = [floor, flame], CellSize = 48,
            Lights = [new L2Light("lamp_light", L2Light.Point, new Vector3(3, 0, 1.2f), new Vector3(1f, 0.7f, 0.4f), 6f, 6f, Shadows: false)],
            Fixtures = [new L2Fixture { Name = "lamp", Kind = "lamp", Lights = ["lamp_light"],
                                        States = [new() { Name = "lit", Share = 1 }, new() { Name = "out", Share = 0 }] }],
            FixtureParts = [new L2FixturePart { Fixture = 0, States = ["lit"] }],
        }, package);
        return package;
    }

    [Fact]
    public void A_fixture_lit_lights_the_floor_and_shows_its_flame_and_out_does_neither()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-fixtureframe-" + Guid.NewGuid().ToString("N"));
        try
        {
            var package = Cook(root);
            var settings = new ModernSettings { SunAzimuth = 180, SunElevation = -20, HazeVisibilityMetres = 0 };
            using var stream = new CellStreamScene(h.Gpu!, Vitomir.Platform.Render.Level.RenderLevel.Load(package), 1f, new ModernStreamSettings());
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            // From above the lamp, looking down at it a little ahead.
            var camera = new FreeCamera { Position = new Vector3(0, 0, 6f) * M, Yaw = 0, Pitch = -55 };
            var viewProj = ModernRenderer.ViewProjection(camera, (float)W / H);
            stream.LoadNow(camera.Position, viewProj);
            Assert.NotNull(stream.Fixtures);
            byte[] Frame(int state, double seconds)
            {
                stream.Fixtures!.Follow([state], night: true, seconds);
                var cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
                stream.Update(cmd, camera.Position, viewProj);
                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
                SDL_WaitForGPUFences(h.Gpu!.Device, true, &fence, 1);
                SDL_ReleaseGPUFence(h.Gpu!.Device, fence);
                return renderer.RenderToImage(stream.Scene, camera, W, H);
            }
            int At(byte[] pixels, Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), viewProj);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return pixels[o] + pixels[o + 1] + pixels[o + 2];
            }
            var lit = Frame(0, 0);
            var drawsLit = stream.Scene.Draws.Count;
            var dark = Frame(1, 10);                                                    // out, eased all the way
            var drawsOut = stream.Scene.Draws.Count;
            Assert.True(drawsOut < drawsLit, $"{drawsLit} draws lit, {drawsOut} out");   // the flame's draws left out
            var floorNear = new Vector3(3, 1.2f, 0);                                    // the floor beside the flame, under the light
            Assert.True(At(lit, floorNear) > At(dark, floorNear) + 30, $"the floor lit {At(lit, floorNear)}, out {At(dark, floorNear)}");
            // By day the flame's square shows blue over the white floor while it is lit, and is gone when out.
            settings.SunElevation = 40;
            var day = Frame(0, 20);
            var dayOut = Frame(1, 30);
            int Blue(byte[] pixels, Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), viewProj);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return pixels[o + 2] - pixels[o];
            }
            var flameAt = new Vector3(3, 0, 0.4f);
            Assert.True(Blue(day, flameAt) > Blue(dayOut, flameAt) + 20, $"blue over red lit {Blue(day, flameAt)}, out {Blue(dayOut, flameAt)}");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
