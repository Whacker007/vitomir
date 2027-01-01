// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Data for the modern look: what a game passes the platform to draw each frame.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Cameras;

/// <summary>What clicking the focus would do: nothing, talk to a person, accept a requested target, refuse one, or work a part that moves.</summary>
[Preview]
public enum PointerVerb : byte
{
    None = 0,
    /// <summary>A person within talking distance, other than the player, in sight of the body's eyes.</summary>
    Talk = 1,
    /// <summary>Something a target request accepts (its kind, within its range, and seen if it needs sight).</summary>
    Target = 2,
    /// <summary>Something a target request does not accept (<c>TargetRefusal</c> says why).</summary>
    Refused = 3,
    /// <summary>A part of the level that moves (a door, a lid, a gate's windlass) within use's reach and in sight: use works it (Vitomir's own).</summary>
    Work = 4,
}
