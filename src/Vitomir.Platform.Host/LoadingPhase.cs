// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: the start's loading phase, the game built on a worker while the program's thread keeps the window and the loading screen.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Render;
using Vitomir.Platform.Render.Windowing;

namespace Vitomir.Platform.Host;

/// <summary>What the loading phase asks of the program's window (<see cref="LoadingPhase"/>): the program's host in a run, a stand-in in the tests.</summary>
internal interface ILoadingWindow
{
    /// <summary>Opens the window, on the program's thread.</summary>
    void OpenWindow();

    /// <summary>Opens the look on the window (its GPU device and passes), on the program's thread.</summary>
    void OpenLook();

    /// <summary>Makes the look's level ready to draw (the game's <see cref="Hosting.GameLoading.Level"/>), on the program's thread.</summary>
    void PrepareLevel();

    /// <summary>Opens the speakers ahead of the game's own output (its first picture then finds them open), on the program's thread.</summary>
    void OpenSpeakers();

    /// <summary>The host's frames (<see cref="SdlHost.Frames"/>): each one's events, until the frame answers a negative time.</summary>
    void Frames(Func<HostTick, long> frame);

    /// <summary>Draws one loading picture with the bar at <paramref name="reached"/> (0 to 1) and shows it.</summary>
    void Picture(float reached);

    /// <summary>A window's event heard while loading (its place kept, as in play).</summary>
    void Heard(in LoopInput e);
}

/// <summary>
/// How far the loading has come (Vitomir's own; <see cref="Hosting.ILoadingSteps"/>): the bar's share for the game's modules loaded, for
/// the game's own steps (scaled into the share it is given) and for the look's level made ready to draw. The bar never goes back, and
/// each step said is kept with its time for the log. Safe from any thread.
/// </summary>
public sealed class LoadingProgress : Hosting.ILoadingSteps
{
    /// <summary>The bar's shares: the modules loaded, the level made ready to draw; the rest is the game's own (its registration and its steps).</summary>
    public const float ModulesShare = 0.15f, LevelShare = 0.10f, GameShare = 1f - ModulesShare - LevelShare;

    readonly object gate = new();
    readonly long begun = Stopwatch.GetTimestamp();
    readonly List<(string Words, double Ms)> steps = [];
    float game, shown;
    bool modules, level, built;
    double modulesMs = -1, builtMs = -1;

    public void Step(string words, float reached)
    {
        lock (gate)
        {
            if (built) return;
            if (float.IsFinite(reached)) game = Math.Max(game, Math.Clamp(reached, 0f, 1f));
            steps.Add((words, Ms()));
        }
    }

    /// <summary>The game's modules are loaded (the platform's own step).</summary>
    public void ModulesLoaded() { lock (gate) { modules = true; modulesMs = Ms(); } }

    /// <summary>The look's level is ready to draw.</summary>
    public void LevelReady() { lock (gate) level = true; }

    /// <summary>The game is built: its share is whole, and its later steps are ignored.</summary>
    public void Built() { lock (gate) { built = true; modules = true; game = 1f; builtMs = Ms(); } }

    /// <summary>How far the bar stands (0 to 1): never less than it stood when last read.</summary>
    public float Reached
    {
        get
        {
            lock (gate)
            {
                float now = (modules ? ModulesShare : 0f) + GameShare * game + (level ? LevelShare : 0f);
                shown = Math.Max(shown, Math.Min(1f, now));
                return shown;
            }
        }
    }

    /// <summary>
    /// The build's account for the log: its time, its modules' and each step the game said with the time it was said
    /// (<c>the game built in 3,400 ms (its modules loaded at 800; its steps: the content at 1,200, the people at 2,900)</c>).
    /// </summary>
    public string BuildWords()
    {
        lock (gate)
        {
            var ci = CultureInfo.InvariantCulture;
            string own = steps.Count == 0 ? "" : "; its steps: " + string.Join(", ", steps.Select(s => string.Create(ci, $"{s.Words} at {s.Ms:N0}")));
            return string.Create(ci, $"the game built on a worker in {builtMs:N0} ms (its modules loaded at {modulesMs:N0}{own})");
        }
    }

    double Ms() => Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
}

/// <summary>
/// The loading screen as it is drawn until the game's art for it comes (Vitomir's own): black, with a small bar
/// low in the middle that fills as the loading comes along. Laid into a draw list for the modern look's loading picture.
/// </summary>
public static class LoadingScreen
{
    /// <summary>The bar's track and its filled part.</summary>
    public static readonly Rgba Track = new(1f, 1f, 1f, 0.14f), Fill = new(0.86f, 0.80f, 0.68f, 0.92f);

    /// <summary>Lays the screen into <paramref name="list"/> for a picture of <paramref name="width"/> × <paramref name="height"/>, the bar filled to <paramref name="reached"/>.</summary>
    public static void Lay(DrawList list, int width, int height, float reached)
    {
        list.Begin(width, height);
        if (width <= 0 || height <= 0) return;
        var (track, filled) = Bar(width, height, reached);
        list.Solid(track, Track);
        list.Solid(filled, Fill);
    }

    /// <summary>The bar's track and its filled part, in the picture's pixels: a quarter of its width, 0.4 % of its height (3 pixels at least), at 90 % of the way down.</summary>
    public static (PixelRect Track, PixelRect Filled) Bar(int width, int height, float reached)
    {
        int w = Math.Max(8, (int)MathF.Round(width * 0.25f));
        int h = Math.Max(3, (int)MathF.Round(height * 0.004f));
        int x = (width - w) / 2, y = (int)MathF.Round(height * 0.9f) - h / 2;
        int fill = (int)MathF.Round(w * Math.Clamp(float.IsFinite(reached) ? reached : 0f, 0f, 1f));
        return (new PixelRect(x, y, w, h), new PixelRect(x, y, fill, h));
    }
}

/// <summary>
/// The start's loading phase (Vitomir's own): the
/// game's world is built on a worker of its own while the program's thread opens the window and the look, draws the loading screen,
/// makes the look's level ready to draw, and keeps the window answering (moved, minimised, closed) until the world is built. The worker
/// never calls the window, the look or the GPU; the program's thread touches nothing of the game until it is built.
/// </summary>
internal static class LoadingPhase
{
    /// <summary>Whether the loading screen is used when a game asks for it: <c>VITOMIR_LOADING_SCREEN=0</c> builds on the program's thread, as before (a developer's comparison).</summary>
    public static bool Enabled => Environment.GetEnvironmentVariable("VITOMIR_LOADING_SCREEN") != "0";

    /// <summary>The longest a loading picture waits for the next: the worker's end is seen at once, the bar at 30 pictures a second at most.</summary>
    public const int PictureEveryMs = 33;

    /// <summary>The worker's stack: as large as the program's own thread may need for a game's registration.</summary>
    public const int BuildStackBytes = 16 << 20;

    /// <summary>What the phase gives back: the build's result, whether the window was closed meanwhile, and the phase's account for the log.</summary>
    public sealed record Outcome<T>(T Built, bool CloseAsked, int Pictures, double WindowMs, double LookMs, double FirstPictureMs, double LevelMs,
                                    double LongestWaitMs, double PhaseMs, int BuildThread, double SpeakersMs = 0);

    /// <summary>
    /// Runs <paramref name="build"/> on a worker while <paramref name="window"/> is opened and drawn on this thread (no pictures when
    /// <paramref name="pictures"/> is false: a game started again keeps its last picture). A failure of the build, or of the
    /// window, is thrown as itself once the worker has ended; <paramref name="progress"/> is told when the build is done.
    /// </summary>
    public static Outcome<T> Run<T>(ILoadingWindow window, LoadingProgress progress, Func<T> build, bool pictures = true)
    {
        long begun = Stopwatch.GetTimestamp();
        T result = default!;
        ExceptionDispatchInfo? failed = null;
        int buildThread = 0;
        using var done = new ManualResetEventSlim(false);
        var worker = new Thread(() =>
        {
            buildThread = Environment.CurrentManagedThreadId;
            try { result = build(); }
            catch (Exception e) { failed = ExceptionDispatchInfo.Capture(e); }
            finally { progress.Built(); done.Set(); }
        }, BuildStackBytes) { IsBackground = true, Name = "vitomir: the game's build" };
        worker.Start();
        double windowMs = 0, lookMs = 0, firstMs = -1, levelMs = 0, longest = 0, speakersMs = 0;
        int count = 0;
        bool closeAsked = false;
        ExceptionDispatchInfo? own = null;
        try
        {
            window.OpenWindow();
            windowMs = Since(begun);
            window.OpenLook();
            lookMs = Since(begun);
            if (pictures) { window.Picture(progress.Reached); count++; firstMs = Since(begun); }
            long l0 = Stopwatch.GetTimestamp();
            window.PrepareLevel();
            levelMs = Since(l0);
            progress.LevelReady();
            long s0 = Stopwatch.GetTimestamp();
            window.OpenSpeakers();
            speakersMs = Since(s0);
            long last = Stopwatch.GetTimestamp();
            if (!done.IsSet)
                window.Frames(tick =>
                {
                    foreach (var e in tick.Input)
                    {
                        if (e.Kind is LoopInputKind.Quit or LoopInputKind.CloseRequested) closeAsked = true;
                        window.Heard(e);
                    }
                    if (done.IsSet) return -1;
                    if (pictures)
                    {
                        window.Picture(progress.Reached);
                        count++;
                        if (firstMs < 0) firstMs = Since(begun);
                    }
                    long now = Stopwatch.GetTimestamp();
                    longest = Math.Max(longest, Stopwatch.GetElapsedTime(last, now).TotalMilliseconds);
                    last = now;
                    return done.Wait(PictureEveryMs) ? -1 : 0;
                });
        }
        catch (Exception e) { own = ExceptionDispatchInfo.Capture(e); }
        done.Wait();
        worker.Join();
        failed?.Throw();
        own?.Throw();
        return new Outcome<T>(result, closeAsked, count, windowMs, lookMs, firstMs, levelMs, longest, Since(begun), buildThread, speakersMs);
    }

    static double Since(long t) => Stopwatch.GetElapsedTime(t).TotalMilliseconds;
}

/// <summary>The loading phase's window in a run: the program's host, its window and modern look opened as the game asked (<see cref="Hosting.GameLoading"/>).</summary>
internal sealed class HostLoadingWindow(ClassicHost host, Hosting.PlaySetup setup, Hosting.GameLoading ask, bool again, bool speakers = true) : ILoadingWindow
{
    readonly DrawList list = new();
    PlatformRenderer? look;

    /// <summary>The look's own words for its opening and its level's (<see cref="PlatformRenderer.OpeningWords"/>), once opened.</summary>
    public string OpeningWords() => look?.OpeningWords() ?? "";

    public void OpenWindow() => host.OpenWindow(setup.Title, setup.Window);

    public void OpenLook() => look = host.OpenModern(ask.Look?.Invoke(setup.Look) ?? setup.Look) as PlatformRenderer;

    /// <summary>The game's level loaded to draw; a game started again has it loaded afresh, as its first frame did before.</summary>
    public void PrepareLevel()
    {
        if (look is null || ask.Level is not { } level) return;
        if (again || !PlatformRenderer.SameLevel(look.LevelFolder, level)) look.LoadLevel(level);
    }

    /// <summary>The speakers opened ahead (none with <c>--mute</c>): on some machines the sound device takes half a second to open.</summary>
    public void OpenSpeakers() { if (speakers) host.WarmSpeakers(); }

    public void Frames(Func<HostTick, long> frame) => host.Frames(frame);

    public void Picture(float reached)
    {
        if (look is null) return;
        var (w, h) = look.PixelSize;
        LoadingScreen.Lay(list, w, h, reached);
        look.DrawLoading(list);
    }

    public void Heard(in LoopInput e) => host.Heard(e);
}
