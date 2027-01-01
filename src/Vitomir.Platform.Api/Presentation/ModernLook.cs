// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Assets;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation;

/// <summary>
/// The modern look: the platform renderer as a game draws through it, opened at the services door (<see cref="Hosting.IModernLooks"/>).
/// A level package is loaded once and streamed around the eye; each picture is one <see cref="FrameView"/> (the view, the posed
/// characters, the reticle, the overlays, the time of day, the lines of text) with the screens' draw list over it. It decides
/// nothing about the world.
/// </summary>
[Preview]
public interface IModernLook
{
    /// <summary>The GPU driver it draws with.</summary>
    string Driver { get; }

    /// <summary>The picture's size in pixels (the run's picture size, or the window's).</summary>
    (int Width, int Height) PixelSize { get; }

    /// <summary>Where the picture sits in the window, in the window's pixels (with its bars around it).</summary>
    (int X, int Y, int Width, int Height) PictureRect { get; }

    /// <summary>How many frames a still waits for the level's streaming to settle (1 with no level).</summary>
    int StillFrames { get; }

    /// <summary>Looks up a character part's texture by name in the game's assets; a part whose texture isn't available yet is drawn white and requested again.</summary>
    Func<string, TextureImage?>? CharacterTextures { get; set; }

    /// <summary>Looks up a cursor's picture in the game's assets.</summary>
    Func<CursorId, TextureImage?>? CursorArt { get; set; }

    /// <summary>Loads the level package to draw from now on (its folder).</summary>
    void LoadLevel(string packageFolder);

    /// <summary>
    /// The level package last loaded to draw (its folder, as a full path; the name of a ground built in code as given), or null before
    /// one: a game opening a level its loading screen already made ready (<see cref="Hosting.GameLoading.Level"/>) needn't load it again.
    /// </summary>
    string? LevelFolder => null;

    /// <summary>Draws one picture: <paramref name="frame"/>, then <paramref name="screen"/> (the screens and menus) over it, and shows it.</summary>
    void Draw(FrameView frame, DrawList? screen = null);

    /// <summary>Writes the last picture to <paramref name="pngPath"/>.</summary>
    void SaveScreenshot(string pngPath);
}
