// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.World;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// The light probes as the GPU draws them (Vitomir's own; ModernProbes.hlsli): the street of
/// <see cref="ModernProbeTests"/> — two walls 6 m apart, the sun on the west one's face — baked and handed to
/// the renderer. The east wall's shaded face is brighter with the probes' bounce than with it scaled to
/// nothing, and the probes' sky alone lights it about as the CPU's twin says. The shaders compile and run on
/// any device, a software Vulkan device included.
/// </summary>
[Collection("headless")]
public class ModernProbeFrameTests(Headless h)
{
    const int W = 320, H = 180;
    const float M = ModernMath.UnitsPerMetre;

    static GltfScene SceneOf(ModernProbeTests.Builder b)
    {
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "plaster", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 0.9f });
        var v = new List<ModernVertex>();
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        for (int t = 0; t < b.Indices.Count / 3; t++)
        {
            Vector3 a = b.Positions[b.Indices[3 * t]], c1 = b.Positions[b.Indices[3 * t + 1]], c2 = b.Positions[b.Indices[3 * t + 2]];
            var n = Vector3.Normalize(Vector3.Cross(c1 - a, c2 - a));
            var tan = Vector3.Normalize(c1 - a);
            foreach (var p in new[] { a, c1, c2 })
            {
                v.Add(new ModernVertex { Position = p * M, Normal = n, Tangent = new Vector4(tan, 1), Color = 0xffffffff });
                min = Vector3.Min(min, p * M); max = Vector3.Max(max, p * M);
            }
        }
        s.Primitives.Add(new GltfPrimitive { Vertices = [.. v], Indices = [.. Enumerable.Range(0, v.Count).Select(i => (uint)i)], Material = 0, Min = min, Max = max });
        s.Min = min; s.Max = max;
        return s;
    }

    /// <summary>The mean of the picture round the middle of the east wall's shaded face, seen from the street.</summary>
    Vector3 EastWall(float bounce, bool probes, Vector3 toSun)
    {
        var b = ModernProbeTests.Street(0.7f);
        var grid = b.Bake(new Vector3(-7, -6, 0.5f), new Vector3(7, 6, 10), toSun, rays: 128);
        var settings = new ModernSettings();
        ModernLooks.Apply(settings, "morning");
        settings.Clouds.Cover = 0f;
        settings.SunAzimuth = 0f; settings.NorthYaw = 0f; settings.SunElevation = 45f;   // over +x, 45° up: the street's sun
        settings.Bloom = false; settings.LensFlare = false; settings.Volumetric = false; settings.AmbientOcclusion = false; settings.SkyOcclusion = false;
        settings.Probes = probes; settings.ProbeBounce = bounce;
        using var scene = new ModernScene(h.Gpu!, SceneOf(b));
        using var p = new ModernProbes(grid);
        scene.Probes = p;
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        // From the street's west side, 1.7 m up, looking east at the shaded face.
        var camera = new FreeCamera { Position = new Vector3(-2f * M, 0, 1.7f * M), Yaw = 0f, Pitch = 10f };
        var pixels = renderer.RenderToImage(scene, camera, W, H);
        var sum = Vector3.Zero;
        for (int y = H / 2 - 6; y < H / 2 + 6; y++)
            for (int x = W / 2 - 6; x < W / 2 + 6; x++)
            {
                int o = (y * W + x) * 4;
                sum += new Vector3(pixels[o], pixels[o + 1], pixels[o + 2]);
            }
        return sum / 144f;
    }

    /// <summary>
    /// The mean of the floor's strip along the foot of a shut room's north wall (1.2 m thick, the street sunlit beyond it), seen
    /// from inside, with the room among the probes' rooms or not.
    /// </summary>
    Vector3 FootOfTheWall(bool room) => Seen(room ? new Vector3(6, 6, 4) : null, new FreeCamera { Position = new Vector3(0, 0, 1.7f * M), Yaw = 90f, Pitch = -35f });

    /// <summary>
    /// The mean of the middle of the picture of the shut room below (<see cref="FootOfTheWall"/>'s), its box among the probes' rooms
    /// at <paramref name="box"/>'s size from the room's corner (null: none), from <paramref name="camera"/>.
    /// </summary>
    Vector3 Seen(Vector3? box, FreeCamera camera)
    {
        // A room 6 m by 6 m inside, its walls 1.2 m thick, a roof; the ground round it open to the sun over +x.
        var b = new ModernProbeTests.Builder()
            .Ground(20f, new Vector3(0.4f))
            .Box(new(-4.2f, -4.2f, 0), new(-3f, 4.2f, 4), new Vector3(0.5f))
            .Box(new(3f, -4.2f, 0), new(4.2f, 4.2f, 4), new Vector3(0.5f))
            .Box(new(-3f, -4.2f, 0), new(3f, -3f, 4), new Vector3(0.5f))
            .Box(new(-3f, 3f, 0), new(3f, 4.2f, 4), new Vector3(0.5f))
            .Box(new(-4.2f, -4.2f, 4), new(4.2f, 4.2f, 4.6f), new Vector3(0.5f));
        var toSun = ModernMath.SunDirection(0f, 45f, 0f);
        var grid = b.Bake(new Vector3(-8, -8, 0.5f), new Vector3(8, 8, 7), toSun, rays: 128);
        var settings = new ModernSettings();
        ModernLooks.Apply(settings, "morning");
        settings.Clouds.Cover = 0f;
        settings.SunAzimuth = 0f; settings.NorthYaw = 0f; settings.SunElevation = 45f;
        settings.Bloom = false; settings.LensFlare = false; settings.Volumetric = false; settings.AmbientOcclusion = false; settings.SkyOcclusion = false;
        settings.Probes = true; settings.ProbeBounce = 1f;
        using var scene = new ModernScene(h.Gpu!, SceneOf(b));
        using var p = new ModernProbes(grid);
        if (box is { } size) p.Rooms = [new ModernProbeRoom(new Vector3(-3, -3, 0), 0f, size, "room")];
        scene.Probes = p;
        using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
        var pixels = renderer.RenderToImage(scene, camera, W, H);
        var sum = Vector3.Zero;
        int n = 0;
        for (int y = H / 2 - 30; y < H / 2 + 30; y++)
            for (int x = W / 2 - 60; x < W / 2 + 60; x++)
            {
                int o = (y * W + x) * 4;
                sum += new Vector3(pixels[o], pixels[o + 1], pixels[o + 2]);
                n++;
            }
        return sum / n;
    }

    /// <summary>
    /// A shut room's floor takes no light from the street through its wall: without the room among the probes'
    /// rooms the probes outside a wall light the floor along its foot; with it, the floor is the room's own dark.
    /// </summary>
    [Fact]
    public void A_shut_room_s_floor_by_its_wall_is_not_lit_by_the_street_beyond_it()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var leaked = FootOfTheWall(room: false);
        var kept = FootOfTheWall(room: true);
        Assert.True(kept.X + kept.Y + kept.Z < 0.5f * (leaked.X + leaked.Y + leaked.Z), $"with the room {kept}, without it {leaked}");
    }

    /// <summary>
    /// A roof over a room whose box reaches to 5 cm under the roof's top (within the box's rise) is lit by the air over it, as it
    /// is with no room at all: it faces out through the box's top (a request of the levels': the East Gate's deck over the winch room).
    /// </summary>
    [Fact]
    public void A_roof_just_over_a_rooms_box_reads_the_air_above_it_not_the_room()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        // From over the street to the south, looking down at the roof's middle.
        var above = new FreeCamera { Position = new Vector3(0, -7f * M, 9f * M), Yaw = 90f, Pitch = -35f };
        var open = Seen(null, above);
        var roomed = Seen(new Vector3(6, 6, 4.55f), above);
        float o = open.X + open.Y + open.Z, r = roomed.X + roomed.Y + roomed.Z;
        Assert.True(o > 30f, $"the roof too dark to measure: {open}");
        // The sun on the roof is most of its light, the sky's the rest: read in the room, the roof lost 3% of it (6% of its blue).
        Assert.True(r > 0.99f * o, $"with the room {roomed}, without it {open}");
    }

    /// <summary>
    /// A shut room under a gabled roof whose box runs up to the ridge (a request of the levels': a tower's gallery and its roof
    /// space). Given the roof's slopes (the key 10 cm under the roof's face), the roof's shaded outer face, inside the box, is lit
    /// by the air over it exactly as with no room at all; and the roof's underside, seen from inside, reads the room's own air
    /// held under the slopes, not the sky's probes over the roof.
    /// </summary>
    [Fact]
    public void A_rooms_roof_slopes_give_its_roof_the_air_outside_and_its_underside_the_room()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        float tan = MathF.Tan(55f * MathF.PI / 180f), ridge = 4f + 4.2f * tan;
        var b = new ModernProbeTests.Builder()
            .Ground(20f, new Vector3(0.4f))
            .Box(new(-4.2f, -4.2f, 0), new(-3f, 4.2f, 4), new Vector3(0.5f))
            .Box(new(3f, -4.2f, 0), new(4.2f, 4.2f, 4), new Vector3(0.5f))
            .Box(new(-3f, -4.2f, 0), new(3f, -3f, 4), new Vector3(0.5f))
            .Box(new(-3f, 3f, 0), new(3f, 4.2f, 4), new Vector3(0.5f))
            .Quad(new(-4.2f, -4.2f, 4), new(0, -4.2f, ridge), new(0, 4.2f, ridge), new(-4.2f, 4.2f, 4), new Vector3(0.5f))   // west slope
            .Quad(new(4.2f, 4.2f, 4), new(0, 4.2f, ridge), new(0, -4.2f, ridge), new(4.2f, -4.2f, 4), new Vector3(0.5f))    // east slope
            .Triangle(new(-4.2f, -4.2f, 4), new(4.2f, -4.2f, 4), new(0, -4.2f, ridge), new Vector3(0.5f))
            .Triangle(new(4.2f, 4.2f, 4), new(-4.2f, 4.2f, 4), new(0, 4.2f, ridge), new Vector3(0.5f))
            // the roof's underside, 15 cm under its face, and the gables' inner faces
            .Quad(new(-4.2f, 4.2f, 3.85f), new(0, 4.2f, ridge - 0.15f), new(0, -4.2f, ridge - 0.15f), new(-4.2f, -4.2f, 3.85f), new Vector3(0.5f))
            .Quad(new(4.2f, -4.2f, 3.85f), new(0, -4.2f, ridge - 0.15f), new(0, 4.2f, ridge - 0.15f), new(4.2f, 4.2f, 3.85f), new Vector3(0.5f))
            .Triangle(new(4.2f, -4.19f, 4), new(-4.2f, -4.19f, 4), new(0, -4.19f, ridge), new Vector3(0.5f))
            .Triangle(new(-4.2f, 4.19f, 4), new(4.2f, 4.19f, 4), new(0, 4.19f, ridge), new Vector3(0.5f));
        var toSun = ModernMath.SunDirection(0f, 45f, 0f);
        var grid = b.Bake(new Vector3(-8, -8, 0.5f), new Vector3(8, 8, 12), toSun, rays: 128);
        var settings = new ModernSettings();
        ModernLooks.Apply(settings, "morning");
        settings.Clouds.Cover = 0f;
        settings.SunAzimuth = 0f; settings.NorthYaw = 0f; settings.SunElevation = 45f;
        settings.Bloom = false; settings.LensFlare = false; settings.Volumetric = false; settings.AmbientOcclusion = false; settings.SkyOcclusion = false;
        settings.Probes = true; settings.ProbeBounce = 1f;
        // From over the ground to the west, looking at the west slope's middle; and from inside, up at its underside.
        var outside = new FreeCamera { Position = new Vector3(-12f * M, 0, 9f * M), Yaw = 0f, Pitch = -11.4f };
        var inside = new FreeCamera { Position = new Vector3(1.5f * M, 0, 3f * M), Yaw = 180f, Pitch = 48f };
        float Seen(FreeCamera camera, L2AreaRoof? roof, bool room)
        {
            using var scene = new ModernScene(h.Gpu!, SceneOf(b));
            using var p = new ModernProbes(grid);
            if (room) p.Rooms = [new ModernProbeRoom(new Vector3(-3, -3, 0), 0f, new Vector3(6, 6, ridge), "gallery", roof)];
            scene.Probes = p;
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            var pixels = renderer.RenderToImage(scene, camera, W, H);
            float sum = 0; int n = 0;
            for (int y = H / 2 - 10; y < H / 2 + 10; y++)
                for (int x = W / 2 - 30; x < W / 2 + 30; x++)
                {
                    int o = (y * W + x) * 4;
                    sum += pixels[o] + pixels[o + 1] + pixels[o + 2];
                    n++;
                }
            return sum / n;
        }
        // The slope's face at the box's west side (x −3) stands 1.2 m in from the eaves: 4 + 1.2 tan 55° up; the key 10 cm under it.
        var key = new L2AreaRoof { Eaves = 4f + 1.2f * tan - 0.1f, Pitch = 55f, Ridge = "y" };
        float open = Seen(outside, null, room: false), roofed = Seen(outside, key, room: true);
        Assert.True(open > 30f, $"the slope too dark to measure: {open}");
        Assert.True(MathF.Abs(roofed - open) < 0.01f * open, $"with the roof {roofed}, open {open}");
        float leaked = Seen(inside, null, room: true), kept = Seen(inside, key, room: true);
        Assert.True(leaked > 3f, $"the underside without the roof's slopes too dark to measure: {leaked}");
        Assert.True(kept < 0.5f * leaked, $"the underside with the roof's slopes {kept}, without {leaked}");
    }

    [Fact]
    public void The_shaded_wall_across_from_a_sunlit_one_is_brighter_with_the_probes_bounce()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var toSun = ModernMath.SunDirection(0f, 45f, 0f);
        Assert.InRange(Vector3.Dot(toSun, ModernProbeTests.StreetSun), 0.99f, 1.01f);
        var with = EastWall(1f, true, toSun);
        var without = EastWall(0f, true, toSun);
        var flat = EastWall(1f, false, toSun);
        Assert.True(with.X > without.X + 12f, $"bounce: {with} against none {without}");
        Assert.True(without.X > 3f, $"the probes' sky alone still lights it: {without}");
        // The shaded face is warmer with the bounce (sunlight off plaster) than the sky alone leaves it.
        Assert.True(with.X / MathF.Max(with.Z, 1f) > without.X / MathF.Max(without.Z, 1f), $"{with} against {without}");
        Assert.True(flat.X > 3f, $"without probes the flat ambient light still lights it: {flat}");
    }
}
