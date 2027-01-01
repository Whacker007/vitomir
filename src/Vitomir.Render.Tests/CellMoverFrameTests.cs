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
/// <b>A part that moves, in the picture</b> (Vitomir's own; a request of the levels', stage 3): a small level cooked here, a white floor
/// with a blue lid lying on it (the level's one moving part), drawn through <see cref="CellStreamScene"/> by day. At rest the picture is
/// the same to the byte as with no poses given; slid two meters, the lid is drawn there and the floor shows where it was, its box with
/// it; turned a quarter about the level's middle, it is drawn where the turn puts it, lit as it was (its normals turned with it).
/// Asserts what the change must show, not the exact picture, so it holds on any device.
/// </summary>
[Collection("headless")]
public unsafe class CellMoverFrameTests(Headless h)
{
    const int W = 320, H = 180;
    const float M = L2Manifest.EngineUnitsPerMetre;

    static L2Vertex Vertex(Vector3 p, Vector3 n, uint colour) => new() { Position = p, Normal = n, Tangent = new(1, 0, 0, 1), Uv0 = new(p.X, p.Y), Color = colour };

    /// <summary>A flat square facing up, of a vertex colour (RGBA8, R in the lowest byte).</summary>
    static CookMesh Quad(string name, int material, Vector3 min, Vector3 max, uint colour = 0xffffffff, int mover = 0)
    {
        var v = new[] { new Vector3(min.X, min.Y, max.Z), new(max.X, min.Y, max.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z) };
        return new CookMesh(name, material, [.. v.Select(p => Vertex(p, Vector3.UnitZ, colour))], [0, 1, 2, 0, 2, 3], Mover: mover);
    }

    /// <summary>
    /// The level: the floor and the lid, which slides two meters along +Y. <paramref name="stays"/>: the lid is a prop on a skin's piece
    /// whose every corner is bound to a joint that doesn't move (its tangents' side 1.25 long): it stays where it rests.
    /// </summary>
    static string Cook(string root, bool stays = false)
    {
        var package = L2Package.PathFor(root, "moverframe");
        var floor = Quad("floor", 0, new(-6, -6, 0), new(6, 6, 0));
        var lid = Quad("lid", 1, new(2.4f, -0.6f, 0), new(3.6f, 0.6f, 0.2f), colour: 0xffff0000, mover: 1);   // blue, 0.2 m up
        if (stays) lid = lid with { Vertices = [.. lid.Vertices.Select(v => v with { Tangent = v.Tangent with { W = GltfPrimitive.StaysSide } })] };
        var poses = new List<float>();
        for (int i = 0; i <= 30; i++) L2MoverPart.Write(Matrix4x4.CreateTranslation(0, i / 30f * 2f, 0), poses);
        CellCook.Cook(new CellCookInput
        {
            Name = "moverframe", Vertices = [.. floor.Vertices.Select(v => v.Position * M)], Indices = [.. floor.Indices.Select(i => (int)i)],
            TriangleMaterials = new int[2], Materials = ["ground", "oak"], Ground = m => m == "ground", Passable = _ => false,
            Meshes = [floor, lid], CellSize = 48,
            Movers = [new L2Mover
            {
                Name = "lid", Motion = stays ? "skin" : "slide", Axis = [0, 1, 0], Pivot = [3, 0, 0.2f], Range = 2, States = ["shut", "open"],
                Clips = [new() { Name = "open", From = "shut", To = "open", Seconds = 1 }], Rest = "shut", Start = new() { Day = "shut", Night = "shut" },
            }],
            MoverParts = [new L2MoverPart { Mover = 0, Node = "lid", Poses = [[.. poses]], Collision = [] }],
        }, package);
        return package;
    }

    [Fact]
    public void A_part_at_rest_is_drawn_as_before_and_moved_it_is_drawn_and_boxed_where_its_pose_puts_it()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-moverframe-" + Guid.NewGuid().ToString("N"));
        try
        {
            var package = Cook(root);
            var settings = new ModernSettings { SunAzimuth = 180, SunElevation = 50, HazeVisibilityMetres = 0 };
            using var stream = new CellStreamScene(h.Gpu!, Vitomir.Platform.Render.Level.RenderLevel.Load(package), 1f, new ModernStreamSettings());
            // From above the level's middle, looking down.
            var camera = new FreeCamera { Position = new Vector3(0, 0, 9f) * M, Yaw = 0, Pitch = -89 };
            var viewProj = ModernRenderer.ViewProjection(camera, (float)W / H);
            stream.LoadNow(camera.Position, viewProj);
            byte[] Frame(Matrix4x4[]? poses)
            {
                if (poses is not null) stream.Movers(poses);
                var cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
                stream.Update(cmd, camera.Position, viewProj);
                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
                SDL_WaitForGPUFences(h.Gpu!.Device, true, &fence, 1);
                SDL_ReleaseGPUFence(h.Gpu!.Device, fence);
                using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);   // each picture its own, so none carries the last's history
                return renderer.RenderToImage(stream.Scene, camera, W, H);
            }
            int Blue(byte[] pixels, Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), viewProj);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return pixels[o + 2] - pixels[o];
            }
            ModernScene.Draw Lid()   // the lid's draws (the cell's and its block's far version's), all in one place
            {
                var lids = stream.Scene.Draws.Where(d => d.Mover == 1).ToList();
                Assert.NotEmpty(lids);
                Assert.All(lids, d => Assert.Equal((lids[0].Min, lids[0].Max), (d.Min, d.Max)));
                return lids[0];
            }
            _ = Frame(null);                                                                   // the device's first picture, warmed up
            var none = Frame(null);
            var rest = Frame([Matrix4x4.Identity]);
            Assert.Equal(none, rest);                                                          // at rest: as if there were no movers
            var restBox = Lid();
            var (here, there) = (new Vector3(3, 0, 0.2f), new Vector3(3, 2, 0.2f));
            Assert.True(Blue(rest, here) > Blue(rest, there) + 20, $"at rest: blue {Blue(rest, here)} where it lies, {Blue(rest, there)} two meters on");
            var slid = Frame([Matrix4x4.CreateTranslation(0, 2, 0)]);
            Assert.True(Blue(slid, there) > Blue(slid, here) + 20, $"slid: blue {Blue(slid, there)} where it went, {Blue(slid, here)} where it was");
            var box = Lid();
            Assert.Equal(restBox.Min.Y + 2 * M, box.Min.Y, 1);
            Assert.True(box.Moved > restBox.Moved);
            // Turned a quarter about the level's middle: from x 3 to y 3, as blue as it lay (lit by the same normal, up).
            var turned = Frame([Matrix4x4.CreateRotationZ(MathF.PI / 2)]);
            var turnedTo = new Vector3(0, 3, 0.2f);
            Assert.True(Blue(turned, turnedTo) > Blue(turned, here) + 20, $"turned: blue {Blue(turned, turnedTo)} where it went, {Blue(turned, here)} where it was");
            Assert.InRange(Blue(turned, turnedTo), Blue(rest, here) - 25, Blue(rest, here) + 25);
            // Back at rest, the picture is the first one again.
            Assert.Equal(none, Frame([Matrix4x4.Identity]));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_skins_corner_bound_to_a_joint_that_doesnt_move_stays_where_it_rests_while_its_part_moves()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-moverframe-" + Guid.NewGuid().ToString("N"));
        try
        {
            var package = Cook(root, stays: true);
            var settings = new ModernSettings { SunAzimuth = 180, SunElevation = 50, HazeVisibilityMetres = 0 };
            using var stream = new CellStreamScene(h.Gpu!, Vitomir.Platform.Render.Level.RenderLevel.Load(package), 1f, new ModernStreamSettings());
            var camera = new FreeCamera { Position = new Vector3(0, 0, 9f) * M, Yaw = 0, Pitch = -89 };
            var viewProj = ModernRenderer.ViewProjection(camera, (float)W / H);
            stream.LoadNow(camera.Position, viewProj);
            byte[] Frame(Matrix4x4[]? poses)
            {
                if (poses is not null) stream.Movers(poses);
                var cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
                stream.Update(cmd, camera.Position, viewProj);
                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
                SDL_WaitForGPUFences(h.Gpu!.Device, true, &fence, 1);
                SDL_ReleaseGPUFence(h.Gpu!.Device, fence);
                using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
                return renderer.RenderToImage(stream.Scene, camera, W, H);
            }
            int Blue(byte[] pixels, Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), viewProj);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return pixels[o + 2] - pixels[o];
            }
            _ = Frame(null);
            var rest = Frame([Matrix4x4.Identity]);
            var restBox = stream.Scene.Draws.First(d => d.Mover == 1);
            var (here, there) = (new Vector3(3, 0, 0.2f), new Vector3(3, 2, 0.2f));
            var slid = Frame([Matrix4x4.CreateTranslation(0, 2, 0)]);
            Assert.True(Blue(slid, here) > Blue(slid, there) + 20, $"slid: blue {Blue(slid, here)} where it rests, {Blue(slid, there)} two meters on");
            Assert.InRange(Blue(slid, here), Blue(rest, here) - 25, Blue(rest, here) + 25);
            // Its box keeps where it rests as well as where the pose would take it: a piece some of whose corners stay is culled by both.
            var box = stream.Scene.Draws.First(d => d.Mover == 1);
            Assert.Equal(restBox.Min.Y, box.Min.Y, 1);
            Assert.Equal(restBox.Max.Y + 2 * M, box.Max.Y, 1);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
