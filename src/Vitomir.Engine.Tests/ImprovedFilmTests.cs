// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Vfs;
using Vitomir.Engine.Video;
using Vitomir.Platform.Films;

namespace Vitomir.Engine.Tests;

/// <summary>The films' choice is the game's own state for the run (<see cref="FilmVersions.Active"/>): these tests run alone.</summary>
[CollectionDefinition(nameof(ImprovedFilmTests), DisableParallelization = true)]
public sealed class ImprovedFilmCollection;

/// <summary>
/// **An improved film plays in place of 1.1's** (ours): only once chosen and made, never over a player module's film, and never
/// changing the data a network game compares (it lives in the user folder, not the game's files).
/// </summary>
[Collection(nameof(ImprovedFilmTests))]
public sealed class ImprovedFilmTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("vitomir-improved-films-").FullName;

    public void Dispose()
    {
        FilmVersions.Active = null;
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void The_chosen_version_plays_once_made_and_the_original_otherwise()
    {
        string game = Path.Combine(root, "game", "Video");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, "intro.bik"), "BIKi the original");
        using (var nob = System.IO.Compression.ZipFile.Open(Path.Combine(root, "game", "Resource.nob"), System.IO.Compression.ZipArchiveMode.Create))
            using (var w = new StreamWriter(nob.CreateEntry("misc/x.txt").Open())) w.Write("an archive, as an install has");
        var versions = new FilmVersions(Path.Combine(root, "user"));
        FilmVersions.Active = versions;
        using var files = new GameFiles(Path.Combine(root, "game"));
        string original = Path.Combine(game, "intro.bik");

        Assert.Equal(original, Films.Find(files, Films.NewGame));
        versions.Choose("intro.bik", FilmVersion.Best);
        Assert.Equal(original, Films.Find(files, Films.NewGame));                 // chosen, not made yet

        string best = versions.PathOf(FilmVersion.Best, "intro.bik");
        Directory.CreateDirectory(Path.GetDirectoryName(best)!);
        File.WriteAllText(best, "an MP4");
        Assert.Equal(best, Films.Find(files, "INTRO"));
        Assert.True(File.Exists(original));                                       // 1.1's film is only ever read

        FilmVersions.Active = null;                                               // a run without the user folder's films: tools, tests
        Assert.Equal(original, Films.Find(files, Films.NewGame));
    }

    /// <summary>
    /// **A version made larger is drawn at 1.1's size** (issue 7): the screen is told how many of its pixels make one of 1.1's, 4 for Best and
    /// 2 for Fast, 1 for 1.1's own; and a film on a material is always 1.1's own, since a larger picture would only be cut off at the texture's.
    /// </summary>
    [Fact]
    public void A_larger_version_is_drawn_at_the_originals_size_and_a_material_keeps_the_original()
    {
        string game = Path.Combine(root, "game", "Video");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, "Sunset.bik"), "BIKi the original");
        using (var nob = System.IO.Compression.ZipFile.Open(Path.Combine(root, "game", "Resource.nob"), System.IO.Compression.ZipArchiveMode.Create))
            using (var w = new StreamWriter(nob.CreateEntry("misc/x.txt").Open())) w.Write("an archive, as an install has");
        var versions = new FilmVersions(Path.Combine(root, "user"));
        FilmVersions.Active = versions;
        using var files = new GameFiles(Path.Combine(root, "game"));
        string original = Path.Combine(game, "Sunset.bik");
        foreach (var v in new[] { FilmVersion.Best, FilmVersion.Fast })
        {
            string made = versions.PathOf(v, "Sunset.bik");
            Directory.CreateDirectory(Path.GetDirectoryName(made)!);
            File.WriteAllText(made, "an MP4");
        }

        Assert.Equal(1, Films.TimesOf(original));
        versions.Choose("Sunset.bik", FilmVersion.Best);
        Assert.Equal(4, Films.TimesOf(Films.Find(files, "Sunset")!));
        Assert.Equal(original, Films.Find(files, "Sunset", versions: false));      // a material's film
        versions.Choose("Sunset.bik", FilmVersion.Fast);
        Assert.Equal(2, Films.TimesOf(Films.Find(files, "Sunset")!));

        FilmVersions.Active = null;
        Assert.Equal(1, Films.TimesOf(versions.PathOf(FilmVersion.Best, "Sunset.bik")));
    }
}
