// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// One stuff blended over a surface (Vitomir's own; <c>extras.layers</c>): the layer's material by name, where its weight is
/// painted (<paramref name="Channel"/> 0 to 3 a channel of the vertices' <c>COLOR_1</c>; −1 the <paramref name="Mask"/> picture),
/// whether its edge follows the surface's height map (the layer fills from the hollows up) or its own (it breaks along its own
/// edge), and how hard that edge is.
/// </summary>
internal sealed record GltfLayerKey(string Material, int Channel, GltfTextureSlot Mask, bool FollowSurface, float Sharpness);

/// <summary>
/// <b>Stuffs blended on one surface</b> (Vitomir's own; a request of the levels'): a surface's glTF material names up to
/// <see cref="Most"/> layers in its <c>extras.layers</c>,
/// <code>"layers": [ { "material": "moss", "weight": "COLOR_1.r", "follow": "surface", "sharpness": 12 },
///             { "material": "plaster_lime", "weight": { "mask": { "index": 21, "texCoord": 1 } }, "follow": "layer", "sharpness": 40 } ]</code>
/// and each layer is drawn over the surface's own triangles (<see cref="Expand"/>): a copy of them with their own vertices (the
/// same positions and normals, so the same depth to the last bit), the weight in their colour's alpha, only the triangles some
/// corner of which has weight; drawn with a material of its own, the layer's, blended (so after the opaque surfaces, casting no
/// shadow, left out of the probes' bake), with its coverage worked out in the shader as
/// <c>saturate((weight − (1 − h)) × sharpness)</c>, <c>h</c> the height map it follows. The layer's own tiling, tint, detail and
/// weather come with its material; one that follows a hex-tiled surface takes the surface's tiling (its heights read through the
/// same cells as the surface's, its own maps with them). Both the picture of a glTF and the cook take them from here, so they agree.
/// </summary>
internal static class GltfLayers
{
    /// <summary>The most layers one surface may have.</summary>
    public const int Most = 3;

    /// <summary>What every warning about layers starts with, so the cook can say them.</summary>
    public const string Said = "layers: ";

    /// <summary>The sharpness when none is given: a soft creep.</summary>
    public const float DefaultSharpness = 12f;

    /// <summary>
    /// A material's <c>extras.layers</c> (<paramref name="layers"/>), each sound one in order; what can't be read is said in
    /// <paramref name="warnings"/> and left out. <paramref name="slot"/> reads a texture slot (<c>{"index", "texCoord"}</c>) by name from an owner.
    /// </summary>
    public static List<GltfLayerKey>? Read(JsonElement layers, string surface, Func<JsonElement, string, GltfTextureSlot> slot, List<string> warnings)
    {
        if (layers.ValueKind != JsonValueKind.Array) return null;
        var list = new List<GltfLayerKey>();
        int k = 0;
        foreach (var l in layers.EnumerateArray())
        {
            string at = $"{Said}material {surface}: layer {k++}";
            if (list.Count == Most) { warnings.Add($"{at}: more than {Most} layers; left out"); continue; }
            if (l.ValueKind != JsonValueKind.Object || !l.TryGetProperty("material", out var mn) || mn.ValueKind != JsonValueKind.String || mn.GetString() is not { Length: > 0 } material)
            {
                warnings.Add($"{at}: names no material; left out");
                continue;
            }
            int channel = -2;
            var mask = GltfTextureSlot.None;
            if (l.TryGetProperty("weight", out var w))
            {
                if (w.ValueKind == JsonValueKind.String && w.GetString() is { } s && s.StartsWith("COLOR_1.", StringComparison.Ordinal) && s.Length == 9)
                    channel = "rgba".IndexOf(s[8]) is int c and >= 0 ? c : -2;
                else if (w.ValueKind == JsonValueKind.Object && w.TryGetProperty("mask", out _))
                {
                    mask = slot(w, "mask");
                    if (mask.Present) channel = -1;
                }
            }
            if (channel == -2) { warnings.Add($"{at} ({material}): its weight is neither COLOR_1.r, .g, .b or .a nor a mask picture; left out"); continue; }
            bool followSurface = !(l.TryGetProperty("follow", out var f) && f.ValueKind == JsonValueKind.String && f.GetString() == "layer");
            float sharpness = l.TryGetProperty("sharpness", out var sh) && sh.ValueKind == JsonValueKind.Number ? Math.Clamp(sh.GetSingle(), 0f, 200f) : DefaultSharpness;
            list.Add(new GltfLayerKey(material, channel, mask, followSurface, sharpness));
        }
        return list.Count > 0 ? list : null;
    }

    /// <summary>
    /// Adds every layer's own material and triangles to <paramref name="scene"/>: for each material with layers (in order), a
    /// material per layer appended after the scene's own (the layer's, blended, its weight's source, its sharpness, the height map it
    /// follows, its mask); then for each primitive of such a material, a primitive per layer (<see cref="GltfPrimitive.Layer"/>).
    /// A layer naming a material the scene lacks, or weighted by a <c>COLOR_1</c> the primitive lacks, is said and left out.
    /// Run once, after the scene is read.
    /// </summary>
    public static void Expand(GltfScene scene)
    {
        int own = scene.Materials.Count;
        var derived = new Dictionary<(int Surface, int Layer), int>();
        for (int s = 0; s < own; s++)
        {
            var surface = scene.Materials[s];
            if (surface.Layers is not { } layers) continue;
            for (int k = 0; k < layers.Count; k++)
            {
                var key = layers[k];
                int j = scene.Materials.FindIndex(0, own, m => string.Equals(m.Name, key.Material, StringComparison.OrdinalIgnoreCase));
                if (j < 0) { scene.Warnings.Add($"{Said}material {surface.Name}: layer {k} names {key.Material}, which the file has not; left out"); continue; }
                var m = scene.Materials[j].Clone();
                m.Name = $"{surface.Name}+{scene.Materials[j].Name}";
                m.Layers = null;
                m.AlphaMode = GltfAlphaMode.Blend;
                m.LayerSource = key.Channel >= 0 ? 1 : 2;
                if (key.Channel < 0) { m.TransmissionTexture = key.Mask; m.Transmission = 0f; m.DiffuseTransmission = 0f; }
                if (key.FollowSurface)
                {
                    m.HeightTexture = surface.HeightTexture; m.HeightScale = surface.HeightScale;
                    // On a hex-tiled surface the heights the player sees are the cells' blend (a request of the levels': the setts'
                    // earth off the joints): the layer takes the surface's tiling, so its heights, and its own maps, are read through
                    // the same cells and weights. A layer coursed of its own keeps its own.
                    if (surface.Tiling is { Hex: true } hex && m.Tiling is not { Coursed: true }) m.Tiling = hex;
                }
                m.LayerSharpness = m.HeightTexture.Present ? key.Sharpness : 0f;   // no height map to follow: the weight as it is
                derived[(s, k)] = scene.Materials.Count;
                scene.Materials.Add(m);
            }
        }
        if (derived.Count == 0) return;
        int count = scene.Primitives.Count;
        for (int p = 0; p < count; p++)
        {
            var prim = scene.Primitives[p];
            if (prim.Material < 0 || prim.Material >= own || scene.Materials[prim.Material].Layers is not { } layers) continue;
            for (int k = 0; k < layers.Count; k++)
            {
                if (!derived.TryGetValue((prim.Material, k), out int material)) continue;
                var key = layers[k];
                if (key.Channel >= 0 && prim.Colour1 is null)
                {
                    scene.Warnings.Add($"{Said}{prim.Name}: layer {k} ({key.Material}) is weighted by COLOR_1, which it has not; left out");
                    continue;
                }
                if (Layer(prim, key, material, k) is { } layer) scene.Primitives.Add(layer);
            }
        }
    }

    /// <summary>A layer's copy of <paramref name="prim"/>: its vertices with the weight in their colour's alpha, the triangles with any weight.</summary>
    static GltfPrimitive? Layer(GltfPrimitive prim, GltfLayerKey key, int material, int k)
    {
        var v = (ModernVertex[])prim.Vertices.Clone();
        if (key.Channel >= 0)
            for (int i = 0; i < v.Length; i++)
            {
                uint weight = prim.Colour1![i] >> (8 * key.Channel) & 0xff;
                v[i].Color = v[i].Color & 0x00ffffffu | weight << 24;
            }
        var indices = new List<uint>(prim.Indices.Length);
        for (int t = 0; t + 2 < prim.Indices.Length; t += 3)
        {
            uint a = prim.Indices[t], b = prim.Indices[t + 1], c = prim.Indices[t + 2];
            if (key.Channel >= 0 && (v[a].Color >> 24) == 0 && (v[b].Color >> 24) == 0 && (v[c].Color >> 24) == 0) continue;
            indices.Add(a); indices.Add(b); indices.Add(c);
        }
        if (indices.Count == 0) return null;
        return new GltfPrimitive { Name = $"{prim.Name}+{k}", Vertices = v, Indices = [.. indices], Material = material, Min = prim.Min, Max = prim.Max, Layer = true };
    }
}
