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

    /// <summary>
    /// What the modern look can say of its frames (Vitomir's own; a request of the levels'): how a frame splits between waiting for the GPU
    /// and drawing, the draws and lights of the last frame, and a measure of the next frame's stages (said to the given action).
    /// </summary>
    public sealed record LookMeasures(Func<(double WaitMs, double WorkMs)> Split, Func<string> Draws, Action<Action<string>> Measure,
                                      Func<string>? Relights = null)
    {
        /// <summary>Whether the people are skinned by the GPU, and its switch (Vitomir's own; <c>VITOMIR_GPU_SKINNING</c>), or null where the look can't.</summary>
        public Func<bool>? GpuSkinning { get; init; }
        public Action<bool>? SetGpuSkinning { get; init; }

        /// <summary>Whether the camera draws a cell's clustered draws by their clusters in view, and its switch (Vitomir's own; <c>VITOMIR_CAMERA_CLUSTERS</c>), or null where the look can't.</summary>
        public Func<bool>? CameraClusters { get; init; }
        public Action<bool>? SetCameraClusters { get; init; }
    }

    /// <summary>Adds the program's pages to <paramref name="pages"/>, reading and setting the rows <paramref name="host"/> draws.</summary>
    public static void Add(IDeveloperPages pages, string game, FrameClock clock, Func<GraphicsChoice?> rows, Action<GraphicsChoice> draw, Func<string> gpu,
                           Func<GraphicsChoice>? defaults = null, Func<bool>? modernLook = null, Func<LookMeasures?>? measures = null,
                           Action<string>? say = null, FramePartsLine? parts = null)
    {
        GraphicsChoice Own() => defaults?.Invoke() ?? GraphicsChoice.OneOneLook;
        var ci = CultureInfo.InvariantCulture;
        string lastStages = "-";   // the last measured frame's totals and costliest stages
        pages.Add(new DeveloperPage("Program",
        [
            new DeveloperValue("Frames Per Second", () => clock.LastSecond.Frames.ToString(ci)),
            new DeveloperValue("Frame Time (Mean, Worst)", () => string.Create(ci, $"{clock.LastSecond.MeanMs:0.0} ms, {clock.LastSecond.WorstMs:0.0} ms")),
            new DeveloperValue("Game", () => game),
            new DeveloperValue("GPU", gpu),
            new DeveloperValue("Draw Distance", () => rows()?.DrawDistancePercent is { } dd ? string.Create(ci, $"{dd} %") : "100% (Default)"),
            new DeveloperValue("Waiting for the GPU", () => measures?.Invoke() is { } m && m.Split() is var (wait, work) && wait + work > 0
                ? string.Create(ci, $"{wait:0.0} ms of {wait + work:0.0} ms") : "-",
                "A frame's wait for the GPU to give back a picture, against the whole of its drawing (the last second's mean): the rest is the processor's."),
            new DeveloperValue("Costliest Parts", () => parts?.Costliest() ?? "-",
                "Of each frame (the last second's mean): the three parts that took longest, of the game's ticks, its own work for the picture, the characters, the level's streaming, the level's drawing, the rest and the wait for the GPU. Frame Parts writes them all to the log."),
            new DeveloperValue("Processor", () => parts?.Processor() ?? "-", "How busy the program's threads kept the processor over the last second, and how long the runtime's collections stopped it."),
            new DeveloperButton("Frame Parts", "Write to Log", () => { if (parts is not null) say?.Invoke(parts.Line()); }, "Every part of the last second's frames, written to the log."),
            new DeveloperValue("Draws", () => measures?.Invoke()?.Draws() ?? "-", "The world's draws in view, of the scene's, and its lights."),
            new DeveloperValue("Probe Relights", () => measures?.Invoke()?.Relights?.Invoke() ?? "-",
                "How often the level's light probes were lit again (each time the sky moved on), and how long the last took: once a level, or when the time of day or the clouds change, not every frame."),
            DeveloperChoice.Toggle("People Skinned by the GPU", () => measures?.Invoke()?.GpuSkinning?.Invoke() ?? false,
                on => measures?.Invoke()?.SetGpuSkinning?.Invoke(on),
                "The people skinned by a compute pass on the GPU instead of the processor, for this run (on unless VITOMIR_GPU_SKINNING=0): compare Costliest Parts and Frame Parts either way. The viewer's own body in first person stays the processor's."),
            DeveloperChoice.Toggle("Camera's Clusters", () => measures?.Invoke()?.CameraClusters?.Invoke() ?? false,
                on => measures?.Invoke()?.SetCameraClusters?.Invoke(on),
                "The level's draws of one material drawn by the 4 m clusters the view meets, not whole, for this run (VITOMIR_CAMERA_CLUSTERS=1 starts so): more, smaller draws for fewer triangles, the picture the same. The program's --switch-test measures it."),
            new DeveloperButton("Frame Stages", "Measure", () =>
                {
                    if (measures?.Invoke() is not { } m) { lastStages = "no modern look to measure"; return; }
                    lastStages = "measuring...";
                    m.Measure(line =>
                    {
                        // The characters' lines come first (the last frame's), the stages' with the measured frame: the page shows the stages.
                        if (!line.StartsWith("frame characters", StringComparison.Ordinal)) lastStages = Summary(line);
                        say?.Invoke(line);
                    });
                }, "The next frame drawn once more stage by stage, each waited for: the GPU's milliseconds for each, the costliest here and all in the log."),
            new DeveloperValue("Costliest Stages", () => lastStages),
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

    /// <summary>The measured frame's line (ModernRenderer.StagesLine) cut to its totals and costliest stages, for the page.</summary>
    internal static string Summary(string line)
    {
        int at = line.IndexOf("; in all ", StringComparison.Ordinal);
        if (at < 0) return line;
        int end = line.IndexOf("; ", at + 2, StringComparison.Ordinal);
        int costliest = line.IndexOf("the costliest: ", at, StringComparison.Ordinal);
        string totals = line[(at + 2)..(end > 0 ? end : line.Length)];
        if (costliest < 0) return totals;
        int stop = line.IndexOf("; ", costliest, StringComparison.Ordinal);
        return totals + "; " + line[(costliest + 15)..(stop > 0 ? stop : line.Length)];
    }

    static T Pick<T>((string Shown, T Value)[] steps, string words)
    {
        foreach (var (w, v) in steps) if (w == words) return v;
        return default!;
    }
}
