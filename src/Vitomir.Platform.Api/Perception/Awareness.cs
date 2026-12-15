// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Data for the modern look: what a game passes the platform to draw each frame.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Perception;

/// <summary>
/// An observer's awareness of something supernatural (its ladder): <b>unaware</b>;
/// <b>aware</b>, "the person has to process and start to understand what they're seeing"; <b>alerted</b>, "a reasonable
/// idea of what they're looking at"; <b>alarmed</b>, "they've fully concluded what they're looking at, and it's not
/// normal or right".
/// </summary>
[Preview]
public enum Awareness
{
    Unaware = 0,
    Aware = 1,
    Alerted = 2,
    Alarmed = 3,
}
