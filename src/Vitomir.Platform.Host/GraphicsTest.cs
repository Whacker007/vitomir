// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Text;
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Host;

/// <summary>
/// The graphics test (<c>--graphics-test</c>, for developers; Vitomir's own). It draws the game's picture with each of the Advanced
/// Graphical Settings page's rows in turn where the game stands, each for a while, and records the frame times, so that the defaults
/// can be chosen by what a slow machine draws in time. Nothing reaches the game: it plays (or stands) as it would, the rows are the
/// window's only, and the player's own rows come back at the end, when the program ends with the report written. [Q327]
/// <para>The test begins once the game is steady (<see cref="SteadySeconds"/> without a frame over <see cref="SteadyFrameMs"/>: the
/// place loaded, its first pictures made). Each step is first allowed to settle (its pipelines and targets made, the frames before it
/// gone), then measured. A frame's time is the host's, from one frame to the next: with VSync on, no step reads faster than the
/// screen's refresh rate, which is still the question (does it keep up?); <c>--no-vsync</c> shows what each step costs.</para>
/// </summary>
public sealed class GraphicsTest
{
    /// <summary>The program's switch.</summary>
    public const string Flag = "--graphics-test";

    /// <summary>One step: its name in the report, and the rows it draws with.</summary>
    public readonly record struct Step(string Name, GraphicsChoice Rows);

    /// <summary>A step's frames: how many, their mean, the median, the 95th percentile and the worst, in milliseconds.</summary>
    public readonly record struct Result(Step Step, int Frames, double MeanMs, double MedianMs, double P95Ms, double WorstMs);

    /// <summary>The steps: the look's own first and last (so that any drift over the run shows), and each row on its own in between.</summary>
    public static readonly Step[] Steps =
    [
        new("each look's own", new GraphicsChoice()),
        new("anisotropic filtering 16x", new GraphicsChoice { Anisotropy = 16 }),
        new("multisampling 2x", new GraphicsChoice { Multisample = 2 }),
        new("multisampling 4x", new GraphicsChoice { Multisample = 4 }),
        new("multisampling 8x", new GraphicsChoice { Multisample = 8 }),
        new("anti-aliasing FXAA", new GraphicsChoice { AntiAliasing = "fxaa" }),
        new("anti-aliasing temporal", new GraphicsChoice { AntiAliasing = "temporal" }),
        new("sharpening 50 %", new GraphicsChoice { SharpenPercent = 50 }),
        new("render scale 75 %", new GraphicsChoice { RenderScalePercent = 75 }),
        new("render scale 150 %", new GraphicsChoice { RenderScalePercent = 150 }),
        new("render scale 200 %", new GraphicsChoice { RenderScalePercent = 200 }),
        new("ambient occlusion half", new GraphicsChoice { AmbientOcclusion = "half" }),
        new("ambient occlusion full", new GraphicsChoice { AmbientOcclusion = "full" }),
        new("bloom 50 %", new GraphicsChoice { BloomPercent = 50 }),
        new("draw distance 300 %", new GraphicsChoice { DrawDistancePercent = 300 }),
        new("the proposed defaults (anisotropic 16x, multisampling 4x)", new GraphicsChoice { Anisotropy = 16, Multisample = 4 }),
        new("each look's own, again", new GraphicsChoice()),
    ];

    /// <summary>The game is steady once this long has passed without a frame over <see cref="SteadyFrameMs"/>.</summary>
    public const double SteadySeconds = 3, SteadyFrameMs = 250;

    readonly Action<GraphicsChoice> draw;
    long steadyNs;
    readonly long settleNs, measureNs;
    readonly List<double> frames = [];
    readonly List<Result> results = [];
    int step = -1;
    long stepNs;

    /// <param name="draw">Sets the window's rows (the host's).</param>
    /// <param name="settleSeconds">How long a step is allowed to settle before it is measured.</param>
    /// <param name="measureSeconds">How long a step is measured.</param>
    public GraphicsTest(Action<GraphicsChoice> draw, double settleSeconds = 2, double measureSeconds = 6)
    {
        this.draw = draw;
        settleNs = (long)(settleSeconds * 1e9);
        measureNs = (long)(measureSeconds * 1e9);
    }

    /// <summary>Whether the steps have begun (the game is steady).</summary>
    public bool Begun => step >= 0;

    /// <summary>Whether every step has been measured.</summary>
    public bool Done => step >= Steps.Length;

    /// <summary>The steps measured so far.</summary>
    public IReadOnlyList<Result> Results => results;

    /// <summary>
    /// Handles one of the host's frames, <paramref name="elapsedNs"/> after the one before: the first starts the first step, and when a
    /// step's time is up it ends and the next starts (its rows drawn from the next frame). Returns true when the test has just ended.
    /// </summary>
    public bool Frame(long elapsedNs, bool touched = false)
    {
        if (Done) return false;
        if (touched && step >= 0) touchedSteps.Add(step);
        if (step < 0)
        {
            steadyNs = elapsedNs > SteadyFrameMs * 1e6 ? 0 : steadyNs + elapsedNs;
            if (steadyNs >= SteadySeconds * 1e9) Next();
            return false;
        }
        stepNs += elapsedNs;
        if (stepNs <= settleNs) return false;
        frames.Add(elapsedNs / 1e6);
        if (stepNs < settleNs + measureNs) return false;
        results.Add(Measured(Steps[step], frames));
        Next();
        return Done;
    }

    void Next()
    {
        step++;
        stepNs = 0;
        frames.Clear();
        if (!Done)
        {
            draw(Steps[step].Rows);
            StepBegun?.Invoke(step, Steps[step]);
        }
    }

    readonly HashSet<int> touchedSteps = [];

    /// <summary>Raised when a step begins, with its index (from 0) and the step (the program shows it on screen).</summary>
    public event Action<int, Step>? StepBegun;

    /// <summary>Returns whether the player pressed a key or a button while the step was drawn (the view may then have changed under it).</summary>
    public bool Touched(int step) => touchedSteps.Contains(step);

    /// <summary>Returns a step's frames summed up.</summary>
    public static Result Measured(Step s, IReadOnlyList<double> ms)
    {
        if (ms.Count == 0) return new(s, 0, 0, 0, 0, 0);
        var sorted = ms.Order().ToArray();
        double At(double share) => sorted[Math.Clamp((int)Math.Ceiling(share * sorted.Length) - 1, 0, sorted.Length - 1)];
        return new(s, sorted.Length, sorted.Average(), At(0.5), At(0.95), sorted[^1]);
    }

    /// <summary>Returns what a step's frames mean for a player: keeps 60 frames per second, keeps 30, or "chugs" (by the 95th percentile).</summary>
    public static string Verdict(Result r) =>
        r.Frames == 0 ? "no frames" : r.P95Ms <= 1000.0 / 55 ? "keeps 60 frames per second" : r.P95Ms <= 1000.0 / 28 ? "keeps 30 frames per second" : "chugs";

    /// <summary>Returns the report: the machine and the run, then one line per step.</summary>
    public string Report(string game, string machine)
    {
        var b = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;
        b.AppendLine(ci, $"Vitomir graphics test, {DateTime.Now:yyyy-MM-dd HH:mm}, the game {game}");
        b.AppendLine(machine);
        b.AppendLine("Each step's frames in milliseconds (mean, middle, 95th in a hundred, worst) and what it means for play:");
        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            b.AppendLine(ci, $"  {r.Step.Name,-60} {r.Frames,5} frames  {r.MeanMs,6:0.0} {r.MedianMs,6:0.0} {r.P95Ms,6:0.0} {r.WorstMs,7:0.0}  {Verdict(r)}{(Touched(i) ? "  (touched)" : "")}");
        }
        if (touchedSteps.Count > 0)
            b.AppendLine("A step marked touched had a key or a button pressed while it was measured: its view may have changed, so it compares loosely.");
        return b.ToString();
    }
}
