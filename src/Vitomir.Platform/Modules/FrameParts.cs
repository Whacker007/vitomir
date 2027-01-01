// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own (a request of the levels'): a frame's parts timed, for the developer window and its measure.
using System.Diagnostics;

namespace Vitomir.Platform.Modules;

/// <summary>
/// The parts of the program's frames timed on the processor (<see cref="Stopwatch"/> ticks added to a part as it runs), and each
/// part's mean over the last whole second, in milliseconds a frame. One thread's: the frame's own. A developer's measure (Vitomir's
/// own, a request of the levels'): where a frame's time goes, beside the renderer's own stages.
/// </summary>
public sealed class FrameParts
{
    readonly long[] sums, atFrame;
    long since = Stopwatch.GetTimestamp();
    int frames;

    /// <param name="names">The parts' names, in the order their means are given.</param>
    public FrameParts(params string[] names)
    {
        Names = names;
        sums = new long[names.Length];
        atFrame = new long[names.Length];
        LastSecond = new double[names.Length];
        LastFrame = new double[names.Length];
    }

    /// <summary>Each part's milliseconds in the frame last ended (the start's first frames are told by these; the same array each frame).</summary>
    public double[] LastFrame { get; }

    /// <summary>How many frames have ended since it was made.</summary>
    public long Ended { get; private set; }

    /// <summary>The parts' names.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Each part's mean over the last whole second (ms a frame); all 0 before a second has passed.</summary>
    public double[] LastSecond { get; private set; }

    /// <summary>The frames the last whole second held (0 before one has passed).</summary>
    public int Frames { get; private set; }

    /// <summary>Adds <paramref name="ticks"/> (<see cref="Stopwatch"/>'s) to part <paramref name="part"/> of the frame in hand.</summary>
    public void Add(int part, long ticks) => sums[part] += ticks;

    /// <summary>Ends a frame; once a second has passed since the last whole one, its means are taken and the sums begun again.</summary>
    public void Frame()
    {
        frames++;
        Ended++;
        for (int i = 0; i < sums.Length; i++) { LastFrame[i] = (sums[i] - atFrame[i]) * 1000.0 / Stopwatch.Frequency; atFrame[i] = sums[i]; }
        long now = Stopwatch.GetTimestamp();
        if (now - since < Stopwatch.Frequency) return;
        double ms = 1000.0 / Stopwatch.Frequency / frames;
        var means = new double[sums.Length];
        for (int i = 0; i < sums.Length; i++) means[i] = sums[i] * ms;
        (LastSecond, Frames) = (means, frames);
        Array.Clear(sums);
        Array.Clear(atFrame);
        (frames, since) = (0, now);
    }
}
