// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's own pages of the developer window (Vitomir's own): <c>Program</c> (the frames per second and their times over the
/// last second, the game, the GPU, the draw distance) and <c>Advanced Graphical Settings</c>, listed as Graphics (each of the Advanced
/// Graphical Settings page's rows, changed at once for this run and not kept, since that page keeps them). Its words are Frames Per
/// Second, Draw Distance and Advanced Graphical Settings.
/// </summary>
public static class DeveloperProgramPages
{
    /// <summary>The frame times over the last whole second (the host's, from frame to frame).</summary>
    public sealed class FrameClock
    {
        long spanNs;
        int frames;
        double sumMs, worstMs;

        /// <summary>The last whole second's frames, their mean time, and their worst time, in milliseconds.</summary>
        public (int Frames, double MeanMs, double WorstMs) LastSecond { get; private set; }

        /// <summary>Adds a frame that came <paramref name="elapsedNs"/> after the one before.</summary>
        public void Add(long elapsedNs)
        {
            double ms = elapsedNs / 1e6;
            frames++;
            sumMs += ms;
            worstMs = Math.Max(worstMs, ms);
            spanNs += elapsedNs;
            if (spanNs < 1_000_000_000) return;
            LastSecond = (frames, sumMs / frames, worstMs);
            (spanNs, frames, sumMs, worstMs) = (0, 0, 0, 0);
        }
    }

    /// <summary>Adds the program's pages to <paramref name="pages"/>, reading and setting the rows <paramref name="host"/> draws.</summary>
    public static void Add(IDeveloperPages pages, string game, FrameClock clock, Func<GraphicsChoice?> rows, Action<GraphicsChoice> draw, Func<string> gpu,
                           Func<GraphicsChoice>? defaults = null, Func<bool>? modernLook = null)
    {
        GraphicsChoice Own() => defaults?.Invoke() ?? GraphicsChoice.OneOneLook;
        var ci = CultureInfo.InvariantCulture;
        pages.Add(new DeveloperPage("Program",
        [
            new DeveloperValue("Frames Per Second", () => clock.LastSecond.Frames.ToString(ci)),
            new DeveloperValue("Frame Time (Mean, Worst)", () => string.Create(ci, $"{clock.LastSecond.MeanMs:0.0} ms, {clock.LastSecond.WorstMs:0.0} ms")),
            new DeveloperValue("Game", () => game),
            new DeveloperValue("GPU", gpu),
            new DeveloperValue("Draw Distance", () => rows()?.DrawDistancePercent is { } dd ? string.Create(ci, $"{dd} %") : "100% (Default)"),
        ]));
        GraphicsChoice Now() => rows() ?? new GraphicsChoice();
        // Each row as the Advanced Graphical Settings page lists it, with the look's own value marked "(Default)" (GraphicsPage.Labelled).
        DeveloperChoice Row<T>(string name, (string Shown, T Value)[] steps, Func<GraphicsChoice, T> get, Func<GraphicsChoice, T, GraphicsChoice> set)
        {
            var listed = GraphicsPage.Labelled(steps, get(Own()));
            return new(name, [.. listed.Select(s => s.Shown)], () => GraphicsPage.Shown(listed, get(Now()), get(Own())),
                       words => draw(set(Now(), Pick(listed, words)).Checked()), "For this run only; the Advanced Graphical Settings page in the options keeps a row.");
        }
        pages.Add(new DeveloperPage("Advanced Graphical Settings",
        [
            Row("Anisotropic Filtering", GraphicsPage.Anisotropies, g => g.Anisotropy, (g, v) => g with { Anisotropy = v }),
            Row("Ambient Occlusion", GraphicsPage.Occlusions, g => g.AmbientOcclusion, (g, v) => g with { AmbientOcclusion = v }),
            Row("Anti-Aliasing", GraphicsPage.AntiAliasingsFor(modernLook?.Invoke() == true),
                g => GraphicsPage.AntiAliasingAsDrawn(g.AntiAliasing, modernLook?.Invoke() == true), (g, v) => g with { AntiAliasing = v }),
            Row("Multisampling", GraphicsPage.Multisamples, g => g.Multisample, (g, v) => g with { Multisample = v }),
            Row("Draw Distance", GraphicsPage.DrawDistances, g => g.DrawDistancePercent, (g, v) => g with { DrawDistancePercent = v }),
            Row("Bloom", GraphicsPage.Blooms, g => g.BloomPercent, (g, v) => g with { BloomPercent = v }),
            Row("Render Scale", GraphicsPage.RenderScales, g => g.RenderScalePercent, (g, v) => g with { RenderScalePercent = v }),
            Row("Sharpening", GraphicsPage.Sharpenings, g => g.SharpenPercent, (g, v) => g with { SharpenPercent = v }),
        ], listName: "Graphics"));
    }

    static T Pick<T>((string Shown, T Value)[] steps, string words)
    {
        foreach (var (w, v) in steps) if (w == words) return v;
        return default!;
    }
}
