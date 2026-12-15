// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// How far ahead of the speakers Vitomir's own sound output keeps its queue. The problem was found by the slow-frame check, when a
// frame was allowed to last a second (World.FrameStep).
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Audio;

/// <summary>
/// How much mixed sound is queued ahead of the speakers. 1.1's sound is Miles's, mixed on Miles's own thread whatever the game's
/// frame rate. Vitomir mixes once a frame and queues the result for the device (<see cref="AudioOutput"/>, formerly
/// <c>Render.AudioOut</c>) a tenth of a second ahead. Below ten frames a second that queue ran dry between frames and the sound
/// broke up into bursts and silences. That was not the game's behavior but a Vitomir system that couldn't handle a long frame,
/// which is easy to hit on a slow machine because a frame can last up to a second (1.1's limit, <c>World.FrameStep</c>). So the
/// queue is kept at least one and a half times the last gap between two pumps, up to <see cref="LongestSeconds"/>: at sixty frames a
/// second it is the same tenth of a second as before, and at four it lasts until the next frame.
/// </summary>
[Preview]
public static class OutputQueue
{
    /// <summary>How many times the last gap between pumps the queue holds.</summary>
    public const double GapShare = 1.5;

    /// <summary>The most it holds, in seconds: one and a half times 1.1's longest frame.</summary>
    public const double LongestSeconds = 1.5;

    /// <summary>
    /// Returns the frames to keep queued at <paramref name="rate"/> frames a second (1.1's mixer runs at 22,050), after a gap of
    /// <paramref name="gapSeconds"/> since the last pump; never fewer than <paramref name="least"/>.
    /// </summary>
    public static int Frames(int least, double gapSeconds, int rate)
    {
        double want = Math.Min(Math.Max(gapSeconds, 0) * GapShare, LongestSeconds) * rate;
        return Math.Max(least, (int)Math.Ceiling(want));
    }
}
