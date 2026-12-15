// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Level;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// Wax and thin cloth (<c>KHR_materials_diffuse_transmission</c>) in the platform's renderer: read from a
/// glTF (the factor, its map's alpha, the color; a glass's transmission overriding it), carried through a cooked level's
/// material, drawn opaque; and on the GPU (headless; skipped without a device), a pane with the low sun behind it: its face
/// to the eye lit through it, tinted by its color, where the same pane without the extension is dark.
/// </summary>
[Collection(GpuCollection.Name)]
public sealed class WaxTests(ITestOutputHelper output)
{
    const int W = 320, H = 180;
    const float M = ModernMath.UnitsPerMetre;

    static string Uri()
    {
        var png = Path.Combine(Path.GetTempPath(), $"vitomir-wax-{Guid.NewGuid():N}.png");
        Png.Write(png, 1, 1, [255, 255, 255, 255]);
        var uri = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(png));
        File.Delete(png);
        return uri;
    }

    static GltfScene Read(string extensions, string required = "") => GltfReader.Read(Encoding.UTF8.GetBytes($$"""
        { "asset": { "version": "2.0" }, {{required}}
          "images": [ { "uri": "{{Uri()}}" } ], "textures": [ { "source": 0 } ],
          "materials": [ { "name": "wax_natural",
                           "pbrMetallicRoughness": { "baseColorFactor": [0.9, 0.85, 0.7, 1], "metallicFactor": 0, "roughnessFactor": 0.5 },
                           "extensions": { {{extensions}} } } ] }
        """), Path.GetTempPath());

    // ----- without a GPU -----

    [Fact]
    public void Wax_reads_KHR_materials_diffuse_transmission_its_factor_map_and_colour_and_stays_opaque()
    {
        var wax = Read("""
            "KHR_materials_diffuse_transmission": { "diffuseTransmissionFactor": 0.6, "diffuseTransmissionTexture": { "index": 0, "texCoord": 1 },
                                                    "diffuseTransmissionColorFactor": [1, 0.8, 0.5], "diffuseTransmissionColorTexture": { "index": 0 } }
            """, """ "extensionsRequired": ["KHR_materials_diffuse_transmission"], """);
        var m = Assert.Single(wax.Materials);
        Assert.Equal((0.6f, new GltfTextureSlot(0, 1), new Vector3(1, 0.8f, 0.5f)), (m.DiffuseTransmission, m.DiffuseTransmissionTexture, m.DiffuseTransmissionColor));
        Assert.False(m.SeenThrough);   // opaque: drawn with the opaque surfaces, casting its shadow
        Assert.DoesNotContain(wax.Warnings, w => w.Contains("required extension"));
        Assert.Contains(wax.Warnings, w => w.Contains("colour map is not read"));
        Assert.Equal(new Vector4(1, 0.8f, 0.5f, 0.6f), ModernRenderer.ThroughFor(m));
        Assert.Equal(1f, ModernRenderer.TransmitFor(m).Y);   // the shared slot's set is the diffuse map's
        Assert.Equal(m.DiffuseTransmissionTexture, ModernRenderer.TransmissionMapOf(m));
    }

    [Fact]
    public void A_glass_s_transmission_overrides_the_diffuse_and_a_material_without_either_is_as_before()
    {
        var both = Assert.Single(Read("""
            "KHR_materials_transmission": { "transmissionFactor": 0.9 },
            "KHR_materials_diffuse_transmission": { "diffuseTransmissionFactor": 0.6, "diffuseTransmissionTexture": { "index": 0 } }
            """).Materials);
        Assert.Equal((0.9f, 0f, false), (both.Transmission, both.DiffuseTransmission, both.DiffuseTransmissionTexture.Present));
        Assert.Equal(0f, ModernRenderer.ThroughFor(both).W);
        var plain = new GltfMaterial { Name = "stone" };
        Assert.Equal(new Vector4(1, 1, 1, 0), ModernRenderer.ThroughFor(plain));
        Assert.Equal(GltfTextureSlot.None, ModernRenderer.TransmissionMapOf(plain));
    }

    [Fact]
    public void The_cook_carries_wax_into_a_levels_material_and_back_and_leaves_every_other_material_as_it_was()
    {
        var wax = new GltfMaterial { Name = "wax_red", DiffuseTransmission = 0.5f, DiffuseTransmissionColor = new Vector3(1, 0.3f, 0.2f),
                                     DiffuseTransmissionTexture = new GltfTextureSlot(0, 1) };
        var white = new GltfMaterial { Name = "wax_bleached", DiffuseTransmission = 0.7f };
        var plain = new GltfMaterial { Name = "stone" };
        var kinds = new List<TextureKind>();
        L2MaterialMap? Map(GltfTextureSlot slot, TextureKind kind)
        {
            if (!slot.Present) return null;
            kinds.Add(kind);
            return new L2MaterialMap { File = $"textures/t{slot.Texture}_{kind}.ktx2", TexCoord = slot.TexCoord };
        }
        var folder = Path.Combine(Path.GetTempPath(), $"vitomir-wax-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "materials"));
        try
        {
            var texts = new[] { wax, white, plain }.Select(m => CellMaterials.Define(m, m.Name, Map, ground: false, passable: false).Write()).ToArray();
            Assert.Equal([TextureKind.Data], kinds);
            Assert.DoesNotContain("diffuseTransmission", texts[2]);            // the cook's output for anything else unchanged
            Assert.DoesNotContain("diffuseTransmissionColorFactor", texts[1]);  // white is left out
            string[] names = ["materials/wax_red.json", "materials/wax_bleached.json", "materials/stone.json"];
            for (int i = 0; i < 3; i++) File.WriteAllText(Path.Combine(folder, names[i]), texts[i]);
            var (loaded, files) = CellMaterials.Load(folder, names);
            var (red, bleached, stone) = (loaded.Materials[0], loaded.Materials[1], loaded.Materials[2]);
            Assert.Equal((0.5f, new Vector3(1, 0.3f, 0.2f), true, 1), (red.DiffuseTransmission, red.DiffuseTransmissionColor, red.DiffuseTransmissionTexture.Present, red.DiffuseTransmissionTexture.TexCoord));
            Assert.Equal((0.7f, Vector3.One, false), (bleached.DiffuseTransmission, bleached.DiffuseTransmissionColor, bleached.DiffuseTransmissionTexture.Present));
            Assert.Equal((0f, false), (stone.DiffuseTransmission, stone.DiffuseTransmissionTexture.Present));
            Assert.Contains("textures/t0_Data.ktx2", files);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    // ----- on the GPU -----

    /// <summary>A vertical quad in the x–z plane at <paramref name="y"/> meters, facing −y (the eye).</summary>
    static void Pane(GltfScene s, float x0, float x1, float y, float z0, float z1, int material)
    {
        var o = new Vector3(x0 * M, y * M, z0 * M);
        var u = new Vector3((x1 - x0) * M, 0, 0);
        var v = new Vector3(0, 0, (z1 - z0) * M);
        var n = -Vector3.UnitY;
        var t = new Vector4(1, 0, 0, 1);
        var vs = new[]
        {
            new ModernVertex { Position = o, Normal = n, Tangent = t, Uv0 = new Vector2(0, 1), Color = 0xffffffff },
            new ModernVertex { Position = o + u, Normal = n, Tangent = t, Uv0 = new Vector2(1, 1), Color = 0xffffffff },
            new ModernVertex { Position = o + u + v, Normal = n, Tangent = t, Uv0 = new Vector2(1, 0), Color = 0xffffffff },
            new ModernVertex { Position = o + v, Normal = n, Tangent = t, Uv0 = new Vector2(0, 0), Color = 0xffffffff },
        };
        var min = Vector3.Min(o, o + u + v);
        var max = Vector3.Max(o, o + u + v);
        s.Primitives.Add(new GltfPrimitive { Vertices = vs, Indices = [0, 1, 2, 0, 2, 3], Material = material, Min = min, Max = max });
        s.Min = Vector3.Min(s.Min, min); s.Max = Vector3.Max(s.Max, max);
    }

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -6 * M, 2 * M), Yaw = 90, Pitch = 0 };

    /// <summary>The picture's mean color over 3 × 3 pixels round where each point (meters) is seen.</summary>
    static Vector3[] Render(GltfScene gltf, ModernSettings settings, params Vector3[] points)
    {
        var gpu = Stills.Device();
        byte[] pixels;
        using (var scene = new ModernScene(gpu, gltf))
        using (var renderer = new ModernRenderer(gpu, settings, gpu.ColorFormat))
            pixels = renderer.RenderToImage(scene, Eye, W, H);
        bool bgra = gpu.ColourIsBgra;
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        return [.. points.Select(p =>
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            var sum = Vector3.Zero;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int o = (Math.Clamp(y + dy, 0, H - 1) * W + Math.Clamp(x + dx, 0, W - 1)) * 4;
                    sum += bgra ? new Vector3(pixels[o + 2], pixels[o + 1], pixels[o]) : new Vector3(pixels[o], pixels[o + 1], pixels[o + 2]);
                }
            return sum / 9f;
        })];
    }

    static float Grey(Vector3 c) => (c.X + c.Y + c.Z) / 3f;

    [Fact]
    public void A_wax_pane_with_the_low_sun_behind_it_is_lit_through_tinted_by_its_colour_where_a_plain_one_is_dark()
    {
        // The sun low behind the panes (as far towards +y, away from the eye, as one of the four quarters puts it).
        float azimuth = new[] { 0f, 90f, 180f, 270f }.MaxBy(a => new ModernSettings { SunAzimuth = a, SunElevation = 15 }.ToSun.Y);
        var settings = new ModernSettings
        {
            SunAzimuth = azimuth, SunElevation = 15, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false,
            AmbientOcclusion = false, SkyOcclusion = false, Volumetric = false, SsrSteps = 0, Fxaa = false,
        };
        Assert.True(settings.ToSun.Y > 0.5f, $"the sun is behind the panes: {settings.ToSun}");
        var s = new GltfScene();
        var wax = new Vector4(0.85f, 0.8f, 0.65f, 1);
        s.Materials.Add(new GltfMaterial { Name = "plain", BaseColorFactor = wax, MetallicFactor = 0, RoughnessFactor = 0.6f });
        s.Materials.Add(new GltfMaterial { Name = "wax", BaseColorFactor = wax, MetallicFactor = 0, RoughnessFactor = 0.6f,
                                           DiffuseTransmission = 0.8f, DiffuseTransmissionColor = new Vector3(1f, 0.55f, 0.2f) });
        Pane(s, -4, -1, 3, 1, 3, 0);
        Pane(s, 1, 4, 3, 1, 3, 1);
        var p = Render(s, settings, new Vector3(-2.5f, 3, 2), new Vector3(2.5f, 3, 2));
        var (plain, through) = (p[0], p[1]);
        output.WriteLine($"plain {plain}, wax {through}");
        Assert.True(Grey(through) > Grey(plain) + 25, $"the wax pane is lit through from behind: {through}, the plain one {plain}");
        Assert.True(through.X > through.Z * 1.3f, $"and the light through it takes its colour: {through}");
    }
}
