// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Engine.World;

/// <summary>
/// The draw distance row (Vitomir's own; 2.0's advanced graphics page, the program's <c>drawDistance</c>): how far the world is drawn, as a
/// multiple of 1.1's own. The render view's far clip (the scene's <c>RENDERINFO_ZCLIP</c>, else 10,000) and the scene's linear fog
/// (its start and end) are moved out together, so distant things still fade into the fog, only further off; the portal walk's far
/// test follows the far clip. Presentation only: the place's own numbers (<c>Location.Fog</c>, the camera's far clip) are untouched,
/// and nothing the game decides reads these.
/// </summary>
public static class DrawDistanceRow
{
    /// <summary>The far clip drawn with: <paramref name="far"/> times <paramref name="scale"/> (1: as it is).</summary>
    public static float Far(float far, float scale) => scale > 1f ? far * scale : far;

    /// <summary>
    /// The fog drawn with: a linear fog's start and end times <paramref name="scale"/>; the exponential kinds (which no shipped scene
    /// uses) and no fog as they are.
    /// </summary>
    public static FogSettings Fog(FogSettings fog, float scale) =>
        scale > 1f && fog.Type == 1 ? fog with { Start = fog.Start * scale, End = fog.End * scale } : fog;
}
