// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The tests' player module code: every event counted and said, one action, one command, a block in saves, nothing in the game changed.
using Vitomir.Classic.Sdk;

namespace Vitomir.Classic.Sdk.TestMod;

/// <summary>The tests' mod (<c>testmod</c>): counts the game's events and says them in the log; changes nothing.</summary>
public sealed class Mod : IClassicMod
{
    int runs, levels, ticks;

    public void Load(IClassicSdk sdk)
    {
        sdk.Log($"loaded on the module SDK {sdk.Version}");
        sdk.Events.RunStarted += game => { runs++; sdk.Log($"run started in {game.Level}"); };
        sdk.Events.LevelLoaded += game => { levels++; sdk.Log($"level {game.Level}, steered {game.Steered?.Template ?? "nobody"}, party {game.Party.Count}"); };
        sdk.Events.Tick += _ => ticks++;
        sdk.Events.RunEnded += () => sdk.Log($"run ended: runs {runs}, levels {levels}, ticks {ticks}");
        sdk.Actions.Register("test-ping", game => $"pong from {game.Level}");
        sdk.Commands.Register("test-ping", "answers pong and counts the things in the level",
            (game, words) => $"pong ({game.Things.Count()} things{(words.Count > 0 ? ", " + string.Join(' ', words) : "")})");
        // Its own block in each save: what it counted, given back (and said) when that save is loaded.
        sdk.SaveData.Register(2, _ => $"runs={runs};levels={levels}", (_, version, data) => sdk.Log($"block given back: version {version}: {data}"));
    }
}
