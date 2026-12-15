// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The 1.1 look, a platform presentation a module can choose: the module describes each frame and the look draws it.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation.Classic;

/// <summary>
/// The 1.1 look: a presentation the platform provides and a module can choose. A module never draws: each frame it describes
/// what is to be seen, the Classic snapshot (<see cref="ClassicFrame"/>) and what goes over it (<see cref="ClassicOver"/>), and passes
/// them to the look, which draws them into the picture it handed out (<see cref="Acquire"/>). What the look keeps while a place is
/// shown (its textures, its sky, its click rings) is behind <see cref="ILookPlace"/>; the drawers for what goes over a frame belong to
/// the look, created on first use and released at the end of a run (<see cref="EndRun"/>). Every type it accepts is data; no GPU
/// object crosses the interface.
/// </summary>
[Preview]
public interface IClassicLook
{
    /// <summary>The name of the GPU driver (for the place's log line).</summary>
    string Driver { get; }
    /// <summary>The name of the shader format (for the place's log line).</summary>
    string ShaderFormatName { get; }
    /// <summary>Whether a still's bytes come back in BGRA order (writing a still swaps them).</summary>
    bool ColourIsBgra { get; }
    /// <summary>Whether the sky is never drawn (the console's <c>sky 0</c>), in every place.</summary>
    bool SkyOff { get; set; }

    /// <summary>
    /// Gets the frame's picture from the window (or the run's own target when there is no window): its size, and whether there is a
    /// picture to draw into (none while the window is minimized). Return it with <see cref="Submit"/>, whether or not it was drawn into.
    /// </summary>
    LookPicture Acquire();
    /// <summary>Sends the picture <see cref="Acquire"/> handed out to the screen.</summary>
    void Submit(in LookPicture picture);

    /// <summary>Starts showing a place, with its lightmaps and sky as its snapshot first sent them; kept until disposed.</summary>
    ILookPlace Place(IReadOnlyList<ClassicPicture> lightmaps, ClassicSky? sky);
    /// <summary>Draws a screen with no world (the front end, a film, the loading plaque): black into the picture, with <paramref name="over"/> on top.</summary>
    void Show(in LookPicture picture, ClassicOver? over);
    /// <summary>Does the same with no window and returns RGBA, top row first (<see cref="ColourIsBgra"/> can swap the channels).</summary>
    byte[] Still(int width, int height, ClassicOver? over);

    /// <summary>Creates the interface's model insert for the draw lists' scene <paramref name="scene"/> now (for the party heads and the portrait).</summary>
    void MakeInsert(int scene);
    /// <summary>
    /// Ends a run: releases the drawers for what went over its frames (the interface and its model inserts, the modules' screens, the
    /// screen's fade and flash, the developer overlay). The next run's frames create their own.
    /// </summary>
    void EndRun();
}

/// <summary>
/// A place as the 1.1 look keeps it while it is shown: the level and its things, the sky, the shadows, the mirrors, the particles,
/// the blobs, the decals, the halos, the click ring and the brightness curve, drawn each frame as its snapshot describes.
/// </summary>
[Preview]
public interface ILookPlace : IDisposable
{
    /// <summary>The brightness curve's gamma (the Options brightness setting, the console's <c>gamma</c>).</summary>
    float Gamma { get; set; }
    /// <summary>A viewer aid: the sky over the whole world instead of inside its window (<c>--sky-everywhere</c>).</summary>
    bool SkyEverywhere { get; set; }
    /// <summary>Draws the sky's models only if their name contains <paramref name="only"/>, and never if it contains <paramref name="hide"/> (<c>--sky-only</c>, <c>--sky-hide</c>); does nothing for a place with no sky.</summary>
    void Sky(string? only, string? hide);
    /// <summary>Creates a click ring using this place's material <paramref name="material"/> (which the game loads first).</summary>
    ILookRing NewRing(int material);
    /// <summary>The ring drawn wherever the frame shows one; null draws none.</summary>
    ILookRing? Ring { get; set; }

    /// <summary>How many textures named by the place's materials couldn't be loaded (for the place's log line).</summary>
    int MissingTextures { get; }
    /// <summary>How many textures have been created so far (detail for slow frames).</summary>
    int TexturesMade { get; }
    /// <summary>How many times the scene's buffers were rebuilt (detail for slow frames).</summary>
    int Rebuilds { get; }
    /// <summary>How many pipelines have been created so far (for the frame log).</summary>
    int PipelinesMade { get; }
    /// <summary>The animated things the last frame uploaded, and those it skipped as out of view.</summary>
    (int Posed, int Passed) LastAnimated { get; }
    /// <summary>Where the last frame's drawing time went, in milliseconds of this thread's time (for the slow-frame line).</summary>
    (double Animated, double Shadows, double Mirrors, double World, double Interface) LastDrawMs { get; }

    /// <summary>Shows the frame in the picture: <paramref name="frame"/>'s world, then <paramref name="over"/> on top.</summary>
    void Show(in LookPicture picture, ClassicFrame frame, ClassicOver? over);
    /// <summary>Does the same with no window and returns the pixels (RGBA, top row first; the look's <c>ColourIsBgra</c> can swap the channels).</summary>
    byte[] Still(int width, int height, ClassicFrame frame, ClassicOver? over);
}

/// <summary>A click ring that a place draws (<see cref="ILookPlace.NewRing"/>), kept until disposed.</summary>
[Preview]
public interface ILookRing : IDisposable;

/// <summary>
/// The frame's picture as the look handed it out (<see cref="IClassicLook.Acquire"/>): its size and whether it can be drawn into.
/// <see cref="Number"/> identifies which of the look's pictures it is (the look only draws into the one it handed out last).
/// </summary>
[Preview]
public readonly record struct LookPicture(int Width, int Height, bool Acquired, long Number);
