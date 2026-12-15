// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Compiled into every test assembly of the Classic game's (src/Directory.Build.props): the engine has the platform's services.
using System.Runtime.CompilerServices;
using Vitomir.Platform.Modules;

namespace Vitomir.Testing;

/// <summary>
/// A test run of the Classic game's has the platform's services the program offers at the services door (the network, the
/// films with 1.1's own alone, streamer mode, the setup, the release: <see cref="ProgramServices.AddPlatform"/>), taken by the
/// engine as the test assembly loads (<c>Vitomir.Engine.PlatformDoor</c>), as vitomir-tools takes them as it starts and the
/// Classic module as it registers. A test that runs the game through the program takes the program's door over these.
/// </summary>
static class TestRunsHaveThePlatformsServices
{
    [ModuleInitializer]
    internal static void Take() => Vitomir.Engine.PlatformDoor.Take(new ServiceSet().AddPlatform());
}
