// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Data for the modern look: what a game passes the platform to draw each frame.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Combat;

/// <summary>
/// A flash to draw: where it is, its age and its lifetime in seconds, and its place in the flurry (1 is the first extra blow).
/// <paramref name="Guarded"/> marks a blow that was blocked at a guard (or parried); it is drawn as a small steel-gray flash at the
/// shield or blade, not the gold star of a blow that landed.
/// </summary>
[Preview]
public readonly record struct BlowCueMark(Vector3 Point, float Age, float Life, int Index, bool Guarded = false);

/// <summary>
/// The part of a person's body a hit volume belongs to: what a contact reports as its <c>AnatomySite</c> until the rules package's
/// anatomy arrives. <b>SANDBOX</b>: the rules decide what a part means (armor, the heart, severing); the engine only reports which
/// part was hit.
/// </summary>
[Preview]
public enum BodyRegion : byte
{
    None = 0,
    Head, Neck, Chest, Belly, Hips,
    LeftUpperArm, RightUpperArm, LeftForearm, RightForearm, LeftHand, RightHand,
    LeftThigh, RightThigh, LeftShin, RightShin, LeftFoot, RightFoot,
}
