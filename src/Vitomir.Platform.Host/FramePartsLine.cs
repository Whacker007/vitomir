// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own (a request of the levels'): where a frame's time goes, said in a line, for the developer window and its measure.
using System.Diagnostics;
using System.Globalization;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's frames in parts (Vitomir's own, a request of the levels'): the loop's ticks and picture (<see cref="ProgramLoop.Frame"/>'s
/// parts), the modern look's drawing in its parts (<c>PlatformRenderer.DrawParts</c>), and, once a second, how busy the program's threads
/// keep the processor and how long the runtime's collections stopped it, said as one line.
/// </summary>
public sealed class FramePartsLine
{
    /// <summary>The loop's parts (<see cref="ProgramLoop.PartNames"/>), handed to <see cref="ProgramLoop.Frame"/>.</summary>
    public FrameParts Loop { get; } = new(ProgramLoop.PartNames);

    readonly Func<FrameParts?> drawing;
    long since = Stopwatch.GetTimestamp();
    TimeSpan cpuBefore = Process.GetCurrentProcess().TotalProcessorTime, pausedBefore = GC.GetTotalPauseDuration();

    /// <param name="drawing">The modern look's drawing parts, or null with none (the 1.1 look).</param>
    public FramePartsLine(Func<FrameParts?> drawing) => this.drawing = drawing;

    /// <summary>The program's threads' processor time over the last whole second, in cores (1: one core busy the whole second).</summary>
    public double Cores { get; private set; }

    /// <summary>The runtime's collections' pauses over the last whole second (ms).</summary>
    public double CollectionMs { get; private set; }

    /// <summary>Takes the second's processor and collection figures once a second has passed; called once a frame.</summary>
    public void Frame()
    {
        long now = Stopwatch.GetTimestamp();
        double seconds = (now - since) / (double)Stopwatch.Frequency;
        if (seconds < 1) return;
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        var paused = GC.GetTotalPauseDuration();
        Cores = (cpu - cpuBefore).TotalSeconds / seconds;
        CollectionMs = (paused - pausedBefore).TotalMilliseconds / seconds;
        (cpuBefore, pausedBefore, since) = (cpu, paused, now);
    }

    /// <summary>
    /// Each part's mean (ms a frame) over the last whole second, largest last-measured first where <paramref name="sorted"/>: the game's
    /// ticks, the game's own work for its picture (the picture less the drawing), and the drawing's parts.
    /// </summary>
    public List<(string Name, double Ms)> Parts(bool sorted = false)
    {
        var loop = Loop.LastSecond;
        var list = new List<(string, double)> { ("the game's ticks", loop[ProgramLoop.TicksPart]) };
        if (drawing() is { } d && d.Frames > 0)
        {
            double drawn = d.LastSecond.Sum();
            list.Add(("the game's picture", Math.Max(0, loop[ProgramLoop.PicturePart] - drawn)));
            for (int i = 0; i < d.Names.Count; i++) list.Add((d.Names[i], d.LastSecond[i]));
        }
        else list.Add(("the picture", loop[ProgramLoop.PicturePart]));
        if (sorted) list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
        return list;
    }

    /// <summary>The whole line, for the log: <c>frame parts, ms a frame over the last second: the game's ticks 2.1, ...; 31 frames; the program's threads 1.4 cores of 16, collections 0.0 ms a second</c>.</summary>
    public string Line()
    {
        var ci = CultureInfo.InvariantCulture;
        if (Loop.Frames == 0) return "frame parts: not a whole second yet";
        string parts = string.Join(", ", Parts().Select(p => string.Create(ci, $"{p.Name} {p.Ms:0.0}")));
        return string.Create(ci, $"frame parts, ms a frame over the last second: {parts}; {Loop.Frames} frames; the program's threads {Cores:0.0} cores of {Environment.ProcessorCount}, collections {CollectionMs:0.0} ms a second");
    }

    /// <summary>The three costliest parts, for the developer window: <c>characters 14.2, level 9.8, waiting for the GPU 3.4 ms</c>.</summary>
    public string Costliest()
    {
        if (Loop.Frames == 0) return "-";
        var ci = CultureInfo.InvariantCulture;
        return string.Join(", ", Parts(sorted: true).Take(3).Select(p => string.Create(ci, $"{p.Name} {p.Ms:0.0}"))) + " ms";
    }

    /// <summary>The processor's row: <c>1.4 of 16 cores busy, collections 0.0 ms a second</c>.</summary>
    public string Processor() => Loop.Frames == 0 ? "-"
        : string.Create(CultureInfo.InvariantCulture, $"{Cores:0.0} of {Environment.ProcessorCount} cores busy, collections {CollectionMs:0.0} ms a second");
}
