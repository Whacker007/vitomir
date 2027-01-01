// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using System.Globalization;
using SDL;
using static SDL.SDL3;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Vitomir's own (a request of the levels': where a slow place's frame goes): one frame's stages measured apart. SDL's GPU layer has
/// no timestamps, so the frame is drawn once more, into a picture of its own, each stage submitted alone and waited for with the GPU
/// otherwise idle: what the processor took to record it, and what the GPU took to run it. A developer's measure (the developer
/// window's Program page, <c>--measure-frame</c>); the frame on the screen is drawn as always, after it.
/// </summary>
internal sealed unsafe partial class ModernRenderer
{
    Action<string>? measureNext;

    /// <summary>One stage of a measured frame: its name, and the milliseconds the processor took to record it and the GPU to run it.</summary>
    internal readonly record struct Stage(string Name, double ProcessorMs, double GpuMs);

    /// <summary>The last measured frame's stages, in order (empty before the first).</summary>
    public IReadOnlyList<Stage> LastStages { get; private set; } = [];

    /// <summary>Measures the next frame's stages (<see cref="MeasureStages"/>) and says them, in one line, to <paramref name="report"/>.</summary>
    public void MeasureNext(Action<string> report) => measureNext = report;

    /// <summary>Times a frame stage by stage: each stage's commands submitted alone and waited for.</summary>
    internal sealed class StageClock(Gpu gpu)
    {
        public readonly List<Stage> Stages = [];
        long mark = Stopwatch.GetTimestamp();

        /// <summary>Ends a stage with no clock (<paramref name="clock"/> null: the frame not measured) by answering the same command buffer.</summary>
        public static SDL_GPUCommandBuffer* Next(StageClock? clock, string name, SDL_GPUCommandBuffer* cmd) => clock is null ? cmd : clock.End(name, cmd, true);

        /// <summary>Ends the stage <paramref name="name"/>: its commands submitted and waited for; a new command buffer for the next, if asked.</summary>
        public SDL_GPUCommandBuffer* End(string name, SDL_GPUCommandBuffer* cmd, bool more)
        {
            double processor = Stopwatch.GetElapsedTime(mark).TotalMilliseconds;
            long sent = Stopwatch.GetTimestamp();
            var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
            if (fence != null)
            {
                SDL_WaitForGPUFences(gpu.Device, true, &fence, 1);
                SDL_ReleaseGPUFence(gpu.Device, fence);
            }
            Stages.Add(new Stage(name, processor, Stopwatch.GetElapsedTime(sent).TotalMilliseconds));
            var next = more ? SDL_AcquireGPUCommandBuffer(gpu.Device) : null;
            mark = Stopwatch.GetTimestamp();
            return next;
        }
    }

    /// <summary>
    /// The frame of <paramref name="camera"/>'s view drawn once into a picture of its own, stage by stage, the GPU emptied first (what was
    /// queued before is not counted): <see cref="LastStages"/> set and said in one line.
    /// </summary>
    void MeasureStages(int w, int h, ModernScene scene, FreeCamera camera, Action<string> report)
    {
        var clock = new StageClock(gpu);
        clock.End("(the GPU emptied first)", SDL_AcquireGPUCommandBuffer(gpu.Device), false);
        clock.Stages.Clear();
        var target = gpu.CreateTarget(w, h, outputFormat,
            SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
        var last = RenderFrame(SDL_AcquireGPUCommandBuffer(gpu.Device), target, w, h, scene, camera, clock);
        clock.End("bloom, tone and the last filter", last, false);
        SDL_ReleaseGPUTexture(gpu.Device, target);
        LastStages = clock.Stages;
        report(StagesLine(LastStages, w, h, LastDrawn, scene.Draws.Count, LastLights, LastCasters, CameraClusters ? LastCameraClusters : null));
    }

    // The sun's casters the last shadow pass drew, by cascade (ShadowPass and ExtraShadows count them; the measured frame's line says them).
    readonly int[] castDraws = new int[4];
    readonly long[] castTriangles = new long[4], castCutTriangles = new long[4];
    int castCascades;

    /// <summary>A new shadow pass of <paramref name="cascades"/> cascades: the casters counted from nothing.</summary>
    void CountCasters(int cascades)
    {
        castCascades = cascades;
        Array.Clear(castDraws); Array.Clear(castTriangles); Array.Clear(castCutTriangles);
    }

    /// <summary>A caster drawn into cascade <paramref name="cascade"/>: its triangles, and whether it tests its alpha.</summary>
    void CountCaster(int cascade, uint indexCount, bool cutOut)
    {
        castDraws[cascade]++;
        castTriangles[cascade] += indexCount / 3;
        if (cutOut) castCutTriangles[cascade] += indexCount / 3;
    }

    /// <summary>The last shadow pass's casters, one per cascade: the draws, their triangles, and those of them cut out (alpha tested).</summary>
    public IReadOnlyList<Casters> LastCasters
    {
        get
        {
            var all = new Casters[castCascades];
            for (int c = 0; c < castCascades; c++) all[c] = new Casters(castDraws[c], castTriangles[c], castCutTriangles[c]);
            return all;
        }
    }

    /// <summary>One cascade's casters: the draws, their triangles, and the triangles of the cut-out ones among them.</summary>
    public readonly record struct Casters(int Draws, long Triangles, long CutTriangles);

    /// <summary>
    /// A measured frame in one line: each stage's processor and GPU milliseconds, the costliest GPU stages first named again, the
    /// totals, the draws and the lights, and the sun's casters by cascade when there were any.
    /// </summary>
    internal static string StagesLine(IReadOnlyList<Stage> stages, int w, int h, int drawn, int draws, int lights,
                                      IReadOnlyList<Casters>? casters = null, (long Drawn, long Of)? clusters = null)
    {
        var ci = CultureInfo.InvariantCulture;
        double cpu = stages.Sum(s => s.ProcessorMs), gpuMs = stages.Sum(s => s.GpuMs);
        var costliest = stages.OrderByDescending(s => s.GpuMs).Take(3).Select(s => string.Create(ci, $"{s.Name} {s.GpuMs:0.0}"));
        return string.Create(ci, $"frame stages at {w}x{h}, the GPU's ms (the processor's): ")
             + string.Join(", ", stages.Select(s => string.Create(ci, $"{s.Name} {s.GpuMs:0.0} ({s.ProcessorMs:0.0})")))
             + string.Create(ci, $"; in all {gpuMs:0.0} ms on the GPU, {cpu:0.0} on the processor; the costliest: {string.Join(", ", costliest)}; ")
             + string.Create(ci, $"{drawn} of {draws} draws in view, {lights} lights")
             + (clusters is { } k ? string.Create(ci, $"; the camera's clustered draws by their clusters in view: {Millions(k.Drawn)} of {Millions(k.Of)} triangles") : "")
             + (casters is { Count: > 0 } ? "; the sun's casters by cascade, near to far: " + string.Join(", ", casters.Select(c =>
                   string.Create(ci, $"{c.Draws} {(c.Draws == 1 ? "draw" : "draws")} of {Millions(c.Triangles)} triangles ({Share(c.CutTriangles, c.Triangles)} cut out)"))) : "");

        static string Millions(long n) => n >= 100_000 ? (n / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + " M" : n.ToString("N0", CultureInfo.InvariantCulture);
        static string Share(long part, long whole) => whole == 0 ? "0 %" : (100.0 * part / whole).ToString("0", CultureInfo.InvariantCulture) + " %";
    }
}
