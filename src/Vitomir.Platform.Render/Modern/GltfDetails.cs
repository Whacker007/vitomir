// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Detail maps through the formats (Vitomir's own; the levels' request for detail maps).
using System.Text.Json;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own: detail maps through the formats. A glTF material's <c>extras.detail</c> —
/// <c>{"normal": {"index": n}, "roughness": {"index": n}, "colour": {"index": n}, "scale": 8, "strength": 1,
/// "fadeStart": 1, "fadeEnd": 4}</c>, the pictures glTF textures as <c>extras.height</c>'s is, <c>colour</c> optional — is
/// read into <see cref="GltfDetail"/>; the materials naming the same pictures share a layer; the layers are packed at one
/// size (<see cref="L2DetailPack"/>); and a cooked material's <see cref="L2Detail"/> comes back from its package.
/// </summary>
internal static class GltfDetails
{
    /// <summary>
    /// <c>extras.detail</c> (<paramref name="detail"/>), its pictures through <paramref name="slot"/>; null when it names no
    /// picture. A missing scale is 8, strength 1, fade 1 to 4 m; a fade's end no nearer than its start.
    /// </summary>
    public static GltfDetail? Read(JsonElement detail, Func<string, GltfTextureSlot> slot, int texCoord)
    {
        var normal = slot("normal"); var roughness = slot("roughness"); var colour = slot("colour");
        if (!normal.Present && !roughness.Present && !colour.Present) return null;
        float Num(string name, float fallback) =>
            detail.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;
        float start = Math.Max(0f, Num("fadeStart", 1f));
        return new GltfDetail(normal, roughness, colour, Math.Clamp(Num("scale", 8f), 0.01f, 1024f), Math.Clamp(Num("strength", 1f), 0f, 1f),
                              start, Math.Max(start + 0.01f, Num("fadeEnd", 4f)), texCoord);
    }

    /// <summary>The images a detail map's pictures are (−1 for one left out): the key materials share a layer by.</summary>
    static (int, int, int) Key(GltfScene scene, GltfDetail d)
    {
        int Image(GltfTextureSlot s) => s.Present ? scene.Textures[s.Texture].Image : -1;
        return (Image(d.Normal), Image(d.Roughness), Image(d.Colour));
    }

    /// <summary>
    /// The scene's detail maps packed: each material's <see cref="GltfDetail.Layer"/> set (materials naming the same pictures
    /// sharing one), and each layer's texels at <paramref name="size"/> (the pictures' longest side, as
    /// <see cref="L2DetailPack.SizeFor"/> has it), the pictures decoded one layer at a time. Empty when no material has one.
    /// </summary>
    public static List<byte[]> Pack(GltfScene scene, out int size)
    {
        var keys = new List<(int N, int R, int C)>();
        foreach (var m in scene.Materials)
        {
            if (m.Detail is not { } d) continue;
            var key = Key(scene, d);
            int layer = keys.IndexOf(key);
            if (layer < 0) { layer = keys.Count; keys.Add(key); }
            m.Detail = d with { Layer = layer };
        }
        size = L2DetailPack.MinSize;
        if (keys.Count == 0) return [];
        // The size from the images' headers where they are known, else from their pixels.
        var sizes = new List<L2DetailPack.Picture>();
        foreach (var (n, r, c) in keys)
            foreach (int i in new[] { n, r, c })
                if (i >= 0 && Picture(scene, i) is { } p) sizes.Add(p);
        size = L2DetailPack.SizeFor(sizes);
        var layers = new List<byte[]>();
        foreach (var (n, r, c) in keys)
            layers.Add(L2DetailPack.Pack(n >= 0 ? Picture(scene, n) : null, r >= 0 ? Picture(scene, r) : null, c >= 0 ? Picture(scene, c) : null, size));
        return layers;
    }

    static L2DetailPack.Picture? Picture(GltfScene scene, int image)
    {
        var img = scene.Images[image];
        return img.Decode() is { } rgba && img.Width > 0 && img.Height > 0 ? new L2DetailPack.Picture(rgba, img.Width, img.Height) : null;
    }

    /// <summary>The glTF path's detail maps (a file read whole): packed, with their mips, into <see cref="GltfScene.DetailLayers"/> as RGBA8.</summary>
    public static void PackInto(GltfScene scene)
    {
        var layers = Pack(scene, out int size);
        scene.DetailLayers.Clear();
        foreach (var layer in layers) scene.DetailLayers.Add(new GltfDetailLayer(size, Bc7: false, L2DetailPack.Mips(layer, size)));
    }

    /// <summary>The cook's <see cref="L2Detail"/> for a material's detail map, once packed; null for none.</summary>
    public static L2Detail? Define(GltfDetail? d) =>
        d is null || d.Layer < 0 ? null : new L2Detail
        {
            Layer = d.Layer, Scale = d.Scale, Strength = d.Strength, FadeStart = d.FadeStart, FadeEnd = d.FadeEnd, TexCoord = d.TexCoord,
        };

    /// <summary>A cooked material's detail map back as the renderer's (the inverse of <see cref="Define"/>); null for none.</summary>
    public static GltfDetail? Load(L2Detail? d, int layers) =>
        d is null || d.Layer < 0 || d.Layer >= layers ? null
        : new GltfDetail(GltfTextureSlot.None, GltfTextureSlot.None, GltfTextureSlot.None, d.Scale, Math.Clamp(d.Strength, 0f, 1f),
                         Math.Max(0f, d.FadeStart), Math.Max(d.FadeStart + 0.01f, d.FadeEnd), d.TexCoord) { Layer = d.Layer };

    /// <summary>A cooked level's detail maps (its manifest's <c>detailMaps</c>), read whole: BC7 layers, all one size, or none if any is unreadable or of another size.</summary>
    public static List<GltfDetailLayer> LoadLayers(string package, IReadOnlyList<string>? files, Action<string>? warn = null)
    {
        var layers = new List<GltfDetailLayer>();
        foreach (var f in files ?? [])
        {
            string path = Path.Combine(package, f);
            if (!File.Exists(path)) { warn?.Invoke($"detail map {f} is missing; the level's detail maps are left out"); return []; }
            var k = Ktx2.Read(File.ReadAllBytes(path), f);
            if (k.Format != Ktx2Format.Bc7Unorm || k.Width != k.Height || (layers.Count > 0 && k.Width != layers[0].Size))
            {
                warn?.Invoke($"detail map {f} is not a square BC7 map of the others' size; the level's detail maps are left out");
                return [];
            }
            layers.Add(new GltfDetailLayer(k.Width, Bc7: true, k.Levels));
        }
        return layers;
    }
}
