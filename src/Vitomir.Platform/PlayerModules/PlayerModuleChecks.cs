// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// The game's files with the player modules layered over the base game's, read as the engine reads its files (the later layer wins;
/// within a module, its loose files before its archives; then 1.1's), for the checks: which layer supplies each path, what is under it,
/// and a material's or texture's path found along 1.1's search path.
/// </summary>
public sealed class LayeredFiles : IDisposable
{
    /// <summary>The base game's layer index (below every module).</summary>
    public const int Base = -1;

    readonly GameInstall? install;
    readonly List<PlayerModule> modules;
    readonly List<Dictionary<string, ModuleFileRecord>> files = [];
    readonly Dictionary<string, NobArchive> archives = new(StringComparer.Ordinal);

    /// <param name="install">The base game's files (null when they aren't available, and then nothing is found under the modules).</param>
    /// <param name="order">The enabled modules, in load order.</param>
    public LayeredFiles(GameInstall? install, IReadOnlyList<PlayerModule> order)
    {
        this.install = install;
        modules = [.. order];
        foreach (var m in modules)
        {
            var map = new Dictionary<string, ModuleFileRecord>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in m.Record.Files.Where(f => f.In is null)) map.TryAdd(f.Path, f);
            foreach (var f in m.Record.Files.Where(f => f.In is not null)) map.TryAdd(f.Path, f);
            files.Add(map);
        }
    }

    public IReadOnlyList<PlayerModule> Modules => modules;

    /// <summary>Returns the module's files by their 1.1 paths.</summary>
    public IReadOnlyDictionary<string, ModuleFileRecord> FilesOf(int layer) => files[layer];

    /// <summary>Returns the top layer that has <paramref name="path"/> (a module's index, or <see cref="Base"/>), or null when none has it.</summary>
    public int? Owner(string path) => Below(path, modules.Count);

    /// <summary>Returns the highest layer below <paramref name="above"/> that has <paramref name="path"/>, or null.</summary>
    public int? Below(string path, int above)
    {
        path = Normal(path);
        for (int i = Math.Min(above, modules.Count) - 1; i >= 0; i--)
            if (files[i].ContainsKey(path)) return i;
        return install?.Exists(path) == true ? Base : null;
    }

    public bool Exists(string path) => Owner(path) is not null;

    /// <summary>Returns who a layer is, for a line: the module's id, or <c>1.1</c>.</summary>
    public string Name(int layer) => layer == Base ? "1.1" : modules[layer].Id;

    /// <summary>Returns the bytes of <paramref name="path"/> as layer <paramref name="layer"/> has it.</summary>
    public byte[]? Read(string path, int layer)
    {
        path = Normal(path);
        if (layer == Base) return install is not null && install.TryRead(path, out var d) ? d : null;
        if (!files[layer].TryGetValue(path, out var f)) return null;
        var m = modules[layer];
        if (f.In is null) return File.ReadAllBytes(Path.Combine(m.DataFolder, f.Path.Replace('/', Path.DirectorySeparatorChar)));
        string archive = Path.Combine(m.DataFolder, f.In);
        if (!archives.TryGetValue(archive, out var nob)) archives[archive] = nob = new NobArchive(archive);
        return nob.TryRead(path, out var bytes) ? bytes : null;
    }

    /// <summary>Returns the bytes of <paramref name="path"/> as the game reads it (from its top layer), or null.</summary>
    public byte[]? Read(string path) => Owner(path) is { } layer ? Read(path, layer) : null;

    /// <summary>Finds a material's or texture's path as 1.1 finds one named without a folder: its search path's folders, then the name alone.</summary>
    public string? AlongSearchPath(string name)
    {
        name = Normal(name);
        foreach (var dir in GameInstall.MaterialSearchPath)
            if (Exists(dir + "/" + name)) return dir + "/" + name;
        return Exists(name) ? name : null;
    }

    /// <summary>Finds a file by its name alone in any layer, the top first (the engine's last way to find a texture), or returns null.</summary>
    public string? ByFileName(string fileName)
    {
        for (int i = modules.Count - 1; i >= 0; i--)
            foreach (var p in files[i].Keys)
                if (Path.GetFileName(p).Equals(fileName, StringComparison.OrdinalIgnoreCase)) return p;
        return install?.FindByFileName(fileName);
    }

    /// <summary>Returns the base game's paths under <paramref name="folder"/>.</summary>
    public IReadOnlyList<string> BaseList(string folder) => install?.List(folder) ?? [];

    static string Normal(string path) => path.Replace('\\', '/').TrimStart('/');

    public void Dispose()
    {
        foreach (var a in archives.Values) a.Dispose();
        archives.Clear();
    }
}

/// <summary>
/// Checks the enabled modules together (each problem is a line naming the module, the file and what to do;
/// <see cref="PlayerModuleProblem"/>). Errors refuse the start: a file that didn't decode at its import, or a module's model whose
/// material or texture is found nowhere after layering. Warnings are accepted by the player once for the combination: two modules
/// replacing the same file (which one wins, by order); <b>made for</b>: a texture a module supplies that another module's model uses,
/// when the texture was made for another base (its <c>madeFor</c>, or inferred: a module that ships no model using a texture of 1.1's
/// that it replaces made it for 1.1's model), unless its author says it fits (<c>fits</c>); a replacement texture of a different shape
/// (aspect ratio) from the one it replaces; a replacement without the alpha that the one it replaces uses, where the material needs it
/// (masked or translucent); and a module whose <c>kind</c> says less than its files are. The resolution's problems
/// (<see cref="PlayerModuleResolver"/>) come first.
/// </summary>
public static class PlayerModuleChecks
{
    /// <summary>Returns whether a module's movie takes 1.1's out: empty, or not a Bink movie (an older import recorded the latter as a problem).</summary>
    public static bool IsBlankedFilm(ModuleFileRecord f) =>
        f.Path.EndsWith(".bik", StringComparison.OrdinalIgnoreCase)
        && (f.Empty == true || f.NotFilm == true || f.Problem?.StartsWith("cannot be read as a Bink film", StringComparison.Ordinal) == true);

    /// <summary>Returns whether a file didn't decode at its import (an error at every check), apart from a blanked movie.</summary>
    public static bool DoesNotRead(ModuleFileRecord f) => f.Problem is not null && !IsBlankedFilm(f);

    /// <summary>
    /// Returns whether a texture can't be read (a warning): 1.1 draws nothing of a picture it can't read and plays on, so the parts that use
    /// it are drawn with no texture, as they are for a texture found nowhere (Maps of the Ages' CotD_Marble_04.tga is 8 KB with no picture
    /// at all). Anything else that can't be read stops the start (<see cref="Blocks"/>).
    /// </summary>
    public static bool IsUnreadTexture(ModuleFileRecord f) =>
        DoesNotRead(f) && Path.GetExtension(f.Path).ToLowerInvariant() is ".tga" or ".bmp" or ".jpg" or ".jpeg" or ".dds";

    /// <summary>Returns whether a file can't be read and stops the game's start while its module is enabled (every kind except a texture).</summary>
    public static bool Blocks(ModuleFileRecord f) => DoesNotRead(f) && !IsUnreadTexture(f);

    public static IReadOnlyList<PlayerModuleProblem> Run(GameInstall? install, IReadOnlyList<PlayerModule> order, CancellationToken cancel = default)
    {
        var problems = new List<PlayerModuleProblem>();
        if (order.Count == 0) return problems;
        using var layers = new LayeredFiles(install, order);

        // ---- each module's own: what didn't decode, and a declared kind that is less than its files are -----------------------------
        foreach (var m in order)
        {
            // A movie taken out (empty, or not a Bink movie: a blanked one) is a note; an older import's record called the latter a problem.
            foreach (var f in m.Record.Files.Where(IsBlankedFilm))
                problems.Add(new(ProblemLevel.Note, m.Id, f.Path,
                    $"{(f.Empty == true ? "it is an empty film" : "it is not a film")}: it takes 1.1's film out, so the game skips it", "") { Kind = "film-out" });
            var broken = m.Record.Files.Where(Blocks).ToList();
            foreach (var f in broken)
                problems.Add(new(ProblemLevel.Error, m.Id, f.Path, $"{PackFiles.What(f.Path)} that {f.Problem}",
                    "the pack's file is damaged or not of 1.1's format: get the pack again, or turn the module off") { Kind = "decode" });
            var pictures = m.Record.Files.Where(IsUnreadTexture).Select(f => f.Path).ToList();
            if (pictures.Count > 0)
                problems.Add(new(ProblemLevel.Warning, m.Id, pictures[0],
                    $"{Count(pictures.Count, "texture")} that cannot be read as {(pictures.Count == 1 ? "a picture" : "pictures")}: the parts that use "
                    + $"{(pictures.Count == 1 ? "it" : "them")} are drawn with no texture, as 1.1 draws them",
                    "accept it if the game looks right; the pack may be damaged: get it again") { Kind = "decode-texture", Files = pictures });
            if (m.Manifest.Kind is { } said && (m.Kinds & ~said) != 0)
                problems.Add(new(ProblemLevel.Warning, m.Id, PlayerModuleManifest.FileName,
                    $"it says it is {PackKindWords.Words(said)}, and its files are {PackKindWords.Words(m.Kinds)}" + (m.Rules ? ": it is taken as a rules module (every player of a network game needs it)" : ""),
                    "its files decide; its author can say so in its module.json") { Kind = "kind" });
        }

        // ---- interface actions: each on the list, on an element of a status bar, and not one of 1.1's own ------------------------------
        problems.AddRange(Actions(layers, order));

        // ---- a game's own saves folder and chronicle: one enabled module may choose each, and its chronicle must be there ------------
        problems.AddRange(SavesAndChronicle(layers, order, install is not null));

        // ---- two modules replacing one file ------------------------------------------------------------------------------------------
        for (int b = 1; b < order.Count; b++)
            for (int a = 0; a < b; a++)
            {
                var both = layers.FilesOf(b).Keys.Where(p => TextPatch.Patched(p) is null && layers.FilesOf(a).ContainsKey(p))
                                 .Order(StringComparer.OrdinalIgnoreCase).ToList();
                if (both.Count == 0) continue;
                problems.Add(new(ProblemLevel.Warning, order[b].Id, both[0],
                    $"{order[a].Id} and {order[b].Id} both give {Count(both.Count, "file")}: {order[b].Id}'s {(both.Count == 1 ? "is" : "are")} used, as it loads later",
                    $"to use {order[a].Id}'s, put it after {order[b].Id} (module-order)") { Kind = "overlap", Files = both });
            }

        // ---- patches: two modules changing one entry, and a patch that a later module's whole file replaces (OverrideReport) ----------
        problems.AddRange(Patches(layers, order, cancel));

        cancel.ThrowIfCancellationRequested();
        var textures = new TextureFacts(layers);

        // ---- models: their materials and textures found, and the textures made for them --------------------------------------------
        var madeFor = new Dictionary<(int Texture, int Model), List<string>>();
        for (int i = 0; i < order.Count; i++)
        {
            var missing = new List<string>();
            foreach (var model in layers.FilesOf(i).Values.Where(f => f.Path.EndsWith(".nod", StringComparison.OrdinalIgnoreCase) && f.Problem is null))
            {
                cancel.ThrowIfCancellationRequested();
                if (layers.Owner(model.Path) != i) continue;                                   // a later module's model is used instead
                var uses = TexturesOf(layers, model.Materials ?? [], out var notFound);
                if (notFound.Count > 0 && install is not null && install.TryRead(model.Path, out var original))
                {
                    // When 1.1's own model at that path is missing the same material, the gap is 1.1's, not the module's.
                    try
                    {
                        using var baseOnly = new LayeredFiles(install, []);
                        TexturesOf(baseOnly, NodModel.Read(original).Materials, out var baseMissing);
                        notFound.RemoveAll(baseMissing.Contains);
                    }
                    catch (Exception e) when (e is not OutOfMemoryException) { }
                }
                missing.AddRange(notFound.Select(n => $"{model.Path} ({n})"));
                foreach (var texture in uses)
                {
                    if (layers.Owner(texture) is not { } t || t == i || t == LayeredFiles.Base) continue;
                    var maker = order[t];
                    if (maker.Manifest.FitsWith(order[i].Id, texture)) continue;
                    if (maker.Manifest.MadeFor is { } bases && bases.Contains(order[i].Id)) continue;
                    if (!madeFor.TryGetValue((t, i), out var list)) madeFor[(t, i)] = list = [];
                    list.Add($"{texture} ({Path.GetFileName(model.Path)})");
                }
            }
            if (missing.Count > 0)
                // A warning, not an error: a whole pack's own slip (a material named vane10 for its vane010.tga) can't be told apart from a pack
                // missing files, and 1.1 plays both, drawing those parts with no texture. [Q167]
                problems.Add(new(ProblemLevel.Warning, order[i].Id, missing[0],
                    $"{Count(missing.Count, "model")} {(missing.Count == 1 ? "uses a material or texture" : "use materials or textures")} found nowhere, in 1.1's files or the enabled modules (named in brackets)",
                    "those parts are drawn with no texture, as 1.1 draws them: the pack may be missing files, need another module on, or name them wrongly itself") { Kind = "missing", Files = missing });
        }
        foreach (var ((t, i), list) in madeFor.OrderBy(k => k.Key.Texture).ThenBy(k => k.Key.Model))
        {
            var maker = order[t];
            string basis = maker.Manifest.MadeFor is { Count: > 0 } said && !said.Contains(AssetId.OneOne)
                ? $"{string.Join(" and ", said)}'s models" : "1.1's models";
            var first = list[0];
            string texture = first[..first.IndexOf(' ')], model = first[(first.IndexOf('(') + 1)..^1];
            problems.Add(new(ProblemLevel.Warning, maker.Id, first,
                list.Count == 1
                    ? $"{maker.Id}'s {texture} was made for {(basis == "1.1's models" ? "1.1's " + model : basis)}, but {order[i].Id} replaces {model}: the picture may not fit the model"
                    : $"{maker.Id}'s textures ({list.Count}) were made for {basis}, but {order[i].Id} replaces the models that use them: the pictures may not fit the models",
                $"if they fit, {maker.Id}'s author can say so (\"fits\": {{\"{order[i].Id}\": [...]}} in its module.json); else turn one of them off")
                { Kind = "made-for", Files = list });
        }

        // ---- replacement textures: their shape and their alpha --------------------------------------------------------------------
        for (int i = 0; i < order.Count; i++)
        {
            var shape = new List<string>();
            var alpha = new List<string>();
            foreach (var f in layers.FilesOf(i).Values.Where(f => f.Width is > 0 && f.Height is > 0))
            {
                cancel.ThrowIfCancellationRequested();
                if (layers.Below(f.Path, i) is not { } under) continue;                            // a texture of its own, replacing nothing
                if (textures.Of(f.Path, under) is not { } old) continue;
                if ((long)f.Width!.Value * old.Height != (long)f.Height!.Value * old.Width)
                    shape.Add($"{f.Path} ({f.Width}x{f.Height} over {old.Width}x{old.Height})");
                if (f.AlphaUsed != true && textures.AlphaUsed(f.Path, under) && textures.NeedsAlpha(f.Path))
                    alpha.Add(f.Path);
            }
            if (shape.Count > 0)
                problems.Add(new(ProblemLevel.Warning, order[i].Id, shape[0],
                    $"{Count(shape.Count, "texture")} of another shape (aspect ratio) than the {(shape.Count == 1 ? "one it replaces" : "ones they replace")}: a model's or a wall's picture may be stretched",
                    "accept it if the game looks right; else turn the module off") { Kind = "aspect", Files = shape });
            if (alpha.Count > 0)
                problems.Add(new(ProblemLevel.Warning, order[i].Id, alpha[0],
                    $"{Count(alpha.Count, "texture")} without the alpha (transparency) the {(alpha.Count == 1 ? "one it replaces uses" : "ones they replace use")}, where the material is masked or translucent: those parts will be solid",
                    "accept it if the game looks right; else turn the module off") { Kind = "alpha", Files = alpha });
        }
        return problems;
    }

    /// <summary>
    /// Checks the interface bindings. An action that isn't on Vitomir's list (<see cref="InterfaceActions"/>) is an error, and the module is
    /// refused until it is fixed. A binding of an element that 1.1's status bars have is a note (the element keeps 1.1's behavior). An
    /// element that no status bar layout of the game has (after layering) is a note (the binding does nothing in this release). Two modules
    /// binding one element is a note (the later one's binding is used).
    /// </summary>
    static IEnumerable<PlayerModuleProblem> Actions(LayeredFiles layers, IReadOnlyList<PlayerModule> order)
    {
        if (!order.Any(m => m.Manifest.Actions.Count > 0)) yield break;
        var barElements = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var layout in InterfaceActions.BarLayouts)
            if (layers.Read(layout) is { } bytes)
                try { foreach (var e in NuiPane.Read(bytes, layout).Elements) barElements.Add(e.Name); }
                catch (Exception e) when (e is FormatException or InvalidDataException or ArgumentException) { }
        var boundBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // The actions the game's modules' code provides (since 1.2.0, the module SDK): any module in the game may bind to them.
        var provided = new Dictionary<string, InterfaceAction>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in order)
            foreach (var (name, action) in m.Manifest.Provides) provided.TryAdd(name, action);
        foreach (var m in order)
            foreach (var (element, name) in m.Manifest.Actions)
            {
                if (InterfaceActions.Find(name, provided) is null)
                {
                    yield return new(ProblemLevel.Error, m.Id, PlayerModuleManifest.FileName,
                        $"it binds the element {element} to \"{name}\", which is neither one of Vitomir's interface actions ({string.Join(", ", InterfaceActions.All.Select(a => a.Name))}) "
                        + $"nor one a module of this game provides{(provided.Count > 0 ? $" ({string.Join(", ", provided.Keys)})" : "")}",
                        "its author can bind it to one of those, or add the module that provides it; else turn the module off") { Kind = "action" };
                    continue;
                }
                if (InterfaceActions.OneOneBarElements.Contains(element))
                {
                    yield return new(ProblemLevel.Note, m.Id, PlayerModuleManifest.FileName,
                        $"{element} is one of 1.1's own status bar elements: it keeps 1.1's behaviour, and its binding to {name} is not used", "") { Kind = "action" };
                    continue;
                }
                if (!barElements.Contains(element))
                    yield return new(ProblemLevel.Note, m.Id, PlayerModuleManifest.FileName,
                        $"no status bar layout of the game with these modules has an element {element}: its binding to {name} does nothing", "") { Kind = "action" };
                if (boundBy.TryGetValue(element, out var earlier))
                    yield return new(ProblemLevel.Note, m.Id, PlayerModuleManifest.FileName,
                        $"{earlier} binds {element} too: {m.Id}'s binding ({name}) is used, as it loads later", "") { Kind = "action" };
                boundBy[element] = m.Id;
            }
    }

    /// <summary>
    /// Finds patch clashes: two modules' patches changing one entry (the same key, or a section or record one of them takes out), where the
    /// later one's patch is used; and a module's patch of a file that a later module supplies whole, which replaces it with the rest of the
    /// file. One warning per pair of modules, naming every entry. [Q164]
    /// </summary>
    static IEnumerable<PlayerModuleProblem> Patches(LayeredFiles layers, IReadOnlyList<PlayerModule> order, CancellationToken cancel)
    {
        var report = OverrideReport.Of(layers, cancel);
        var index = order.Select((m, i) => (m.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        var pairs = new SortedDictionary<(int A, int B), List<string>>();
        var replaced = new SortedDictionary<(int A, int B), SortedSet<string>>();
        foreach (var line in report.Lines.Where(l => l.Entry is not null))
        {
            var used = line.Steps.Where(s => s.Patch && s.Used).Select(s => index[s.Source]).Distinct().Order().ToList();
            for (int x = 0; x < used.Count; x++)
                for (int y = x + 1; y < used.Count; y++)
                {
                    if (!pairs.TryGetValue((used[x], used[y]), out var list)) pairs[(used[x], used[y])] = list = [];
                    list.Add($"{line.Path} {line.Entry}");
                }
            if (line.Steps.FirstOrDefault(s => !s.Patch && s.Source != OverrideReport.Base) is { } under)
                foreach (var lost in line.Steps.Where(s => s.Patch && !s.Used).Select(s => index[s.Source]).Distinct())
                {
                    if (!replaced.TryGetValue((lost, index[under.Source]), out var files)) replaced[(lost, index[under.Source])] = files = new(StringComparer.OrdinalIgnoreCase);
                    files.Add(line.Path);
                }
        }
        foreach (var ((a, b), entries) in pairs)
            yield return new(ProblemLevel.Warning, order[b].Id, entries[0],
                $"{order[a].Id} and {order[b].Id} both change {(entries.Count == 1 ? "1 entry" : entries.Count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " entries")} of the same files: {order[b].Id}'s {(entries.Count == 1 ? "is" : "are")} used, as it loads later",
                $"to use {order[a].Id}'s, put it after {order[b].Id} (module-order; module-overrides lists every one)") { Kind = "patch-clash", Files = entries };
        foreach (var ((a, b), files) in replaced)
            yield return new(ProblemLevel.Warning, order[a].Id, files.First(),
                $"{order[b].Id} gives {(files.Count == 1 ? "a file" : Count(files.Count, "file"))} whole that {order[a].Id} patches, and loads after it: {order[a].Id}'s changes to {(files.Count == 1 ? "it" : "them")} are not used",
                $"to keep them, put {order[a].Id} after {order[b].Id} (module-order)") { Kind = "patch-replaced", Files = [.. files] };
    }

    static string Count(int n, string what) => n == 1 ? $"1 {what}" : $"{n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} {what}s";

    /// <summary>
    /// Checks the saves folder and the chronicle the enabled modules choose (<see cref="PlayerModuleManifest.Saves"/>,
    /// <see cref="PlayerModuleManifest.Chronicle"/>). A game keeps one saves folder and starts one chronicle, so two enabled modules choosing
    /// either is an error, naming both; a chronicle that neither an enabled module nor the base game has (looked for when the base game's
    /// files are available) is an error too.
    /// </summary>
    static IEnumerable<PlayerModuleProblem> SavesAndChronicle(LayeredFiles layers, IReadOnlyList<PlayerModule> order, bool baseKnown)
    {
        var saving = order.Where(m => m.Manifest.Saves is not null).ToList();
        if (saving.Count > 1)
            yield return new(ProblemLevel.Error, saving[1].Id, PlayerModuleManifest.FileName,
                $"{string.Join(" and ", saving.Select(m => $"{m.Id} (saves in {m.Manifest.Saves})"))} each keep their saves in a folder of their own; a game keeps one",
                "turn all but one of them off (they are not meant to be played together)") { Kind = "saves" };
        var starting = order.Where(m => m.Manifest.Chronicle is not null).ToList();
        if (starting.Count > 1)
            yield return new(ProblemLevel.Error, starting[1].Id, PlayerModuleManifest.FileName,
                $"{string.Join(" and ", starting.Select(m => $"{m.Id} (the chronicle {m.Manifest.Chronicle})"))} each start a new game in a chronicle of their own; a game starts one",
                "turn all but one of them off (they are not meant to be played together)") { Kind = "chronicle" };
        foreach (var m in starting)
            if (baseKnown && m.Manifest.ChroniclePath is { } path && !layers.Exists(path))
                yield return new(ProblemLevel.Error, m.Id, PlayerModuleManifest.FileName,
                    $"it starts a new game in the chronicle {m.Manifest.Chronicle}, which neither it, a module on nor the base game has ({path})",
                    "its author names a chronicle it carries in its module.json") { Kind = "chronicle" };
    }

    /// <summary>
    /// Returns the texture paths a model's materials use, found as the engine finds them: each material's <c>.nam</c>, or else its
    /// <c>.tga</c>, along 1.1's search path; a material's textures along the search path, then in the material's folder, then by name in
    /// any layer. Names for which neither is found are put in <paramref name="notFound"/>.
    /// </summary>
    public static IReadOnlyCollection<string> TexturesOf(LayeredFiles layers, IEnumerable<string> materials, out List<string> notFound)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        notFound = [];
        foreach (var material in materials.Where(m => m.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (layers.AlongSearchPath(material + ".nam") is { } nam)
            {
                NamMaterial parsed;
                try { parsed = NamMaterial.Read(layers.Read(nam) ?? [], nam); }
                catch (Exception e) when (e is not OutOfMemoryException) { continue; }
                string folder = nam[..(nam.LastIndexOf('/') + 1)];
                foreach (var t in Named(parsed))
                {
                    string name = t.Contains('.') ? t : t + ".tga";
                    if ((layers.AlongSearchPath(name) ?? (layers.Exists(folder + name) ? folder + name : null) ?? layers.ByFileName(Path.GetFileName(name))) is { } path)
                        found.Add(path);
                    else notFound.Add(name);
                }
            }
            else if (layers.AlongSearchPath(material + ".tga") is { } tga) found.Add(tga);
            else notFound.Add(material);
        }
        return found;
    }

    /// <summary>Returns a material's textures: its frames, its passes' textures (except the light maps), its glow and its detail.</summary>
    internal static IEnumerable<string> Named(NamMaterial nam) =>
        nam.Textures.Concat(nam.Passes.Select(p => p.Texture)).Concat(new[] { nam.Glow, nam.Detail }.OfType<string>())
           .Where(t => t.Length > 0 && !t.StartsWith('$')).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>What the checks learn about the textures under the modules' (their size and alpha) and the materials that use them, each once.</summary>
    sealed class TextureFacts(LayeredFiles layers)
    {
        readonly Dictionary<(string, int), (int Width, int Height, int Bits)?> headers = [];
        readonly Dictionary<(string, int), bool> alphaUsed = [];
        Dictionary<string, List<NamMaterial>>? byTexture;

        public (int Width, int Height, int Bits)? Of(string path, int layer)
        {
            if (headers.TryGetValue((path, layer), out var known)) return known;
            (int, int, int)? header = null;
            if (layer != LayeredFiles.Base && layers.FilesOf(layer).TryGetValue(path, out var f) && f.Width is { } w && f.Height is { } h)
                header = (w, h, f.Alpha == true ? 32 : 24);
            else if (layers.Read(path, layer) is { Length: >= 18 } data)
                header = (data[12] | data[13] << 8, data[14] | data[15] << 8, data[16]);
            return headers[(path, layer)] = header is { Item1: > 0, Item2: > 0 } ? header : null;
        }

        public bool AlphaUsed(string path, int layer)
        {
            if (alphaUsed.TryGetValue((path, layer), out var known)) return known;
            bool used = false;
            if (layer != LayeredFiles.Base && layers.FilesOf(layer).TryGetValue(path, out var f)) used = f.AlphaUsed == true;
            else if (Of(path, layer) is { Bits: 32 } && layers.Read(path, layer) is { } data)
                try
                {
                    var image = TgaImage.Read(data, path);
                    for (int i = 3; i < image.Rgba.Length && !used; i += 4) used = image.Rgba[i] != 255;
                }
                catch (Exception e) when (e is not OutOfMemoryException) { }
            return alphaUsed[(path, layer)] = used;
        }

        /// <summary>
        /// Returns whether a material that draws <paramref name="path"/> needs its alpha: one that is masked, or that draws it as its first
        /// picture blended by its alpha (the engine blends a picture with alpha that no <c>.nam</c> makes additive). A texture that no material
        /// names is drawn as a plain material of its own, blended by its alpha. Only when every material naming it is additive or subtractive
        /// is its alpha not needed.
        /// </summary>
        public bool NeedsAlpha(string path)
        {
            byTexture ??= Index();
            if (!byTexture.TryGetValue(Path.GetFileName(path), out var using_)) return true;
            return using_.Any(n => n.Masked || !(n.AddBlend || n.SubBlend));
        }

        Dictionary<string, List<NamMaterial>> Index()
        {
            var index = new Dictionary<string, List<NamMaterial>>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var all = new List<string>();
            for (int i = 0; i < layers.Modules.Count; i++) all.AddRange(layers.FilesOf(i).Keys);
            all.AddRange(BaseMaterials());
            foreach (var nam in all.Where(p => p.EndsWith(".nam", StringComparison.OrdinalIgnoreCase)))
            {
                if (!seen.Add(nam) || layers.Read(nam) is not { } data) continue;
                NamMaterial parsed;
                try { parsed = NamMaterial.Read(data, nam); }
                catch (Exception e) when (e is not OutOfMemoryException) { continue; }
                foreach (var t in Named(parsed))
                {
                    string name = Path.GetFileName(t.Contains('.') ? t : t + ".tga");
                    if (!index.TryGetValue(name, out var list)) index[name] = list = [];
                    list.Add(parsed);
                }
            }
            return index;
        }

        IEnumerable<string> BaseMaterials() => layers.BaseList("");
    }
}
