// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Scripting.Tests;

/// <summary>
/// **<see cref="CodexHost.Forget"/>** drops every native and the judge. The story sweep calls it after each place: the
/// scripts' class loader keeps its host for the process, and through the natives' closures every finished place's game
/// stayed alive, until the multiplayer sweep ran out of memory a hundred places in.
/// </summary>
public class CodexHostForgetTests
{
    [Fact]
    public void Forget_drops_the_natives_and_the_judge()
    {
        var host = new CodexHost();
        host.On("Codex.NetIsServer", (_, _) => CodexHost.Box(true));
        host.Judging = _ => true;
        Assert.True(host.Implements("Codex.NetIsServer"));

        host.Forget();

        Assert.False(host.Implements("Codex.NetIsServer"));
        Assert.Null(host.Judging);
    }
}
