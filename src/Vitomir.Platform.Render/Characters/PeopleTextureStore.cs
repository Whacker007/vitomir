// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Security.Cryptography;
using System.Text;
using Vitomir.Formats;
using Vitomir.Formats.L2;
using Vitomir.Platform.Assets;

namespace Vitomir.Platform.Render.Characters;

/// <summary>What a people's texture is drawn as, which decides its block format and how its mips are made.</summary>
internal enum PeopleTextureKind
{
    /// <summary>A base color: BC7 sRGB, its mips averaged in linear light.</summary>
    Colour,
    /// <summary>A cut-out base color (hair, lashes): BC7 sRGB, its mips keeping its coverage at the cut-off.</summary>
    CutColour,
    /// <summary>A tangent-space normal map: BC5 (X and Y; the shader rebuilds Z), its mips averaged as stored.</summary>
    Normal,
    /// <summary>An occlusion-roughness-metal map: BC7 linear, its mips averaged as stored.</summary>
    Data,
}

/// <summary>
/// Vitomir's own: the people's textures block-compressed (BC7, BC5 for normal maps; a quarter of RGBA8's memory on the GPU) and kept on
/// disk between runs, each in a KTX2 file named by what it was made from: the image's <see cref="TextureImage.Key"/>, its kind, the
/// renderer's texture limit and a cut-out's cut-off. The first run that draws a person makes its files (on a worker, while the RGBA8 copy
/// is drawn); a later run reads them and never needs the pixels. A file that can't be read or doesn't match is made again.
/// </summary>
internal sealed class PeopleTextureStore(string folder)
{
    /// <summary>Changes when what a file holds would differ for the same image (the encoders, the mips): every file is then made again.</summary>
    public const int Version = 1;

    /// <summary>Where the files are kept.</summary>
    public string Folder { get; } = folder;

    /// <summary>A file's name (without its folder) for an image's key, its kind, the texture limit and a cut-out's cut-off.</summary>
    public static string Name(string imageKey, PeopleTextureKind kind, int limit, float cutoff)
    {
        string what = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"people-textures {Version}|{imageKey}|{kind}|{limit}|{cutoff:R}");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(what)).AsSpan(0, 16)) + ".ktx2";
    }

    /// <summary>The compressed texture kept for <paramref name="name"/>, or null when there is none (or it is not what it should be).</summary>
    public Ktx2? TryRead(string name, int width, int height, PeopleTextureKind kind)
    {
        string path = Path.Combine(Folder, name);
        try
        {
            if (!File.Exists(path)) return null;
            var k = Ktx2.Read(File.ReadAllBytes(path), path);
            return k.Width == width && k.Height == height && k.Format == FormatOf(kind) && k.Levels.Count == Ktx2.FullChain(width, height) ? k : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NodFormatException) { return null; }
    }

    /// <summary>Keeps <paramref name="texture"/> as <paramref name="name"/> (written whole, then moved into place); false when it can't be.</summary>
    public bool Write(string name, Ktx2 texture, out string? why)
    {
        why = null;
        string path = Path.Combine(Folder, name), part = path + $".{Environment.ProcessId}.part";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(part, texture.Write());
            File.Move(part, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            why = e.Message;
            try { File.Delete(part); } catch (Exception f) when (f is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }

    /// <summary>The block format a kind is kept in.</summary>
    public static Ktx2Format FormatOf(PeopleTextureKind kind) => kind switch
    {
        PeopleTextureKind.Normal => Ktx2Format.Bc5Unorm,
        PeopleTextureKind.Data => Ktx2Format.Bc7Unorm,
        _ => Ktx2Format.Bc7Srgb,
    };

    /// <summary>
    /// An image (already no larger than the limit) compressed with its whole mip chain: a base color's mips averaged in linear light, a cut-out's
    /// keeping its coverage at <paramref name="cutoff"/> (as the RGBA8 path makes them), a normal or data map's averaged as stored; each level
    /// BC7 (mode 6) or, for a normal map, BC5.
    /// </summary>
    public static Ktx2 Compress(TextureImage fitted, PeopleTextureKind kind, float cutoff)
    {
        bool srgb = kind is PeopleTextureKind.Colour or PeopleTextureKind.CutColour;
        int count = Ktx2.FullChain(fitted.Width, fitted.Height);
        byte[][] rgba = kind == PeopleTextureKind.CutColour ? CharacterTextureSize.CoverageMips(fitted, cutoff, srgb) : Chain(fitted, count, srgb);
        var format = FormatOf(kind);
        var levels = new List<byte[]>(count);
        for (int l = 0; l < count; l++)
        {
            int w = Math.Max(1, fitted.Width >> l), h = Math.Max(1, fitted.Height >> l);
            levels.Add(format == Ktx2Format.Bc5Unorm ? Bc5.Encode(rgba[l], w, h) : Bc7Mode6.Encode(rgba[l], w, h));
        }
        return new Ktx2 { Format = format, Width = fitted.Width, Height = fitted.Height, Levels = levels };
    }

    /// <summary>The image's mip chain, each level the box filter's halving of the one before.</summary>
    static byte[][] Chain(TextureImage image, int count, bool srgb)
    {
        var levels = new byte[count][];
        var at = image;
        for (int l = 0; l < count; l++)
        {
            levels[l] = at.Rgba;
            if (l + 1 < count) at = TextureHalving.Halve(at, srgb);
        }
        return levels;
    }

    /// <summary>The GPU memory of a compressed texture, bytes.</summary>
    public static long GpuBytes(Ktx2 texture) => texture.Levels.Sum(l => (long)l.Length);
}
