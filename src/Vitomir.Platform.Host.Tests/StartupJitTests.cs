// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Host;

namespace Vitomir.Platform.Host.Tests;

/// <summary>The runtime's multicore JIT for a game's start (<see cref="StartupJit"/>): its profile per game under the user folder.</summary>
public class StartupJitTests
{
    [Fact]
    public void Each_game_keeps_its_profile_in_the_user_folders_cache()
    {
        string user = Path.Combine(Path.GetTempPath(), "vitomir-jit-" + Guid.NewGuid().ToString("N"));
        Assert.Equal(Path.Combine(user, "Cache", "Jit", "reimagined.jitprofile"), StartupJit.ProfileOf(user, "reimagined"));
        Assert.NotEqual(StartupJit.ProfileOf(user, "classic"), StartupJit.ProfileOf(user, "reimagined"));
    }
}
