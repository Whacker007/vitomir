// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render.Characters;
using Vitomir.Platform.Render.Level;
using Vitomir.Platform.Render.Modern;
using Vitomir.Platform.Render.Overlay;
using static SDL.SDL3;

namespace Vitomir.Platform.Render;

/// <summary>
/// How the renderer is made: the GPU driver (<c>vulkan</c>, <c>direct3d12</c>; empty for the platform's
/// default, as the old program's <c>--gpu</c>), the graphics quality preset (<c>low</c>, <c>medium</c>,
/// <c>high</c>, <c>ultra</c>, <c>auto</c>; empty for the GPU's), whether to wait for the screen, and the
/// picture's size: with <see cref="PictureWidth"/> and <see cref="PictureHeight"/> set the world is drawn at
/// that size and shown as large as fits the window, centered, black around it (a borderless window
/// over the whole desktop with the picture at a size he picks); 0 draws at the window's own size.
/// </summary>
/// <param name="Look">The modern path's look (<c>morning</c>, <c>dusk</c>, …; <c>dusk</c> for a night), or empty for the default.</param>
/// <param name="CharacterTextureLimit">an earlier build: the largest side a character's texture is uploaded at, 1024, 2048 or 4096
/// (<see cref="Characters.CharacterTextureSize"/>; the player's <c>characterTextureLimit</c>); 0 for the default, 2048.</param>
public sealed record RendererOptions(string Driver = "", string Quality = "", bool VSync = true, int PictureWidth = 0, int PictureHeight = 0, string Look = "",
                                     int CharacterTextureLimit = 0, Characters.PeopleSkinning? PeopleSkinning = null);

/// <summary>
/// The platform's renderer: the old program's modern renderer brought over
/// whole. The program makes the window and owns its events; this draws into it.
/// A level package is given once (<see cref="LoadLevel"/>) and streamed round the eye as the old program
/// streams it; each frame's <see cref="FrameView"/> gives the view, the characters posed, the reticle, the
/// time of day and two lines of text. It decides nothing about the world.
/// </summary>
public sealed unsafe class PlatformRenderer : IModernLook, IDisposable
{
    readonly Gpu gpu;
    readonly SDL_Window* window;
    readonly RendererOptions options;
    readonly Presenter presenter;
    readonly CharacterPass characters;
    readonly OverlayPass overlay;
    readonly ReachPass reach;
    readonly AwarenessPass awareness;   // the developer's awareness overlay
    readonly HitVolumePass hitVolumes;  // the developer's hit volumes overlay
    readonly DebugLinePass debugLines;  // the developer window's lines in the world (IDebugDraw)
    readonly CuePass cues;              // the flurry's cue
    readonly SwingTrailPass swingTrail; // the developer's swing trail
    readonly SwingArcPass swingArc;     // the swing's arc
    readonly CellLooks looks;
    readonly bool ownsSdl, ownsGpu;
    LevelPass? level;
    SDL_GPUTexture* headless;
    SDL_GPUFence* headlessFrame;   // the last headless picture's, waited for before the next (no window paces a headless run)
    readonly int headlessWidth, headlessHeight;
    bool drawn;

    PlatformRenderer(Gpu gpu, SDL_Window* window, RendererOptions options, int headlessWidth, int headlessHeight, bool ownsSdl,
                     bool ownsGpu = true)
    {
        this.gpu = gpu;
        this.ownsGpu = ownsGpu;
        this.window = window;
        this.options = options;
        this.ownsSdl = ownsSdl;
        (this.headlessWidth, this.headlessHeight) = (headlessWidth, headlessHeight);
        looks = new CellLooks { Quality = string.IsNullOrWhiteSpace(options.Quality) ? null : options.Quality, Look = string.IsNullOrWhiteSpace(options.Look) ? null : options.Look };
        if (!ModernQualities.Check(looks.Quality)) looks.Quality = null;
        presenter = new Presenter(gpu);
        characters = new CharacterPass(gpu)
        {
            TextureLimit = CharacterTextureSize.Limit(options.CharacterTextureLimit), Skinning = options.PeopleSkinning ?? PeopleSkinning.Default,
            TextureStore = PeopleTextureFolder,
        };
        overlay = new OverlayPass(gpu);
        reach = new ReachPass(gpu);
        awareness = new AwarenessPass(gpu);
        hitVolumes = new HitVolumePass(gpu);
        debugLines = new DebugLinePass(gpu);
        cues = new CuePass(gpu);
        swingTrail = new SwingTrailPass(gpu);
        swingArc = new SwingArcPass(gpu);
        if (window == null)
            headless = gpu.CreateTarget(headlessWidth, headlessHeight, gpu.ColorFormat,
                                        SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
        else if (!options.VSync) gpu.Unthrottle();
    }

    /// <summary>A renderer drawing into the program's window (an <c>SDL_Window*</c>; SDL's video already initialised by the program).</summary>
    public static PlatformRenderer Create(nint sdlWindow, RendererOptions options)
    {
        if (sdlWindow == 0) throw new ArgumentException("no window", nameof(sdlWindow));
        long begun = System.Diagnostics.Stopwatch.GetTimestamp();
        var gpu = GpuDrivers.Open((SDL_Window*)sdlWindow, Asked(options.Driver), debug: false, Console.WriteLine);
        double deviceMs = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
        try
        {
            var made = new PlatformRenderer(gpu, (SDL_Window*)sdlWindow, options, 0, 0, ownsSdl: false);
            made.Opening = new(deviceMs, System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds - deviceMs);
            return made;
        }
        catch { gpu.Dispose(); throw; }
    }

    /// <summary>
    /// A renderer with no window, drawing into a <paramref name="width"/> × <paramref name="height"/> target
    /// (tests, stills). Initializes SDL's video when nothing has (set <c>SDL_VIDEO_DRIVER=offscreen</c> on a
    /// machine with no screen). Throws when no GPU device can be made.
    /// </summary>
    public static PlatformRenderer CreateHeadless(int width, int height, RendererOptions options)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "a headless picture needs a size");
        bool init = (SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO) & SDL_InitFlags.SDL_INIT_VIDEO) == 0;
        if (init && !SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO)) throw new SdlException("SDL_Init");
        Gpu? gpu = null;
        try
        {
            gpu = GpuDrivers.Open(null, Asked(options.Driver), debug: false, Console.WriteLine);
            return new PlatformRenderer(gpu, null, options, width, height, ownsSdl: init);
        }
        catch
        {
            gpu?.Dispose();
            if (init) SDL_Quit();
            throw;
        }
    }

    /// <summary>
    /// A renderer with no window on <paramref name="device"/>, a headless device its caller made and keeps: a test run's one
    /// device, made once for all its pictures, as a driver can race inside itself when one process makes and lets go of many.
    /// Disposing it lets go of what it made on the device, not of the device or of SDL.
    /// </summary>
    public static PlatformRenderer CreateHeadless(int width, int height, RendererOptions options, Gpu device)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "a headless picture needs a size");
        ArgumentNullException.ThrowIfNull(device);
        if (device.Window != null) throw new ArgumentException("a window's device, not a headless one", nameof(device));
        return new PlatformRenderer(device, null, options, width, height, ownsSdl: false, ownsGpu: false);
    }

    static string? Asked(string driver) => string.IsNullOrWhiteSpace(driver) ? null : driver.Trim();

    /// <summary>
    /// Starts, on a worker, what every modern look needs and can be made before one (Vitomir's own): the clouds' noise, a second or so of
    /// the processor's time. The program calls it as a game that will draw in a window starts loading, so the first picture finds it made;
    /// made when a level loaded, the first frame waited for most of it. Calling it again does nothing.
    /// </summary>
    public static void PrepareEarly() => ModernCloudNoise.Prepare();

    /// <summary>The renderer's options for a game's ask at the services door (<see cref="Hosting.IModernLooks"/>).</summary>
    public static RendererOptions OptionsFor(Hosting.ModernLookAsk ask) => new(
        ask.Driver ?? "", ask.Quality ?? "", ask.VSync, ask.PictureWidth, ask.PictureHeight, ask.Look ?? "", ask.CharacterTextureLimit,
        ask.Skinning switch
        {
            null => null,
            { EveryFrame: true } => PeopleSkinning.EveryFrame,
            var s => new PeopleSkinning { Cull = s.Cull, NearMetres = s.NearMetres, FarMetres = s.FarMetres, MidEvery = s.MidEvery, FarEvery = s.FarEvery },
        });

    /// <summary>A character part's texture by name (the program's assets); a part whose texture is not there yet is drawn white and asked for again next frame.</summary>
    public Func<string, TextureImage?>? CharacterTextures
    {
        get => characters.Textures;
        set => characters.Textures = value;
    }

    /// <summary>
    /// The GPU memory the characters' textures take so far, bytes (RGBA8 with their mips, each no larger than
    /// <see cref="RendererOptions.CharacterTextureLimit"/>), and that limit.
    /// </summary>
    public long CharacterTextureBytes => characters.TextureBytes;

    /// <summary>
    /// Where a renderer made from now on keeps the models repository's people's textures block-compressed between runs (Vitomir's own: a
    /// quarter of RGBA8's memory on the GPU, and the processor's copy of the pixels let go of once drawn), or null for RGBA8 (the default: a
    /// still or a test is drawn the same every run). The program sets it under the user folder; <c>VITOMIR_PEOPLE_TEXTURES=rgba</c> keeps
    /// RGBA8 all the same.
    /// </summary>
    public static string? PeopleTextureFolder { get; set; }

    /// <summary>The characters' textures in a line: their GPU memory, and how many of the people's came from the store or were compressed.</summary>
    public string CharacterTexturesLine => characters.TexturesLine();

    /// <summary>This renderer's store for the people's textures (<see cref="PeopleTextureFolder"/> as it was made; a test sets its own).</summary>
    internal string? CharacterTextureStore { get => characters.TextureStore; set => characters.TextureStore = value; }

    /// <summary>The people's textures so far (<see cref="CharacterPass.TextureCounts"/>).</summary>
    internal (int FromStore, int Compressed, int Pending, string? LastFailure) CharacterTextureCounts => characters.TextureCounts;
    /// <inheritdoc cref="CharacterTextureBytes"/>
    public int CharacterTextureLimit => characters.TextureLimit;

    /// <summary>The last frame's characters' cost on the CPU (the skinning, the upload; the people skinned, reused, out of view).</summary>
    public CharacterCost CharacterCost => characters.LastCost;

    /// <summary>How the people are skinned when there are several (<see cref="RendererOptions.PeopleSkinning"/>; can change between frames).</summary>
    public PeopleSkinning PeopleSkinning { get => characters.Skinning; set => characters.Skinning = value; }

    /// <summary>
    /// Whether the people are skinned by the GPU (<see cref="CharacterPass.GpuSkinning"/>; <c>VITOMIR_GPU_SKINNING</c>; the developer window's
    /// Program page), can change between frames.
    /// </summary>
    public bool GpuSkinning { get => characters.GpuSkinning; set => characters.GpuSkinning = value; }

    RenderSwitches? levelSwitches;   // the switches set, for a level loaded after (null: each level's own, from the environment)

    /// <summary>
    /// The modern look's switches a developer measures (Vitomir's own; the program's switch test): the people's skinning and indices, the
    /// camera's clusters and the far sun cascades. Set, they are drawn from the next frame, and kept for a level loaded after.
    /// </summary>
    public RenderSwitches Switches
    {
        get
        {
            var start = levelSwitches ?? RenderSwitches.FromEnvironment();
            return new(characters.GpuSkinning, level?.CameraClusters ?? start.CameraClusters, level?.Settings.FarCascadeEvery ?? start.FarCascadeEvery,
                       characters.OwnIndices);
        }
        set
        {
            characters.GpuSkinning = value.GpuSkinning;
            characters.OwnIndices = value.PeopleOwnIndices;
            levelSwitches = value;
            Switch(level, value);
        }
    }

    static void Switch(LevelPass? level, RenderSwitches s)
    {
        if (level is null) return;
        level.CameraClusters = s.CameraClusters;
        level.Settings.FarCascadeEvery = Math.Clamp(s.FarCascadeEvery, 1, 8);
    }

    /// <summary>First person's cut (<see cref="CharacterBatch.FirstPersonCut"/>), a tuning aid for the stills.</summary>
    internal float FirstPersonCut { get => characters.FirstPersonCut; set => characters.FirstPersonCut = value; }

    /// <summary>Coverage-keeping mips for people's cut-outs (on), a comparison aid for the stills.</summary>
    internal bool KeepCoverage { get => characters.KeepCoverage; set => characters.KeepCoverage = value; }

    /// <summary>1.1's art for a cursor (the program's, read from the install), or null: the freed pointer is then a plain arrow.</summary>
    public Func<CursorId, TextureImage?>? CursorArt
    {
        get => overlay.CursorArt;
        set => overlay.CursorArt = value;
    }

    /// <summary>The GPU driver in use (<c>vulkan</c>, <c>direct3d12</c>, …).</summary>
    public string Driver => gpu.Driver;

    /// <summary>Returns the device as SDL names it: the driver, the adapter, and the graphics driver's name and version (<see cref="Gpu.Describe"/>).</summary>
    public string Device => gpu.Describe();

    /// <summary>
    /// Opens a cooked level package for drawing, in place of any before: a streamed
    /// package's cells and far versions are read round the eye from the first <see cref="Draw"/> on, as the
    /// old program reads them; a version-1 package's glTF is read whole. A ground built in code (<see cref="Space.BuiltInGround"/>)
    /// has no package: nothing of the level is drawn.
    /// </summary>
    public void LoadLevel(string packageFolder)
    {
        SDL_WaitForGPUIdle(gpu.Device);
        level?.Dispose();
        level = null;
        LevelFolder = null;
        if (Space.BuiltInGround.Is(packageFolder)) { LevelFolder = packageFolder; return; }
        long begun = System.Diagnostics.Stopwatch.GetTimestamp();
        string folder = Path.GetFullPath(packageFolder.TrimEnd('/', '\\'));
        var read = RenderLevel.Load(folder);
        double readMs = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
        level = new LevelPass(gpu, read, looks);
        if (levelSwitches is { } s) Switch(level, s);
        LevelOpening = new(readMs, level.SceneMilliseconds, level.PassesMilliseconds);
        LevelFolder = folder;
    }

    /// <summary>The level package last loaded to draw (its full path; a ground built in code by its name), or null before one (<see cref="LoadLevel"/>).</summary>
    public string? LevelFolder { get; private set; }

    /// <summary>
    /// Returns whether <paramref name="packageFolder"/> names the level loaded to draw now (<see cref="LevelFolder"/>), the same folder
    /// however it is written (Vitomir's own): what a game opening a level its loading screen made ready asks first.
    /// </summary>
    public static bool SameLevel(string? loaded, string packageFolder)
    {
        if (loaded is null) return false;
        if (Space.BuiltInGround.Is(packageFolder) || Space.BuiltInGround.Is(loaded)) return string.Equals(loaded, packageFolder, StringComparison.Ordinal);
        return string.Equals(Path.GetFullPath(loaded.TrimEnd('/', '\\')), Path.GetFullPath(packageFolder.TrimEnd('/', '\\')),
                             OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>How long the look took to open (Vitomir's own, for the start's line): its GPU device, then the rest of it (its passes); null for a headless one.</summary>
    public readonly record struct OpenTimes(double DeviceMs, double PassesMs);

    /// <summary>How long the last level took to be made ready to draw: its package read, its scene (the cells' buffers, materials, textures' streaming and probes), the renderer's passes.</summary>
    public readonly record struct LevelTimes(double ReadMs, double SceneMs, double PassesMs)
    {
        public double TotalMs => ReadMs + SceneMs + PassesMs;
    }

    /// <summary>How long this look took to open, when it opened into a window (<see cref="Create"/>).</summary>
    public OpenTimes? Opening { get; private set; }

    /// <summary>How long the level last loaded took to be made ready to draw (<see cref="LoadLevel"/>); null before one.</summary>
    public LevelTimes? LevelOpening { get; private set; }

    /// <summary>
    /// The look's opening and its level's, in words for the start's line: <c>the look opened in 410 ms (its GPU device 280), the level
    /// made ready to draw in 900 ms (its package read 20, its scene 400, the renderer's passes 480)</c>; empty when neither is known.
    /// </summary>
    public string OpeningWords()
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var parts = new List<string>();
        if (Opening is { } o) parts.Add(string.Create(ci, $"the look opened in {o.DeviceMs + o.PassesMs:N0} ms (its GPU device {o.DeviceMs:N0})"));
        if (LevelOpening is { } l)
            parts.Add(string.Create(ci, $"the level made ready to draw in {l.TotalMs:N0} ms (its package read {l.ReadMs:N0}, its scene {l.SceneMs:N0}, the renderer's passes {l.PassesMs:N0})"));
        return string.Join(", ", parts);
    }

    /// <summary>
    /// The program's graphics choices over the quality preset (the advanced graphics page's rows; null: the preset's own), drawn from
    /// the next picture, and kept for a level loaded after.
    /// </summary>
    /// <summary>
    /// The look's own rows, each as a value (what a null row draws here): its quality preset's anisotropic filtering, ambient occlusion and
    /// anti-aliasing (medium's until the preset is worked out), its own bloom, no sharpening, the world at the picture's size; the 1.1
    /// look's rows it has none of (multisampling, the draw distance) as the 1.1 look has them.
    /// </summary>
    public GraphicsChoice LookDefaults
    {
        get
        {
            var p = looks.Preset ?? ModernQualityPreset.For(ModernQuality.Medium);
            bool taa = looks.Taa ?? p.Taa;
            return GraphicsChoice.OneOneLook with
            {
                Anisotropy = (int)MathF.Round(p.Anisotropy),
                AmbientOcclusion = p.AmbientOcclusion switch { ModernAoQuality.Full => "full", ModernAoQuality.Half => "half", _ => "off" },
                AntiAliasing = taa ? "temporal" : p.Fxaa ? "fxaa" : "off",
                BloomPercent = GraphicsChoice.ModernBloom,
                RenderScalePercent = OwnRenderScale(p),
            };
        }
    }

    public GraphicsChoice? Graphics
    {
        get => looks.Graphics;
        set
        {
            looks.Graphics = value;
            level?.Graphics(value);
            presenter.Sharpen = (value?.SharpenPercent ?? 0) / 100f;   // the sharpening: the presenter's, as the 1.1 look's
        }
    }

    /// <summary>
    /// How many <see cref="Draw"/>s of one unchanged view a still needs before <see cref="SaveScreenshot"/>: two
    /// when the screen's reflections are on (they read the frame before), else one, as the old program's stills.
    /// </summary>
    public int StillFrames => level?.StillFrames ?? 1;

    /// <summary>
    /// Whether the level's streaming has everything in that the view wants, its textures' mips included (true with no level or no
    /// streaming). Its cells come in before the first picture; its textures go on arriving after, on their own thread, so a still
    /// that must not change waits for this first. A person's texture being read (its pixels not held, drawn with a stand-in until it is up)
    /// is waited for too.
    /// </summary>
    public bool Settled => (level?.Stream is not { } stream || stream.Settled) && characters.TexturesUp;

    /// <summary>The picture's size in pixels: <see cref="RendererOptions.PictureWidth"/> × <see cref="RendererOptions.PictureHeight"/>, else the window's (or the headless target's).</summary>
    public (int Width, int Height) PixelSize => Picture(WindowPixels());

    /// <summary>Where the picture lands in the window's pixels (all of it, unless the picture's size was given and differs from the window's shape).</summary>
    public (int X, int Y, int Width, int Height) PictureRect
    {
        get
        {
            var (ww, wh) = WindowPixels();
            var (pw, ph) = Picture((ww, wh));
            return Presenter.Fit(pw, ph, ww, wh);
        }
    }

    (int Width, int Height) WindowPixels()
    {
        if (window == null) return (headlessWidth, headlessHeight);
        int w, h;
        return SDL_GetWindowSizeInPixels(window, &w, &h) ? (w, h) : (0, 0);
    }

    (int Width, int Height) Picture((int Width, int Height) target) =>
        options.PictureWidth > 0 && options.PictureHeight > 0 ? (options.PictureWidth, options.PictureHeight) : target;

    /// <summary>
    /// Draws a frame: the level from <see cref="FrameView.View"/> with <see cref="FrameView.Characters"/> skinned
    /// and lit in it, the sun at <see cref="FrameView.TimeOfDay"/> (else the level's own), the reticle, the
    /// status line and the banner; then <paramref name="screen"/> over it all when one is open (an interface screen's
    /// draw list, laid out for <see cref="PixelSize"/>); then shows it. Nothing is drawn but black (and the screen)
    /// before a level is loaded.
    /// </summary>
    public void Draw(FrameView frame, Interface.DrawList? screen = null)
    {
        long begun = System.Diagnostics.Stopwatch.GetTimestamp();
        long charactersTicks = 0, skinTicks = 0, streamTicks = 0, levelTicks = 0;
        var cmd = SDL_AcquireGPUCommandBuffer(gpu.Device);
        if (cmd == null) throw new SdlException("SDL_AcquireGPUCommandBuffer");
        SDL_GPUTexture* target;
        int tw, th;
        long waited = 0;
        if (window != null)
        {
            SDL_GPUTexture* swap;
            uint sw, sh;
            long asked = System.Diagnostics.Stopwatch.GetTimestamp();
            bool got = SDL_WaitAndAcquireGPUSwapchainTexture(cmd, window, &swap, &sw, &sh);
            waited = System.Diagnostics.Stopwatch.GetTimestamp() - asked;
            if (!got || swap == null || sw == 0 || sh == 0)
            {
                SDL_SubmitGPUCommandBuffer(cmd);   // minimised, or the swapchain is being made again
                return;
            }
            target = swap;
            (tw, th) = ((int)sw, (int)sh);
        }
        else
        {
            // With no window there is no swapchain to hold the frames back: a run of headless pictures as fast as the machine goes
            // would queue the GPU's work without end (descriptor pools and all; the software Vulkan gave way after a few hundred).
            // One picture in flight: the last one's done before the next is begun.
            WaitHeadlessFrame();
            target = headless;
            (tw, th) = (headlessWidth, headlessHeight);
        }

        var (pw, ph) = Picture((tw, th));
        var picture = presenter.SceneTarget(pw, ph);
        if (level is not null)
        {
            // The advanced graphics page's render scale (Vitomir's own; none: the picture's own size, as before): the world drawn at that share
            // of the picture's size and filtered up or down into it; the overlay after it at the picture's own size.
            var (ww, wh) = Scaled(pw, ph);
            var world = (ww, wh) == (pw, ph) ? picture : WorldTarget(ww, wh);
            long c0 = System.Diagnostics.Stopwatch.GetTimestamp();
            characters.Prepare(cmd, frame.Characters, new SkinView(frame.View, ph > 0 ? pw / (float)ph : 16f / 9f));   // the people in view
            long c1 = System.Diagnostics.Stopwatch.GetTimestamp();
            level.TimeOfDay(frame.TimeOfDay);
            level.Fixtures(frame.FixtureStates, frame.Seconds);   // the lights a player can put out and light, in the world's states
            level.Movers(frame.MoverPoses);                       // the level's moving parts where the world has them
            level.Draw(cmd, world, ww, wh, FreeCamera.From(frame.View), frame.Seconds, characters.Extra);
            long c2 = System.Diagnostics.Stopwatch.GetTimestamp();
            (charactersTicks, streamTicks, levelTicks) = (c1 - c0, level.LastStreamTicks, c2 - c1 - level.LastStreamTicks);
            skinTicks = Math.Min(charactersTicks, (long)(characters.LastCost.SkinMilliseconds * System.Diagnostics.Stopwatch.Frequency / 1000.0));
            // The reach highlight: in the world, against the scene's depth, under the overlay.
            reach.Draw(cmd, world, level.Depth, ww, wh, frame);
            awareness.Draw(cmd, world, level.Depth, ww, wh, frame);
            hitVolumes.Draw(cmd, world, level.Depth, ww, wh, frame);
            cues.Draw(cmd, world, level.Depth, ww, wh, frame);
            swingArc.Draw(cmd, world, level.Depth, ww, wh, frame);   // under the developer's trail
            swingTrail.Draw(cmd, world, level.Depth, ww, wh, frame);
            debugLines.Draw(cmd, world, level.Depth, ww, wh, frame);   // the developer window's lines, against the scene's depth
            if (world != picture)
            {
                var blit = new SDL_GPUBlitInfo
                {
                    source = new SDL_GPUBlitRegion { texture = world, w = (uint)ww, h = (uint)wh },
                    destination = new SDL_GPUBlitRegion { texture = picture, w = (uint)pw, h = (uint)ph },
                    load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR,
                };
                SDL_BlitGPUTexture(cmd, &blit);
            }
        }
        else Clear(cmd, picture);
        overlay.Lay(frame, pw, ph);
        if (screen is not null) overlay.LayScreen(screen);
        overlay.Draw(cmd, picture, pw, ph);
        presenter.Present(cmd, target, tw, th);
        if (window == null) headlessFrame = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
        else SDL_SubmitGPUCommandBuffer(cmd);
        drawn = true;
        long ended = System.Diagnostics.Stopwatch.GetTimestamp();
        split.Add(waited, ended - begun - waited);
        if (window != null) FollowAutoScale(begun, waited);   // the render scale's Auto, when it is in effect (ours)
        parts.Add(SkinningPart, skinTicks);
        parts.Add(UploadPart, charactersTicks - skinTicks);
        parts.Add(StreamingPart, streamTicks);
        parts.Add(LevelPart, levelTicks);
        parts.Add(RestPart, ended - begun - waited - charactersTicks - streamTicks - levelTicks);
        parts.Add(WaitPart, waited);
        parts.Frame();
    }

    /// <summary>
    /// Draws a loading picture (Vitomir's own; the program's loading screen, <see cref="Hosting.GameLoading"/>): black, with
    /// <paramref name="screen"/> over it, laid out for <see cref="PixelSize"/>, and shows it. Nothing of the level is drawn, loaded or not,
    /// and the frame's measures (<see cref="DrawParts"/>, the render scale's Auto) don't count it. A minimised window shows nothing.
    /// </summary>
    public void DrawLoading(Interface.DrawList? screen)
    {
        var cmd = SDL_AcquireGPUCommandBuffer(gpu.Device);
        if (cmd == null) throw new SdlException("SDL_AcquireGPUCommandBuffer");
        SDL_GPUTexture* target;
        int tw, th;
        if (window != null)
        {
            SDL_GPUTexture* swap;
            uint sw, sh;
            if (!SDL_WaitAndAcquireGPUSwapchainTexture(cmd, window, &swap, &sw, &sh) || swap == null || sw == 0 || sh == 0)
            {
                SDL_SubmitGPUCommandBuffer(cmd);
                return;
            }
            target = swap;
            (tw, th) = ((int)sw, (int)sh);
        }
        else
        {
            WaitHeadlessFrame();
            target = headless;
            (tw, th) = (headlessWidth, headlessHeight);
        }
        var (pw, ph) = Picture((tw, th));
        var picture = presenter.SceneTarget(pw, ph);
        Clear(cmd, picture);
        overlay.Begin();
        if (screen is not null) overlay.LayScreen(screen);
        overlay.Draw(cmd, picture, pw, ph);
        presenter.Present(cmd, target, tw, th);
        if (window == null) headlessFrame = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
        else SDL_SubmitGPUCommandBuffer(cmd);
    }

    /// <summary>
    /// Vitomir's own (a request of the levels'): each frame's drawing in parts, the last second's means (ms a frame): the characters
    /// skinned, and their vertices uploaded (each its own part), the streaming of the level's cells and maps, the level's own drawing (the renderer's recording of its
    /// stages), the rest (the highlights, the overlay and the interface, the picture shown), and the wait for the GPU to give back a picture.
    /// </summary>
    public Modules.FrameParts DrawParts => parts;

    /// <summary>The parts of <see cref="DrawParts"/>, in order.</summary>
    public const int SkinningPart = 0, UploadPart = 1, StreamingPart = 2, LevelPart = 3, RestPart = 4, WaitPart = 5;

    readonly Modules.FrameParts parts = new("characters skinned", "characters uploaded", "streaming", "level", "the rest", "waiting for the GPU");

    /// <summary>
    /// Vitomir's own (a request of the levels'): how each frame's drawing splits, over the last whole second: the milliseconds a frame
    /// waited for the GPU to give back a picture to draw into (the GPU still busy with the frames before: a frame the GPU holds back),
    /// and those it spent drawing (the processor's own work for the picture). Both 0 before a second has passed.
    /// </summary>
    public (double WaitMs, double WorkMs) FrameSplit => split.LastSecond;

    readonly FrameSplitClock split = new();

    sealed class FrameSplitClock
    {
        long ticks, waited, worked;
        int frames;
        public (double WaitMs, double WorkMs) LastSecond { get; private set; }

        public void Add(long wait, long work)
        {
            waited += wait; worked += work; ticks += wait + work; frames++;
            if (ticks < System.Diagnostics.Stopwatch.Frequency) return;
            double ms = 1000.0 / System.Diagnostics.Stopwatch.Frequency / frames;
            LastSecond = (waited * ms, worked * ms);
            (ticks, waited, worked, frames) = (0, 0, 0, 0);
        }
    }

    /// <summary>
    /// Why the world cannot be drawn on this device, said once, or null (Vitomir's own): a level that needs more sampler descriptors in a
    /// frame than SDL's Direct3D 12 driver has (<c>D3D12SamplerBudget</c>). The program's loop ends the run with it.
    /// </summary>
    public static string? CannotDraw => Modern.D3D12SamplerBudget.Stopped;

    /// <summary>The exit code of a run ended by <see cref="CannotDraw"/>.</summary>
    public const int CannotDrawExitCode = Modern.D3D12SamplerBudget.ExitCode;

    /// <summary>The GPU the look draws with, as SDL names it: the driver, the adapter, and the graphics driver's name and version (<see cref="Gpu.Describe"/>).</summary>
    public string GpuDescription => gpuDescription ??= gpu.Describe();
    string? gpuDescription;

    /// <summary>The level's last frame: its draws in view, the scene's draws, its lights; none before a level is drawn.</summary>
    public (int Drawn, int Draws, int Lights)? LastCounts => level?.LastCounts;

    /// <summary>The level's light probes: how often they were lit again and the last one's milliseconds, or null without a level or probes.</summary>
    public (int Count, double LastMs)? ProbeRelights => level?.ProbeRelights;

    /// <summary>
    /// The next frame of the level measured stage by stage, the GPU's and the processor's milliseconds for each, said in one line to
    /// <paramref name="report"/> (Vitomir's own; <see cref="ModernRenderer.MeasureNext"/>: a developer's measure, the frame drawn once more
    /// for it).
    /// </summary>
    public void MeasureFrame(Action<string> report)
    {
        if (level is null) { report("frame stages: no level drawn, nothing to measure"); return; }
        report(characters.Line());   // the last frame's people: what the processor spent on them, and on how many threads
        report(characters.TexturesLine());   // their textures' memory on the GPU, and the people's compressed ones
        report(characters.MeshesLine());     // their prepared meshes' memory on the processor
        level.MeasureNext(report);
    }

    void WaitHeadlessFrame()
    {
        if (headlessFrame == null) return;
        var fence = headlessFrame;
        headlessFrame = null;
        SDL_WaitForGPUFences(gpu.Device, true, &fence, 1);
        SDL_ReleaseGPUFence(gpu.Device, fence);
    }

    SDL_GPUTexture* worldTarget;
    int worldWidth, worldHeight;

    /// <summary>A preset's own render scale: Auto with the Low preset (an integrated GPU's), else the picture's own size.</summary>
    static int OwnRenderScale(ModernQualityPreset p) => p.Quality == ModernQuality.Low ? GraphicsChoice.AutoRenderScale : 100;

    /// <summary>The frame's budget the render scale's Auto aims at: 30 frames a second with the Low preset, 60 with the others, ms.</summary>
    static double AutoBudgetMs(ModernQualityPreset p) => 1000.0 / (p.Quality == ModernQuality.Low ? 30 : 60);

    AutoRenderScale? autoScale;
    long lastDrawn;

    /// <summary>The render scale in effect: the program's row, else the preset's own; Auto's share now when it is Auto (100 % with no window).</summary>
    int RenderScaleNow()
    {
        var p = looks.Preset ?? ModernQualityPreset.For(ModernQuality.Medium);
        int asked = looks.Graphics?.RenderScalePercent ?? OwnRenderScale(p);
        if (asked != GraphicsChoice.AutoRenderScale) { autoScale = null; return asked; }
        if (window == null) return 100;
        autoScale ??= new AutoRenderScale(AutoBudgetMs(p));
        autoScale.BudgetMs = AutoBudgetMs(p);
        return autoScale.Percent;
    }

    /// <summary>The render scale's Auto told of a frame drawn (its time since the last, and its wait for the GPU), when it is in effect.</summary>
    void FollowAutoScale(long begun, long waited)
    {
        long last = lastDrawn;
        lastDrawn = begun;
        if (autoScale is not { } auto || last == 0) return;
        double frameMs = System.Diagnostics.Stopwatch.GetElapsedTime(last, begun).TotalMilliseconds;
        if (auto.Frame(frameMs, waited * 1000.0 / System.Diagnostics.Stopwatch.Frequency))
            Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"picture: the world drawn at {auto.Percent} % of the picture from the next frame (the render scale's Auto, aiming at {auto.BudgetMs:0.0} ms a frame)"));
    }

    /// <summary>The render scale's Auto's share now, in per cent; null when the render scale is not Auto.</summary>
    public int? AutoRenderScalePercent => autoScale?.Percent;

    /// <summary>The size the world is drawn at for a picture of <paramref name="width"/> × <paramref name="height"/>: the render scale's share of it (none: the same).</summary>
    (int Width, int Height) Scaled(int width, int height)
    {
        int percent = RenderScaleNow();
        if (percent == 100) return (width, height);
        float s = percent / 100f;
        return (Math.Max(1, (int)MathF.Round(width * s)), Math.Max(1, (int)MathF.Round(height * s)));
    }

    /// <summary>The world's own picture at the render scale, made or remade as needed.</summary>
    SDL_GPUTexture* WorldTarget(int width, int height)
    {
        if (worldTarget != null && worldWidth == width && worldHeight == height) return worldTarget;
        if (worldTarget != null) SDL_ReleaseGPUTexture(gpu.Device, worldTarget);
        worldTarget = gpu.CreateTarget(width, height, gpu.ColorFormat,
            SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
        (worldWidth, worldHeight) = (width, height);
        return worldTarget;
    }

    /// <summary>The size the last picture's world was drawn at (the render scale's share of the picture's; tests).</summary>
    internal (int Width, int Height) WorldSize => worldTarget != null && RenderScaleNow() != 100 ? (worldWidth, worldHeight) : presenter.SceneSize;

    static void Clear(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target)
    {
        var colour = new SDL_GPUColorTargetInfo
        {
            texture = target, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 1 },
        };
        SDL_EndGPURenderPass(SDL_BeginGPURenderPass(cmd, &colour, 1, null));
    }

    /// <summary>The last frame's picture (without the bars), as a PNG. Waits for the GPU.</summary>
    public void SaveScreenshot(string pngPath)
    {
        if (!drawn) throw new InvalidOperationException("nothing drawn yet");
        var rgba = Pixels(out int w, out int h);
        for (int i = 3; i < rgba.Length; i += 4) rgba[i] = 255;
        var folder = Path.GetDirectoryName(Path.GetFullPath(pngPath));
        if (folder is not null) Directory.CreateDirectory(folder);
        Png.Write(pngPath, w, h, rgba);
    }

    /// <summary>The last frame's picture as RGBA bytes, top row first (tests).</summary>
    internal byte[] Pixels(out int width, out int height)
    {
        (width, height) = presenter.SceneSize;
        var rgba = gpu.Download(presenter.SceneTarget(width, height), width, height);
        if (gpu.ColorFormat is SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_B8G8R8A8_UNORM or SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_B8G8R8A8_UNORM_SRGB)
            for (int i = 0; i < rgba.Length; i += 4) (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
        return rgba;
    }

    public void Dispose()
    {
        WaitHeadlessFrame();
        SDL_WaitForGPUIdle(gpu.Device);
        level?.Dispose();
        level = null;
        overlay.Dispose();
        reach.Dispose();
        awareness.Dispose();
        hitVolumes.Dispose();
        debugLines.Dispose();
        cues.Dispose();
        swingTrail.Dispose();
        swingArc.Dispose();
        characters.Dispose();
        presenter.Dispose();
        if (worldTarget != null) SDL_ReleaseGPUTexture(gpu.Device, worldTarget);
        worldTarget = null;
        if (headless != null) SDL_ReleaseGPUTexture(gpu.Device, headless);
        headless = null;
        if (ownsGpu) gpu.Dispose();
        if (ownsSdl) SDL_Quit();
    }
}
