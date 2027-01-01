// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Hosting;

namespace Vitomir.Platform.Host.Tests;

/// <summary>
/// The developer window's Program page (Vitomir's own): with the modern look, how a frame splits between waiting for the GPU and drawing,
/// the draws in view, and a button that measures the next frame's stages, its totals and costliest stages then shown and its whole line
/// logged (a request of the levels': where a slow place's frame goes).
/// </summary>
public class DeveloperProgramPagesTests
{
    sealed class Pages : IDeveloperPages
    {
        public readonly List<DeveloperPage> Added = [];
        public void Add(DeveloperPage page) => Added.Add(page);
        public bool Remove(string name) => Added.RemoveAll(p => p.Name == name) > 0;
        public bool IsOpen => false;
        public bool Toggle() => false;
        public bool GameBindsKey { get; set; }
        public Func<IReadOnlyList<string>>? GameKeyNames { get; set; }
    }

    const string Line = "frame stages at 2560x1440, the GPU's ms (the processor's): lights 0.2 (0.1), surfaces 20.3 (1.2); "
                      + "in all 20.5 ms on the GPU, 1.3 on the processor; the costliest: surfaces 20.3, lights 0.2; 148 of 225 draws in view, 26 lights";

    [Fact]
    public void The_program_page_says_the_frames_split_and_measures_the_next_frames_stages()
    {
        var pages = new Pages();
        Action<string>? pending = null;
        var logged = new List<string>();
        bool onGpu = false, clusters = false;
        var measures = new DeveloperProgramPages.LookMeasures(() => (12.5, 3.0), () => "148 of 225, 26 lights", report => pending = report,
                                                                () => "1, the last 21.4 ms")
        { GpuSkinning = () => onGpu, SetGpuSkinning = on => onGpu = on, CameraClusters = () => clusters, SetCameraClusters = on => clusters = on };
        DeveloperProgramPages.Add(pages, "reimagined", new DeveloperProgramPages.FrameClock(), () => null, _ => { }, () => "vulkan",
                                  measures: () => measures, say: logged.Add);
        var page = pages.Added.Single(p => p.Name == "Program");
        string Value(string name) => ((DeveloperValue)page.Rows.Single(r => r.Name == name)).Get();
        Assert.Equal("vulkan", Value("GPU"));
        Assert.Equal("12.5 ms of 15.5 ms", Value("Waiting for the GPU"));
        Assert.Equal("148 of 225, 26 lights", Value("Draws"));
        Assert.Equal("1, the last 21.4 ms", Value("Probe Relights"));
        Assert.Equal("-", Value("Costliest Parts"));      // no parts given
        Assert.Equal("-", Value("Processor"));
        Assert.Equal("-", Value("Costliest Stages"));
        var button = (DeveloperButton)page.Rows.Single(r => r.Name == "Frame Stages");
        Assert.Equal("Measure", button.Label);
        button.Press();
        Assert.Equal("measuring...", Value("Costliest Stages"));
        pending!(Line);                                                         // the next frame drawn and measured
        Assert.Equal("in all 20.5 ms on the GPU, 1.3 on the processor; surfaces 20.3, lights 0.2", Value("Costliest Stages"));
        Assert.Equal([Line], logged);
        // The people skinned by the GPU, switched for the run.
        var gpu = (DeveloperChoice)page.Rows.Single(r => r.Name == "People Skinned by the GPU");
        Assert.Equal("Off", gpu.Get());
        gpu.Set("On");
        Assert.True(onGpu);
        Assert.Equal("On", gpu.Get());
        // The camera's clusters, the same.
        var cameraClusters = (DeveloperChoice)page.Rows.Single(r => r.Name == "Camera's Clusters");
        Assert.Equal("Off", cameraClusters.Get());
        cameraClusters.Set("On");
        Assert.True(clusters);
        Assert.Equal("On", cameraClusters.Get());
    }

    /// <summary>
    /// The frame's parts (Vitomir's own, a request of the levels'): the loop's ticks and picture and the drawing's parts, the game's own
    /// work for its picture being the picture less the drawing; the three costliest on the page, all of them in the log.
    /// </summary>
    [Fact]
    public void The_program_page_names_the_frames_costliest_parts_and_writes_them_all_to_the_log()
    {
        var drawing = new Modules.FrameParts("characters", "streaming", "level", "the rest", "waiting for the GPU");
        var line = new FramePartsLine(() => drawing);
        Assert.Equal("frame parts: not a whole second yet", line.Line());
        Assert.Equal("-", line.Costliest());
        long ms = System.Diagnostics.Stopwatch.Frequency / 1000;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (line.Loop.Frames == 0 && clock.Elapsed.TotalSeconds < 5)
        {
            // A frame: 2 ms of ticks; a picture of 50 ms, 46 of them the drawing's (14 characters, 1 streaming, 9 level, 2 the rest, 20 waiting).
            line.Loop.Add(Modules.ProgramLoop.TicksPart, 2 * ms);
            line.Loop.Add(Modules.ProgramLoop.PicturePart, 50 * ms);
            foreach (var (part, n) in new[] { (0, 14L), (1, 1L), (2, 9L), (3, 2L), (4, 20L) }) drawing.Add(part, n * ms);
            Thread.Sleep(20);
            drawing.Frame();
            line.Loop.Frame();
            line.Frame();
        }
        Assert.True(line.Loop.Frames > 0 && drawing.Frames > 0);
        Assert.Equal("waiting for the GPU 20.0, characters 14.0, level 9.0 ms", line.Costliest());
        var all = line.Line();
        Assert.StartsWith("frame parts, ms a frame over the last second: the game's ticks 2.0, the game's picture 4.0, characters 14.0, streaming 1.0, level 9.0, the rest 2.0, waiting for the GPU 20.0; ", all);
        Assert.Contains($"cores of {Environment.ProcessorCount}, collections ", all);

        var pages = new Pages();
        var logged = new List<string>();
        DeveloperProgramPages.Add(pages, "reimagined", new DeveloperProgramPages.FrameClock(), () => null, _ => { }, () => "vulkan", say: logged.Add, parts: line);
        var page = pages.Added.Single(p => p.Name == "Program");
        Assert.Equal("waiting for the GPU 20.0, characters 14.0, level 9.0 ms", ((DeveloperValue)page.Rows.Single(r => r.Name == "Costliest Parts")).Get());
        Assert.EndsWith("collections " + line.CollectionMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms a second",
                        ((DeveloperValue)page.Rows.Single(r => r.Name == "Processor")).Get());
        ((DeveloperButton)page.Rows.Single(r => r.Name == "Frame Parts")).Press();
        Assert.Single(logged);
        Assert.StartsWith("frame parts, ms a frame over the last second: ", logged[0]);
    }

    [Fact]
    public void Without_the_modern_look_the_rows_say_so()
    {
        var pages = new Pages();
        DeveloperProgramPages.Add(pages, "classic", new DeveloperProgramPages.FrameClock(), () => null, _ => { }, () => "?");
        var page = pages.Added.Single(p => p.Name == "Program");
        Assert.Equal("-", ((DeveloperValue)page.Rows.Single(r => r.Name == "Waiting for the GPU")).Get());
        Assert.Equal("-", ((DeveloperValue)page.Rows.Single(r => r.Name == "Probe Relights")).Get());
        ((DeveloperButton)page.Rows.Single(r => r.Name == "Frame Stages")).Press();
        Assert.Equal("no modern look to measure", ((DeveloperValue)page.Rows.Single(r => r.Name == "Costliest Stages")).Get());
    }
}
