// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its GltfTilings.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Text.Json;
using Vitomir.Formats.L2;
using TextureKind = Vitomir.Platform.Render.Level.TextureKind;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own: the tiling flag through the formats (the levels'
/// shared contract): a glTF material's <c>extras.tiling</c> read into <see cref="GltfTiling"/>, a decal given
/// the tiling of the surface it lies on, and the flag into the cooked <see cref="L2Tiling"/> and back.
/// </summary>
internal static class GltfTilings
{
    /// <summary>
    /// <c>extras.tiling</c>: <c>{"mode": "hex", "rotate": true|false, "scale": ~0.5}</c>; null when absent or not an
    /// object (a plain repeat). A missing scale is ½, a missing rotate false, a missing mode <c>hex</c>. Or
    /// <c>{"mode": "courses", "courses": n, "phase": f}</c>: a coursed stuff's tile holding <c>n</c> courses along its v, its
    /// first joint <c>f</c> of a course above v = 0 (0 when missing); without a number of courses, a plain repeat. Or, for courses of
    /// their own heights (a request of the levels': Prague's small-block masonry, 12 to 28 cm), <c>{"mode": "courses", "joints": [0,
    /// 0.27, 0.51, 0.77]}</c>: each joint's place along the tile's v, 2 to <see cref="MaxJoints"/> of them, ascending within one tile
    /// (each taken as its fraction), which stand for the number of courses and the phase; each course stays in its own row and is slid
    /// along it at random. A list that is not that is a plain repeat.
    /// </summary>
    public const int MaxJoints = 16;

    public static GltfTiling? Read(JsonElement extras)
    {
        if (!extras.TryGetProperty("tiling", out var t) || t.ValueKind != JsonValueKind.Object) return null;
        string mode = t.TryGetProperty("mode", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "hex";
        bool rotate = t.TryGetProperty("rotate", out var r) && r.ValueKind == JsonValueKind.True;
        float scale = t.TryGetProperty("scale", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetSingle() : 0.5f;
        int set = t.TryGetProperty("texCoord", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : 0;
        int courses = t.TryGetProperty("courses", out var n) && n.ValueKind == JsonValueKind.Number ? Math.Clamp(n.GetInt32(), 0, 256) : 0;
        float phase = t.TryGetProperty("phase", out var ph) && ph.ValueKind == JsonValueKind.Number ? ph.GetSingle() - MathF.Floor(ph.GetSingle()) : 0f;
        float[]? joints = mode == "courses" && t.TryGetProperty("joints", out var j) ? Joints(j) : null;
        if (joints is not null) (courses, phase) = (joints.Length, 0f);
        return new GltfTiling(mode, rotate, Math.Clamp(scale, 0.01f, 4f), set)
        {
            Courses = mode == "courses" ? courses : 0, Phase = mode == "courses" ? phase : 0f, Joints = joints,
        };
    }

    /// <summary>A joint list's places, each as its fraction, when there are 2 to <see cref="MaxJoints"/> numbers rising within one tile; else null.</summary>
    public static float[]? Joints(JsonElement list)
    {
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is < 2 or > MaxJoints) return null;
        var at = new float[list.GetArrayLength()];
        int i = 0;
        foreach (var e in list.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Number || !float.IsFinite(e.GetSingle())) return null;
            at[i++] = e.GetSingle() - MathF.Floor(e.GetSingle());
        }
        for (int k = 1; k < at.Length; k++) if (at[k] <= at[k - 1]) return null;
        return at;
    }

    /// <summary>
    /// A stain decal borrows the normal and occlusion-roughness-metal maps of the surface under it through a second
    /// set of texture coordinates (the levels generator's decals). When that surface is hex-tiled, the
    /// decal's borrowed maps must show the same cells, or a stain shows the plain tile's stones through the
    /// surface's shuffled ones: so a decal without a tiling of its own (<c>extras.decal.on</c> naming a material
    /// with one) takes the surface's, laid out on the set it borrows through, with the blend's weights from the
    /// surface's height map. A decal that shares no map with its surface keeps a plain repeat.
    /// </summary>
    public static void ResolveDecals(IReadOnlyList<GltfMaterial> materials)
    {
        foreach (var m in materials)
        {
            if (m.Tiling is not null || m.DecalOn is null) continue;
            var under = materials.FirstOrDefault(x => x.Name == m.DecalOn && x.Tiling is { Hex: true } or { Coursed: true });
            if (under?.Tiling is not { } tiling) continue;
            int set = -1;
            if (m.NormalTexture.Present && m.NormalTexture.Texture == under.NormalTexture.Texture) set = m.NormalTexture.TexCoord;
            else if (m.MetallicRoughnessTexture.Present && m.MetallicRoughnessTexture.Texture == under.MetallicRoughnessTexture.Texture) set = m.MetallicRoughnessTexture.TexCoord;
            else if (m.OcclusionTexture.Present && m.OcclusionTexture.Texture == under.OcclusionTexture.Texture) set = m.OcclusionTexture.TexCoord;
            if (set < 0) continue;
            var weights = under.HeightTexture.Present ? new GltfTextureSlot(under.HeightTexture.Texture, set) : GltfTextureSlot.None;
            m.Tiling = tiling with { TexCoord = set, Weights = weights };
        }
    }

    /// <summary>The cook's <see cref="L2Tiling"/> for a material's tiling, its weights' height map cooked by <paramref name="map"/>; null for a plain repeat.</summary>
    public static L2Tiling? Define(GltfTiling? t, Func<GltfTextureSlot, TextureKind, L2MaterialMap?> map) =>
        t is null ? null : new L2Tiling
        {
            Mode = t.Mode, Rotate = t.Rotate, Scale = t.Scale, TexCoord = t.TexCoord, Courses = t.Courses, Phase = t.Phase, Joints = t.Joints,
            Weights = t.Weights.Present ? map(t.Weights, TextureKind.Height) : null,
        };

    /// <summary>A cooked level's tiling back into the renderer's (the inverse of <see cref="Define"/>), its weights' map through <paramref name="slot"/>.</summary>
    public static GltfTiling? Load(L2Tiling? t, Func<L2MaterialMap?, GltfTextureSlot> slot) =>
        t is null ? null : new GltfTiling(t.Mode, t.Rotate, t.Scale, t.TexCoord) { Weights = slot(t.Weights), Courses = t.Courses, Phase = t.Phase, Joints = t.Joints };
}
