// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Render;

[assembly: AssemblyFixture(typeof(Vitomir.Render.Tests.GpuTestRun))]

namespace Vitomir.Render.Tests;

/// <summary>
/// The GPU this run draws with, and only the driver's own code with it. Before any test makes a device: the PC's own
/// Vulkan add-ons (the loader's implicit layers: a recorder's capture hook, an overlay) are kept out of this process
/// (<c>VK_LOADER_LAYERS_DISABLE</c>, unless the run already sets it), so the tests' devices are the driver's and Vitomir's alone;
/// and the first device made says which GPU and driver it is, in the run's output.
/// </summary>
public sealed class GpuTestRun
{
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
}
