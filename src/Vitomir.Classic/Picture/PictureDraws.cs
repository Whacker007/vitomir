// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The look's picture drawn from what the module says (what vitomir.exe's HostPicture did; the module's).
using Vitomir.Engine.World;

namespace Vitomir.Classic;

/// <summary>
/// The frame controller's frames into the look's picture: the game's frame from a camera, or a screen with no world
/// (the front end, a film), said by the module and drawn by the 1.1 look into the <see cref="LookPicture"/> it handed out.
/// The controller calls these and names no GPU handle.
/// </summary>
public static class PictureDraws
{
    /// <summary>The game's frame drawn into it from the camera.</summary>
    public static void Draw(this in LookPicture picture, PlaceFrame frame, FreeCamera camera) => frame.Render(picture, camera);

    /// <summary>A screen (the front end, a film) drawn into it.</summary>
    public static void Draw(this in LookPicture picture, ScreenFrame screen) => screen.Render(picture);
}
