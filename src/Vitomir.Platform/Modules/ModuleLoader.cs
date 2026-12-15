// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Config;
using Vitomir.Platform.Control;
using Vitomir.Platform.Text;

namespace Vitomir.Platform.Modules;

/// <summary>What the loader is given: where the modules are, the game, 1.1's install, and the requested switches and profile.</summary>
public sealed record ModuleLoadOptions
{
    /// <summary>The folders that hold module folders, in search order (the program's <c>Modules/</c>, then any <c>--modules</c>).</summary>
    public required IReadOnlyList<string> ModuleFolders { get; init; }

    public required GameList Game { get; init; }

    /// <summary>The player's 1.1 install behind <c>oneone:</c> ids, or null.</summary>
    public GameInstall? OneOne { get; init; }

    /// <summary>The switches given on the command line; each module is given the ones its manifest declares.</summary>
    public IReadOnlySet<string> Switches { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>A profile requested by name, given to every module with code (null for each module's default).</summary>
    public string? Profile { get; init; }

    public Action<string> Say { get; init; } = _ => { };

    /// <summary>
    /// Module data values changed for this load only (a scenario's <c>overrides.data</c>), applied to the registry's reads before any
    /// module is configured, so that each module reads and checks the changed data; none by default.
    /// </summary>
    public IReadOnlyList<DataOverride> DataOverrides { get; init; } = [];

    /// <summary>The language the game's texts are played in (the platform's strings, <see cref="IStrings"/>); English unless one is given.</summary>
    public string Language { get; init; } = StringService.English;

    /// <summary>
    /// Services from the layers above the platform (the interface's screens), added by the program after the platform's own and before
    /// any module is configured. It is given the set so far and the game's assets (every module's files, with the overrides applied). A
    /// problem it adds refuses the load, as a module's own problem does.
    /// </summary>
    public Action<ServiceSet, AssetRegistry, List<string>>? MoreServices { get; init; }
}

/// <summary>A module as loaded: its manifest, its code (null for a data-only module), the hash of its files, and the switches it was given.</summary>
public sealed record LoadedModule(ModuleManifest Manifest, IModule? Code, string FilesHash, IReadOnlySet<string> Switches);

/// <summary>A game's modules, loaded, checked and configured, in load order, with the registry they read through.</summary>
public sealed class LoadedGame
{
    internal LoadedGame(GameList game, IReadOnlyList<LoadedModule> modules, AssetRegistry assets, ServiceSet services)
    {
        Game = game;
        Modules = modules;
        Assets = assets;
        Services = services;
    }

    /// <summary>
    /// The platform's shared services this game's modules were given (<see cref="IServices"/>), for the program to pass on to the world it
    /// builds (<see cref="WorldBuilder.Services"/>): the strings now, and every other service as it arrives.
    /// </summary>
    public ServiceSet Services { get; }

    public GameList Game { get; }

    public IReadOnlyList<LoadedModule> Modules { get; }

    public AssetRegistry Assets { get; }

    /// <summary>The base game's install the modules were loaded with, or null.</summary>
    public GameInstall? OneOne { get; init; }

    /// <summary>The modules with code, in load order.</summary>
    public IEnumerable<IModule> Code => Modules.Where(m => m.Code is not null).Select(m => m.Code!);

    /// <summary>Registers every module with code in load order (the digest's order).</summary>
    public void Register(WorldBuilder world)
    {
        foreach (var m in Modules) m.Code?.Register(world);
    }

    /// <summary>What the modules ask the program to show on screen while they run (such as the sandbox's warning), or null.</summary>
    public string? Banner
    {
        get
        {
            var lines = Code.Select(c => c.Banner).Where(b => !string.IsNullOrEmpty(b)).ToList();
            return lines.Count == 0 ? null : string.Join("   ", lines);
        }
    }

    /// <summary>The modules as a recording names them: their ids, versions and file hashes, in load order.</summary>
    public List<TapeModule> Recorded => [.. Modules.Select(m => new TapeModule(m.Manifest.Id, m.Manifest.Version.ToString(), m.FilesHash))];

    /// <summary>
    /// Returns how these modules differ from the ones a recording names, in plain words. <paramref name="sameModules"/> is false when the
    /// ids, versions or order differ (a replay would mean nothing); a difference only in the file hashes leaves it true (the same versions
    /// rebuilt or edited, so the digests decide).
    /// </summary>
    public IReadOnlyList<string> Differences(IReadOnlyList<TapeModule> recorded, out bool sameModules) =>
        TapeModule.Differences(Game.Id, Recorded, recorded, out sameModules);
}

/// <summary>
/// The module loader (Vitomir's own). It belongs to the platform, not the program, so that the modules' own tests and tools load a
/// module exactly as the program does, headless; the program only says where to look. It finds the module folders, has the
/// <see cref="ModuleChecker"/> check them and order the game (failing closed, with every problem named), logs every override applied,
/// loads each module's assembly, makes its <see cref="IModule"/>, checks that the code and the manifest agree on the version, and
/// configures each one in load order with a <see cref="ModuleConfigContext"/> whose data is read through the registry by id.
/// <para><b>Assemblies</b> load into the default load context: Vitomir's own modules are built with the solution against the same
/// <c>Vitomir.Platform</c>, and one context keeps one <see cref="IModule"/> type. A module loaded from its folder has its own libraries
/// found in its <c>bin/</c> (<see cref="ModuleDependencies"/>). A separate context per module would later need: a resolver that loads
/// the module's own <c>bin/</c> dependencies into its context while handing back the default context's <c>Vitomir.Platform</c> (so
/// that the interface types stay one), a rule for two modules shipping different versions of one library, and unloading (a
/// collectible context) only if a game can drop a module without restarting.</para>
/// </summary>
public static class ModuleLoader
{
    /// <summary>The name of the folder of module folders next to the program.</summary>
    public const string ModulesFolderName = "Modules";

    /// <summary>The name of the folder of game files next to the program.</summary>
    public const string GamesFolderName = "Games";

    /// <summary>The game played when none is named: the Classic game, the one 2.0's package carries. [Q400]</summary>
    public const string DefaultGame = "classic";

    /// <summary>The program's own <c>Modules/</c>.</summary>
    public static string ProgramModules => Path.Combine(AppContext.BaseDirectory, ModulesFolderName);

    /// <summary>The program's own <c>Games/</c>.</summary>
    public static string ProgramGames => Path.Combine(AppContext.BaseDirectory, GamesFolderName);

    /// <summary>The base game's id (<c>Games/classic.json</c>): the one game in the released package.</summary>
    public const string ClassicGame = "classic";

    /// <summary>
    /// Returns the game named by <paramref name="idOrFile"/>: a game file's path (<c>.json</c>), or an id looked up as <c>&lt;id&gt;.json</c>
    /// in each of <paramref name="gameFolders"/> in turn; <see cref="DefaultGame"/> when it is null. Throws
    /// <see cref="ModuleCheckException"/> naming what is wrong.
    /// </summary>
    public static GameList FindGame(string? idOrFile, IEnumerable<string> gameFolders)
    {
        var problems = new List<string>();
        string asked = idOrFile ?? DefaultGame;
        if (asked.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || asked.Contains('/') || asked.Contains('\\'))
            return GameList.Read(asked, problems) ?? throw new ModuleCheckException(problems);
        var folders = gameFolders.ToList();
        foreach (var folder in folders)
        {
            string path = Path.Combine(folder, asked + ".json");
            if (!File.Exists(path)) continue;
            var game = GameList.Read(path, problems) ?? throw new ModuleCheckException(problems);
            if (game.Id != asked) throw new ModuleCheckException([$"{game.File}: its id is '{game.Id}', not '{asked}' as its name says"]);
            return game;
        }
        throw new ModuleCheckException([$"no game '{asked}' (looked for {asked}.json in {string.Join(", ", folders.Select(Path.GetFullPath))})"]);
    }

    /// <summary>Runs the checker alone (<c>--check-modules</c>): every problem of every module found, and of the game.</summary>
    public static ModuleCheck Check(IReadOnlyList<string> moduleFolders, GameList game, GameInstall? oneOne = null) =>
        ModuleChecker.Check(moduleFolders, game, oneOne);

    /// <summary>
    /// Checks, orders, loads and configures the game's modules. Throws <see cref="ModuleCheckException"/> with every problem of the modules
    /// (found by the checks, or while loading their code), or the first <see cref="ModuleRefusedException"/> a module's configuration
    /// throws (with a hint naming the switches its manifest declares).
    /// </summary>
    public static LoadedGame Load(ModuleLoadOptions options)
    {
        var say = options.Say;
        var check = ModuleChecker.Check(options.ModuleFolders, options.Game, options.OneOne);
        if (!check.Ok) throw new ModuleCheckException(check.Problems);
        foreach (var p in check.Elsewhere) say($"modules: not loaded, a problem: {p}");
        var registry = check.Assets!;
        say($"game: {options.Game.Id} ({options.Game.Name}), modules {string.Join(", ", check.Order.Select(m => $"{m.Id} {m.Version}"))}");
        foreach (var o in registry.Overrides) say(o.ToString());
        // The data overrides are applied before any module reads its data (a problem refuses the load).
        if (options.DataOverrides.Count > 0)
        {
            var dataProblems = new List<string>();
            registry.ApplyData(options.DataOverrides, dataProblems);
            if (dataProblems.Count > 0) throw new ModuleCheckException(dataProblems);
            foreach (var d in registry.DataOverrides) say(d.ToString());
        }

        // The platform's services, before any module is configured: the game's texts, and every module's own tables in load order (a later
        // module that restates an id overrides the earlier one, and the log says so).
        var problems = new List<string>();
        var strings = new StringService(options.Language);
        foreach (var m in check.Order)
            foreach (var table in ModuleStrings.Read(m.Folder, m.Id, problems)) strings.Override(table);
        if (problems.Count > 0) throw new ModuleCheckException(problems);
        foreach (var o in strings.Overrides) say(o.ToString());
        // The sound: the platform's mixer, which a game in the platform's world plays through (a game with a mixer of its own, such as the
        // Classic game, is played by its own loop).
        var saves = new Saves.SaveService(options.Game.Id);
        var services = new ServiceSet().Add<IStrings>(strings).Add<Audio.IAudio>(new Audio.AudioMixer()).Add<Saves.ISaves>(saves);
        options.MoreServices?.Invoke(services, registry, problems);
        if (problems.Count > 0) throw new ModuleCheckException(problems);

        // Each module's code, with all problems gathered before any module is configured.
        var code = new Dictionary<string, IModule>(StringComparer.Ordinal);
        foreach (var m in check.Order)
        {
            if (!m.HasCode) continue;
            var made = Make(m, problems, say);
            if (made is not null) code[m.Id] = made;
        }
        if (problems.Count > 0) throw new ModuleCheckException(problems);

        var loaded = new List<LoadedModule>();
        foreach (var m in check.Order)
        {
            var given = new HashSet<string>(m.Switches.Select(s => s.Name).Where(options.Switches.Contains), StringComparer.Ordinal);
            var c = code.GetValueOrDefault(m.Id);
            if (c is not null)
            {
                var context = new ModuleConfigContext { Assets = registry.For(m.Id), Switches = given, Profile = options.Profile, Services = services };
                try { c.Configure(context); }
                catch (ModuleRefusedException refused)
                {
                    // A module that names the switch that fixes its refusal keeps its own hint (its other switches may only turn things off); otherwise
                    // every switch not given is suggested, as before.
                    throw new ModuleRefusedException(refused.ModuleId, refused.Reasons)
                    {
                        Hint = m.Switches.Count == 0 || refused.Hint.Length > 0 ? refused.Hint
                            : string.Join("\n", m.Switches.Where(s => !given.Contains(s.Name)).Select(s => $"Start with --{s.Name} to {s.Help}.")),
                    };
                }
            }
            loaded.Add(new LoadedModule(m, c, FilesHash(m.Folder), given));
        }
        saves.Modules = [.. loaded.Select(m => new Saves.SaveModule(m.Manifest.Id, m.Manifest.Version.ToString(), m.FilesHash))];
        return new LoadedGame(options.Game, loaded, registry, services) { OneOne = options.OneOne };
    }

    /// <summary>Makes a module's <see cref="IModule"/> from its assembly and type, or returns null with the problems named.</summary>
    static IModule? Make(ModuleManifest m, List<string> problems, Action<string> say)
    {
        string path = Path.GetFullPath(Path.Combine(m.Folder, m.Assembly!));
        Assembly assembly;
        try { assembly = LoadAssembly(path, m, say); }
        catch (Exception e) when (e is IOException or BadImageFormatException)
        {
            problems.Add($"module {m.Id}: its assembly {m.Assembly} could not be loaded ({e.Message})");
            return null;
        }
        var type = assembly.GetType(m.Type!, throwOnError: false);
        if (type is null) { problems.Add($"module {m.Id}: its assembly {m.Assembly} has no type {m.Type}"); return null; }
        if (!typeof(IModule).IsAssignableFrom(type) || type.IsAbstract)
        {
            problems.Add($"module {m.Id}: {m.Type} is not a module (it does not implement {typeof(IModule).FullName})");
            return null;
        }
        if (type.GetConstructor(Type.EmptyTypes) is null) { problems.Add($"module {m.Id}: {m.Type} has no public constructor without parameters"); return null; }
        IModule made;
        try { made = (IModule)Activator.CreateInstance(type)!; }
        catch (TargetInvocationException e) { problems.Add($"module {m.Id}: {m.Type} could not be made ({e.InnerException?.Message ?? e.Message})"); return null; }
        if (!ModuleVersion.TryParse(made.Info.Version, out var codeVersion) || codeVersion != m.Version)
        {
            problems.Add($"module {m.Id}: its code says version {made.Info.Version} and its {ModuleManifest.FileName} {m.Version}; they must agree");
            return null;
        }
        // The preview parts of the API it uses are reported, never refused; --check-modules lists them. [Q290]
        if (PreviewUse.Of(m) is { Count: > 0 } preview)
            say($"module {m.Id} uses {preview.Count} preview part(s) of the platform's API, the likeliest to change in a minor version "
                + $"({string.Join(", ", preview.Take(3))}{(preview.Count > 3 ? ", …" : "")}; --check-modules lists them)");
        return made;
    }

    /// <summary>
    /// Returns the game's own start (<see cref="Hosting.IGameEntry"/>): the entry named in the manifest of the first of
    /// <paramref name="modules"/> (in the game's order) that names one, made from its assembly; null when none does. A type that can't be
    /// made is refused, by name.
    /// </summary>
    public static Hosting.IGameEntry? Entry(IEnumerable<ModuleManifest> modules, Action<string> say)
    {
        if (modules.FirstOrDefault(m => m.Entry is not null && m.Assembly is not null) is not { } m) return null;
        string path = Path.GetFullPath(Path.Combine(m.Folder, m.Assembly!));
        Assembly assembly;
        try { assembly = LoadAssembly(path, m, say); }
        catch (Exception e) when (e is IOException or BadImageFormatException)
        {
            throw new ModuleCheckException([$"module {m.Id}: its assembly {m.Assembly} could not be loaded for its entry ({e.Message})"]);
        }
        var type = assembly.GetType(m.Entry!, throwOnError: false);
        if (type is null || !typeof(Hosting.IGameEntry).IsAssignableFrom(type) || type.IsAbstract || type.GetConstructor(Type.EmptyTypes) is null)
            throw new ModuleCheckException([$"module {m.Id}: its entry {m.Entry} is not a game's start in {m.Assembly} (a type implementing {typeof(Hosting.IGameEntry).FullName} with a public constructor without parameters)"]);
        try { return (Hosting.IGameEntry)Activator.CreateInstance(type)!; }
        catch (TargetInvocationException e) { throw new ModuleCheckException([$"module {m.Id}: its entry {m.Entry} could not be made ({e.InnerException?.Message ?? e.Message})"]); }
    }

    /// <summary>
    /// Loads the module's assembly into the default load context. When an assembly of that name is already loaded, or is one of the
    /// program's own (a module's tests reference its project), that copy is used and the log says so.
    /// </summary>
    static Assembly LoadAssembly(string path, ModuleManifest m, Action<string> say)
    {
        var name = AssemblyName.GetAssemblyName(path);
        foreach (var a in AssemblyLoadContext.Default.Assemblies)
            if (string.Equals(a.GetName().Name, name.Name, StringComparison.Ordinal))
            {
                if (!string.Equals(a.Location, path, StringComparison.Ordinal)) say($"module {m.Id}: {name.Name} is already loaded from {a.Location}; that copy is used");
                else ModuleDependencies.Add(m.Id, Path.GetDirectoryName(path)!, say);   // loaded from its folder before: its log is this load's now
                return a;
            }
        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa
            && tpa.Split(Path.PathSeparator).Any(p => string.Equals(Path.GetFileNameWithoutExtension(p), name.Name, StringComparison.Ordinal)))
        {
            var own = AssemblyLoadContext.Default.LoadFromAssemblyName(name);
            say($"module {m.Id}: {name.Name} is one of the program's own assemblies ({own.Location}); that copy is used");
            return own;
        }
        // The module's own libraries (in its bin\: the Classic module's engine, scripting, IKVM and the rest) are found there.
        ModuleDependencies.Add(m.Id, Path.GetDirectoryName(path)!, say);
        return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }

    /// <summary>
    /// Returns the hash of a module's files (what a recording names): SHA-256 over every file in its folder except debug symbols
    /// (<c>.pdb</c>), each as its path (relative, with <c>/</c>) and its own SHA-256, in ordinal order of path.
    /// </summary>
    public static string FilesHash(string folder)
    {
        var entries = new List<(string Rel, string Full)>();
        foreach (var full in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (full.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
            entries.Add((Path.GetRelativePath(folder, full).Replace('\\', '/'), full));
        }
        entries.Sort((a, b) => string.CompareOrdinal(a.Rel, b.Rel));
        var text = new StringBuilder();
        foreach (var (rel, full) in entries) text.Append(rel).Append('\n').Append(ContentHash.Sha256OfFile(full)).Append('\n');
        return ContentHash.Sha256Hex(text.ToString());
    }
}
