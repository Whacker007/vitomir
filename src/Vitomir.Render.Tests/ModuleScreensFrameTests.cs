// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Classic;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using static SDL.SDL3;

namespace Vitomir.Render.Tests;

/// <summary>
/// The modules' screens in the Classic game, actually drawn: 1.1's interface the bottom screen, a screen open over it and under
/// 1.1's cursor; none open, the one list it always was.
/// </summary>
[Collection("headless")]
public unsafe class ModuleScreensFrameTests(Headless gpu)
{
    const int W = 640, H = 480;
    static readonly SDL_FColor Backdrop = new() { r = 0.35f, g = 0.33f, b = 0.30f, a = 1f };

    /// <summary>A pass that starts the sheet and draws nothing (1.1's interface with nothing up).</summary>
    sealed class Bare(UiCanvas ui) : IUiPass
    {
        public UiCanvas Ui => ui;
        public void Emit(int width, int height, FreeCamera camera, Simulation sim) => ui.Begin(width, height);
    }

    (byte[] Pixels, int Items) Draw(IFrameLayer layer)
    {
        var target = gpu.Gpu!.CreateTarget(W, H, gpu.Gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET);
        var cmd = SDL_AcquireGPUCommandBuffer(gpu.Gpu.Device);
        var clear = new SDL_GPUColorTargetInfo
        {
            texture = target, clear_color = Backdrop,
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        SDL_EndGPURenderPass(SDL_BeginGPURenderPass(cmd, &clear, 1, null));
        var over = new ClassicOver();
        layer.Emit(over, W, H, null, new FreeCamera(), null!);
        Drawers.Draw(over, cmd, target, W, H, null);
        SDL_SubmitGPUCommandBuffer(cmd);
        var pixels = gpu.Gpu.Download(target, W, H);
        SDL_ReleaseGPUTexture(gpu.Gpu.Device, target);
        if (Environment.GetEnvironmentVariable("VTMR_SHOTS") is { Length: > 0 } dir)
            Png.Write(Path.Combine(dir, $"module-screens-{over.Count}.png"), W, H, pixels);
        return (pixels, over.Count);
    }

    static int At(int x, int y) => ((H - 1 - y) * W + x) * 4;

    static bool Same(byte[] a, byte[] b, int i) => a[i] == b[i] && a[i + 1] == b[i + 1] && a[i + 2] == b[i + 2];

    [Fact]
    public void A_screen_open_goes_over_1_1_s_interface_and_under_its_cursor_and_none_open_draws_as_before()
    {
        Assert.SkipWhen(gpu.Skip is not null, gpu.Skip ?? "");
        var renderer = new ClassicRenderer(gpu.Gpu!);
        using var drawers = Drawers = renderer.Drawers;                 // the 1.1 look's drawers of what goes over a frame
        var ui = new UiCanvas(new UiAssets(gpu.Files!));
        var under = new UiPasses(new Bare(ui));
        var cursor = new CursorPass(ui, new CursorState()) { X = 100f, Y = 120f };
        // A game of no modules: the program's own screens only.
        var none = Directory.CreateTempSubdirectory("vitomir-screens-").FullName;
        var game = ModuleLoader.Load(new ModuleLoadOptions
        {
            ModuleFolders = [none], Game = new GameList("test", "the test game", []), MoreServices = ScreenService.Offer(),
        });
        var service = Assert.IsType<ScreenService>(game.Services.Get<IScreens>());
        Directory.Delete(none);
        var screens = new ModuleScreens(service);
        var layer = ModuleScreens.Layer(under, cursor, screens);

        // None open: one list, drawn as 1.1's order always drew it (the cursor last in it).
        var (plain, plainItems) = Draw(layer);
        var (before, _) = Draw(new ListLayer(new UiPasses(new Bare(ui), cursor)));
        Assert.Equal(1, plainItems);
        Assert.Equal(before, plain);
        Assert.Equal(plain, Draw(ModuleScreens.Layer(under, cursor, null)).Pixels);   // no screens offered: the same

        // The program's pause screen open (its veil over the whole picture, its plate in the middle): the interface cut under the
        // cursor, the screen between.
        service.Open(ScreenService.Platform("pause"));
        var (shown, shownItems) = Draw(layer);
        Assert.Equal(3, shownItems);
        var corner = At(600, 20);
        Assert.False(Same(plain, shown, corner));        // the veil darkens what is under it
        Assert.True(shown[corner] < plain[corner]);
        // The cursor is drawn over the veil: where its art is solid, its pixels are its own whatever is under it.
        int kept = 0, painted = 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = At(x, y);
                if (Same(plain, BackdropPixels, i)) continue;    // not the cursor's
                painted++;
                if (Same(plain, shown, i)) kept++;
            }
        Assert.True(painted > 20, $"the cursor drew {painted} pixels");
        Assert.True(kept > painted / 3, $"{kept} of the cursor's {painted} pixels kept over the screen");

        // Closed again: as before.
        foreach (var open in service.Opened.ToList()) open.Close();
        Assert.Equal(plain, Draw(layer).Pixels);
    }

    /// <summary>The backdrop alone, for telling the cursor's pixels.</summary>
    byte[] BackdropPixels => backdrop ??= Draw(new FrameLayers()).Pixels;
    byte[]? backdrop;

    /// <summary>What draws what goes over the frame (the look's, made in the test).</summary>
    OverDrawers Drawers { get; set; } = null!;
}
