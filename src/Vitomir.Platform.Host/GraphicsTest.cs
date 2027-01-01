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
/// window's only, and the player's own rows come back at the end, when the program ends with the report written.
/// <para>The test begins once the game is steady (<see cref="SteadySeconds"/> without a frame over <see cref="SteadyFrameMs"/>: the
/// place loaded, its first pictures made). Each step is first allowed to settle (its pipelines and targets made, the frames before it
/// gone), then measured. A frame's time is the host's, from one frame to the next: with VSync on, no step reads faster than the
/// screen's refresh rate, which is still the question (does it keep up?); <c>--no-vsync</c> shows what each step costs.</para>
/// <para>The switch test (<c>--switch-test</c>) is the same test over <see cref="SwitchSteps"/>: the modern look's switches a developer
/// measures (<see cref="RenderSwitches"/>: the people skinned by the GPU, the camera's clusters, the far sun cascades, the people's own
/// indices) each tried where the game stands, the frame's parts said under each step, and the switches as they were back at the end.</para>
/// </summary>
public sealed class GraphicsTest
{
    /// <summary>The program's switch.</summary>
    public const string Flag = "--graphics-test";

    /// <summary>The switch test's switch (the modern look's switches, <see cref="SwitchSteps"/>).</summary>
    public const string SwitchFlag = "--switch-test";

    /// <summary>One step: its name in the report, the rows it draws with, and for the switch test the switches it changes.</summary>
    public readonly record struct Step(string Name, GraphicsChoice Rows, RenderSwitchChange? Switches = null);

    /// <summary>
    /// A step's frames: how many, their mean, the median, the 95th percentile and the worst, in milliseconds; and the frame's parts as
    /// its measuring ended (the program's line, when the test was given one).
    /// </summary>
    public readonly record struct Result(Step Step, int Frames, double MeanMs, double MedianMs, double P95Ms, double WorstMs, string? Parts = null);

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

    /// <summary>
    /// The switch test's steps: the switches as the run has them first and last (so that any drift shows), each switch the other way on
    /// its own in between, and the two that move the most work together.
    /// </summary>
    public static readonly Step[] SwitchSteps =
    [
        new("as the run has them", new GraphicsChoice(), new RenderSwitchChange()),
        new("the people skinned by the GPU", new GraphicsChoice(), new RenderSwitchChange(GpuSkinning: true)),
        new("the people skinned by the CPU", new GraphicsChoice(), new RenderSwitchChange(GpuSkinning: false)),
        new("the camera's clustered draws by their clusters", new GraphicsChoice(), new RenderSwitchChange(CameraClusters: true)),
        new("the camera's clustered draws whole", new GraphicsChoice(), new RenderSwitchChange(CameraClusters: false)),
        new("every sun cascade every frame", new GraphicsChoice(), new RenderSwitchChange(FarCascadeEvery: 1)),
        new("the far sun cascades one frame in two", new GraphicsChoice(), new RenderSwitchChange(FarCascadeEvery: 2)),
        new("the people's indices written each frame", new GraphicsChoice(), new RenderSwitchChange(PeopleOwnIndices: false)),
        new("the GPU's skinning and the camera's clusters together", new GraphicsChoice(), new RenderSwitchChange(GpuSkinning: true, CameraClusters: true)),
        new("as the run has them, again", new GraphicsChoice(), new RenderSwitchChange()),
    ];

    /// <summary>The game is steady once this long has passed without a frame over <see cref="SteadyFrameMs"/>.</summary>
    public const double SteadySeconds = 3, SteadyFrameMs = 250;

    IReadOnlyList<Step> steps;
    readonly Func<Step, bool>? taken;
    readonly Action<Step> draw;
    readonly Func<string>? parts;
    readonly string title;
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
        : this(Steps, s => draw(s.Rows), null, "graphics test", settleSeconds, measureSeconds) { }

    /// <param name="steps">The steps, in turn (<see cref="Steps"/>, <see cref="SwitchSteps"/>).</param>
    /// <param name="draw">Draws with a step's rows and switches (the host's).</param>
    /// <param name="parts">The program's frame parts as a line (said under each step in the report), or null.</param>
    /// <param name="title">The test's name in the report's first line.</param>
    /// <param name="settleSeconds">How long a step is allowed to settle before it is measured.</param>
    /// <param name="measureSeconds">How long a step is measured.</param>
    /// <param name="taken">Whether a step is taken, asked of each as the test begins (the switch test passes over a step that would draw
    /// as the run already does, <see cref="ChangesSomething"/>); null: every one.</param>
    public GraphicsTest(IReadOnlyList<Step> steps, Action<Step> draw, Func<string>? parts, string title, double settleSeconds = 2, double measureSeconds = 6,
                        Func<Step, bool>? taken = null)
    {
        this.steps = steps;
        this.taken = taken;
        this.draw = draw;
        this.parts = parts;
        this.title = title;
        settleNs = (long)(settleSeconds * 1e9);
        measureNs = (long)(measureSeconds * 1e9);
    }

    /// <summary>The steps this test takes in turn (once it has begun, without those it passes over).</summary>
    public IReadOnlyList<Step> StepList => steps;

    /// <summary>
    /// Returns whether a switch test's step draws otherwise than <paramref name="start"/> (the switches as the run has them), or is one of
    /// the steps that changes nothing on purpose (the first and the last): a step that would draw as the run already does is passed over.
    /// </summary>
    public static bool ChangesSomething(Step s, RenderSwitches start) =>
        s.Switches is not { } c || c == default || c.Over(start) != start;

    /// <summary>Whether the steps have begun (the game is steady).</summary>
    public bool Begun => step >= 0;

    /// <summary>Whether every step has been measured.</summary>
    public bool Done => step >= steps.Count;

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
        results.Add(Measured(steps[step], frames) with { Parts = parts?.Invoke() });
        Next();
        return Done;
    }

    void Next()
    {
        if (step < 0 && taken is not null) steps = [.. steps.Where(taken)];
        step++;
        stepNs = 0;
        frames.Clear();
        if (!Done)
        {
            draw(steps[step]);
            StepBegun?.Invoke(step, steps[step]);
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
        b.AppendLine(ci, $"Vitomir {title}, {DateTime.Now:yyyy-MM-dd HH:mm}, the game {game}");
        b.AppendLine(machine);
        b.AppendLine("Each step's frames in milliseconds (mean, middle, 95th in a hundred, worst) and what it means for play:");
        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            b.AppendLine(ci, $"  {r.Step.Name,-60} {r.Frames,5} frames  {r.MeanMs,6:0.0} {r.MedianMs,6:0.0} {r.P95Ms,6:0.0} {r.WorstMs,7:0.0}  {Verdict(r)}{(Touched(i) ? "  (touched)" : "")}");
            if (r.Parts is { Length: > 0 } p) b.AppendLine(ci, $"      {p}");
        }
        if (touchedSteps.Count > 0)
            b.AppendLine("A step marked touched had a key or a button pressed while it was measured: its view may have changed, so it compares loosely.");
        return b.ToString();
    }
}
