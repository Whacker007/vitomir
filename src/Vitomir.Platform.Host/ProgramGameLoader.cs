// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Assets;
using Vitomir.Platform.Control;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's loader of a game's modules (<see cref="IGameLoader"/>, offered at the services door; Vitomir's own). It opens the
/// base game's install, loads the game's modules with the platform's loader as the program does for a game it plays
/// (<see cref="ModulesCommand.Load"/>), and opens levels with the platform's level space.
/// </summary>
public sealed class ProgramGameLoader : IGameLoader
{
    /// <summary>The one loader (it keeps no state).</summary>
    public static ProgramGameLoader Instance { get; } = new();

    public ILoadedGame Load(GameAsk ask, IOneOneFiles? install) =>
        View(ModulesCommand.Load(ask, install as GameInstall));

    public bool Refused(Exception e) => e is ModuleCheckException;

    public IReadOnlyList<string> RefusalReasons(Exception e) => e is ModuleCheckException c ? c.Problems : [];

    public InstallOpened? OpenInstall(string? folder) =>
        GameInstall.TryOpen(folder) is { } opened ? new InstallOpened(opened, opened.Root, opened) : null;

    /// <summary>The platform's levels: a package's folder, or a ground built in code.</summary>
    public ILevelSpaces Levels { get; } = new LevelSpaces();

    /// <summary>Returns the platform's loaded game as a game reads it.</summary>
    public static ILoadedGame View(LoadedGame loaded) => new LoadedGameView(loaded);

    sealed class LoadedGameView(LoadedGame loaded) : ILoadedGame
    {
        public string GameId => loaded.Game.Id;

        public IReadOnlyList<GameModule> Modules { get; } =
            [.. loaded.Modules.Select(m => new GameModule(m.Manifest.Id, m.Manifest.Folder, [.. m.Manifest.Switches.Select(s => (s.Name, s.Help))], m.Switches))];

        public IReadOnlyList<IModule> Code { get; } = [.. loaded.Code];

        public IServices Services => loaded.Services;

        public void Register(WorldBuilder world) => loaded.Register(world);

        public string? Banner => loaded.Banner;

        public IReadOnlyList<TapeModule> Recorded => loaded.Recorded;

        public bool Has(AssetId id) => loaded.Assets.TryResolve(id, out _);

        public string? FileOf(AssetId id) => loaded.Assets.TryResolve(id, out var source) ? source.File : null;

        public byte[] Read(AssetId id) => loaded.Assets.Read(id);

        public IReadOnlyList<AssetId> List(string module, string folder) => loaded.Assets.List(module, folder);

        public IReadOnlyCollection<AssetId> ReadSoFar => loaded.Assets.ReadSoFar;

        public IOneOneFiles? BaseGame => loaded.OneOne;
    }
}
