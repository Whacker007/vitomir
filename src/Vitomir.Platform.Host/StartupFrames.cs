// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: how long the start takes to its first frames, and what those frames spent, said once in the log.
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Host;

/// <summary>
/// The start's first frames (Vitomir's own): when the first one was done, counted from the program's start, and each of the first
/// <see cref="Count"/> frames' time with its costliest parts (the loop's and the drawing's, <see cref="FramePartsLine"/>), said once as a
/// line when they are done. The frame parts line tells a steady second; a start's frames are where loading, first uploads and first
/// pipelines show, and a second's mean hides them.
/// </summary>
public sealed class StartupFrames
{
    /// <summary>How many of the first frames are told.</summary>
    public const int Count = 10;

    /// <summary>A part named in a frame's account when it took at least this (ms).</summary>
    public const double Named = 2.0;

    readonly double startedMs;
    readonly long begun = Stopwatch.GetTimestamp();
    long last;
    int frames;
    double firstDoneMs;
    long drawingEnded;
    readonly StringBuilder told = new();

    /// <param name="sinceStartMs">The milliseconds since the program started, as the frames begin (its process's start to now).</param>
    public StartupFrames(double sinceStartMs)
    {
        startedMs = sinceStartMs;
        last = begun;
    }

    /// <summary>How many of the costliest systems <see cref="SystemsLine"/> names.</summary>
    public const int SystemsNamed = 8;

    /// <summary>
    /// The first frames' ticks by system, for the log: the costliest <see cref="SystemsNamed"/> with their milliseconds, and the whole
    /// (<c>start: the first 10 frames' 31 ticks by system, ms: a 2,100, b 150, …; 64 systems, 2,400 ms in all</c>).
    /// </summary>
    public static string SystemsLine(IReadOnlyDictionary<string, double> times, long ticks)
    {
        var ci = CultureInfo.InvariantCulture;
        var top = times.OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.Ordinal).Take(SystemsNamed)
                       .Select(t => string.Create(ci, $"{t.Key} {t.Value:N0}"));
        return string.Create(ci, $"start: the first {Count} frames' {ticks} ticks by system, ms: ") + string.Join(", ", top)
             + string.Create(ci, $"; {times.Count} systems, {times.Values.Sum():N0} ms in all");
    }

    /// <summary>The milliseconds since this process started (its start time to now), for the constructor.</summary>
    public static double SinceProcessStart()
    {
        try { using var p = Process.GetCurrentProcess(); return (DateTime.Now - p.StartTime).TotalMilliseconds; }
        catch (InvalidOperationException) { return 0; }
    }

    /// <summary>Whether every frame told has been.</summary>
    public bool Done => frames >= Count;

    /// <summary>
    /// A frame done (after the parts' own <c>Frame</c>): its time since the last and its parts taken. The whole line when the last frame told is
    /// done, else null; with <paramref name="opening"/> (the look's own words for its opening and its level's, read then) after the frames.
    /// </summary>
    public string? Frame(FramePartsLine parts, Modules.FrameParts? drawing, Func<string>? opening = null)
    {
        if (Done) return null;
        long now = Stopwatch.GetTimestamp();
        double ms = Stopwatch.GetElapsedTime(last, now).TotalMilliseconds;
        last = now;
        frames++;
        if (frames == 1) firstDoneMs = startedMs + Stopwatch.GetElapsedTime(begun, now).TotalMilliseconds;
        var ci = CultureInfo.InvariantCulture;
        var named = new List<(string Name, double Ms)>();
        var loop = parts.Loop;
        named.Add(("the game's ticks", loop.LastFrame[ProgramLoop.TicksPart]));
        double drawn = 0;
        if (drawing is not null && drawing.Ended != drawingEnded)   // the drawing's figures are this frame's only if it drew
        {
            drawingEnded = drawing.Ended;
            for (int i = 0; i < drawing.Names.Count; i++) { named.Add((drawing.Names[i], drawing.LastFrame[i])); drawn += drawing.LastFrame[i]; }
            named.Add(("the game's picture", Math.Max(0, loop.LastFrame[ProgramLoop.PicturePart] - drawn)));
        }
        else named.Add(("the picture", loop.LastFrame[ProgramLoop.PicturePart]));
        double counted = loop.LastFrame[ProgramLoop.TicksPart] + loop.LastFrame[ProgramLoop.PicturePart];
        named.Add(("outside the game's frame", Math.Max(0, ms - counted)));
        named.Sort((a, b) => b.Ms.CompareTo(a.Ms));
        string costliest = string.Join(", ", named.Where(p => p.Ms >= Named).Take(3).Select(p => string.Create(ci, $"{p.Name} {p.Ms:N0}")));
        if (told.Length > 0) told.Append("; ");
        told.Append(string.Create(ci, $"{frames}: {ms:N0} ms")).Append(costliest.Length > 0 ? $" ({costliest})" : "");
        if (!Done) return null;
        string own = opening?.Invoke() is { Length: > 0 } words ? "; of the first frame's picture, " + words : "";
        return string.Create(ci, $"start: the first frame done {firstDoneMs / 1000:0.0} s after the program started (the frames begun at {startedMs / 1000:0.0} s); ")
             + string.Create(ci, $"the first {Count} frames, ms and their costliest parts: ") + told + own;
    }
}
