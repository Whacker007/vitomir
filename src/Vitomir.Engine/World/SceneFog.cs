// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Engine.World;

/// <summary>
/// A scene's fog for the 1.1 look (RENDERINFO_FOG*): read from the scene's own file (<see cref="NsdScene"/>) here, the game's,
/// and handed to the look as data (<see cref="FogSettings"/>, the platform's API, which knows no file of 1.1's).
/// </summary>
public static class SceneFog
{
    /// <summary>The scene's fog, or none (no scene, or a fog type the renderer does not have).</summary>
    public static FogSettings Of(NsdScene? scene) => scene is null || scene.FogType is 0 or > 3
        ? FogSettings.None
        : new FogSettings(scene.FogType, scene.FogColor / 255f, scene.FogDist1, scene.FogDist2, scene.FogDist1);
}
