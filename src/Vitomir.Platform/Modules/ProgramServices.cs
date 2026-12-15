// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The platform's own services that every game is offered at the services door (Vitomir's own): the network, the movies, streamer
// mode, the setup, the player's modules and the release, each backed by the platform's own code. [Q254 (a), Q272 (a)]
using Vitomir.Platform.Films;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Net;
using Vitomir.Platform.PlayerModules;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Setup;

namespace Vitomir.Platform.Modules;

/// <summary>
/// The platform's own services at the door, besides the host's: the network (<see cref="INetwork"/>), the movies (<see cref="IFilms"/>:
/// the player's FFmpeg and, when the program keeps them, the improved movies' versions), streamer mode (<see cref="IStreamerMode"/>),
/// the setup (<see cref="IGameSetup"/>), the player's modules (<see cref="IPlayerModules"/>) and the release (<see cref="IRelease"/>).
/// The program offers them to every game, and a program that runs a game without the program's loop (vitomir-tools, a test) offers the
/// same.
/// </summary>
public static class ProgramServices
{
    /// <summary>Adds the platform's own services to <paramref name="set"/>, with the movie versions in <paramref name="films"/> (null: only 1.1's own movies).</summary>
    public static ServiceSet AddPlatform(this ServiceSet set, FilmVersions? films = null) =>
        set.Add<INetwork>(new Network()).Add<IFilms>(new PlatformFilms(films)).Add<IStreamerMode>(new PlatformStreamerMode())
           .Add<IGameSetup>(new PlatformSetup()).Add<IPlayerModules>(new PlatformPlayerModules()).Add<IRelease>(new PlatformRelease());

    /// <summary>The movies: the setup's search for FFmpeg, and the versions the player made, when a folder of them is given.</summary>
    sealed class PlatformFilms(FilmVersions? versions) : IFilms
    {
        public FFmpegFound? FFmpeg(string? told) => FFmpegSearch.Find(told);
        public string? Playing(string film) => versions?.Playing(film);
        public int TimesOf(string path) => versions?.TimesOf(path) ?? 1;
    }

    /// <summary>Streamer mode: the program's one setting (<see cref="StreamerMode"/>), which also masks the log.</summary>
    sealed class PlatformStreamerMode : IStreamerMode
    {
        public bool On => StreamerMode.On;
        public int Version => StreamerMode.Version;
        public void Set(bool on, bool keep = true)
        {
            if (keep) StreamerMode.Set(on);
            else StreamerMode.On = on;
        }
        public string? Begin(string userData, IReadOnlyList<string> args, Action<string>? say = null) =>
            StreamerMode.Kept is null ? StreamerMode.Start(userData, args, say) : null;
        public void Hide(string? secret) => StreamerMode.Hide(secret);
        public string Shown(string text) => StreamerMode.Shown(text);
        public string Dots(string text) => StreamerMode.Dots(text);
        public IReadOnlyList<string> Redact(IReadOnlyList<string> texts) => Reports.Redaction.All(texts, Reports.Redaction.ThisMachine());
    }

    /// <summary>The setup: the imported data's marker, and the manifest this program carries.</summary>
    sealed class PlatformSetup : IGameSetup
    {
        public string? OriginalOf(string folder) => ImportedData.SourceOf(folder);
        public IReadOnlyList<CarriedFile> Carried(string part) => [.. DataManifest.Builtin.Of(part).Select(f => new CarriedFile(f.Path, f.Sha256))];
    }

    /// <summary>The player's modules: reads an imported module's folder (<see cref="PlayerModule.Open"/>).</summary>
    sealed class PlatformPlayerModules : IPlayerModules
    {
        public PlayerModuleLayer? Open(string folder, List<string>? problems = null) => PlayerModule.Open(folder, problems ?? [])?.Layer;
    }

    /// <summary>The release: this build's (<see cref="ReleaseVersion"/>).</summary>
    sealed class PlatformRelease : IRelease
    {
        public string Line(string program) => ReleaseVersion.Line(program);
        public string Shown(string line) => ReleaseVersion.Shown(line);
    }
}
