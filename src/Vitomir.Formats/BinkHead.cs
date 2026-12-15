// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Whether a file is a Bink film, by its first bytes (moved here from the platform's PackFiles.IsBinkFilm in 2.0, so
// the game and the import ask the same; Vitomir never decodes Bink itself).
namespace Vitomir.Formats;

/// <summary>A Bink film's first bytes: <c>BIK</c>, or Bink 2's own three letters, then a version letter.</summary>
public static class BinkHead
{
    /// <summary>Returns whether a film's first bytes are a Bink film's (<c>BIK</c>, or Bink 2's own three letters): an empty or blanked one is not.</summary>
    public static bool IsFilm(ReadOnlySpan<byte> head) =>
        head.Length >= 4 && (head[0] == 'B' && head[1] == 'I' && head[2] == 'K' || head[0] == 'K' && head[1] == 'B' && head[2] == '2');

    /// <summary>As <see cref="IsFilm(ReadOnlySpan{byte})"/>, of a file's first four bytes.</summary>
    public static bool IsFilm(string path)
    {
        Span<byte> head = stackalloc byte[4];
        using var s = File.OpenRead(path);
        return IsFilm(head[..s.ReadAtLeast(head, 4, throwOnEndOfStream: false)]);
    }
}
