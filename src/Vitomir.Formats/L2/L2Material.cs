// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitomir.Formats.L2;

/// <summary>One map of a material: its cooked texture (<c>textures/&lt;name&gt;.ktx2</c>), texture coordinate set and wrapping.</summary>
public sealed class L2MaterialMap
{
    [JsonPropertyName("file")] public string File { get; set; } = "";
    [JsonPropertyName("texCoord")] public int TexCoord { get; set; }
    [JsonPropertyName("repeatU")] public bool RepeatU { get; set; } = true;
    [JsonPropertyName("repeatV")] public bool RepeatV { get; set; } = true;
    [JsonPropertyName("mirrorU")] public bool MirrorU { get; set; }
    [JsonPropertyName("mirrorV")] public bool MirrorV { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own: a foliage material's extras — leaves, grass, weeds and ivy, cut out (<c>MASK</c>) and
/// two-sided: how much of the sun's light comes through a leaf (0..1) and how much the wind sways it
/// (0..1, times each vertex's sway weight, its color's alpha).
/// </summary>
public sealed class L2Foliage
{
    [JsonPropertyName("translucency")] public float Translucency { get; set; }
    [JsonPropertyName("wind")] public float Wind { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own: how a material's maps tile — the glTF material's <c>extras.tiling</c>. Absent, the maps
/// repeat plainly. <c>hex</c>: hex-tile stochastic sampling (Mikkelsen 2022, after Heitz and Neyret 2018) — the
/// surface is cut into hexagonal cells, each showing the maps at a random offset (and, with <see cref="Rotate"/>,
/// a random rotation), blended across the cells' edges, so a large surface shows no repeat. <c>courses</c> (a request
/// of the levels'): for a coursed stuff, whose tile holds <see cref="Courses"/> courses along its v — each course of the
/// surface shows a course of the tile picked at random, slid along its row by a random amount, so a front shows no repeat
/// and every course stays straight.
/// </summary>
public sealed class L2Tiling
{
    /// <summary><c>hex</c>; any other word draws as a plain repeat.</summary>
    [JsonPropertyName("mode")] public string Mode { get; set; } = "hex";
    /// <summary>Whether each cell also turns the maps by a random angle (and the normals back with it).</summary>
    [JsonPropertyName("rotate")] public bool Rotate { get; set; }
    /// <summary>The distance between neighboring cells' centers, as a fraction of the maps' tile (about ½).</summary>
    [JsonPropertyName("scale")] public float Scale { get; set; } = 0.5f;
    /// <summary>The texture coordinate set the cells are laid out in; only maps read through it are tiled (a decal's borrowed maps are on 1).</summary>
    [JsonPropertyName("texCoord")] public int TexCoord { get; set; }
    /// <summary>
    /// For a material without a height map of its own on that set (a decal over cobbles): the height map whose
    /// stones the blend between cells follows — the surface's under it — so its cells match the surface's.
    /// </summary>
    [JsonPropertyName("weights")] public L2MaterialMap? Weights { get; set; }
    /// <summary><c>courses</c>: how many courses the tile holds along its v (all of one height); 0 for any other mode.</summary>
    [JsonPropertyName("courses"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Courses { get; set; }
    /// <summary><c>courses</c>: where the tile's first joint lies, as a fraction of a course above v = 0 (0: on it).</summary>
    [JsonPropertyName("phase"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Phase { get; set; }
    /// <summary>
    /// <c>courses</c> with courses of their own heights: where each joint lies along the tile's v (fractions, ascending, from
    /// the first joint); each course stays in its own row and is slid along it at random. Null for even courses.
    /// </summary>
    [JsonPropertyName("joints"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float[]? Joints { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    [JsonIgnore] public bool Hex => Mode == "hex";
    [JsonIgnore] public bool Coursed => Mode == "courses" && Courses > 0;
}

/// <summary>
/// Vitomir's own (a request of the levels'): a material made by the cook for a stuff blended over a surface (the surface's glTF
/// material's <c>extras.layers</c>): the layer's material, blended, drawn over the surface's own triangles, its coverage the
/// painted weight (<see cref="Source"/>: <c>vertex</c>, the vertices' colour's alpha; <c>mask</c>, the picture in the
/// transmission map's place) sharpened along the height map in the height map's place (the surface's, or the layer's own) by
/// <see cref="Sharpness"/> (0: the weight as it is).
/// </summary>
public sealed class L2Layer
{
    [JsonPropertyName("source")] public string Source { get; set; } = "vertex";
    [JsonPropertyName("sharpness")] public float Sharpness { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own (a request of the levels'): a material made by the cook for a kind of far tree drawn as its picture (a glTF
/// mesh whose <c>extras</c> carry <c>impostor</c>): its base colour, normal and metal-roughness maps are atlases of
/// <see cref="Frames"/> × <see cref="Frames"/> pictures of the tree seen from over the upper half of a sphere (the base colour's
/// alpha its coverage; the normal in each picture's own view; the depth in the metal-roughness map's red), drawn in the far
/// versions as one square a tree, turned to the eye.
/// </summary>
public sealed class L2Impostor
{
    [JsonPropertyName("frames")] public int Frames { get; set; } = 8;
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own (a request of the levels'): a tint that can lighten — the glTF material's <c>extras.tint</c>. The vertex
/// colour (glTF's <c>COLOR_0</c>, which multiplies the base colour) is taken times <see cref="Range"/>: with 2, a mid grey
/// (0.5) changes nothing, white doubles the colour and black darkens it to nothing, so a stone or a house can be made
/// lighter as well as darker than its stuff. Absent, or 1, the vertex colour multiplies as glTF has it.
/// </summary>
public sealed class L2Tint
{
    /// <summary>What the vertex colour is multiplied by before it tints (1 to 4).</summary>
    [JsonPropertyName("range")] public float Range { get; set; } = 2f;
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own (the levels' request for detail maps): a material's detail map — a small map of fine grain tiled
/// many times over the surface and faded in near the eye — as the cook leaves it: its layer in the level's detail maps
/// (the manifest's <c>detailMaps</c>), how many times it tiles per tile of the material's own maps, how much of it is
/// added, and where it fades (metres from the eye). The glTF material's <c>extras.detail</c> names the pictures; the cook
/// packs them into a layer (<see cref="L2DetailPack"/>).
/// </summary>
public sealed class L2Detail
{
    /// <summary>The layer, an index into the manifest's <c>detailMaps</c>.</summary>
    [JsonPropertyName("layer")] public int Layer { get; set; }
    /// <summary>Tiles of the detail per tile of the material's own maps.</summary>
    [JsonPropertyName("scale")] public float Scale { get; set; } = 8f;
    /// <summary>0 to 1: how much of the detail's relief, roughness and lightness are added.</summary>
    [JsonPropertyName("strength")] public float Strength { get; set; } = 1f;
    /// <summary>Metres from the eye: the detail whole nearer than this.</summary>
    [JsonPropertyName("fadeStart")] public float FadeStart { get; set; } = 1f;
    /// <summary>Metres from the eye: no detail past this.</summary>
    [JsonPropertyName("fadeEnd")] public float FadeEnd { get; set; } = 4f;
    /// <summary>The texture coordinate set the detail is laid out on: the material's normal map's.</summary>
    [JsonPropertyName("texCoord")] public int TexCoord { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own (the levels' request for wetness): how a material takes the weather — the glTF material's
/// <c>extras.wet</c>. Its porosity (how much water it drinks: wet, a porous stuff darkens, a non-porous one shines; left out,
/// the renderer works it out from the roughness and metal), how damp it always is whatever the weather (a wall's foot, a
/// gutter's run), and whether water stands in its height map's hollows. Absent, every default.
/// </summary>
public sealed class L2Wet
{
    /// <summary>0 to 1; null to work it out from the roughness and metal.</summary>
    [JsonPropertyName("porosity")] public float? Porosity { get; set; }
    /// <summary>0 to 1: how wet it is even dry weather.</summary>
    [JsonPropertyName("damp"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Damp { get; set; }
    /// <summary>Whether water stands in its height map's hollows when the hollows fill.</summary>
    [JsonPropertyName("puddles")] public bool Puddles { get; set; } = true;
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

/// <summary>
/// Vitomir's own (Phase 3): a material definition, <c>materials/&lt;name&gt;.json</c> — the
/// glTF metallic-roughness model's factors and maps, with the maps cooked to KTX2 (<see cref="Ktx2"/>:
/// base color and emission BC7 sRGB, metal-roughness and occlusion BC7 linear, normals BC5, height BC4), and what
/// the cook made of the surface (ground, passable). The manifest's <c>materialFiles</c> lists them in
/// the order of its <c>materials</c>, so a draw's material number finds its file.
/// </summary>
public sealed class L2Material
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("baseColorFactor")] public float[] BaseColorFactor { get; set; } = [1, 1, 1, 1];
    [JsonPropertyName("baseColorTexture")] public L2MaterialMap? BaseColorTexture { get; set; }
    [JsonPropertyName("metallicFactor")] public float MetallicFactor { get; set; } = 1f;
    [JsonPropertyName("roughnessFactor")] public float RoughnessFactor { get; set; } = 1f;
    [JsonPropertyName("metallicRoughnessTexture")] public L2MaterialMap? MetallicRoughnessTexture { get; set; }
    [JsonPropertyName("normalTexture")] public L2MaterialMap? NormalTexture { get; set; }
    [JsonPropertyName("normalScale")] public float NormalScale { get; set; } = 1f;
    [JsonPropertyName("occlusionTexture")] public L2MaterialMap? OcclusionTexture { get; set; }
    [JsonPropertyName("occlusionStrength")] public float OcclusionStrength { get; set; } = 1f;
    [JsonPropertyName("emissiveFactor")] public float[] EmissiveFactor { get; set; } = [0, 0, 0];
    [JsonPropertyName("emissiveTexture")] public L2MaterialMap? EmissiveTexture { get; set; }
    [JsonPropertyName("emissiveStrength")] public float EmissiveStrength { get; set; } = 1f;
    [JsonPropertyName("specularFactor")] public float SpecularFactor { get; set; } = 1f;
    /// <summary>A height map (Vitomir's own; the glTF material's <c>extras.height</c>): 1 the highest, drawn with parallax occlusion.</summary>
    [JsonPropertyName("heightTexture")] public L2MaterialMap? HeightTexture { get; set; }
    /// <summary>The meters the height map's full range spans (0 for no relief).</summary>
    [JsonPropertyName("heightScale")] public float HeightScale { get; set; }
    /// <summary>Leaves and grass (Vitomir's own; the glTF material's <c>extras.foliage</c>); null for anything else.</summary>
    [JsonPropertyName("foliage")] public L2Foliage? Foliage { get; set; }
    /// <summary>How the maps tile (Vitomir's own; the glTF material's <c>extras.tiling</c>); null for a plain repeat, as every older package's.</summary>
    [JsonPropertyName("tiling")] public L2Tiling? Tiling { get; set; }
    /// <summary><c>OPAQUE</c>, <c>MASK</c> or <c>BLEND</c>, as glTF's.</summary>
    [JsonPropertyName("alphaMode")] public string AlphaMode { get; set; } = "OPAQUE";
    [JsonPropertyName("alphaCutoff")] public float AlphaCutoff { get; set; } = 0.5f;
    [JsonPropertyName("doubleSided")] public bool DoubleSided { get; set; }
    /// <summary>
    /// Glass: <c>KHR_materials_transmission</c>'s factor, how much of the light behind the surface passes through it
    /// (0..1, times its map's red, tinted by the base color). Left out when 0, as every older package's materials are.
    /// </summary>
    [JsonPropertyName("transmissionFactor"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float TransmissionFactor { get; set; }
    /// <summary>The transmission's map (its red channel), cooked as data (BC7 linear); null without one.</summary>
    [JsonPropertyName("transmissionTexture")] public L2MaterialMap? TransmissionTexture { get; set; }
    /// <summary>
    /// Wax and thin cloth: <c>KHR_materials_diffuse_transmission</c>'s factor, the share of the light not reflected by the
    /// specular layer that passes through the surface diffusely (0..1, times its map's alpha). Left out when 0, as every older
    /// package's materials are.
    /// </summary>
    [JsonPropertyName("diffuseTransmissionFactor"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float DiffuseTransmissionFactor { get; set; }
    /// <summary>The color the light through it takes (r, g, b); null for white.</summary>
    [JsonPropertyName("diffuseTransmissionColorFactor")] public float[]? DiffuseTransmissionColorFactor { get; set; }
    /// <summary>The diffuse transmission's map (its alpha channel), cooked as data (BC7 linear); null without one.</summary>
    [JsonPropertyName("diffuseTransmissionTexture")] public L2MaterialMap? DiffuseTransmissionTexture { get; set; }
    /// <summary>The material's detail map (Vitomir's own, <see cref="L2Detail"/>); null for none, as every older package's.</summary>
    [JsonPropertyName("detail")] public L2Detail? Detail { get; set; }
    /// <summary>A tint that can lighten (Vitomir's own, <see cref="L2Tint"/>); null for glTF's own multiply, as every older package's.</summary>
    [JsonPropertyName("tint")] public L2Tint? Tint { get; set; }
    /// <summary>How it takes the weather (Vitomir's own, <see cref="L2Wet"/>); null for every default, as every older package's.</summary>
    [JsonPropertyName("wet")] public L2Wet? Wet { get; set; }
    /// <summary>A stuff blended over a surface (Vitomir's own, <see cref="L2Layer"/>): this material is one; null for an ordinary one.</summary>
    [JsonPropertyName("layer")] public L2Layer? Layer { get; set; }
    /// <summary>A far tree's pictures (Vitomir's own, <see cref="L2Impostor"/>): this material is a kind's; null for an ordinary one.</summary>
    [JsonPropertyName("impostor")] public L2Impostor? Impostor { get; set; }
    /// <summary>
    /// Whether what is drawn with it casts the sun's shadow (Vitomir's own, the glTF's <c>extras.sunShadow</c>): false for things in rooms
    /// the sun can't reach, still drawn and casting into the lights' cubes; null (written only when false) for true, as every older package's.
    /// </summary>
    [JsonPropertyName("sunShadow"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? SunShadow { get; set; }
    /// <summary>
    /// Whether what is drawn with it hides what is behind it from the run's occlusion (Vitomir's own, the glTF's <c>extras.occluder</c>):
    /// true counts it, false leaves it out; null (written only when given) leaves it to the rules, as every older package's.
    /// </summary>
    [JsonPropertyName("occluder"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? Occluder { get; set; }
    /// <summary>
    /// The distance in metres past which what is drawn with it isn't drawn (Vitomir's own, the glTF's <c>extras.vitomir.drawWithin</c>:
    /// the levels' small deco cards); null (written only when given) for any distance, as every older package's.
    /// </summary>
    [JsonPropertyName("drawWithin"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? DrawWithin { get; set; }
    /// <summary>Whether the cook took the surface for ground (walkable when it faces up) and for passable (no collision).</summary>
    [JsonPropertyName("ground")] public bool Ground { get; set; }
    [JsonPropertyName("passable")] public bool Passable { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }

    public string Write() => JsonSerializer.Serialize(this, L2Manifest.Json);
    public static L2Material Read(string text, string name = "material") =>
        JsonSerializer.Deserialize<L2Material>(text, L2Manifest.Json) ?? throw new NodFormatException($"{name}: empty material");

    /// <summary>The material's maps and whether each is color (sRGB).</summary>
    public IEnumerable<(L2MaterialMap Map, bool Srgb)> Maps()
    {
        if (BaseColorTexture is { } b) yield return (b, true);
        if (MetallicRoughnessTexture is { } mr) yield return (mr, false);
        if (NormalTexture is { } n) yield return (n, false);
        if (OcclusionTexture is { } o) yield return (o, false);
        if (EmissiveTexture is { } e) yield return (e, true);
        if (HeightTexture is { } h) yield return (h, false);
        if (Tiling?.Weights is { } w) yield return (w, false);
        if (TransmissionTexture is { } t) yield return (t, false);
        if (DiffuseTransmissionTexture is { } dt) yield return (dt, false);
    }
}
