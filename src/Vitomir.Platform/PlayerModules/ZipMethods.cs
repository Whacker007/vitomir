// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using SharpCompress.Common;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// Makes any zip a modder makes readable at import. A <c>.nob</c> is a zip, and the game reads it with .NET's reader, which accepts
/// three of the zip format's compression methods: stored (1.1's own archives), Deflate (what every zip tool writes by default) and
/// Deflate64. A zip tool can choose others (7-Zip's LZMA, BZip2 and PPMd, Info-ZIP's and WinZip's BZip2), and such a zip is as valid as
/// any; the importer reads it once (through SharpCompress) and writes it again with every file stored, as 1.1's are, so that the game
/// reads it as fast as its own and 1.1 can read it too. A password-protected zip is refused: the game has no password to give.
/// Archives that aren't zips (7z, RAR) are refused before this, by name (<see cref="PlayerModuleImport.NotAZip"/>): they are poor at
/// the game's work, many small reads in no set order, since a "solid" 7z or RAR keeps its files in one compressed stream that must be
/// unpacked from its start to reach any of them. [issue 9]
/// </summary>
public static class ZipMethods
{
    /// <summary>What a zip is, for the game's reader: its first method that the reader doesn't accept (null when it accepts them all), and whether any file is locked.</summary>
    public readonly record struct Look(string? Foreign, bool Locked);

    /// <summary>Returns whether .NET's reader accepts a method: stored, Deflate or Deflate64.</summary>
    public static bool Readable(CompressionType method) => method is CompressionType.None or CompressionType.Deflate or CompressionType.Deflate64;

    /// <summary>Examines the zip at <paramref name="path"/>, method by method. Throws as SharpCompress does when it isn't a zip.</summary>
    public static Look Of(string path)
    {
        using var zip = SharpCompress.Archives.Zip.ZipArchive.Open(path);
        string? foreign = null;
        bool locked = false;
        foreach (var e in zip.Entries)
        {
            if (e.IsDirectory) continue;
            locked |= e.IsEncrypted;
            if (foreign is null && !Readable(e.CompressionType)) foreign = Name(e.CompressionType);
        }
        return new(foreign, locked);
    }

    /// <summary>Writes the zip at <paramref name="from"/> again at <paramref name="to"/>, with its files (and folders) in their order, every one stored.</summary>
    public static void Rewrite(string from, string to)
    {
        using var source = SharpCompress.Archives.Zip.ZipArchive.Open(from);
        using var zip = ZipFile.Open(to, ZipArchiveMode.Create);
        foreach (var e in source.Entries)
        {
            if (e.Key is not { Length: > 0 } key) continue;
            var entry = zip.CreateEntry(key, CompressionLevel.NoCompression);
            if (e.LastModifiedTime is { } when && when.Year is >= 1980 and <= 2107) entry.LastWriteTime = when;
            if (e.IsDirectory) continue;
            using var read = e.OpenEntryStream();
            using var write = entry.Open();
            read.CopyTo(write);
        }
    }

    /// <summary>Returns a method's name as zip tools show it.</summary>
    public static string Name(CompressionType method) => method switch
    {
        CompressionType.LZMA => "LZMA",
        CompressionType.BZip2 => "BZip2",
        CompressionType.PPMd => "PPMd",
        CompressionType.Xz => "XZ",
        CompressionType.ZStandard => "Zstandard",
        _ => method.ToString(),
    };
}
