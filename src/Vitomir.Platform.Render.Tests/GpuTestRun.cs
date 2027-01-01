// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using SDL;
using Vitomir.Platform.Render;
using static SDL.SDL3;

[assembly: AssemblyFixture(typeof(Vitomir.Platform.Render.Tests.GpuTestRun))]

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The GPU this run draws with, one device for the whole run, and only the driver's own code with it. Before any test makes
/// a device: the PC's own Vulkan add-ons (the loader's implicit layers: a recorder's capture hook, an overlay) are kept out of
/// this process (<c>VK_LOADER_LAYERS_DISABLE</c>, unless the run already sets it), so the tests' device is the driver's and Vitomir's own
/// alone; and the first device made says which GPU and driver it is, in the run's output.
/// <para>
/// One device (<see cref="Device"/>): made by the first test that draws, every renderer of the run on it
/// (<see cref="PlatformRenderer.CreateHeadless(int, int, RendererOptions, Gpu)"/>), let go when the run ends. A device made and
/// let go per test met a race inside NVIDIA's Vulkan driver now and then (a fault on a thread of its own, its shader compiler's,
/// with the test thread in a Vulkan call), through two driver versions and with the capture layers off; a game makes one.
/// </para>
/// </summary>
public sealed unsafe class GpuTestRun : IDisposable
{
    static readonly object gate = new();
    static Gpu? device;
    static bool ownsSdl;
    static string? refused;
    int told;

    public GpuTestRun()
    {
        if (Environment.GetEnvironmentVariable("VK_LOADER_LAYERS_DISABLE") is null)
            Environment.SetEnvironmentVariable("VK_LOADER_LAYERS_DISABLE", "~implicit~");
        Gpu.Made = gpu =>
        {
            if (Interlocked.Exchange(ref told, 1) == 0)
                Console.Error.WriteLine($"gpu under test: {gpu.Describe()}; VK_LOADER_LAYERS_DISABLE={Environment.GetEnvironmentVariable("VK_LOADER_LAYERS_DISABLE")}");
        };
    }

    /// <summary>
    /// The run's one headless device, made on first asking (SDL's video started first when nothing has); throws
    /// <see cref="InvalidOperationException"/> with the reason, every time it is asked, when none can be made here.
    /// </summary>
    public static Gpu Device()
    {
        lock (gate)
        {
            if (device is not null) return device;
            if (refused is not null) throw new InvalidOperationException(refused);
            bool init = (SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO) & SDL_InitFlags.SDL_INIT_VIDEO) == 0;
            if (init && !SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
                throw new InvalidOperationException(refused = "no video: " + SDL_GetError());
            try
            {
                device = GpuDrivers.Open(null, GpuDrivers.TestDriver, debug: false, _ => { });   // Vulkan first on Windows, unless asked
                ownsSdl = init;
                return device;
            }
            catch (Exception e) when (e is SdlException or DllNotFoundException or InvalidOperationException)
            {
                if (init) SDL_Quit();
                throw new InvalidOperationException(refused = e.Message);
            }
        }
    }

    /// <summary>The run over: its device let go once the GPU is idle, and SDL's video if the device started it.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (device is null) return;
            SDL_WaitForGPUIdle(device.Device);
            device.Dispose();
            device = null;
            if (ownsSdl) SDL_Quit();
        }
    }
}
