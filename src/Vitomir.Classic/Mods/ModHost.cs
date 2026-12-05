// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The module SDK's game side: the player modules' code loaded once, given the game's events, actions and commands (1.2.0).
using System.Reflection;
using System.Runtime.Loader;
using Vitomir.Classic.Sdk;
using Vitomir.Engine.Save;
using Vitomir.Engine.World;
using Vitomir.Platform.Modules;
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Classic.Mods;

/// <summary>
/// **The player modules' code, hosted** (1.2.0, the module SDK, <see cref="IClassicMod"/>). One for the process:
/// the first run that has modules with <c>code</c> loads each one's assembly (into the default load context, its own <c>bin\</c>
/// searched for what it needs), checks the SDK version it was built for, makes its <see cref="IClassicMod"/> and calls
/// <see cref="IClassicMod.Load"/>, in the modules' order. A run's game (<see cref="Begin"/>, <see cref="End"/>) is handed to the
/// events; the actions and commands they registered are done when asked. **With no module of code, nothing here does anything**:
/// every hook is a test of an empty list, and the base game is the base game (the replays prove it).
/// <para>A module whose code fails to load or throws in <see cref="IClassicMod.Load"/> is said in the log and left out (its
/// registrations taken back); a handler that throws is said once and not called again in that run.</para>
/// </summary>
public sealed class ModHost
{
    /// <summary>The developer's seam that loads one more imported module's code (<see cref="Start"/>).</summary>
    public const string ExtraModule = "VITOMIR_EXTRA_MODULE";

    /// <summary>The process's host, or null while no module of code has been loaded (the base game).</summary>
    public static ModHost? Current { get; private set; }

    readonly Action<string> log;
    readonly List<Loaded> loaded = [];
    readonly Dictionary<string, (Loaded By, Func<IGame, string> Run)> actions = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, (Loaded By, string Help, Func<IGame, IReadOnlyList<string>, string> Run)> commands = new(StringComparer.OrdinalIgnoreCase);
    readonly List<(Loaded By, StatusBarButton Button)> buttons = [];
    /// <summary>The actions the modules with code declare they provide (their <c>provides</c>), known before any of them is loaded.</summary>
    readonly HashSet<string> declared = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<Delegate> failed = new(ReferenceEqualityComparer.Instance);
    GameView? game;

    ModHost(Action<string> log) => this.log = log;

    /// <summary>The modules whose code is running, in order: id and version.</summary>
    public IReadOnlyList<string> Running => [.. loaded.Select(l => $"{l.Layer.Id} {l.Layer.Version}")];

    /// <summary>The game being played, or null between runs.</summary>
    public IGame? Game => game;

    /// <summary>
    /// **The modules' code, loaded once for the process** from the game's player modules (<paramref name="layers"/>, in order): those
    /// with <c>code</c> only. A second call (the next run) changes nothing: the modules a process plays with are chosen before it
    /// starts (the launcher starts the game again for another set). Null when none has code.
    /// </summary>
    public static ModHost? Start(IReadOnlyList<PlayerModuleLayer> layers, Action<string> log)
    {
        if (Current is not null) return Current;
        var withCode = layers.Where(l => l.Code is not null).ToList();
        // A developer's seam (the tests'): VITOMIR_EXTRA_MODULE names an imported player module's folder whose code is loaded as well,
        // without its being one of the game's modules (so the game's identity, a save's and a tape's, is unchanged): a replay with a
        // module's code listening must match the replay without (ReplayBaselineTests).
        if (Environment.GetEnvironmentVariable(ExtraModule) is { Length: > 0 } extra)
            try { withCode.Add(PlayerModuleLayer.Open(extra)); log($"mods: {ExtraModule}: {extra}"); }
            catch (InvalidDataException e) { log($"mods: {ExtraModule}: {e.Message}"); }
        if (withCode.Count == 0) return null;
        var host = new ModHost(log);
        foreach (var layer in withCode) host.declared.UnionWith(layer.Provides.Keys);
        foreach (var layer in withCode) host.Load(layer);
        Current = host;
        return host;
    }

    /// <summary>Takes the process's host away (a test's, between its games).</summary>
    public static void Reset() => Current = null;

    /// <summary>The SDK version a module built for <paramref name="built"/> may run on, or why not: the same major, not newer.</summary>
    public static string? SdkProblem(ModuleVersion built)
    {
        var ours = ModuleVersion.Parse(SdkVersion.Current);
        if (built.Major != ours.Major) return $"it was built for the module SDK {built}, and this Vitomir has {ours}: a different major version";
        if (built.CompareTo(ours) > 0) return $"it was built for the module SDK {built}, newer than this Vitomir's {ours}: a newer Vitomir is needed";
        return null;
    }

    void Load(PlayerModuleLayer layer)
    {
        var code = layer.Code!;
        string id = layer.Id;
        if (SdkProblem(code.Sdk) is { } sdk) { log($"mods: {id}: not loaded: {sdk}"); return; }
        string path = Path.GetFullPath(Path.Combine(layer.ModuleFolder, code.Assembly.Replace('/', Path.DirectorySeparatorChar)));
        string bin = Path.GetFullPath(Path.Combine(layer.ModuleFolder, ModuleCode.Folder));
        if (!path.StartsWith(bin + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        {
            log($"mods: {id}: not loaded: its assembly {code.Assembly} is not in its {ModuleCode.Folder} folder");
            return;
        }
        var entry = new Loaded(this, layer);
        try
        {
            // What the module's assembly needs and the game has not got is looked for in its own bin\ (and nowhere else).
            AssemblyLoadContext.Default.Resolving += (_, name) =>
            {
                string wanted = Path.Combine(bin, name.Name + ".dll");
                return File.Exists(wanted) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(wanted) : null;
            };
            var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            var type = assembly.GetType(code.Type, throwOnError: false)
                ?? throw new InvalidOperationException($"its assembly has no type {code.Type}");
            if (!typeof(IClassicMod).IsAssignableFrom(type)) throw new InvalidOperationException($"{code.Type} does not implement {nameof(IClassicMod)}");
            var mod = (IClassicMod)(Activator.CreateInstance(type)
                ?? throw new InvalidOperationException($"{code.Type} could not be made"));
            loaded.Add(entry);
            mod.Load(entry);
            log($"mods: {id} {layer.Version}: loaded ({code.Assembly}, built for the module SDK {code.Sdk}); "
                + $"{entry.ActionCount} actions, {entry.CommandCount} commands, {entry.ButtonCount} status bar buttons");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            var why = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
            log($"mods: {id}: not loaded: {why.GetType().Name}: {why.Message}");
            loaded.Remove(entry);
            foreach (var name in actions.Where(a => ReferenceEquals(a.Value.By, entry)).Select(a => a.Key).ToList()) actions.Remove(name);
            foreach (var name in commands.Where(c => ReferenceEquals(c.Value.By, entry)).Select(c => c.Key).ToList()) commands.Remove(name);
            buttons.RemoveAll(b => ReferenceEquals(b.By, entry));
        }
    }

    // ---- a run ---------------------------------------------------------------------------------------

    /// <summary>
    /// A run began: the modules' blocks in the save it was loaded from given back (<paramref name="saved"/>: <see cref="ISaveData"/>), then
    /// their <see cref="IClassicEvents.RunStarted"/> and <see cref="IClassicEvents.LevelLoaded"/>.
    /// </summary>
    public void Begin(Func<Location> here, Func<bool> network, Action<string> message, IReadOnlyDictionary<string, ModuleSave>? saved = null)
    {
        failed.Clear();
        game = new GameView(here, network, message);
        if (saved is { Count: > 0 })
            foreach (var l in loaded)
            {
                if (l.SaveRead is not { } read || !saved.TryGetValue(l.Layer.Id, out var block)) continue;
                try
                {
                    read(game, block.Version, block.Data);
                    log($"mods: {l.Layer.Id}: its block in the save given back (version {block.Version}, {block.Data.Length} characters, written by {block.Module})");
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    log($"mods: {l.Layer.Id}: its block in the save was not read: {e.GetType().Name}: {e.Message}");
                }
            }
        foreach (var l in loaded) Raise(l, l.RunStarted, h => h(game));
        Arrived();
    }

    /// <summary>A level was loaded (the run's first, or a journey's end).</summary>
    public void Arrived()
    {
        if (game is null) return;
        foreach (var l in loaded) Raise(l, l.LevelLoaded, h => h(game));
    }

    /// <summary>A frame of the game's simulation was stepped.</summary>
    public void Tick()
    {
        if (game is null) return;
        foreach (var l in loaded) Raise(l, l.Tick, h => h(game));
    }

    /// <summary>The most a module's block in a save may hold, in characters.</summary>
    public const int SaveDataLimit = 1_000_000;

    /// <summary>
    /// **The modules' blocks for a save being written** (<see cref="ISaveData"/>): each module that keeps one asked for it; a block that is
    /// empty is left out, one that throws or is over <see cref="SaveDataLimit"/> is said in the log and left out (the save itself is made).
    /// </summary>
    public IEnumerable<(string Id, ModuleSave Block)> Saving()
    {
        if (game is null) yield break;
        foreach (var l in loaded)
        {
            if (l.SaveWrite is not { } write) continue;
            string? data;
            try { data = write(game); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                log($"mods: {l.Layer.Id}: its block was left out of the save: {e.GetType().Name}: {e.Message}");
                continue;
            }
            if (string.IsNullOrEmpty(data)) continue;
            if (data.Length > SaveDataLimit)
            {
                log($"mods: {l.Layer.Id}: its block was left out of the save: {data.Length} characters, over the {SaveDataLimit} a module may keep");
                continue;
            }
            yield return (l.Layer.Id, new ModuleSave { Version = l.SaveVersion, Module = l.Layer.Version, Data = data });
        }
    }

    /// <summary>The run ended.</summary>
    public void End()
    {
        if (game is null) return;
        foreach (var l in loaded) Raise(l, l.RunEnded, h => h());
        game = null;
    }

    void Raise<T>(Loaded by, T? handlers, Action<T> call) where T : Delegate
    {
        if (handlers is null) return;
        foreach (var d in handlers.GetInvocationList())
        {
            if (failed.Contains(d)) continue;
            try { call((T)d); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                failed.Add(d);
                log($"mods: {by.Layer.Id}: a handler of {typeof(T).Name} threw {e.GetType().Name}: {e.Message} (not called again this run)");
            }
        }
    }

    // ---- actions and commands --------------------------------------------------------------------------

    /// <summary>The actions the modules' code provides, as the interface's bindings know them (their declarations).</summary>
    public IReadOnlyDictionary<string, InterfaceAction> Provided =>
        loaded.SelectMany(l => l.Layer.Provides).Where(p => actions.ContainsKey(p.Key))
              .GroupBy(p => p.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Value, StringComparer.OrdinalIgnoreCase);

    /// <summary>Does a module's action: what it answered, or null when no module's code does it.</summary>
    public string? Perform(InterfaceAction action)
    {
        if (game is null || !actions.TryGetValue(action.Name, out var a)) return null;
        try { return a.Run(game); }
        catch (Exception e) when (e is not OutOfMemoryException) { return $"{a.By.Layer.Id}'s action threw {e.GetType().Name}: {e.Message}"; }
    }

    // ---- the interface ---------------------------------------------------------------------------------

    /// <summary>
    /// **The modules' buttons for one status bar** (<see cref="IInterfaceRegistry.AddStatusBarButton"/>), in the order they were added,
    /// each with its module and its action as the bar's bindings know it. A button whose action no module's code does after all (its
    /// module failed to load) is left out, and said.
    /// </summary>
    public IEnumerable<(string Module, StatusBarButton Button, InterfaceAction Action)> Buttons(StatusBarLayout layout)
    {
        var provided = Provided;
        foreach (var (by, button) in buttons)
        {
            if (button.Layout != layout) continue;
            if (InterfaceActions.Find(button.Action, provided) is { } action) yield return (by.Layer.Id, button, action);
            else log($"mods: {by.Layer.Id}: its button {button.Name} left off the bar: no module's code does its action {button.Action}");
        }
    }

    /// <summary>
    /// What is wrong with a status bar button, or null: its name (3 to 40 letters, digits and <c>_</c>, starting with a letter), its
    /// place and size (inside the bar's 640 x 139), its pictures' names (a file's name without a folder, letters, digits, <c>_</c>,
    /// <c>-</c> and <c>.</c>, up to 64), its hint (up to 120 characters, one line) and its action (<paramref name="known"/>).
    /// </summary>
    public static string? ButtonProblem(StatusBarButton button, Func<string, bool> known)
    {
        ArgumentNullException.ThrowIfNull(button);
        static bool Plain(string? s, int most, bool dots) => s is { Length: > 0 } && s.Length <= most && char.IsAsciiLetter(s[0])
            && s.All(c => char.IsAsciiLetterOrDigit(c) || c == '_' || (dots && c is '-' or '.'));
        if (!Plain(button.Name, 40, false) || button.Name.Length < 3)
            return $"its name '{button.Name}' must be 3 to 40 letters, digits and '_', starting with a letter";
        if (!Enum.IsDefined(button.Layout)) return $"{button.Name}: its layout {button.Layout} is not a status bar";
        if (button.Width is < 1 or > 128 || button.Height is < 1 or > 128)
            return $"{button.Name}: its size {button.Width} x {button.Height} must be 1 to 128 each way";
        if (button.X < 0 || button.Y < 0 || button.X + button.Width > 640 || button.Y + button.Height > 139)
            return $"{button.Name}: at {button.X}, {button.Y} it is not inside the bar (640 x 139)";
        foreach (var (what, picture) in new[] { ("picture", button.Picture), ("pressed picture", button.Pressed) })
            if ((what == "picture" || picture is not null) && !Plain(picture, 64, true))
                return $"{button.Name}: its {what} '{picture}' must be a file's name without a folder (letters, digits, '_', '-' and '.', up to 64)";
        if (button.Hint is { } hint && (hint.Length > 120 || hint.Any(char.IsControl)))
            return $"{button.Name}: its hint must be one line of up to 120 characters";
        if (button.Action is null || !known(button.Action))
            return $"{button.Name}: its action '{button.Action}' is neither one of Vitomir's interface actions nor one a module of this game provides";
        return null;
    }

    /// <summary>The modules' console commands, put on the developer console's table (a run's, made with it).</summary>
    public void AddCommands(IDictionary<string, Func<string[], string?>> table)
    {
        foreach (var (name, c) in commands)
        {
            if (table.ContainsKey(name)) { log($"mods: {c.By.Layer.Id}: its command {name} is one of the game's own: left out"); continue; }
            table[name] = words =>
            {
                if (game is null) return "not in a game";
                try { return c.Run(game, words); }               // the words after the command's name (DevConsole)
                catch (Exception e) when (e is not OutOfMemoryException) { return $"{c.By.Layer.Id}: {e.GetType().Name}: {e.Message}"; }
            };
        }
    }

    // ---- one module's view ----------------------------------------------------------------------------

    sealed class Loaded(ModHost host, PlayerModuleLayer layer) : IClassicSdk, IClassicEvents, IActionRegistry, ICommandRegistry, ISaveData, IInterfaceRegistry
    {
        public PlayerModuleLayer Layer { get; } = layer;
        public int ActionCount, CommandCount, ButtonCount, SaveVersion;
        public Func<IGame, string?>? SaveWrite;
        public Action<IGame, int, string>? SaveRead;
        public Action<IGame>? RunStarted, LevelLoaded, Tick;
        public Action? RunEnded;

        public string ModuleId => Layer.Id;
        public string Version => SdkVersion.Current;
        public string ModuleFolder => Layer.ModuleFolder;
        public void Log(string line) => host.log($"mod {Layer.Id}: {line}");
        public IClassicEvents Events => this;
        public IActionRegistry Actions => this;
        public ICommandRegistry Commands => this;
        public ISaveData SaveData => this;
        public IInterfaceRegistry Interface => this;
        public IGame? Game => host.game;

        event Action<IGame>? IClassicEvents.RunStarted { add => RunStarted += value; remove => RunStarted -= value; }
        event Action? IClassicEvents.RunEnded { add => RunEnded += value; remove => RunEnded -= value; }
        event Action<IGame>? IClassicEvents.LevelLoaded { add => LevelLoaded += value; remove => LevelLoaded -= value; }
        event Action<IGame>? IClassicEvents.Tick { add => Tick += value; remove => Tick -= value; }

        void IActionRegistry.Register(string name, Func<IGame, string> run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (!Layer.Provides.ContainsKey(name ?? ""))
                throw new ArgumentException($"the action '{name}' is not declared in {Layer.Id}'s module.json (provides.actions)", nameof(name));
            if (host.actions.ContainsKey(name!)) throw new ArgumentException($"the action '{name}' is registered already", nameof(name));
            host.actions[name!] = (this, run);
            ActionCount++;
        }

        void ICommandRegistry.Register(string name, string help, Func<IGame, IReadOnlyList<string>, string> run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (name is not { Length: >= 3 and <= 30 } || !char.IsAsciiLetterLower(name[0])
                || name.Any(c => !(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')))
                throw new ArgumentException($"a command's name is 3 to 30 lower-case letters, digits and '-', starting with a letter: '{name}'", nameof(name));
            if (host.commands.ContainsKey(name)) throw new ArgumentException($"the command '{name}' is registered already", nameof(name));
            host.commands[name] = (this, help ?? "", run);
            CommandCount++;
        }

        void IInterfaceRegistry.AddStatusBarButton(StatusBarButton button)
        {
            if (ButtonProblem(button, name => InterfaceActions.Find(name) is not null || host.declared.Contains(name)) is { } problem)
                throw new ArgumentException($"{Layer.Id}: {problem}", nameof(button));
            if (host.buttons.FirstOrDefault(b => b.Button.Layout == button.Layout && b.Button.Name.Equals(button.Name, StringComparison.OrdinalIgnoreCase)) is { By: { } by })
                throw new ArgumentException($"{Layer.Id}: the button {button.Name} is on that bar already ({by.Layer.Id}'s)", nameof(button));
            host.buttons.Add((this, button));
            ButtonCount++;
        }

        void ISaveData.Register(int version, Func<IGame, string?> save, Action<IGame, int, string> load)
        {
            ArgumentNullException.ThrowIfNull(save);
            ArgumentNullException.ThrowIfNull(load);
            if (SaveWrite is not null) throw new InvalidOperationException($"{Layer.Id} keeps a block in saves already (one registration a module)");
            (SaveVersion, SaveWrite, SaveRead) = (version, save, load);
        }
    }
}

/// <summary>The game as the modules see it (<see cref="IGame"/>): a read of the run's current place, made afresh each call.</summary>
sealed class GameView(Func<Location> here, Func<bool> network, Action<string> message) : IGame
{
    public string Level => here().Name;
    public bool NetworkGame => network();
    public IThing? Steered => here().Steered is { } s ? new ThingView(s) : null;
    public IReadOnlyList<IThing> Party => [.. here().PartyMembers().Select(t => (IThing)new ThingView(t))];
    public IEnumerable<IThing> Things => here().Things.Where(t => t.InWorld).Select(t => (IThing)new ThingView(t)).ToList();
    public IThing? Find(int guid) => here().Things.FirstOrDefault(t => t.Guid == guid && !t.Removed) is { } t ? new ThingView(t) : null;
    public void Message(string text) => message(text ?? "");
}

/// <summary>A thing as the modules see it (<see cref="IThing"/>): the engine's own, read through.</summary>
sealed class ThingView(WorldThing thing) : IThing
{
    public int Guid => thing.Guid;
    public string Template => thing.Template;
    public string Name => Vitomir.Engine.Diagnostics.Watch.Name(thing);
    public System.Numerics.Vector3 Position => thing.Position;
    public bool IsCharacter => thing.Actor is not null;
    public int Health => thing.Actor is { } a ? (int)MathF.Round(a.Health) : 0;
    public int MaxHealth => thing.Actor is { } a ? (int)MathF.Round(a.MaxHealth) : 0;
    public int Blood => thing.Actor is { } a ? (int)MathF.Round(a.Stat[(int)ActorStat.Blood]) : 0;
    public bool Dead => thing.Actor?.Dead == true;
    public bool InWorld => thing.InWorld;
    public override bool Equals(object? o) => o is ThingView v && v.Guid == Guid;
    public override int GetHashCode() => Guid;
}
