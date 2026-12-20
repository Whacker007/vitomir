// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Course-keeping tiling and a tint that can lighten</b> (Vitomir's own; requests of the levels'). The reader takes
/// <c>extras.tiling</c>'s <c>courses</c> mode and <c>extras.tint</c>, the cook carries both into the L2 material and back,
/// and an older material has neither. On the GPU: a coursed wall's courses stay straight (each the same along its row),
/// each shows one of the tile's courses, and the order up the wall is not the plain repeat's; a vertex colour of mid grey
/// with a tint range of 2 draws as no tint at all, and white draws lighter than the untinted stuff.
/// </summary>
[Collection("headless")]
public class ModernCoursesTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    static GltfTiling? ReadTiling(string json) => GltfTilings.Read(JsonDocument.Parse(json).RootElement);

    [Fact]
    public void The_reader_takes_the_courses_mode_and_the_cook_carries_it_into_the_L2_material_and_back()
    {
        var t = ReadTiling("""{"tiling": {"mode": "courses", "courses": 4, "phase": 1.25, "texCoord": 1}}""")!;
        Assert.True(t.Coursed);
        Assert.False(t.Hex);
        Assert.Equal((4, 0.25f, 1), (t.Courses, t.Phase, t.TexCoord));                    // a phase past a course wraps
        Assert.False(ReadTiling("""{"tiling": {"mode": "courses"}}""")!.Coursed);         // no number of courses: a plain repeat
        Assert.Equal(0, ReadTiling("""{"tiling": {"mode": "hex", "courses": 4}}""")!.Courses);
        var cooked = GltfTilings.Define(t, (_, _) => null)!;
        var back = L2Material.Read(new L2Material { Name = "kvadr", Tiling = cooked }.Write()).Tiling!;
        Assert.True(back.Coursed);
        var loaded = GltfTilings.Load(back, _ => GltfTextureSlot.None)!;
        Assert.Equal((true, 4, 0.25f, 1), (loaded.Coursed, loaded.Courses, loaded.Phase, loaded.TexCoord));
        // A hex tiling is written as before, without the courses' keys.
        var hex = new L2Material { Name = "cobble", Tiling = GltfTilings.Define(new GltfTiling("hex", false, 0.5f), (_, _) => null) }.Write();
        Assert.DoesNotContain("courses", hex);
        Assert.DoesNotContain("phase", hex);
    }

    [Fact]
    public void The_reader_takes_a_joint_list_for_courses_of_their_own_heights_and_the_cook_carries_it()
    {
        // Prague's small-block masonry: courses of 12 to 28 cm, each joint where the levels' generator laid it (a request of theirs).
        var t = ReadTiling("""{"tiling": {"mode": "courses", "joints": [0, 0.27, 0.51, 1.77], "phase": 0.5}}""")!;
        Assert.True(t.Coursed);
        Assert.Equal([0f, 0.27f, 0.51f, 0.77f], t.Joints!.Select(j => MathF.Round(j, 4)));           // each joint as its fraction
        Assert.Equal((4, 0f), (t.Courses, t.Phase));                                                  // the list stands for both
        // Not a list of 2 to 16 numbers rising within a tile: even courses as asked, or a plain repeat.
        Assert.Null(ReadTiling("""{"tiling": {"mode": "courses", "courses": 3, "joints": [0.5, 0.2]}}""")!.Joints);
        Assert.Equal(3, ReadTiling("""{"tiling": {"mode": "courses", "courses": 3, "joints": [0.5, 0.2]}}""")!.Courses);
        Assert.False(ReadTiling("""{"tiling": {"mode": "courses", "joints": [0.5]}}""")!.Coursed);
        Assert.Null(ReadTiling("""{"tiling": {"mode": "courses", "joints": [0, "a"]}}""")!.Joints);
        string seventeen = string.Join(", ", Enumerable.Range(0, 17).Select(i => (i / 17f).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Null(ReadTiling("{\"tiling\": {\"mode\": \"courses\", \"joints\": [" + seventeen + "]}}")!.Joints);
        Assert.Null(ReadTiling("""{"tiling": {"mode": "hex", "joints": [0, 0.5]}}""")!.Joints);
        // Into the cooked material and back; even courses are written without the key.
        var back = L2Material.Read(new L2Material { Name = "kvadr", Tiling = GltfTilings.Define(t, (_, _) => null) }.Write()).Tiling!;
        Assert.Equal(t.Joints, back.Joints);
        Assert.Equal(t.Joints, GltfTilings.Load(back, _ => GltfTextureSlot.None)!.Joints);
        Assert.DoesNotContain("joints", new L2Material { Name = "ashlar", Tiling = GltfTilings.Define(new GltfTiling("courses", false, 0.5f) { Courses = 4 }, (_, _) => null) }.Write());
    }

    [Fact]
    public void The_reader_takes_a_tint_range_and_the_cook_carries_it_and_an_older_material_has_none()
    {
        static float Range(string extras)
        {
            var m = new GltfMaterial();
            var ex = JsonDocument.Parse(extras).RootElement;
            if (ex.TryGetProperty("tint", out var tn) && tn.ValueKind == JsonValueKind.Object)
                m.TintRange = Math.Clamp(tn.TryGetProperty("range", out var rg) && rg.ValueKind == JsonValueKind.Number ? rg.GetSingle() : 2f, 1f, 4f);
            return m.TintRange;
        }
        Assert.Equal(1f, Range("{}"));
        Assert.Equal(2f, Range("""{"tint": {}}"""));
        Assert.Equal(3f, Range("""{"tint": {"range": 3}}"""));
        Assert.Equal(4f, Range("""{"tint": {"range": 9}}"""));
        var def = CellMaterials.Define(new GltfMaterial { Name = "render", TintRange = 2f }, "render", (_, _) => null, ground: false, passable: false);
        Assert.Equal(2f, L2Material.Read(def.Write()).Tint!.Range);
        Assert.Null(CellMaterials.Define(new GltfMaterial { Name = "plain" }, "plain", (_, _) => null, ground: false, passable: false).Tint);
        Assert.Null(L2Material.Read("""{"name": "old"}""").Tint);
    }

    // ---- On the GPU ----

    const int W = 400, H = 300;

    /// <summary>
    /// A wall 3 m ahead of the eye, 4 m wide and 3 m high, its texture coordinates one tile across and three up (twelve
    /// courses of 25 cm), its material lit by its own glow only: a tile of four courses, each dark on its left half (a
    /// grey of its own: 40, 90, 140, 190) and white on its right.
    /// </summary>
    static GltfScene Wall(GltfTiling? tiling)
    {
        var s = new GltfScene();
        var rgba = new byte[64 * 64 * 4];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int course = 3 - y / 16;   // v up the wall, the picture's rows down: course 0 at the tile's foot
                byte c = x < 32 ? (byte)(40 + 50 * course) : (byte)255;
                int o = (y * 64 + x) * 4;
                rgba[o] = rgba[o + 1] = rgba[o + 2] = c; rgba[o + 3] = 255;
            }
        s.Images.Add(new GltfImage { Name = "courses", Width = 64, Height = 64, Rgba = rgba });
        s.Textures.Add(new GltfTexture(0, true, true));
        s.Materials.Add(new GltfMaterial
        {
            Name = "kvadr", BaseColorFactor = new Vector4(0, 0, 0, 1), MetallicFactor = 0, RoughnessFactor = 1,
            EmissiveFactor = Vector3.One, EmissiveTexture = new GltfTextureSlot(0, 0), Tiling = tiling,
        });
        var o3 = new Vector3(-2 * M, 0, 0);
        var u = new Vector3(4 * M, 0, 0);
        var v = new Vector3(0, 0, 3 * M);
        var n = -Vector3.UnitY;
        var t = new Vector4(1, 0, 0, 1);
        // v of the texture runs down the picture; the wall's foot at v = 3 (three tiles), its top at 0.
        var vs = new[]
        {
            new ModernVertex { Position = o3, Normal = n, Tangent = t, Uv0 = new Vector2(0, 3), Color = 0xffffffff },
            new ModernVertex { Position = o3 + u, Normal = n, Tangent = t, Uv0 = new Vector2(1, 3), Color = 0xffffffff },
            new ModernVertex { Position = o3 + u + v, Normal = n, Tangent = t, Uv0 = new Vector2(1, 0), Color = 0xffffffff },
            new ModernVertex { Position = o3 + v, Normal = n, Tangent = t, Uv0 = new Vector2(0, 0), Color = 0xffffffff },
        };
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = o3, Max = o3 + u + v });
        s.Min = o3; s.Max = o3 + u + v;
        return s;
    }

    static ModernSettings Night() => new()
    {
        SunElevation = 40, SunIntensity = 0.0001f, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false,
        SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false, MacroVariation = false,
    };

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -3 * M, 1.5f * M), Yaw = 90, Pitch = 0 };

    /// <summary>Each of the twelve courses (foot first): its grey at forty points across, as the screen shows them.</summary>
    float[][] Courses(GltfScene gltf)
    {
        using var scene = new ModernScene(h.Gpu!, gltf);
        using var renderer = new ModernRenderer(h.Gpu!, Night(), h.Gpu!.ColorFormat);
        var pixels = renderer.RenderToImage(scene, Eye, W, H);
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        var rows = new float[12][];
        for (int r = 0; r < 12; r++)
        {
            rows[r] = new float[40];
            for (int k = 0; k < 40; k++)
            {
                var p = new Vector3(-1.95f + 3.9f * k / 39f, 0, 0.25f * r + 0.125f) * M;
                var c = Vector4.Transform(new Vector4(p, 1), vp);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                rows[r][k] = (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
            }
        }
        return rows;
    }

    /// <summary>A course's dark grey (the least across it) and where its dark part starts (the first point darker than halfway, from the left, as a fraction).</summary>
    static (float Dark, float DarkFrom) Read(float[] row)
    {
        float dark = row.Min(), bright = row.Max(), mid = (dark + bright) / 2;
        int from = Enumerable.Range(0, row.Length).First(k => row[k] < mid && (k == 0 || row[k - 1] >= mid));
        return (dark, from / (float)row.Length);
    }

    [Fact]
    public void A_coursed_walls_courses_stay_straight_each_shows_one_of_the_tiles_and_the_order_is_not_the_plain_repeat()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var plain = Courses(Wall(null)).Select(Read).ToArray();
        var coursed = Courses(Wall(new GltfTiling("courses", false, 0.5f) { Courses = 4 })).Select(Read).ToArray();
        // The plain repeat: the four greys in order up the wall, three times; each dark half starting at the left edge.
        var levels = plain.Take(4).Select(p => p.Dark).ToArray();
        Assert.True(levels[0] < levels[1] && levels[1] < levels[2] && levels[2] < levels[3], string.Join(", ", levels));
        Assert.All(plain, p => Assert.Equal(0f, p.DarkFrom));
        // Coursed: each course's dark grey is one of the tile's four (it reads a whole course), and the order is not the plain one.
        foreach (var c in coursed)
            Assert.True(levels.Min(l => MathF.Abs(l - c.Dark)) < 6f, $"a course's grey {c.Dark:0.0} is none of {string.Join(", ", levels.Select(l => l.ToString("0.0")))}");
        Assert.NotEqual(plain.Select(p => Nearest(levels, p.Dark)).ToArray(), coursed.Select(c => Nearest(levels, c.Dark)).ToArray());
        // Slid along its row: the dark half starts in different places from course to course.
        Assert.True(coursed.Select(c => MathF.Round(c.DarkFrom * 10)).Distinct().Count() >= 4, string.Join(", ", coursed.Select(c => c.DarkFrom.ToString("0.00"))));
        // Straight: a course is one grey wherever its dark part is (within a few levels), never two courses' greys.
        foreach (var row in Courses(Wall(new GltfTiling("courses", false, 0.5f) { Courses = 4 })))
        {
            float mid = (row.Min() + row.Max()) / 2;   // the dark part's inside, its edges' blended texels left out
            var dark = Enumerable.Range(1, row.Length - 2).Where(k => row[k - 1] < mid && row[k] < mid && row[k + 1] < mid).Select(k => row[k]).ToArray();
            Assert.True(dark.Max() - dark.Min() < 12f, $"a course's dark part from {dark.Min():0.0} to {dark.Max():0.0}");
        }
    }

    static int Nearest(float[] levels, float g) => Array.IndexOf(levels, levels.MinBy(l => MathF.Abs(l - g)));

    [Fact]
    public void Courses_of_their_own_joints_each_keep_their_row_and_are_slid_along_it()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var plain = Courses(Wall(null)).Select(Read).ToArray();
        var levels = plain.Take(4).Select(p => p.Dark).ToArray();
        // The tile's own four joints, as a joint list (each course of the test's tile is 25 cm).
        var joined = Courses(Wall(new GltfTiling("courses", false, 0.5f) { Courses = 4, Joints = [0f, 0.25f, 0.5f, 0.75f] })).Select(Read).ToArray();
        // Each course reads its own row of the tile, in the plain order (a course of another height is never read in its place)...
        Assert.Equal(plain.Select(p => Nearest(levels, p.Dark)).ToArray(), joined.Select(c => Nearest(levels, c.Dark)).ToArray());
        // ...and is slid along it, so the dark half starts in different places from course to course.
        Assert.True(joined.Select(c => MathF.Round(c.DarkFrom * 10)).Distinct().Count() >= 4, string.Join(", ", joined.Select(c => c.DarkFrom.ToString("0.00"))));
    }

    [Fact]
    public void A_mid_grey_vertex_colour_with_a_range_of_two_draws_as_no_tint_and_white_draws_lighter()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        // Two walls side by side, lit by day: grey render; the left vertex-coloured mid grey, the right white.
        GltfScene Walls(float range)
        {
            var s = new GltfScene();
            s.Materials.Add(new GltfMaterial { Name = "render", BaseColorFactor = new Vector4(0.4f, 0.4f, 0.4f, 1), MetallicFactor = 0, RoughnessFactor = 1, TintRange = range });
            void Quad(float x0, float x1, uint colour)
            {
                var o = new Vector3(x0 * M, 0, 0); var u = new Vector3((x1 - x0) * M, 0, 0); var v = new Vector3(0, 0, 3 * M);
                var n = -Vector3.UnitY; var t = new Vector4(1, 0, 0, 1);
                var vs = new[]
                {
                    new ModernVertex { Position = o, Normal = n, Tangent = t, Color = colour },
                    new ModernVertex { Position = o + u, Normal = n, Tangent = t, Color = colour },
                    new ModernVertex { Position = o + u + v, Normal = n, Tangent = t, Color = colour },
                    new ModernVertex { Position = o + v, Normal = n, Tangent = t, Color = colour },
                };
                s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = o, Max = o + u + v });
                s.Min = Vector3.Min(s.Min, o); s.Max = Vector3.Max(s.Max, o + u + v);
            }
            Quad(-2, 0, 0xff808080);
            Quad(0, 2, 0xffffffff);
            return s;
        }
        float At(GltfScene g, float x)
        {
            var settings = Night();
            settings.SunIntensity = 1f; settings.SunElevation = 50;
            using var scene = new ModernScene(h.Gpu!, g);
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            var pixels = renderer.RenderToImage(scene, Eye, W, H);
            var c = Vector4.Transform(new Vector4(new Vector3(x, 0, 1.5f) * M, 1), ModernRenderer.ViewProjection(Eye, (float)W / H));
            int px = (int)((c.X / c.W * 0.5f + 0.5f) * W), py = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int o = (py * W + px) * 4;
            return (pixels[o] + pixels[o + 1] + pixels[o + 2]) / 3f;
        }
        var two = Walls(2f);
        var one = Walls(1f);
        float greyTwo = At(two, -1), whiteTwo = At(two, 1), greyOne = At(one, -1), whiteOne = At(one, 1);
        Assert.True(MathF.Abs(greyTwo - whiteOne) <= 3f, $"mid grey at range 2 {greyTwo:0.0}, untinted {whiteOne:0.0}");   // no tint
        Assert.True(whiteTwo > whiteOne + 15f, $"white at range 2 {whiteTwo:0.0}, untinted {whiteOne:0.0}");               // lighter
        Assert.True(greyOne < whiteOne - 15f, $"mid grey at range 1 {greyOne:0.0}, untinted {whiteOne:0.0}");              // glTF's multiply darkens
    }
}
