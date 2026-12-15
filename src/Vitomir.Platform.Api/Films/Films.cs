// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The films as a game plays them. The film versions and the search for the player's FFmpeg stay with the platform and are offered
// through the services door.
using Vitomir.Platform.Modules;
using Vitomir.Platform.Setup;

namespace Vitomir.Platform.Films;

/// <summary>
/// The films, a platform service (provided at the services door): the player's own FFmpeg, which decodes 1.1's Bink films (Vitomir
/// ships none; when none is found the films are skipped), and the improved versions the player made of them.
/// </summary>
[Preview]
public interface IFilms
{
    /// <summary>
    /// Returns the player's FFmpeg: <paramref name="told"/> (from the <c>--ffmpeg</c> switch, the program or its folder), or else
    /// wherever the setup looks (the <c>VITOMIR_FFMPEG</c> variable, the PATH, the installers' folders). Returns null when there is
    /// none, which is not an error.
    /// </summary>
    FFmpegFound? FFmpeg(string? told);

    /// <summary>Returns the improved version of <paramref name="film"/> to play instead of 1.1's (its file), or null to play 1.1's own.</summary>
    string? Playing(string film);

    /// <summary>Returns how many times larger than 1.1's the film at <paramref name="path"/> is (1 for 1.1's own).</summary>
    int TimesOf(string path);
}
