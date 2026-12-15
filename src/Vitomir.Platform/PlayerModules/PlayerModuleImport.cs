// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SharpCompress.Common;
using Vitomir.Formats;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Setup;

namespace Vitomir.Platform.PlayerModules;

/// <summary>What an import of a pack is asked to do.</summary>
public sealed record ModuleImportOptions
{
    /// <summary>The id to give a bare pack (otherwise made from its name); an authored module's id is its manifest's.</summary>
    public string? Id { get; init; }
    /// <summary>Whether to replace a module of that id that came from another source.</summary>
    public bool Replace { get; init; }
    /// <summary>
    /// Whether to accept a module that carries code (since 1.2.0, the module SDK). Without it, such a pack is refused as
    /// <see cref="ModuleRefusal.CarriesCode"/> before anything is copied, so that the player is asked first (the launcher's question, or
    /// the command line's <c>--allow-code</c>).
    /// </summary>
    public bool AllowCode { get; init; }
    /// <summary>1.1's own spelling of each path (lower case in, 1.1's spelling out), from the base game's files, when they are available.</summary>
    public IReadOnlyDictionary<string, string>? BaseSpelling { get; init; }
    /// <summary>The program's version line, for the record.</summary>
    public string By { get; init; } = "";
    public IProgress<SetupProgress>? Progress { get; init; }
    /// <summary>The recognized files whose bindings a bare pack's manifest gets (<see cref="RecognisedPacks.All"/>, or a test's own).</summary>
    public IReadOnlyList<RecognisedFile>? Recognised { get; init; }
}

/// <summary>Why an import was refused, for a caller that handles one refusal in its own way (the launcher's Replace question).</summary>
public enum ModuleRefusal
{
    /// <summary>Not refused.</summary>
    None,
    /// <summary>Any other reason: <see cref="ModuleImportReport.Refusal"/> gives it.</summary>
    Other,
    /// <summary>
    /// A module of the same id is already in the user folder, imported from another source, and <see cref="ModuleImportOptions.Replace"/>
    /// wasn't requested (<see cref="ModuleImportReport.There"/> is that module).
    /// </summary>
    AlreadyThere,
    /// <summary>
    /// The pack carries code (its <c>module.json</c>'s <c>code</c>) and <see cref="ModuleImportOptions.AllowCode"/> wasn't given: nothing
    /// is written. Code runs with the player's rights, so it is accepted only when the player says so.
    /// </summary>
    CarriesCode,
}

/// <summary>What an import did: the module (null when refused, with <see cref="Refusal"/>), what was left out and why, and what was copied.</summary>
public sealed record ModuleImportReport(
    PlayerModule? Module, string? Refusal, IReadOnlyList<ModuleLeftOut> LeftOut, int Copied, int Kept, long Bytes, IReadOnlyList<string> Notes)
{
    public bool Accepted => Module is not null;

    /// <summary>Why it was refused (<see cref="ModuleRefusal.None"/> when it wasn't); <see cref="Refusal"/> has the words.</summary>
    public ModuleRefusal Reason { get; init; } = Module is null ? ModuleRefusal.Other : ModuleRefusal.None;

    /// <summary>The module of that id the user folder had before this import (for a refusal, or the one an update or a replace took over), or null.</summary>
    public PlayerModule? There { get; init; }

    /// <summary>The pack's own manifest when it was refused as <see cref="ModuleRefusal.CarriesCode"/> (its name and its code, for the question), or null.</summary>
    public PlayerModuleManifest? Asking { get; init; }

    /// <summary>
    /// The data files the import removed from the module's copy (by their paths under its <c>Data\</c>): files from an earlier import that
    /// this pack no longer has, and any put there by hand. Its <c>Documents\</c> is made to match the pack too. The pack itself is never
    /// touched.
    /// </summary>
    public IReadOnlyList<string> Removed { get; init; } = [];
}

/// <summary>
/// Imports a pack into a player module (<c>vitomir-platform --setup module-add &lt;path&gt;</c>) from a folder, a zip or a <c>.nob</c>.
/// Its files are read by their 1.1 paths (ignoring case; the pack's top folders are matched to 1.1's own, <c>materials</c>, <c>3d</c>,
/// <c>UI</c>, <c>Strings</c>, <c>Video</c>, …, wherever in the pack they start, so a JSGME <c>MODS\&lt;name&gt;\</c> layout or a zip's
/// wrapping folder is found), copied into the module's folder in the user data and hashed, and the manifest is written: the pack's own
/// (<c>module.json</c> next to a <c>Data\</c> folder, for an authored module) or, for a bare pack, one made from its name (version
/// 0.0.0, made for 1.1's models). Script code and program files are refused and listed, each with what it was for when that is known;
/// files that are neither (readmes, settings) are kept aside in <c>Documents\</c> and never read by the game.
/// <para>As in the 1.1 import, each file is copied to a <c>.partial</c> next to its place, with its SHA-256 taken as it is read, moved
/// in once whole, then read back and hashed again. A journal of the finished files lets a stopped import continue where it stopped,
/// and the record (<see cref="ModuleRecord"/>) is written last. Each data file of a kind Vitomir reads is decoded as it is recorded,
/// and anything that doesn't decode is kept in the record as the module's error.</para>
/// </summary>
public static class PlayerModuleImport
{
    /// <summary>The journal of the files copied so far, in a module's folder while its import runs.</summary>
    public const string JournalName = "import-journal.tsv";

    /// <summary>Imports <paramref name="source"/> into a module folder under <paramref name="store"/>.</summary>
    public static ModuleImportReport Run(string source, string store, ModuleImportOptions options, CancellationToken cancel = default)
    {
        var notes = new List<string>();
        if (File.Exists(source) && !source.EndsWith(".nob", StringComparison.OrdinalIgnoreCase) && !source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            string? installer = null;
            try { if (Installers.Readable(source) is null) installer = Installers.Kind(source); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (installer is not null) return Refused($"{Path.GetFileName(source)} is {installer}. {Installers.Why}");
        }
        PackSource pack;
        try { pack = PackSource.From(source); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException
                                       or SharpCompress.Common.ArchiveException or KeyNotFoundException or IndexOutOfRangeException or ArgumentException)
        {
            return Refused($"{source} cannot be read as a folder, a zip, a .nob or an installer Vitomir reads: {e.Message}");
        }
        using (pack)
        {
            // ---- where the pack's data starts, and whether it is an authored module --------------------------------------------------
            var plan = new List<Item>();
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var leftOut = new List<ModuleLeftOut>();
            PlayerModuleManifest? authored = null;
            string? codeRefused = null;
            byte[]? authoredBytes = null;
            string root, layout = "";
            HashSet<string>? scriptWords = null;                         // NamedByScripts' words, read once when first asked
            string? rootName;
            bool aor = false;
            var manifests = pack.Files.Where(f => Path.GetFileName(f.Path).Equals(PlayerModuleManifest.FileName, StringComparison.OrdinalIgnoreCase)
                                                  && f.Path.Count(c => c == '/') <= 1).ToList();
            if (manifests.Count == 1 && (manifests[0].Path.IndexOf('/') is var slash and >= 0
                    ? pack.Files.All(f => f.Path.StartsWith(manifests[0].Path[..(slash + 1)], StringComparison.Ordinal))
                    : true))
            {
                root = manifests[0].Path[..(manifests[0].Path.LastIndexOf('/') + 1)];
                using (var s = pack.Open(manifests[0].Path)) { var m = new MemoryStream(); s.CopyTo(m); authoredBytes = m.ToArray(); }
                var problems = new List<string>();
                authored = PlayerModuleManifest.Parse(Encoding.UTF8.GetString(authoredBytes), PlayerModuleManifest.FileName, problems);
                if (authored is null) return Refused($"its {PlayerModuleManifest.FileName} is not a player module's: {string.Join("; ", problems)}");
                if (options.Id is { } asked && asked != authored.Id)
                    return Refused($"it is the module {authored.Id} (its {PlayerModuleManifest.FileName} says so); an authored module keeps its own id");
                rootName = authored.Id;
                string data = root + PlayerModule.DataFolderName + "/";
                string bin = root + ModuleCode.Folder + "/";
                string scripts = root + PlayerModule.ScriptsFolderName + "/", scriptFiles = root + PlayerModule.ScriptFilesFolderName + "/";
                foreach (var (path, size) in pack.Files)
                {
                    if (path == manifests[0].Path) continue;
                    if (path.StartsWith(data, StringComparison.OrdinalIgnoreCase)) AddData(path, path[data.Length..], size);
                    else if (authored.Code is not null && path.StartsWith(bin, StringComparison.OrdinalIgnoreCase)) AddCode(path, path[root.Length..], size);
                    else if (path.StartsWith(scripts, StringComparison.OrdinalIgnoreCase)) AddScript(path, path[root.Length..], size);
                    else if (path.StartsWith(scriptFiles, StringComparison.OrdinalIgnoreCase)) AddScriptFile(path, path[root.Length..], size);
                    else Document(path, size, "beside the module's Data folder");
                }
                if (authored.Code is { } declared)
                {
                    if (codeRefused is { } why) return Refused(why);
                    if (!plan.Any(p => p.Code && p.Target.Equals(declared.Assembly, StringComparison.OrdinalIgnoreCase)))
                        return Refused($"its {PlayerModuleManifest.FileName} names the assembly {declared.Assembly}, which it does not have");
                    notes.Add($"it carries code ({declared.Assembly}, built for the module SDK {declared.Sdk}): code runs with your rights on this PC, "
                              + "so add only modules from people you trust; everybody in a network game needs the same code");
                }
                if (plan.Count(p => p.Script) is > 0 and var scriptCount)
                    notes.Add($"it carries scripts ({scriptCount} in its {PlayerModule.ScriptsFolderName} folder), which run in Vitomir's script sandbox: "
                              + $"they may open files only in its own folders (what it ships in its {PlayerModule.ScriptFilesFolderName} folder, and what they write, kept apart); "
                              + "everybody in a network game needs the same");
            }
            else
            {
                var packFiles = pack.Files.ToList();
                // What the packer's own system left behind (a Mac's __MACOSX folder and .DS_Store, AppleDouble ._ files, Windows' Thumbs.db and
                // desktop.ini) isn't the mod's, so it is passed over and reported once (some mods' zips were packed on a Mac).
                int litter = packFiles.RemoveAll(f => PackFiles.IsSystemLitter(f.Path));
                if (litter > 0)
                    notes.Add($"{(litter == 1 ? "1 file" : $"{litter:N0} files")} its packer's own system left (a Mac's __MACOSX and .DS_Store, "
                              + "Windows' Thumbs.db and desktop.ini) passed over: not the mod's");
                // A copy of 1.1 that a mod was installed into: only what isn't 1.1's own belongs to the mod. [Q157]
                if (pack.Kind == "folder" && packFiles.Any(f => f.Path.Equals("Resource.nob", StringComparison.OrdinalIgnoreCase)))
                {
                    var (mods, own, install) = Sift(pack, packFiles, cancel);
                    if (mods.Count == 0)
                        return Refused($"it is a copy of 1.1 with nothing in it that is not 1.1's own ({own:N0} of 1.1's files, {install:N0} of the install's own): nothing to import");
                    notes.Add($"it is a copy of 1.1 with a mod installed into it: {own:N0} of its files are 1.1's own and {install:N0} the install's "
                              + "(its program, its saves, its store's files), all left as they are; the rest is the mod's");
                    packFiles = mods;
                }
                // 1.1's -user switch: the folder a start line names holds the mod's own files, which take precedence over the rest of the pack. [Q158]
                string? user = null;
                var lines = pack.StartLines.Select(l => (Where: "its shortcut", Text: Encoding.Latin1.GetBytes(l))).ToList();
                foreach (var (path, size) in packFiles.Where(f => Installers.IsStartLine(f.Path) && f.Size < 1 << 20))
                    using (var s0 = pack.Open(path)) { var m = new MemoryStream(); s0.CopyTo(m); lines.Add((path, m.ToArray())); }
                foreach (var (path, text) in lines)
                {
                    if (Installers.UserFolder(text) is not { } named) continue;
                    var at = packFiles.Select(f => f.Path.Split('/'))
                                  .Select(seg => Array.FindIndex(seg, 0, seg.Length - 1, d => d.Equals(named, StringComparison.OrdinalIgnoreCase)) is var k and >= 0
                                                 ? string.Join('/', seg[..(k + 1)]) + "/" : null)
                                  .OfType<string>().OrderBy(f => f.Count(c => c == '/')).FirstOrDefault();
                    if (at is null) continue;
                    user = at;
                    notes.Add($"it is started with 1.1's -user {named} ({path}): that folder's files are the mod's own, over the rest of the pack");
                    break;
                }
                if (user is not null)                                             // its files first, so a path in both is the folder's
                    packFiles = [.. packFiles.Where(f => f.Path.StartsWith(user, StringComparison.OrdinalIgnoreCase)),
                             .. packFiles.Where(f => !f.Path.StartsWith(user, StringComparison.OrdinalIgnoreCase))];
                var outside = packFiles.Where(f => user is null || !f.Path.StartsWith(user, StringComparison.OrdinalIgnoreCase)).Select(f => f.Path).ToList();
                var roots = Roots(outside.Count > 0 ? outside : packFiles.Select(f => f.Path));
                if (roots.Count == 0 && user is not null) roots = [user];
                if (roots.Count == 0)
                    return Refused($"no file of it is in one of 1.1's folders ({string.Join(", ", PackFiles.TopFolders.Where(t => t != "Codex"))}) "
                                   + "or a .nob at its top: nothing to import");
                if (roots.Count > 1)
                    return Refused($"it holds {roots.Count} packs ({string.Join(", ", roots.Select(r => r.TrimEnd('/')))}): add the folder of the one you want");
                root = roots[0];
                var parts = root.TrimEnd('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && parts[^2].Equals("MODS", StringComparison.OrdinalIgnoreCase)) layout = "jsgme";
                rootName = parts.Length > 0 ? parts[^1] : null;
                aor = AgeOfRedemption.Is(packFiles.Where(f => f.Path.StartsWith(root, StringComparison.Ordinal)).Select(f => f.Path[root.Length..]))
                      || user is not null && AgeOfRedemption.Is(packFiles.Where(f => f.Path.StartsWith(user, StringComparison.OrdinalIgnoreCase)).Select(f => f.Path[user.Length..]));
                if (aor) notes.Add(AgeOfRedemption.Note);
                foreach (var (path, size) in packFiles)
                {
                    string rel;
                    if (user is not null && path.StartsWith(user, StringComparison.OrdinalIgnoreCase)) rel = path[user.Length..];
                    else if (!path.StartsWith(root, StringComparison.Ordinal)) { Document(path, size, "outside the pack's data"); continue; }
                    else rel = path[root.Length..];
                    if (aor && !rel.Contains('/') && AgeOfRedemption.Programs.TryGetValue(rel, out var program))
                    {
                        leftOut.Add(new() { Path = path, Class = "program", Why = program });
                        continue;
                    }
                    if (aor && AgeOfRedemption.DataTarget(rel) is { } line)
                    {
                        AddData(path, line, size);
                        continue;
                    }
                    if (aor && AgeOfRedemption.FilesTarget(rel) is { } read)
                    {
                        AddScriptFile(path, read, size);
                        if (!rel.Equals(AgeOfRedemption.Archive, StringComparison.OrdinalIgnoreCase)) continue;   // AoR.nob is its data too
                    }
                    // A 1.1 pack's scripts (since 1.2.0): its Codex folder as 1.1 lays it out, and a Codex.nob of compiled classes at its top.
                    if (rel.Equals(ScriptArchiveName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (targets.Add(ScriptArchiveName)) plan.Add(new Item(path, ScriptArchiveName, size, Data: false, Archive: false, 0) { Code = true, ScriptArchive = true });
                        continue;
                    }
                    if (rel.IndexOf('/') is var cut and > 0 && PackFiles.TopFolder(rel[..cut]) == PlayerModule.ScriptsFolderName)
                    {
                        AddScript(path, PlayerModule.ScriptsFolderName + rel[cut..], size);
                        continue;
                    }
                    AddData(path, rel, size);
                }
                if (leftOut.Any(l => l.Why.Contains(Installers.Why, StringComparison.Ordinal)))
                    notes.Add("it holds an installer, refused (named below): the mod's own files may be inside it, and then this module is not the "
                              + "whole mod; install it into a copy of 1.1 and add that folder instead");
                if (plan.Any(p => p.Script || p.ScriptArchive))
                    notes.Add($"it carries scripts (1.1's, {(plan.Any(p => p.ScriptArchive) ? "its Codex.nob's classes" : "its Codex folder")}), which run in Vitomir's "
                              + "script sandbox: they may open files only in the module's own folders; everybody in a network game needs the same");
            }

            void AddData(string path, string rel, long size)
            {
                var c = PackFiles.Classify(rel);
                switch (c.Class)
                {
                    case PackFileClass.Code: leftOut.Add(new() { Path = path, Class = "code", Why = c.Why }); return;
                    case PackFileClass.Program:
                        string? installer = null;
                        if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)
                            || path.EndsWith(".cab", StringComparison.OrdinalIgnoreCase))
                            try { using var f = pack.Open(path); installer = Installers.Kind(f, Path.GetFileName(path)); } catch (IOException) { }
                        leftOut.Add(new() { Path = path, Class = "program",
                                            Why = installer is null ? c.Why : $"{installer}. {(Installers.CanRead(installer) ? Installers.AddAlone : Installers.Why)}" });
                        return;
                    case PackFileClass.Document:
                        // A file that its scripts name (such as Maps of the Ages' LastStand\laststand.cfg, which EmodLastStand reads from the game's folder)
                        // is theirs to read, so it goes where the script sandbox gives them the game's folder, as AoR's rules do.
                        if (!aor && NamedByScripts(rel)) { AddScriptFile(path, PlayerModule.ScriptFilesFolderName + "/" + rel, size); return; }
                        Document(path, size, c.Why);
                        return;
                }
                string target = Spell(rel, options.BaseSpelling);
                if (!targets.Add(target))
                {
                    leftOut.Add(new() { Path = path, Class = "twice", Why = $"a second file of the path {target} (the first is kept)" });
                    return;
                }
                plan.Add(new Item(path, target, size, Data: true, c.Class == PackFileClass.Archive, c.Kind));
            }
            // A module's scripts (since 1.2.0): sources and compiled classes in its Codex folder's root and in 1.1's three folders under it.
            void AddScript(string path, string rel, long size)
            {
                if (!IsScript(rel[(rel.IndexOf('/') + 1)..]))
                {
                    leftOut.Add(new() { Path = path, Class = "code", Why = NotAScript });
                    return;
                }
                if (!targets.Add(rel)) return;
                plan.Add(new Item(path, rel, size, Data: false, Archive: false, 0) { Code = true, Script = true });
            }
            // What a module's scripts read as the game's folder: anything except programs.
            void AddScriptFile(string path, string rel, long size)
            {
                var c = PackFiles.Classify(rel[(PlayerModule.ScriptFilesFolderName.Length + 1)..]);
                if (c.Class is PackFileClass.Program or PackFileClass.Code && !rel.EndsWith(".nob", StringComparison.OrdinalIgnoreCase))
                {
                    leftOut.Add(new() { Path = path, Class = c.Class == PackFileClass.Code ? "code" : "program", Why = c.Why });
                    return;
                }
                if (!targets.Add(rel)) return;
                plan.Add(new Item(path, rel, size, Data: false, Archive: false, 0) { Code = true });
            }
            // A module's code (since 1.2.0, the module SDK): its bin\ folder's assemblies, their symbols and documentation, and nothing else;
            // never a copy of Harmony (not part of Vitomir 1.2.0, so no module brings its own), and never a program.
            void AddCode(string path, string rel, long size)
            {
                string name = Path.GetFileName(rel);
                if (name.Equals("0Harmony.dll", StringComparison.OrdinalIgnoreCase))
                {
                    codeRefused ??= $"it brings its own copy of Harmony ({rel}): Vitomir does not take runtime patching in modules yet, so no module may carry it";
                    return;
                }
                if (ModuleCode.AssemblyProblem(rel.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? rel : rel[..rel.LastIndexOf('.')] + ".dll") is not null
                    || !(rel.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
                {
                    leftOut.Add(new() { Path = path, Class = "program", Why = "not an assembly, its symbols or its documentation (a module's bin folder holds .dll, .pdb and .xml files with plain names)" });
                    return;
                }
                if (!targets.Add(rel)) return;
                plan.Add(new Item(path, rel, size, Data: false, Archive: false, 0) { Code = true });
            }
            // The words in the pack's scripts (its Codex folder's classes and its Codex.nob's): each run of printable bytes, and the parts of its
            // path, in lower case. A file of the pack outside 1.1's folders whose name is one of them is one that a script reads
            // (NamedByScripts).
            bool NamedByScripts(string rel)
            {
                scriptWords ??= ScriptWords();
                return scriptWords.Count > 0 && scriptWords.Contains(Path.GetFileName(rel).ToLowerInvariant());
            }
            HashSet<string> ScriptWords()
            {
                var words = new HashSet<string>(StringComparer.Ordinal);
                void Take(byte[] bytes)
                {
                    int start = -1;
                    for (int i = 0; i <= bytes.Length; i++)
                    {
                        bool printable = i < bytes.Length && bytes[i] is >= 0x20 and < 0x7f;
                        if (printable) { if (start < 0) start = i; continue; }
                        if (start >= 0 && i - start >= 3)
                        {
                            string run = Encoding.Latin1.GetString(bytes, start, i - start).ToLowerInvariant();
                            words.Add(run);
                            foreach (var part in run.Split('/', '\\')) if (part.Length > 0) words.Add(part);
                        }
                        start = -1;
                    }
                }
                foreach (var (path, size) in pack.Files.Where(f => f.Size < 1 << 22))
                {
                    var parts = path.Split('/');
                    bool cls = parts[..^1].Any(p => p.Equals(PlayerModule.ScriptsFolderName, StringComparison.OrdinalIgnoreCase))
                               && path.EndsWith(".class", StringComparison.OrdinalIgnoreCase);
                    bool nob = parts[^1].Equals(ScriptArchiveName, StringComparison.OrdinalIgnoreCase);
                    if (!cls && !nob) continue;
                    using var s0 = pack.Open(path);
                    var m = new MemoryStream();
                    s0.CopyTo(m);
                    if (cls) { Take(m.ToArray()); continue; }
                    try
                    {
                        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(m.ToArray()), System.IO.Compression.ZipArchiveMode.Read);
                        foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase) && e.Length < 1 << 22))
                        {
                            using var es = e.Open();
                            var em = new MemoryStream();
                            es.CopyTo(em);
                            Take(em.ToArray());
                        }
                    }
                    catch (InvalidDataException) { }
                }
                return words;
            }

            void Document(string path, long size, string why)
            {
                plan.Add(new Item(path, path, size, Data: false, Archive: false, 0));
                leftOut.Add(new() { Path = path, Class = "document", Why = why });
            }

            // A whole file and a patch of it in one module (never both): the patch would change the module's own file. [Q161]
            var whole = plan.Where(p => p.Data && TextPatch.Patched(p.Target) is null).Select(p => p.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (plan.FirstOrDefault(p => p.Data && TextPatch.Patched(p.Target) is { } t && whole.Contains(t)) is { } both)
                return Refused($"it has {TextPatch.Patched(both.Target)} whole and a patch of it ({both.Target}): a module gives a file whole or patches it, never both");
            if (!plan.Any(p => p.Data || p.Code)) return Refused("it has no data of 1.1's kinds (nor code) to import" + (leftOut.Count > 0 ? $" ({leftOut.Count} files left out)" : ""));

            // ---- the module's id and folder ------------------------------------------------------------------------------------------
            var known = authored is null ? KnownPacks.Of(rootName ?? pack.Name) ?? KnownPacks.Of(pack.Name) : null;
            if (known is not null) notes.Add(known.Note);
            string id = authored?.Id ?? options.Id ?? (aor ? AgeOfRedemption.Id : null) ?? known?.Id ?? IdFrom(rootName ?? pack.Name);
            if (PlayerModuleManifest.IdProblem(id) is { } idProblem) return Refused($"the id {id}: {idProblem} (give another with --id <id>)");
            string folder = Path.Combine(store, id);
            string fullSource = Path.GetFullPath(source);
            PlayerModule? had = File.Exists(Path.Combine(folder, PlayerModule.RecordName)) ? PlayerModule.Open(folder, []) : null;
            if (had is not null && !string.Equals(had.Record.Source, fullSource, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) && !options.Replace)
                return Refused($"a module {id} is there already (from {had.Record.Source}): remove it first (module-remove {id}), give this one another id (--id <id>), or --replace",
                               ModuleRefusal.AlreadyThere) with { There = had };
            if (authored?.Code is { } carried && !options.AllowCode)
                return Refused($"it carries code ({carried.Assembly}, built for the module SDK {carried.Sdk}), which runs with your rights on this PC: "
                               + "add it with --allow-code if you trust where it came from", ModuleRefusal.CarriesCode) with { There = had, Asking = authored };
            // A saves folder of its own: no other module of the game may keep its saves there.
            if ((authored?.Saves ?? (aor ? AgeOfRedemption.Saves : null)) is { } savesFolder && Directory.Exists(store))
                foreach (var other in Directory.EnumerateDirectories(store))
                {
                    if (string.Equals(Path.GetFileName(other), id, StringComparison.OrdinalIgnoreCase)) continue;
                    var otherManifest = PlayerModuleManifest.Read(other, []);
                    if (otherManifest?.Saves is { } theirs && string.Equals(theirs, savesFolder, StringComparison.OrdinalIgnoreCase))
                        return Refused($"its saves folder {savesFolder} is the module {otherManifest.Id}'s already: each module keeps its saves in a folder of its own");
                }
            Directory.CreateDirectory(folder);
            // A pack refused for its contents once its copy has begun leaves no folder behind, unless it was replacing a module that was already there.
            ModuleImportReport RefusedUnmade(string why)
            {
                if (had is null)
                    try { Directory.Delete(folder, recursive: true); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                return Refused(why);
            }
            long needed = plan.Sum(p => p.Size);
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!);
                if (drive.AvailableFreeSpace < needed + (64L << 20))
                    return Refused($"not enough room: it needs {SetupWords.Size(needed)} and {drive.Name} has {SetupWords.Size(drive.AvailableFreeSpace)} free");
            }
            catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }

            // ---- the copy, continued from the journal ---------------------------------------------------------------------------------
            string journalPath = Path.Combine(folder, JournalName);
            var journal = ReadJournal(journalPath);
            File.Delete(Path.Combine(folder, PlayerModule.RecordName));               // the module is not usable until the record is written again
            int copied = 0, kept = 0;
            long done = 0;
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var journalWriter = new StreamWriter(journalPath, append: true))
            {
                foreach (var item in plan)
                {
                    cancel.ThrowIfCancellationRequested();
                    string place = Place(folder, item);
                    if (journal.TryGetValue(item.Target, out var j) && j.Size == item.Size && File.Exists(place) && new FileInfo(place).Length == item.Size)
                    {
                        hashes[item.Target] = j.Sha;
                        kept++;
                    }
                    else
                    {
                        hashes[item.Target] = Copy(pack, item, place);
                        journalWriter.WriteLine($"{item.Target}\t{item.Size.ToString(CultureInfo.InvariantCulture)}\t{hashes[item.Target]}");
                        journalWriter.Flush();
                        copied++;
                    }
                    done += item.Size;
                    options.Progress?.Report(new SetupProgress("copy and hash", item.Target, done, needed));
                }
            }

            // A .nob compressed with a method the game's reader doesn't accept is written again, stored (ZipMethods); a locked one is refused.
            string? Readied(Item item, string place)
            {
                ZipMethods.Look look;
                try { look = ZipMethods.Of(place); }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArchiveException or IOException) { return null; }   // not a zip: NotAZip says what
                if (look.Locked) return $"{item.Source} is password-protected, and the game has no password to give: make it again without one";
                if (look.Foreign is not { } method) return null;
                string again = place + ".stored";
                ZipMethods.Rewrite(place, again);
                File.Move(again, place, overwrite: true);
                hashes[item.Target] = PlayerModule.HashFile(place);
                notes.Add($"{item.Source} was compressed with {method}, which the game's reader does not take: it is kept with its files stored, as 1.1's own archives are");
                return null;
            }

            // ---- a 1.1 pack's Codex.nob: its scripts extracted into the module's Codex folder, and the archive itself not kept (since 1.2.0) ----
            var extracted = new List<ModuleArchiveRecord>();
            ModuleVersion? aorBuild = null;
            foreach (var item in plan.Where(p => p.ScriptArchive))
            {
                string place = Place(folder, item);
                if (aor) aorBuild = AgeOfRedemption.Build(hashes[item.Target]);
                if (Readied(item, place) is { } locked) return RefusedUnmade(locked);
                NobArchive nob;
                try { nob = new NobArchive(place); }
                catch (InvalidDataException e) { return RefusedUnmade(NotAZip(item.Source, place, e)); }
                using (nob)
                    foreach (var (name, _) in nob.Entries)
                    {
                        string rel = name.Replace('\\', '/').TrimStart('/');
                        if (!IsScript(rel))
                        {
                            var c = PackFiles.Classify(rel);
                            leftOut.Add(new()
                            {
                                Path = $"{item.Source}/{rel}", Class = c.Class == PackFileClass.Program ? "program" : "code",
                                Why = rel.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)
                                    ? $"an archive inside {ScriptArchiveName}, which 1.1 does not search (only the classes at its top)"
                                    : c.Class == PackFileClass.Program ? c.Why : NotAScript,
                            });
                            continue;
                        }
                        string target = PlayerModule.ScriptsFolderName + "/" + rel;
                        if (!targets.Add(target)) continue;                         // a loose script of the pack's of that name wins
                        var bytes = nob.Read(name);
                        string to = Path.Combine(folder, target.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                        File.WriteAllBytes(to, bytes);
                        extracted.Add(new() { Path = target, Size = bytes.Length, Sha256 = PlayerModule.Hash(bytes) });
                    }
                File.Delete(place);
            }

            // ---- archives: kept whole, unless they carry code (then their data is extracted, and the code refused) ----------------------
            var files = new List<ModuleFileRecord>();
            var archives = new List<ModuleArchiveRecord>();
            var dataFolder = Path.Combine(folder, PlayerModule.DataFolderName);
            Directory.CreateDirectory(dataFolder);                            // there even for a module of code alone (the game layers it)
            foreach (var item in plan.Where(p => p.Data && p.Archive))
            {
                string place = Place(folder, item);
                if (Readied(item, place) is { } locked) return RefusedUnmade(locked);
                NobArchive nob;
                try { nob = new NobArchive(place); }
                catch (InvalidDataException e) { return RefusedUnmade(NotAZip(item.Source, place, e)); }
                var entries = new List<(string Name, PackFile Class)>();
                using (nob)
                {
                    foreach (var (name, _) in nob.Entries) entries.Add((name, PackFiles.Classify(name)));
                    if (Wrapped(entries.Select(e => e.Name)) is { } outer)
                        return RefusedUnmade($"{item.Source} has its files inside a folder ({outer}/), not at its top where the game looks for them (1.1's too): "
                                       + $"make the .nob again from inside {outer}, so that its folders ({string.Join(", ", entries.Select(e => e.Name.Split('/') is { Length: > 2 } p ? p[1] : null).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(4))}) are at its top");
                    var refused = entries.Where(e => e.Class.Class is PackFileClass.Code or PackFileClass.Program).ToList();
                    if (refused.Count == 0)
                    {
                        archives.Add(new() { Path = item.Target, Size = new FileInfo(place).Length, Sha256 = hashes[item.Target] });
                        foreach (var (name, c) in entries.Where(e => e.Class.Class == PackFileClass.Data))
                        {
                            var bytes = nob.Read(name);
                            files.Add(Decode(Spell(name, options.BaseSpelling), item.Target, bytes, PlayerModule.Hash(bytes), c.Kind));
                        }
                        continue;
                    }
                    foreach (var (name, c) in refused)
                        leftOut.Add(new() { Path = $"{item.Source}/{name}", Class = c.Class == PackFileClass.Code ? "code" : "program", Why = c.Why });
                    notes.Add($"{item.Source} carries script code, so its data is taken out of it as loose files and the archive itself is not kept");
                    foreach (var (name, c) in entries.Where(e => e.Class.Class == PackFileClass.Data))
                    {
                        string rel = Spell(name, options.BaseSpelling);
                        if (!targets.Add(rel)) continue;                                // a loose file of the pack's of that path wins
                        var bytes = nob.Read(name);
                        string to = Path.Combine(dataFolder, rel.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                        File.WriteAllBytes(to, bytes);
                        files.Add(Decode(rel, null, bytes, PlayerModule.Hash(bytes), c.Kind));
                    }
                }
                File.Delete(place);
            }

            // ---- every loose data file decoded and recorded ------------------------------------------------------------------------------
            foreach (var item in plan.Where(p => p.Data && !p.Archive))
            {
                cancel.ThrowIfCancellationRequested();
                files.Add(Decode(item.Target, null, File.ReadAllBytes(Place(folder, item)), hashes[item.Target], item.Kind));
            }

            // ---- what the import didn't put there is removed (the module's folder belongs to the import) ----------------------------
            var wanted = new HashSet<string>(files.Where(f => f.In is null).Select(f => Path.Combine(dataFolder, f.Path.Replace('/', Path.DirectorySeparatorChar))), PathComparer);
            foreach (var a in archives) wanted.Add(Path.Combine(dataFolder, a.Path));
            foreach (var d in plan.Where(p => !p.Data && !p.ScriptArchive)) wanted.Add(Place(folder, d));
            foreach (var e in extracted) wanted.Add(Path.Combine(folder, e.Path.Replace('/', Path.DirectorySeparatorChar)));
            var removed = new List<string>();
            foreach (var sub in new[] { dataFolder, Path.Combine(folder, PlayerModule.DocumentsFolderName), Path.Combine(folder, ModuleCode.Folder),
                                        Path.Combine(folder, PlayerModule.ScriptsFolderName), Path.Combine(folder, PlayerModule.ScriptFilesFolderName) })
                if (Directory.Exists(sub))
                {
                    foreach (var file in Directory.EnumerateFiles(sub, "*", SearchOption.AllDirectories).ToList())
                        if (!wanted.Contains(file))
                        {
                            File.Delete(file);
                            if (sub == dataFolder) removed.Add(Path.GetRelativePath(sub, file).Replace(Path.DirectorySeparatorChar, '/'));
                        }
                    // ...and the folders that held only those files (Vitomir's own: the copy is left as the import made it)
                    foreach (var dir in Directory.EnumerateDirectories(sub, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).ToList())
                        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
                    // A scripts folder left empty is removed too: its presence is what says the module has scripts.
                    if (Path.GetFileName(sub) is PlayerModule.ScriptsFolderName or PlayerModule.ScriptFilesFolderName && !Directory.EnumerateFileSystemEntries(sub).Any())
                        Directory.Delete(sub);
                }

            // ---- a bare pack's recognized files: the bindings their buttons were made for -----------------------------------------------
            var bindings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (authored is null)
                foreach (var r in options.Recognised ?? RecognisedPacks.All)
                    if (files.FirstOrDefault(f => f.Sha256.Equals(r.Sha256, StringComparison.OrdinalIgnoreCase)) is { } known1)
                    {
                        foreach (var (element, action) in r.Actions) bindings[element] = action;
                        notes.Add($"{known1.Path} is {r.Pack}'s ({r.Path}): its {string.Join(" and ", r.Actions.Select(a => $"{a.Key} button {InterfaceActions.Find(a.Value)?.Words ?? a.Value}"))}"
                                  + " (Vitomir's own actions, bound in its module.json)"
                                  + (r.Actions.Values.Any(a => InterfaceActions.Find(a)?.Rules == true) ? "; that makes it a rules module: every player of a network game needs it, and saves name it" : ""));
                    }

            // ---- the code's files, as copied (since 1.2.0) -----------------------------------------------------------------------------
            var codeFiles = plan.Where(p => p.Code && !p.ScriptArchive).Select(p => new ModuleArchiveRecord { Path = p.Target, Size = p.Size, Sha256 = hashes[p.Target] })
                                .Concat(extracted).OrderBy(c => c.Path, StringComparer.OrdinalIgnoreCase).ToList();

            // ---- the manifest and the record, last -------------------------------------------------------------------------------------
            var kinds = files.Select(f => PackKindWords.Parse(f.Kind) ?? 0).Aggregate((PackKinds)0, (a, k) => a | k);
            var manifest = authored ?? new PlayerModuleManifest
            {
                Id = id,
                Name = aor ? AgeOfRedemption.Name : known?.Name ?? rootName ?? pack.Name,
                Version = aorBuild ?? KnownPacks.VersionIn(VersionNames(root, rootName, pack, fullSource)) ?? new ModuleVersion(0, 0, 0),
                Description = (aor ? "a 1.1 mod of data and scripts (Javokis, e-mods.net); " : known is not null ? known.Description + "; " : "")
                              + $"imported from {Path.GetFileName(Path.TrimEndingDirectorySeparator(fullSource))}",
                Saves = aor ? AgeOfRedemption.Saves : null,
                Chronicle = aor ? AgeOfRedemption.Chronicle : null,
                Game = PlayerModuleManifest.ClassicGame,
                Kind = kinds,
                MadeFor = [AssetId.OneOne],
                Actions = bindings,
            };
            byte[] manifestBytes = authoredBytes ?? Encoding.UTF8.GetBytes(manifest.ToJson());
            File.WriteAllBytes(Path.Combine(folder, PlayerModuleManifest.FileName), manifestBytes);
            if (authored?.Kind is { } said && said != kinds)
                notes.Add($"its {PlayerModuleManifest.FileName} says it is {PackKindWords.Words(said)}; its files are {PackKindWords.Words(kinds)}, which decide");
            var record = new ModuleRecord
            {
                Id = id, Version = manifest.Version.ToString(), Source = fullSource, SourceKind = pack.Kind, Layout = layout,
                ImportedUtc = DateTime.UtcNow, ImportedBy = options.By,
                ContentHash = PlayerModule.ContentHashOf(files, archives, codeFiles), ManifestHash = PlayerModule.Hash(manifestBytes),
                Kinds = [.. PackKindWords.List(kinds)],
                Files = [.. files.OrderBy(f => f.In ?? "", StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)],
                Archives = archives, LeftOut = leftOut, Code = codeFiles,
            };
            PlayerModule.WriteRecord(folder, record);
            File.Delete(Path.Combine(folder, PlayerModule.DamagedName));      // added again: a verification's mark goes with what it found
            File.Delete(journalPath);
            var module = PlayerModule.Open(folder, notes);
            return new ModuleImportReport(module, module is null ? "the module's record cannot be read back" : null, leftOut, copied, kept, needed, notes)
            {
                There = had, Removed = [.. removed.Order(StringComparer.Ordinal)],
            };
        }

        ModuleImportReport Refused(string why, ModuleRefusal reason = ModuleRefusal.Other) => new(null, why, [], 0, 0, 0, notes) { Reason = reason };
    }

    static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>
    /// Returns the names in which a bare pack's version is looked for, nearest first: its data's own folder, the folders above it in the
    /// pack (a JSGME <c>MODS\</c> and the download's folder around it), the pack's own name, and, for a folder added from inside a
    /// download (<c>…\VTMR Crimson Edition-12-1-0-1726673430\MODS\VTMR Crimson Edition</c>), the folder around its <c>MODS\</c>.
    /// </summary>
    static IEnumerable<string?> VersionNames(string? root, string? rootName, PackSource pack, string fullSource)
    {
        yield return rootName;
        var parts = (root ?? "").TrimEnd('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (int i = parts.Length - 2; i >= 0; i--) yield return parts[i];
        yield return pack.Name;
        if (pack.Kind != "folder") yield break;
        var mods = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(fullSource));
        if (mods is null || !Path.GetFileName(mods).Equals("MODS", StringComparison.OrdinalIgnoreCase)) yield break;   // only a JSGME folder's
        yield return Path.GetFileName(Path.GetDirectoryName(mods));
    }

    /// <summary>
    /// Returns why a <c>.nob</c> isn't a zip, in words that say what to do: one made in 7-Zip's own format or as a RAR and named
    /// <c>.nob</c> is identified by its first bytes. Any zip can be read, stored or compressed; 1.1 reads a stored one. [issue 9]
    /// </summary>
    internal static string NotAZip(string source, string place, InvalidDataException e)
    {
        string? kind = null;
        try
        {
            using var f = File.OpenRead(place);
            var b = new byte[6];
            if (f.ReadAtLeast(b, 6, throwOnEndOfStream: false) == 6)
                kind = b switch
                {
                    [0x37, 0x7a, 0xbc, 0xaf, 0x27, 0x1c] => "a 7-Zip archive in 7-Zip's own format (7z)",
                    [0x52, 0x61, 0x72, 0x21, 0x1a, 0x07] => "a RAR archive",
                    [0x1f, 0x8b, ..] => "a gzip file",
                    _ => null,
                };
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        return kind is null
            ? $"{source} is not an archive of 1.1's kind (a zip): {e.Message}"
            : $"{source} is {kind} named .nob, and a .nob is a zip: make it again as a zip (in 7-Zip: Archive format zip, Compression level Store, "
              + "which 1.1 reads too; any zip tool does) and name that .nob";
    }

    /// <summary>
    /// Returns the one folder that all of an archive's files are inside when none of them is in one of 1.1's top folders but they are one
    /// level down, as in an archive made of a pack's folder rather than of its contents; otherwise null. The game would find none of its
    /// files. [issue 9]
    /// </summary>
    internal static string? Wrapped(IEnumerable<string> names)
    {
        var list = names.Select(n => n.Split('/')).ToList();
        if (list.Count == 0 || list.Any(p => p.Length > 1 && PackFiles.TopFolder(p[0]) is not null)) return null;
        var outer = list.Where(p => p.Length > 2 && PackFiles.TopFolder(p[1]) is not null).Select(p => p[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return outer.Count == 1 ? outer[0] : null;
    }

    /// <summary>A planned file: its path in the pack, its target (a 1.1 path under <c>Data\</c>, or a path under <c>Documents\</c>), its size and kind.</summary>
    sealed record Item(string Source, string Target, long Size, bool Data, bool Archive, PackKinds Kind)
    {
        /// <summary>Whether it is a file of the module's code (since 1.2.0): its target is its path in the module's folder (<c>bin/…</c>, <c>Codex/…</c>, <c>Files/…</c>).</summary>
        public bool Code { get; init; }

        /// <summary>Whether it is one of its scripts (in its <c>Codex</c> folder).</summary>
        public bool Script { get; init; }

        /// <summary>Whether it is a 1.1 pack's <c>Codex.nob</c> (since 1.2.0): copied next to the module's folders, its scripts extracted into its <c>Codex</c> folder, then removed.</summary>
        public bool ScriptArchive { get; init; }
    }

    /// <summary>The archive of compiled scripts a 1.1 pack carries at its top, as 1.1's own game folder does.</summary>
    public const string ScriptArchiveName = "Codex.nob";

    const string NotAScript = $"not a script the {PlayerModule.ScriptsFolderName} folder takes (a .java or a .class, plainly named, in it or its SP, MP or System folder)";

    /// <summary>Returns whether a path in a scripts folder (or a <c>Codex.nob</c>) is a script it accepts: a plainly named .java or .class at its top or in SP, MP or System.</summary>
    static bool IsScript(string rel)
    {
        var parts = rel.Replace('\\', '/').Split('/');
        string name = parts[^1];
        bool kind = name.EndsWith(".java", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".class", StringComparison.OrdinalIgnoreCase);
        bool place = parts.Length == 1 || (parts.Length == 2 && parts[0] is var sub
                     && (sub.Equals("SP", StringComparison.OrdinalIgnoreCase) || sub.Equals("MP", StringComparison.OrdinalIgnoreCase) || sub.Equals("System", StringComparison.OrdinalIgnoreCase)));
        string stem = Path.GetFileNameWithoutExtension(name);
        bool plain = stem.Length is > 0 and <= 100 && (char.IsAsciiLetter(stem[0]) || stem[0] == '_') && stem.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '$');
        return kind && place && plain;
    }

    static string Place(string folder, Item item) =>
        item.Code ? Path.Combine(folder, item.Target.Replace('/', Path.DirectorySeparatorChar))
        : Path.Combine(folder, item.Data ? PlayerModule.DataFolderName : PlayerModule.DocumentsFolderName, item.Target.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>The folders of a 1.1 install that belong to the install, not to a mod (lower case): its saves, its sound library's, the
    /// SDK, and the stores' extras.</summary>
    static readonly string[] InstallFolders = ["savegames", "miles", "nodsdk", "crypt", "extras", "__redist", "directx", "support", "commonappdata"];

    /// <summary>
    /// Splits a copy of 1.1 that a mod was installed into between the mod's files and the rest. A file that Setup's manifest names
    /// (<see cref="DataManifest.Builtin"/>) with the same size and SHA-256 is 1.1's own; a file in one of 1.1's data folders, or an archive
    /// at the top, that isn't is the mod's (including a changed one of 1.1's), and so is a folder that a start line names with
    /// <c>-user</c>, and any other folder that isn't one of the install's own (<see cref="InstallFolders"/>). The rest (the program, its
    /// libraries, the saves, the stores' files, the manuals) belongs to the install. [Q157]
    /// </summary>
    static (List<(string Path, long Size)> Mods, int Own, int Install) Sift(PackSource pack, List<(string Path, long Size)> files, CancellationToken cancel)
    {
        var known = DataManifest.Builtin.Files.ToLookup(f => f.Path.ToLowerInvariant());
        var users = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, size) in files.Where(f => Installers.IsStartLine(f.Path) && f.Size < 1 << 20))
        {
            using var s = pack.Open(path);
            var m = new MemoryStream(); s.CopyTo(m);
            if (Installers.UserFolder(m.ToArray()) is { } named) users.Add(named);
        }
        var mods = new List<(string Path, long Size)>();
        int own = 0, install = 0;
        foreach (var f in files)
        {
            cancel.ThrowIfCancellationRequested();
            var mine = known[f.Path.ToLowerInvariant()].ToList();
            if (mine.Count > 0)
            {
                if (mine.Any(m => m.Size == f.Size) && Sha(pack, f.Path) is var sha && mine.Any(m => m.Sha256.Equals(sha, StringComparison.OrdinalIgnoreCase)))
                    own++;
                else mods.Add(f);
                continue;
            }
            int slash = f.Path.IndexOf('/');
            string top = slash < 0 ? "" : f.Path[..slash];
            bool mod = slash < 0
                ? f.Path.EndsWith(".nob", StringComparison.OrdinalIgnoreCase) || Installers.IsStartLine(f.Path) && users.Count > 0
                : PackFiles.TopFolder(top) is not null || users.Contains(top) || !InstallFolders.Contains(top.ToLowerInvariant());
            if (mod) mods.Add(f); else install++;
        }
        return (mods, own, install);
    }

    static string Sha(PackSource pack, string path)
    {
        using var s = pack.Open(path);
        return Convert.ToHexString(SHA256.HashData(s));
    }

    /// <summary>
    /// Returns where a pack's data starts: the shallowest folders (the pack's top among them) that hold one of 1.1's top folders or a
    /// <c>.nob</c> at their own top. One is the pack; several at one depth are several packs (a JSGME <c>MODS\</c> folder holding two),
    /// which the import doesn't choose between.
    /// </summary>
    public static IReadOnlyList<string> Roots(IEnumerable<string> paths)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in paths)
        {
            var segments = p.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                bool top = i < segments.Length - 1 ? PackFiles.TopFolder(segments[i]) is not null
                                                     || segments[i].Equals(TextPatch.Folder, StringComparison.OrdinalIgnoreCase) && i < segments.Length - 2
                                                        && PackFiles.TopFolder(segments[i + 1]) is not null
                                                   : segments[i].EndsWith(".nob", StringComparison.OrdinalIgnoreCase);
                if (!top) continue;
                found.Add(string.Concat(segments.Take(i).Select(s => s + "/")));
                break;
            }
        }
        if (found.Count == 0) return [];
        int least = found.Min(r => r.Count(c => c == '/'));
        return [.. found.Where(r => r.Count(c => c == '/') == least).Order(StringComparer.Ordinal)];
    }

    /// <summary>Returns a 1.1 path as 1.1 spells it: always its top folder, and the whole path when the base game's files have it.</summary>
    public static string Spell(string rel, IReadOnlyDictionary<string, string>? baseSpelling)
    {
        rel = rel.Replace('\\', '/').TrimStart('/');
        if (baseSpelling is not null && baseSpelling.TryGetValue(rel.ToLowerInvariant(), out var spelt)) return spelt;
        int slash = rel.IndexOf('/');
        if (slash > 0 && PackFiles.TopFolder(rel[..slash]) is { } top) return top + rel[slash..];
        return rel;
    }

    /// <summary>Returns 1.1's paths in lower case mapped to their own spelling, from the base game's files (for <see cref="ModuleImportOptions.BaseSpelling"/>).</summary>
    public static IReadOnlyDictionary<string, string> SpellingOf(Assets.GameInstall install)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in install.List("")) map.TryAdd(p.ToLowerInvariant(), p);
        return map;
    }

    /// <summary>Returns a module id made from a pack's name: lower case, with every run of other characters (<c>_</c> among them) made one <c>-</c>, starting with a letter, at most 64 characters.</summary>
    public static string IdFrom(string name)
    {
        var b = new StringBuilder();
        foreach (char c in name.ToLowerInvariant())
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') b.Append(c);
            else if (b.Length > 0 && b[^1] != '-') b.Append('-');
        string id = b.ToString().Trim('-');
        if (id.Length == 0 || id[0] is < 'a' or > 'z') id = "pack-" + id;
        if (id.Length > AssetId.MaxModuleLength) id = id[..AssetId.MaxModuleLength].TrimEnd('-');
        if (PlayerModuleManifest.Reserved.Contains(id)) id = "pack-" + id;
        return id;
    }

    /// <summary>Reads the journal's lines: each file's target, size and SHA-256, as it was copied.</summary>
    static Dictionary<string, (long Size, string Sha)> ReadJournal(string path)
    {
        var done = new Dictionary<string, (long, string)>(StringComparer.Ordinal);
        if (!File.Exists(path)) return done;
        foreach (var line in File.ReadAllLines(path))
            if (line.Split('\t') is [var target, var size, var sha] && long.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out long n))
                done[target] = (n, sha);
        return done;
    }

    /// <summary>Copies one file to a <c>.partial</c>, taking its hash as it is read, moves it into place, then reads it back and hashes it again.</summary>
    static string Copy(PackSource pack, Item item, string place)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(place)!);
        string partial = place + ".partial";
        string sha;
        using (var from = pack.Open(item.Source))
        using (var to = File.Create(partial))
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[1 << 16];
            int n;
            while ((n = from.Read(buffer)) > 0) { hash.AppendData(buffer, 0, n); to.Write(buffer, 0, n); }
            sha = Convert.ToHexStringLower(hash.GetHashAndReset());
        }
        File.Move(partial, place, overwrite: true);
        string again = PlayerModule.HashFile(place);
        if (again != sha) throw new IOException($"{item.Target} did not read back as it was written");
        return sha;
    }

    /// <summary>
    /// Decodes and records a data file: a texture (its size and alpha), a model (its materials), a motion, a material, an interface
    /// layout, a string table, templates, a scene, a chronicle, a sound or a movie's header, each read as the game reads it, with anything
    /// that doesn't read kept as <see cref="ModuleFileRecord.Problem"/>. Other kinds are recorded without decoding.
    /// </summary>
    public static ModuleFileRecord Decode(string path, string? archive, byte[] data, string sha, PackKinds kind)
    {
        var record = new ModuleFileRecord { Path = path, In = archive, Size = data.Length, Sha256 = sha, Kind = PackKindWords.List(kind).FirstOrDefault() ?? "" };
        string name = Path.GetFileName(path);
        try
        {
            // A patch (TextPatch): its own grammar, checked against the patched file's kind; a whole record is taken out only where there are
            // records (a template).
            if (TextPatch.Patched(path) is { } target)
            {
                TextPatch.Check(target, data, name);
                if (TextPatch.FormOf(target) == TextPatch.Form.Sections && PackFiles.RecookedText(target) is not Recooked.Form.Templates
                    && TextPatch.ApplySections("", data, name) is null)
                    return record with { Problem = "a patch that takes out a whole scene or camera path: only a template can be taken out whole" };
                return record;
            }
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".tga":
                    {
                        var image = TgaImage.Read(data, name);
                        bool used = false;
                        if (image.HasAlpha)
                            for (int i = 3; i < image.Rgba.Length && !used; i += 4) used = image.Rgba[i] != 255;
                        return record with { Width = image.Width, Height = image.Height, Alpha = image.HasAlpha, AlphaUsed = used };
                    }
                case ".nod": return record with { Materials = [.. NodModel.Read(data, name).Materials] };
                case ".nad": NadAnimation.Read(data, name); break;
                case ".nam": NamMaterial.Read(data, name); break;
                case ".nui": NuiPane.Read(data, name); break;
                case ".nls": NlsFile.Read(data, name); break;
                case ".not": NotFile.Read(data, name); break;
                case ".nsd": NsdScene.Read(data, name); break;
                case ".nsc": NscChronicle.Read(data, name); break;
                // The recooked text (Formats.Recooked): a template's, a scene's (its geometry is its own file), or a camera path's.
                case ".txt" when PackFiles.RecookedText(path) is { } form:
                    {
                        var text = RecookText.Parse(data, name);
                        if (form == Recooked.Form.Templates) NotText.Read(text, NotText.NameOf(name));
                        else if (form == Recooked.Form.Path) NcpText.Read(text);
                        break;
                    }
                case ".wav":
                    if (Wav.Read(data) is null) return record with { Problem = "cannot be read as a sound (no WAV header)" };
                    break;
                case ".bik":
                    if (data.Length == 0) return record with { Empty = true };
                    if (!PackFiles.IsBinkFilm(data)) return record with { NotFilm = true };     // a blanked film: it takes 1.1's out
                    break;
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return record with { Problem = $"cannot be read as {PackFiles.What(path)}: {e.Message}" };
        }
        return record;
    }
}

/// <summary>A pack's files, by their paths in it (separated by <c>/</c>), from a folder, a zip or one <c>.nob</c>.</summary>
abstract class PackSource : IDisposable
{
    /// <summary><c>folder</c>, <c>zip</c> or <c>nob</c>.</summary>
    public abstract string Kind { get; }
    /// <summary>The pack's own name: its folder's or its file's, without the extension.</summary>
    public abstract string Name { get; }
    public abstract IReadOnlyList<(string Path, long Size)> Files { get; }
    public abstract Stream Open(string path);
    public virtual void Dispose() { }

    /// <summary>How the pack's mod is started, where the pack says so somewhere other than in one of its files (a Windows Installer package's shortcuts).</summary>
    public virtual IReadOnlyList<string> StartLines => [];

    public static PackSource From(string source)
    {
        if (Directory.Exists(source)) return new FolderPack(source);
        if (!File.Exists(source)) throw new FileNotFoundException($"no folder or file {source}");
        if (source.EndsWith(".nob", StringComparison.OrdinalIgnoreCase)) return new NobPack(source);
        if (Installers.Readable(source) is { } unpack) return new UnpackedPack(source, unpack);
        return new ZipPack(source);
    }

    /// <summary>
    /// An installer or self-extractor that Vitomir reads without running it: a Windows Installer package, a cabinet, or a self-extracting
    /// zip, 7-Zip or RAR. Its files are unpacked once into a folder in the system's temporary files, laid out as it would install them,
    /// read from there as a folder's files, and the folder is deleted when the import ends. [Q157]
    /// </summary>
    sealed class UnpackedPack : PackSource
    {
        readonly string folder = Directory.CreateTempSubdirectory("vitomir-unpack-").FullName;
        readonly FolderPack files;
        readonly string source;

        public UnpackedPack(string source, Func<string, string, IReadOnlyList<string>> unpack)
        {
            this.source = source;
            try { StartLines = unpack(source, folder); }
            catch { Dispose(); throw; }
            files = new FolderPack(folder);
        }

        public override string Kind => "installer";
        public override string Name => Path.GetFileNameWithoutExtension(source);
        public override IReadOnlyList<(string Path, long Size)> Files => files.Files;
        public override IReadOnlyList<string> StartLines { get; }
        public override Stream Open(string path) => files.Open(path);
        public override void Dispose() { try { Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    sealed class FolderPack(string root) : PackSource
    {
        public override string Kind => "folder";
        public override string Name => Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)));
        public override IReadOnlyList<(string Path, long Size)> Files { get; } =
            [.. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
                .Select(f => (Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/'), new FileInfo(f).Length))];
        public override Stream Open(string path) => File.OpenRead(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
    }

    sealed class ZipPack : PackSource
    {
        readonly ZipArchive zip;
        readonly Dictionary<string, ZipArchiveEntry> entries = new(StringComparer.Ordinal);
        readonly string path;

        public ZipPack(string path)
        {
            this.path = path;
            zip = ZipFile.OpenRead(path);
            foreach (var e in zip.Entries)
                if (!string.IsNullOrEmpty(e.Name)) entries.TryAdd(e.FullName.Replace('\\', '/').TrimStart('/'), e);
            Files = [.. entries.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => (e.Key, e.Value.Length))];
        }

        public override string Kind => "zip";
        public override string Name => Path.GetFileNameWithoutExtension(path);
        public override IReadOnlyList<(string Path, long Size)> Files { get; }
        SharpCompress.Archives.Zip.ZipArchive? other;

        /// <summary>Opens a file of the pack; one compressed with a method .NET's reader doesn't accept is read through SharpCompress (<see cref="ZipMethods"/>).</summary>
        public override Stream Open(string p)
        {
            try { return entries[p].Open(); }
            catch (InvalidDataException) when (!entries[p].IsEncrypted)
            {
                other ??= SharpCompress.Archives.Zip.ZipArchive.Open(path);
                var e = other.Entries.First(x => !x.IsDirectory && x.Key is { } k && k.Replace('\\', '/').TrimStart('/') == p);
                var copy = new MemoryStream();
                using (var read = e.OpenEntryStream()) read.CopyTo(copy);
                copy.Position = 0;
                return copy;
            }
        }

        public override void Dispose() { zip.Dispose(); other?.Dispose(); }
    }

    sealed class NobPack(string file) : PackSource
    {
        public override string Kind => "nob";
        public override string Name => Path.GetFileNameWithoutExtension(file);
        public override IReadOnlyList<(string Path, long Size)> Files { get; } = [(Path.GetFileName(file), new FileInfo(file).Length)];
        public override Stream Open(string path) => File.OpenRead(file);
    }
}
