// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A skinned model as data: what a game passes the platform's renderer to draw a body.
using System.Numerics;
using System.Runtime.InteropServices;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Assets;

/// <summary>
/// A skinned vertex in the model's own space, in meters, Z up: up to four bones with weights that sum to one (a 1.1 vertex uses
/// two, its bone and that bone's parent; the glTF bodies use four). The layout is also the GPU's vertex layout (48 bytes).
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
[Preview]
public struct SkinVertex
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector2 Uv;
    public uint Bones;      // four bone indices, one a byte, the first in the lowest byte
    public Vector4 Weights;  // not normalised beyond what the source gives; the sum is one in practice

    public readonly int Bone(int i) => (int)((Bones >> (8 * i)) & 0xff);

    public static uint PackBones(int b0, int b1 = 0, int b2 = 0, int b3 = 0) =>
        (uint)(b0 & 0xff) | (uint)(b1 & 0xff) << 8 | (uint)(b2 & 0xff) << 16 | (uint)(b3 & 0xff) << 24;
}

/// <summary>One bone: its name, its parent (−1 for a root), and its rest pose relative to the parent.</summary>
[Preview]
public sealed record BoneInfo(string Name, int Parent, BoneTransform Rest);

/// <summary>A bone's rotation and offset relative to its parent. Matrices follow System.Numerics' row-vector convention: v × M.</summary>
[Preview]
public readonly record struct BoneTransform(Quaternion Rotation, Vector3 Translation)
{
    public static BoneTransform Identity => new(Quaternion.Identity, Vector3.Zero);

    /// <summary>Returns the bone's local matrix: rotate, then translate (row vectors).</summary>
    public Matrix4x4 ToMatrix()
    {
        var m = Matrix4x4.CreateFromQuaternion(Rotation);   // exact arithmetic on the quaternion: no trigonometry
        m.Translation = Translation;
        return m;
    }
}

/// <summary>
/// A skeleton: bones ordered with parents before children, and each bone's inverse bind matrix (from model space to the bone's own
/// space in the rest pose), so a vertex is skinned as v × InverseBind[b] × Pose[b].
/// </summary>
[Preview]
public sealed class Skeleton
{
    public required BoneInfo[] Bones { get; init; }
    public required Matrix4x4[] InverseBind { get; init; }

    public int Count => Bones.Length;

    public int Find(string name) => Array.FindIndex(Bones, b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>A run of a model's triangles drawn with one texture.</summary>
[Preview]
public sealed record ModelPart(int FirstIndex, int IndexCount, string Texture, bool AlphaTest)
{
    /// <summary>Whether both faces are drawn (a 1.1 material marked <c>twosided</c>: capes, hems).</summary>
    public bool TwoSided { get; init; }

    /// <summary>
    /// The part's full material (for the glTF bodies, outfits and hair), or null for a 1.1 part, which is drawn from
    /// <see cref="Texture"/> alone. When set, <see cref="Texture"/> is also the base color's name.
    /// </summary>
    public PartMaterial? Material { get; init; }
}

/// <summary>
/// A glTF metallic-roughness material, as the platform draws a character's part (the models repository's integration spec,
/// section 2). Texture names are keys into the session's textures (<see cref="TextureImage.Name"/>), or null for none. The base
/// color is sRGB; the normal map (tangent space, glTF's +Y green) and the ORM map (occlusion R, roughness G, metal B) are linear.
/// The color is factor × texture, times the vertex color when <see cref="VertexColor"/> is set.
/// </summary>
/// <param name="AlphaCutoff">0 for opaque; above 0, a cutout at that alpha (glTF MASK, hair at 0.35). glTF BLEND (the eyelashes) is
/// drawn as a cutout at 0.5 until the renderer blends characters.</param>
/// <param name="Hidden">Not drawn at all (the cornea, whose transmission the renderer doesn't support; the spec allows skipping it).</param>
[Preview]
public sealed record PartMaterial(string Name, string? BaseColor, string? Normal, string? Orm,
                                  System.Numerics.Vector4 BaseColorFactor, float Roughness, float Metallic,
                                  float AlphaCutoff, bool DoubleSided, bool VertexColor, bool Hidden = false)
{
    /// <summary>
    /// The normal map's scale (glTF's <c>normalTexture.scale</c>; the hair's and beard's are 0.6), or 1 when the file gives none.
    /// </summary>
    public float NormalScale { get; init; } = 1f;
}

/// <summary>
/// A skinned model ready for the simulation and the renderer: vertices in meters, triangles (three indices each), parts by texture,
/// the skeleton, and the bounding box of the rest pose. Built from 1.1's <c>.nod</c> models and from the glTF bodies.
/// </summary>
[Preview]
public sealed class SkinnedModel
{
    public required string Name { get; init; }
    public required SkinVertex[] Vertices { get; init; }
    public required uint[] Indices { get; init; }
    public required ModelPart[] Parts { get; init; }
    public required Skeleton Skeleton { get; init; }
    public Vector3 BoundsMin { get; init; }
    public Vector3 BoundsMax { get; init; }

    /// <summary>Each vertex's tangent (xyz, with w the bitangent's sign, as in glTF), or null (1.1's models have none).</summary>
    public Vector4[]? Tangents { get; init; }

    /// <summary>Each vertex's color, linear RGBA (glTF COLOR_0: an outfit's wear and dye, a hair card's shade), or null.</summary>
    public Vector4[]? Colors { get; init; }
}

/// <summary>An image ready for the GPU: RGBA, eight bits per channel, rows top to bottom.</summary>
/// <remarks>
/// An image its maker can read again (<see cref="Reload"/>) may have its pixels let go once the renderer holds it (Vitomir's own:
/// the people's textures, compressed on the GPU and kept on disk by <see cref="Key"/>): <see cref="Rgba"/> is then empty and
/// <see cref="Pixels"/> reads them again. An image without <see cref="Reload"/> always keeps its pixels.
/// </remarks>
[Preview]
public sealed record TextureImage(string Name, int Width, int Height, byte[] Rgba)
{
    byte[] rgba = Rgba;

    /// <summary>The pixels, or an empty array once let go (<see cref="ReleasePixels"/>; <see cref="Pixels"/> reads them again).</summary>
    public byte[] Rgba { get => rgba; init => rgba = value; }

    /// <summary>
    /// A name for these pixels that stays the same from run to run while the image does (its file's content and how it was read),
    /// so a compressed copy kept on disk can be found again without them; null: the renderer names them by their own bytes.
    /// </summary>
    public string? Key { get; init; }

    /// <summary>Reads the pixels again (the same as <see cref="Rgba"/> was), for an image that may let them go; null: it never does.</summary>
    public Func<byte[]>? Reload { get; init; }

    /// <summary>Whether the pixels are held (<see cref="Rgba"/> whole).</summary>
    public bool PixelsHeld => rgba.Length >= Width * Height * 4;

    /// <summary>Lets the pixels go when the image can read them again (<see cref="Reload"/>); otherwise does nothing.</summary>
    public void ReleasePixels()
    {
        if (Reload is not null) rgba = [];
    }

    /// <summary>The pixels: <see cref="Rgba"/> when held, else read again (not kept); empty when they can't be.</summary>
    public byte[] Pixels() => PixelsHeld || Reload is null ? rgba : Reload();
}
