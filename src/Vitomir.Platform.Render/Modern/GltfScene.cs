// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its GltfScene.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
using System.Numerics;
using System.Runtime.InteropServices;
using PngDecoder = Vitomir.Formats.Png.PngDecoder;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// One vertex of the modern path (Vitomir's own): position, normal and tangent in the engine's world space
/// (Z up, engine units), two texture-coordinate sets and a color. 60 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ModernVertex
{
    public Vector3 Position;
    public Vector3 Normal;
    /// <summary>xyz along the texture's u; w is +1 or −1, the side the bitangent is on (glTF's convention).</summary>
    public Vector4 Tangent;
    public Vector2 Uv0;
    public Vector2 Uv1;
    /// <summary>Linear RGBA8, R in the lowest byte; white when the file has none.</summary>
    public uint Color;
}

/// <summary>How a glTF material's alpha is used: ignored, a cut-out at <see cref="GltfMaterial.AlphaCutoff"/>, or blended.</summary>
internal enum GltfAlphaMode { Opaque, Mask, Blend }

/// <summary>A texture slot of a material: which of the scene's <see cref="GltfScene.Textures"/>, and which coordinate set it reads.</summary>
internal readonly record struct GltfTextureSlot(int Texture, int TexCoord)
{
    public static readonly GltfTextureSlot None = new(-1, 0);
    public bool Present => Texture >= 0;
}

/// <summary>
/// A glTF 2.0 metallic-roughness material, as the file gives it. The texture slots index
/// <see cref="GltfScene.Textures"/>; a missing slot is <see cref="GltfTextureSlot.None"/>, which the
/// shader reads as white (or the flat normal).
/// </summary>
internal sealed class GltfMaterial
{
    public string Name = "";
    public Vector4 BaseColorFactor = Vector4.One;
    public GltfTextureSlot BaseColorTexture = GltfTextureSlot.None;
    public float MetallicFactor = 1f, RoughnessFactor = 1f;
    /// <summary>Roughness in the green channel, metalness in the blue (glTF's packing).</summary>
    public GltfTextureSlot MetallicRoughnessTexture = GltfTextureSlot.None;
    public GltfTextureSlot NormalTexture = GltfTextureSlot.None;
    public float NormalScale = 1f;
    /// <summary>Occlusion in the red channel.</summary>
    public GltfTextureSlot OcclusionTexture = GltfTextureSlot.None;
    public float OcclusionStrength = 1f;
    public Vector3 EmissiveFactor = Vector3.Zero;
    public GltfTextureSlot EmissiveTexture = GltfTextureSlot.None;
    /// <summary><c>KHR_materials_emissive_strength</c>'s multiplier, 1 without it.</summary>
    public float EmissiveStrength = 1f;
    /// <summary><c>KHR_materials_specular</c>'s specularFactor: scales a dielectric's reflection (its F0 and F90), 1 without it.</summary>
    public float SpecularFactor = 1f;
    public GltfAlphaMode AlphaMode = GltfAlphaMode.Opaque;
    public float AlphaCutoff = 0.5f;
    public bool DoubleSided;
    /// <summary>
    /// <c>KHR_materials_transmission</c>'s factor: how much of the light behind the surface passes through it, 0..1,
    /// times its map's red, tinted by the base color (glass); 0 without it. The alpha mode stays coverage, as the
    /// extension says: a transmissive material's alpha is whether the surface is there, not how clear it is.
    /// </summary>
    public float Transmission;
    /// <summary>The transmission's map: its red channel times <see cref="Transmission"/>.</summary>
    public GltfTextureSlot TransmissionTexture = GltfTextureSlot.None;
    /// <summary>
    /// <c>KHR_materials_diffuse_transmission</c>'s factor (wax, thin cloth): the share of the light not
    /// reflected by the surface's specular layer that passes through it diffusely, 0..1, times its map's alpha; 0 without it.
    /// The surface stays opaque; light from behind it shows on it, tinted by <see cref="DiffuseTransmissionColor"/>. A glass
    /// material's transmission overrides it, as the extension says.
    /// </summary>
    public float DiffuseTransmission;
    /// <summary>The diffuse transmission's color (its color factor; 1, 1, 1 without one).</summary>
    public Vector3 DiffuseTransmissionColor = Vector3.One;
    /// <summary>The diffuse transmission's map: its alpha channel times <see cref="DiffuseTransmission"/>.</summary>
    public GltfTextureSlot DiffuseTransmissionTexture = GltfTextureSlot.None;
    /// <summary>A height map (Vitomir's own: <c>extras.height</c>'s index; 1 the highest), drawn with parallax occlusion.</summary>
    public GltfTextureSlot HeightTexture = GltfTextureSlot.None;
    /// <summary>The meters the height map's full range spans (<c>extras.height.scale</c>; 0: none).</summary>
    public float HeightScale;
    /// <summary>Leaves, grass and ivy (Vitomir's own: <c>extras.foliage</c>): lit through, swayed by the wind.</summary>
    public bool Foliage;
    /// <summary>How much of the sun's light comes through the leaf, 0..1.</summary>
    public float Translucency;
    /// <summary>How much the wind sways it, 0..1, times each vertex's sway weight (its color's alpha, which then does not cut).</summary>
    public float Wind;
    /// <summary>How the maps tile (Vitomir's own: <c>extras.tiling</c>); null for a plain repeat.</summary>
    public GltfTiling? Tiling;
    /// <summary>The material a decal lies on (Vitomir's own: <c>extras.decal.on</c>), whose tiling it takes for the maps it borrows from it; null for anything else.</summary>
    public string? DecalOn;
    /// <summary>Its detail map (Vitomir's own: <c>extras.detail</c>, <see cref="GltfDetails"/>); null for none.</summary>
    public GltfDetail? Detail;
    /// <summary>What the vertex colour is multiplied by before it tints (Vitomir's own: <c>extras.tint.range</c>); 1 as glTF has it.</summary>
    public float TintRange = 1f;
    /// <summary>
    /// How it takes the weather (Vitomir's own: <c>extras.wet</c>): its porosity (−1: worked out from its roughness and metal),
    /// how damp it always is, and whether water stands in its height map's hollows.
    /// </summary>
    public float Porosity = -1f, Damp;
    public bool Puddles = true;

    /// <summary>
    /// Whether the surface is seen through: blended by its alpha (<c>BLEND</c>) or transmissive. Such a surface is drawn
    /// after the opaque ones, farthest first, against their depth and writing none; it casts no shadow, and the light
    /// probes are baked through it.
    /// </summary>
    public bool SeenThrough => AlphaMode == GltfAlphaMode.Blend || Transmission > 0f;

    /// <summary>The material glTF prescribes when a primitive names none: white, fully metallic factor 1 and rough.</summary>
    public static GltfMaterial Default() => new() { Name = "(default)" };
}

/// <summary>
/// Vitomir's own: how a material's maps tile (<c>extras.tiling</c>):
/// <c>hex</c> lays hexagonal cells over the texture coordinate set <paramref name="TexCoord"/>, each cell showing
/// the maps read through that set at a random offset and, with <paramref name="Rotate"/>, a random rotation;
/// <paramref name="Scale"/> is the distance between neighboring cells' centers as a fraction of the tile.
/// <see cref="Weights"/> is, for a decal, the height map of the surface under it, whose stones the blend follows.
/// </summary>
internal sealed record GltfTiling(string Mode, bool Rotate, float Scale, int TexCoord = 0)
{
    public GltfTextureSlot Weights { get; init; } = GltfTextureSlot.None;
    /// <summary><c>courses</c>: the courses the tile holds along its v, and where its first joint lies (a fraction of a course).</summary>
    public int Courses { get; init; }
    public float Phase { get; init; }
    /// <summary><c>courses</c> of uneven heights: each joint's place along the tile's v, ascending (null: even courses, <see cref="Courses"/> of them).</summary>
    public float[]? Joints { get; init; }
    public bool Hex => Mode == "hex" && Scale > 0f;
    public bool Coursed => Mode == "courses" && Courses > 0;
}

/// <summary>
/// Vitomir's own: a material's detail map — <c>extras.detail</c>'s pictures (a normal map, a roughness map, perhaps a
/// colour map), how many times it tiles per tile of the material's own maps, how much of it is added and where it fades
/// (metres from the eye), on the texture coordinate set <paramref name="TexCoord"/>. <see cref="Layer"/> is its layer in
/// the scene's <see cref="GltfScene.DetailLayers"/> (−1 until packed, or for a cooked material without one).
/// </summary>
internal sealed record GltfDetail(GltfTextureSlot Normal, GltfTextureSlot Roughness, GltfTextureSlot Colour, float Scale, float Strength,
                                  float FadeStart, float FadeEnd, int TexCoord = 0)
{
    public int Layer { get; init; } = -1;
}

/// <summary>
/// Vitomir's own: a layer of a scene's detail maps, <paramref name="Size"/> square, its mips from the full size down:
/// RGBA8 as <see cref="Vitomir.Formats.L2.L2DetailPack"/> packs it (a glTF file read whole), or BC7 (a cooked level's KTX2).
/// </summary>
internal sealed record GltfDetailLayer(int Size, bool Bc7, IReadOnlyList<byte[]> Levels);

/// <summary>A texture: an image and how it wraps. Filtering is the modern path's own (trilinear, anisotropic).</summary>
internal sealed record GltfTexture(int Image, bool RepeatU, bool RepeatV, bool MirrorU = false, bool MirrorV = false);

/// <summary>A decoded image: 8-bit RGBA, top row first; <see cref="Rgba"/> is null when it could not be decoded (a JPEG, say).</summary>
internal sealed class GltfImage
{
    public string Name = "";
    public string MimeType = "";
    public int Width, Height;
    public byte[]? Rgba;
    /// <summary>
    /// Vitomir's own: the image's PNG bytes, read from the file again at each call, when the reader was told to
    /// leave images undecoded (<see cref="GltfReadOptions.DeferImages"/>; the cook, which needs one image at a
    /// time, not a town's two gigabytes of pixels at once). <see cref="Rgba"/> is then null.
    /// </summary>
    public Func<byte[]>? Encoded;
    /// <summary>The mean of its color in linear light, once something has worked it out (Vitomir's own; the probe bake's albedo).</summary>
    public System.Numerics.Vector3? Mean;
    /// <summary>Whether it has pixels: decoded, or to be decoded when wanted.</summary>
    public bool Present => Rgba is not null || Encoded is not null;
    /// <summary>Its pixels: <see cref="Rgba"/>, or, deferred, decoded afresh and not kept (null if the PNG cannot be decoded).</summary>
    public byte[]? Decode() => Rgba ?? (Encoded is { } read ? PngDecoder.Decode(read(), out Width, out Height) : null);
}

/// <summary>
/// A triangle list in world space, with its material. The node transforms and the change from glTF's
/// axes and meters to the engine's are already applied to every vertex.
/// </summary>
internal sealed class GltfPrimitive
{
    public string Name = "";
    public ModernVertex[] Vertices = [];
    public uint[] Indices = [];
    public int Material = -1;
    public Vector3 Min, Max;
}

/// <summary>The kinds of <c>KHR_lights_punctual</c> light.</summary>
internal enum GltfLightType { Directional, Point, Spot }

/// <summary>
/// A <c>KHR_lights_punctual</c> light placed by its node: position in engine units, the direction it
/// shines in (engine axes, unit length), color, intensity as the file gives it (candela for point and
/// spot lights, lux for directional ones), range in engine units (0: none given, unlimited), and a
/// spot's inner and outer cone angles in radians.
/// </summary>
internal sealed record GltfLight(string Name, GltfLightType Type, Vector3 Position, Vector3 Direction, Vector3 Colour,
                               float Intensity, float Range, float InnerCone, float OuterCone);

/// <summary>
/// What <see cref="GltfReader"/> reads: a glTF scene flattened into world-space triangle lists in the
/// engine's coordinates, its materials, textures and decoded images, and anything worth a warning.
/// </summary>
internal sealed class GltfScene
{
    public List<GltfPrimitive> Primitives { get; } = [];
    public List<GltfMaterial> Materials { get; } = [];
    public List<GltfTexture> Textures { get; } = [];
    public List<GltfImage> Images { get; } = [];
    public List<string> Warnings { get; } = [];
    /// <summary>The <c>KHR_lights_punctual</c> lights the scene's nodes place.</summary>
    public List<GltfLight> Lights { get; } = [];
    /// <summary>Its detail maps, one layer each, all the same size (Vitomir's own); a material's <see cref="GltfDetail.Layer"/> indexes them.</summary>
    public List<GltfDetailLayer> DetailLayers { get; } = [];
    public Vector3 Min = new(float.MaxValue), Max = new(float.MinValue);
    public int TriangleCount => Primitives.Sum(p => p.Indices.Length / 3);
    public bool Empty => Primitives.Count == 0;
}
