// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Engine.World;

/// <summary>
/// The camera's point of interest climbs a stair rather than hopping up it (Vitomir's own; presentation only; the rule
/// <see cref="WorldCamera.SmoothSteps"/> uses, <see cref="CameraChoices.Steps"/>). A walker on the base game's stairs rises a
/// whole riser in the one tick it crosses the riser's line; with smoothing on, the camera takes that change of height out
/// and pays it back over the ground covered and a short while. Where the walker is, and where it is drawn, is not changed.
/// (Taken from the cell levels' walker easing, which went with Classic's cooked levels in 2.0.)
/// </summary>
public static class StepEase
{
    /// <summary>The most one tick's change of height may be for it to be a step (0.4 m). More is a fall or a move by a script, shown as it is.</summary>
    public const float MaxStep = 0.4f * Formats.L2.L2Manifest.EngineUnitsPerMetre;
    /// <summary>Units of lift paid back per unit of ground covered: a little steeper than a stair of 0.17 m on 0.33 m (0.52), so the eye is level with a tread before the next riser.</summary>
    public const float Slope = 0.55f;
    /// <summary>Units of lift paid back a second whatever the walker does: a riser in a quarter of a second.</summary>
    public const float Settle = 48f;
    /// <summary>Further than this over the ground in one tick is no walk: the thing was put somewhere else, and nothing is eased.</summary>
    public const float Put = 96f;

    /// <summary>
    /// The lift after a tick in which the thing went from <paramref name="from"/> to <paramref name="to"/>:
    /// the tick's change of height taken out, then <see cref="Slope"/> of the ground covered and
    /// <paramref name="seconds"/> of <see cref="Settle"/> paid back. A change of more than
    /// <see cref="MaxStep"/>, or a move of more than <see cref="Put"/>, clears it.
    /// </summary>
    public static float Next(float lift, Vector3 from, Vector3 to, float seconds)
    {
        float rise = to.Z - from.Z;
        float ground = Vector2.Distance(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y));
        if (MathF.Abs(rise) > MaxStep || ground > Put) return 0f;
        lift -= rise;
        float pay = ground * Slope + MathF.Max(seconds, 0f) * Settle;
        lift = lift > 0f ? MathF.Max(0f, lift - pay) : MathF.Min(0f, lift + pay);
        return Math.Clamp(lift, -MaxStep, MaxStep);
    }
}
