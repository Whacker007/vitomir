// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The search for the player's own FFmpeg (moved here from the engine's VideoTests.cs in 2.0: the search is the
// platform's setup's, which the game asks through the films' service at the services door).
using Vitomir.Platform.Setup;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The player's FFmpeg, as the setup looks for it (<see cref="FFmpegSearch"/>): none found is no error, and the installers'
/// folders are looked in when the PATH has none. They change the process's PATH while they run, so they run alone.
/// </summary>
[Collection(nameof(FFmpegSearchCollection))]
public sealed class FFmpegSearchTests
{
    /// <summary>
    /// The whole arrangement rests on this: with nothing to find, the search answers that it
    /// has none — it does not guess, and it does not throw: if the player
    /// does not have it, the engine fails closed and skips the video. A bad
    /// `--ffmpeg` is not the same thing: that falls through to the PATH, so one mistyped flag does
    /// not cost a player the films they could have had.
    ///
    /// The machine running this may well have one where an installer left it (a development machine, from
    /// winget), and an empty PATH does not hide that: so the installers' folders are emptied too, and
    /// <see cref="With_an_empty_PATH_an_ffmpeg_in_an_installers_folder_is_still_found"/> pins that they
    /// are looked in.
    /// </summary>
    [Fact]
    public void A_machine_with_no_ffmpeg_gets_no_ffmpeg()
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        string? told = Environment.GetEnvironmentVariable(FFmpegSearch.Variable);
        try
        {
            // Nowhere to look and nothing to look for: the answer is none, not a guess and not a throw.
            Environment.SetEnvironmentVariable("PATH", "");
            Environment.SetEnvironmentVariable(FFmpegSearch.Variable, null);
            var nowhere = Path.Combine(Path.GetTempPath(), "not-ffmpeg-" + Guid.NewGuid());
            Assert.Null(FFmpegSearch.Find(nowhere, installerFolders: []));
            Assert.Null(FFmpegSearch.Find(Path.GetTempPath(), installerFolders: []));   // a real folder with no ffmpeg in it
            Assert.Null(FFmpegSearch.Find(null, installerFolders: []));
            Assert.Null(FFmpegSearch.Find(null, installerFolders: [nowhere, Path.GetTempPath()]));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
            Environment.SetEnvironmentVariable(FFmpegSearch.Variable, told);
        }
    }

    /// <summary>
    /// The last place looked: where the Windows installers leave it. A player who installed FFmpeg with
    /// winget and whose PATH has not caught up (a terminal opened before the install) still gets the
    /// films. Skipped on a machine with no FFmpeg, which has nothing to stand in an installer's folder.
    /// </summary>
    [Fact]
    public void With_an_empty_PATH_an_ffmpeg_in_an_installers_folder_is_still_found()
    {
        var real = FFmpegSearch.Find();
        Assert.SkipWhen(real is null, "no ffmpeg on this machine");
        string folder = Path.GetDirectoryName(real!.FFmpeg)!;
        string? path = Environment.GetEnvironmentVariable("PATH");
        string? told = Environment.GetEnvironmentVariable(FFmpegSearch.Variable);
        try
        {
            Environment.SetEnvironmentVariable("PATH", "");
            Environment.SetEnvironmentVariable(FFmpegSearch.Variable, null);
            var found = FFmpegSearch.Find(null, installerFolders: [Path.Combine(Path.GetTempPath(), "not-ffmpeg-" + Guid.NewGuid()), folder]);
            Assert.NotNull(found);
            Assert.Equal(real.FFmpeg, found!.FFmpeg);
            Assert.Equal(real.Version, found.Version);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
            Environment.SetEnvironmentVariable(FFmpegSearch.Variable, told);
        }
    }
}

/// <summary>The search's tests change the process's PATH: no other test runs beside them.</summary>
[CollectionDefinition(nameof(FFmpegSearchCollection), DisableParallelization = true)]
public sealed class FFmpegSearchCollection;
