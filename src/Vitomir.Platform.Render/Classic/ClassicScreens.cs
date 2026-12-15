// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The modules' screens over the Classic game's interface: the interface framework's draw lists, drawn as the program draws
// them over its own game (the overlay pass's screen half).
using SDL;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Render.Overlay;

namespace Vitomir.Platform.Render.Classic;

/// <summary>
/// The modules' screens drawn over the Classic game (<see cref="OverDrawers.Screens"/>): a list of the interface
/// framework's (rectangles, words in Vitomir's faces, pictures, clips) in the picture's pixels, drawn by the program's own overlay pass
/// (<see cref="OverlayPass.LayScreen"/>), so a module's screen looks the same over Classic as over the program's game. The pass is
/// made the first time a screen is drawn: a game with none open loads none of its faces.
/// </summary>
public sealed unsafe class ClassicScreens(Gpu gpu) : IDisposable
{
    OverlayPass? pass;

    /// <summary>Draws <paramref name="list"/> over <paramref name="target"/> (<paramref name="width"/> × <paramref name="height"/>, its contents kept).</summary>
    public void Draw(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target, int width, int height, DrawList list)
    {
        if (list.Count == 0) return;
        pass ??= new OverlayPass(gpu);
        pass.Clear();
        pass.LayScreen(list);
        pass.Draw(cmd, target, width, height);
    }

    public void Dispose()
    {
        pass?.Dispose();
        pass = null;
    }
}
