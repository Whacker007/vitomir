// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// One data file of a player module, as its import found it: its 1.1 path, the module's archive it is in (null for a loose file in
/// <c>Data\</c>), its size and SHA-256, its kind, and what was read from it (a texture's size and alpha, a model's materials), and
/// what doesn't decode (<see cref="Problem"/>; an error at every check until the module is fixed).
/// </summary>
public sealed record ModuleFileRecord
{
    public string Path { get; init; } = "";
    /// <summary>The module's archive holding it (its file name in <c>Data\</c>), or null for a loose file.</summary>
    public string? In { get; init; }
    public long Size { get; init; }
    public string Sha256 { get; init; } = "";
    /// <summary><c>look</c>, <c>world</c> or <c>interface</c> (<see cref="PackKindWords"/>).</summary>
    public string Kind { get; init; } = "";
    /// <summary>A texture's width and height.</summary>
    public int? Width { get; init; }
    public int? Height { get; init; }
    /// <summary>Whether a texture has an alpha channel (32 bits per pixel).</summary>
    public bool? Alpha { get; init; }
    /// <summary>Whether a texture's alpha is used: some pixel isn't fully opaque.</summary>
    public bool? AlphaUsed { get; init; }
    /// <summary>A model's materials, by name, in its own order.</summary>
    public List<string>? Materials { get; init; }
    /// <summary>A movie of zero bytes: the pack takes 1.1's movie out (the game skips it).</summary>
    public bool? Empty { get; init; }
    /// <summary>
    /// A movie whose bytes aren't a Bink movie (a JSGME-era pack's <c>#Dummy.bik</c> text, of any size): it takes 1.1's movie out as an
    /// empty one does, since the game skips a movie it can't open. This is a note, never an error.
    /// </summary>
    public bool? NotFilm { get; init; }
    /// <summary>Why the file doesn't decode, or null when it reads (or is of a kind the import doesn't decode).</summary>
    public string? Problem { get; init; }
}

/// <summary>A <c>.nob</c> archive of a player module, kept whole in its <c>Data\</c> and mounted at the module's place in the order.</summary>
public sealed record ModuleArchiveRecord
{
    /// <summary>Its file name in <c>Data\</c>.</summary>
    public string Path { get; init; } = "";
    public long Size { get; init; }
    public string Sha256 { get; init; } = "";
}

/// <summary>A file of the pack that the import left out, refused (code, a program) or kept aside as a document, with its path in the pack and the reason.</summary>
public sealed record ModuleLeftOut
{
    public string Path { get; init; } = "";
    /// <summary><c>code</c>, <c>program</c>, <c>document</c> or <c>twice</c> (a second file with the same 1.1 path).</summary>
    public string Class { get; init; } = "";
    public string Why { get; init; } = "";
}

/// <summary>
/// A player module's import record, <c>vitomir-module.json</c> in its folder, written last: the module it holds, where it came from,
/// when and by what, the hash of its content (every data file's path and SHA-256) and of its manifest, its kinds, every data file
/// (<see cref="ModuleFileRecord"/>), its archives, and what was left out of the pack and why. A module's folder without it didn't
/// finish importing, and no game uses it.
/// </summary>
public sealed record ModuleRecord
{
    /// <summary>The record's format: 1 for this record.</summary>
    public int Format { get; init; } = 1;
    public string Id { get; init; } = "";
    public string Version { get; init; } = "";
    /// <summary>What it was imported from: a folder, a zip or a .nob, by its full path on this machine.</summary>
    public string Source { get; init; } = "";
    /// <summary><c>folder</c>, <c>zip</c> or <c>nob</c>.</summary>
    public string SourceKind { get; init; } = "";
    /// <summary>The pack's own layout, when it is one the import knows (<c>jsgme</c>: a <c>MODS\&lt;name&gt;\</c> folder), or else empty.</summary>
    public string Layout { get; init; } = "";
    public DateTime ImportedUtc { get; init; }
    public string ImportedBy { get; init; } = "";
    /// <summary>SHA-256 over every data file's path and hash (<see cref="PlayerModule.ContentHashOf"/>), in hex.</summary>
    public string ContentHash { get; init; } = "";
    /// <summary>SHA-256 of <c>module.json</c> as written, in hex (its fits and madeFor decide warnings).</summary>
    public string ManifestHash { get; init; } = "";
    /// <summary>The kinds of its files (<see cref="PackKindWords"/>).</summary>
    public List<string> Kinds { get; init; } = [];
    public List<ModuleFileRecord> Files { get; init; } = [];
    public List<ModuleArchiveRecord> Archives { get; init; } = [];

    /// <summary>Its code's files (since 1.2.0, the module SDK): each under its <c>bin\</c>, with its size and SHA-256. Empty for a data-only module.</summary>
    public List<ModuleArchiveRecord> Code { get; init; } = [];
    public List<ModuleLeftOut> LeftOut { get; init; } = [];
}

/// <summary>
/// An imported player module: its folder in the user data (<c>&lt;user data&gt;\PlayerModules\&lt;id&gt;\</c>), with its
/// <c>module.json</c>, its <c>Data\</c> (in 1.1's paths, with its archives at the top), its <c>Documents\</c> (what the pack carried for
/// people to read), and its record (<see cref="ModuleRecord"/>).
/// </summary>
public sealed class PlayerModule
{
    /// <summary>Opens the layer of the imported module in <paramref name="folder"/>; throws when it isn't one (no record, or one that can't be read).</summary>
    public static PlayerModuleLayer OpenLayer(string folder)
    {
        var problems = new List<string>();
        return Open(folder, problems)?.Layer
            ?? throw new InvalidDataException($"{folder} is not an imported player module: {string.Join("; ", problems)}");
    }

    /// <summary>The record's file name, written last by the import.</summary>
    public const string RecordName = "vitomir-module.json";

    /// <summary>The data folder in a module's folder, with 1.1's paths under it.</summary>
    public const string DataFolderName = "Data";

    /// <summary>The documents folder (readmes, settings, pictures the pack carried): never read by the game.</summary>
    public const string DocumentsFolderName = "Documents";

    /// <summary>
    /// A module's scripts (since 1.2.0): Java sources and compiled classes laid out as 1.1's Codex folder is (its root, <c>SP</c>, <c>MP</c>,
    /// <c>System</c>), run over the shipped ones in the game's script sandbox.
    /// </summary>
    public const string ScriptsFolderName = PlayerModuleLayer.ScriptsFolderName;

    /// <summary>What a module's scripts read as the game's folder (since 1.2.0): its own settings and archives, as 1.1's mods kept them.</summary>
    public const string ScriptFilesFolderName = PlayerModuleLayer.ScriptFilesFolderName;

    /// <summary>
    /// The mark that <see cref="VerifyAndMark"/> leaves in a module's folder when its files aren't as imported (one line per file): the
    /// module is an error at every check (<see cref="CheckWhole"/>) until it is removed and added again (importing it removes the mark).
    /// </summary>
    public const string DamagedName = "vitomir-module-damaged.txt";

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string Folder { get; }
    public PlayerModuleManifest Manifest { get; }
    public ModuleRecord Record { get; }

    PlayerModule(string folder, PlayerModuleManifest manifest, ModuleRecord record)
    {
        Folder = folder;
        Manifest = manifest;
        Record = record;
        Kinds = record.Kinds.Select(PackKindWords.Parse).OfType<PackKinds>().Aggregate((PackKinds)0, (a, k) => a | k);
    }

    public string Id => Manifest.Id;

    /// <summary>The kinds of its files.</summary>
    public PackKinds Kinds { get; }

    /// <summary>
    /// Whether it changes the rules or the world (a network game's machines must agree on it, and a save names it): a world file, or an
    /// interface binding that opens the advancement screen or the vault where 1.1 wouldn't.
    /// </summary>
    public bool Rules => PackKindWords.IsRules(Kinds) || Manifest.Code is not null || Scripts || RulesByActions;

    /// <summary>Whether it has scripts (its <see cref="ScriptsFolderName"/> folder): Java the game runs in its script sandbox.</summary>
    public bool Scripts => Directory.Exists(Path.Combine(Folder, ScriptsFolderName));

    /// <summary>Whether its interface bindings alone make it a rules module (<see cref="InterfaceActions.ChangeRules"/>).</summary>
    public bool RulesByActions => InterfaceActions.ChangeRules(Manifest.Actions, Manifest.Provides);

    public string DataFolder => Path.Combine(Folder, DataFolderName);

    /// <summary>Its archives' full paths, in the order the import found them.</summary>
    public IReadOnlyList<string> Archives => [.. Record.Archives.Select(a => Path.Combine(DataFolder, a.Path))];

    /// <summary>Its layer of the game's files.</summary>
    public PlayerModuleLayer Layer => new(Id, Manifest.Version.ToString(), Record.ContentHash, Kinds, DataFolder, Archives)
    {
        Actions = Manifest.Actions, Code = Manifest.Code, Provides = Manifest.Provides, Saves = Manifest.Saves, Chronicle = Manifest.Chronicle,
        StorytellerHide = Manifest.StorytellerHide,
    };

    /// <summary>The module, its version, and the first sixteen hex digits of its rules hash: <c>id version hash</c> (<see cref="PlayerModuleLayer.Stamp"/>).</summary>
    public string Stamp => Layer.Stamp;

    public override string ToString() => $"{Id} {Manifest.Version}";

    /// <summary>Opens the module in <paramref name="folder"/>, or returns null (and adds the reason) when it has no record, or its manifest or record can't be read.</summary>
    public static PlayerModule? Open(string folder, List<string> problems)
    {
        folder = Path.GetFullPath(folder);
        string recordPath = Path.Combine(folder, RecordName);
        if (!Directory.Exists(folder)) { problems.Add($"{folder}: there is no such folder (Vitomir keeps the modules it added in the user folder's PlayerModules)"); return null; }
        if (!File.Exists(recordPath)) { problems.Add($"{folder}: its import did not finish (no {RecordName}): add it again"); return null; }
        var manifest = PlayerModuleManifest.Read(folder, problems);
        if (manifest is null) return null;
        ModuleRecord? record;
        try { record = JsonSerializer.Deserialize<ModuleRecord>(File.ReadAllText(recordPath), Json); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            problems.Add($"{recordPath}: cannot be read ({e.Message}): add the module again");
            return null;
        }
        if (record is null || record.Id != manifest.Id)
        {
            problems.Add($"{recordPath}: is not the record of the module {manifest.Id}: add it again");
            return null;
        }
        return new PlayerModule(folder, manifest, record);
    }

    /// <summary>
    /// Checks whether its files are as imported: every data file and archive is there at its size, its manifest is the one imported (by
    /// its hash), and no file in <c>Data\</c> was put there except by the import (one added by hand is named, and refused by its class when
    /// it is code or a program). Returns the problems, none when it is whole. This checks sizes only: a file changed in place at the same
    /// size is found by <see cref="Verify"/>, which hashes.
    /// </summary>
    public IReadOnlyList<string> CheckWhole()
    {
        var problems = new List<string>();
        foreach (var f in Record.Files.Where(f => f.In is null))
        {
            var full = Path.Combine(DataFolder, f.Path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) problems.Add($"{f.Path}: missing since the import");
            else if (new FileInfo(full).Length != f.Size) problems.Add($"{f.Path}: not the size it was imported at");
        }
        foreach (var a in Record.Archives)
        {
            var full = Path.Combine(DataFolder, a.Path);
            if (!File.Exists(full)) problems.Add($"{a.Path}: missing since the import");
            else if (new FileInfo(full).Length != a.Size) problems.Add($"{a.Path}: not the size it was imported at");
        }
        foreach (var rel in NotImported())
        {
            var c = PackFiles.Classify(rel);
            problems.Add(c.Class is PackFileClass.Code or PackFileClass.Program
                ? $"{rel}: put there after the import, and refused: {c.Why} (a module's Data folder carries data only)"
                : $"{rel}: {AddedByHand}");
        }
        string damaged = Path.Combine(Folder, DamagedName);
        if (File.Exists(damaged))
            foreach (var line in File.ReadAllLines(damaged).Where(l => l.Contains(':')).Except(problems))
                problems.Add($"{line} (found by Verify): remove the module and add it again");
        string manifestPath = Path.Combine(Folder, PlayerModuleManifest.FileName);
        if (File.Exists(manifestPath) && Hash(File.ReadAllBytes(manifestPath)) != Record.ManifestHash)
            problems.Add($"{PlayerModuleManifest.FileName}: changed since the import: add the module again to check it");
        return problems;
    }

    /// <summary>What <see cref="CheckWhole"/> says about a data file put in its <c>Data\</c> by hand (one that isn't code or a program).</summary>
    public const string AddedByHand = "put there after the import: add the module again from its source to take it in";

    /// <summary>Returns the files in its <c>Data\</c> that its import didn't put there (by their 1.1 paths, separated by <c>/</c>, in the folder's order).</summary>
    public IReadOnlyList<string> NotImported()
    {
        var found = new List<string>();
        if (!Directory.Exists(DataFolder)) return found;
        var expected = new HashSet<string>(Record.Files.Where(f => f.In is null).Select(f => f.Path).Concat(Record.Archives.Select(a => a.Path)), StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(DataFolder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string rel = Path.GetRelativePath(DataFolder, file).Replace(Path.DirectorySeparatorChar, '/');
            if (!expected.Contains(rel)) found.Add(rel);
        }
        return found;
    }

    /// <summary>
    /// Returns the data files put in its <c>Data\</c> by hand since its import (<see cref="NotImported"/> minus code and program files,
    /// which are refused on their own). The game doesn't play them, and an update from the module's own folder takes them in when they are
    /// there.
    /// </summary>
    public IReadOnlyList<string> HandAdded() =>
        [.. NotImported().Where(rel => PackFiles.Classify(rel).Class is not (PackFileClass.Code or PackFileClass.Program))];

    /// <summary>Checks as <see cref="CheckWhole"/> does, and also every file's SHA-256 against the record's.</summary>
    public IReadOnlyList<string> Verify()
    {
        var problems = CheckWhole().ToList();
        if (problems.Count > 0) return problems;
        foreach (var f in Record.Files.Where(f => f.In is null))
            if (HashFile(Path.Combine(DataFolder, f.Path.Replace('/', Path.DirectorySeparatorChar))) != f.Sha256) problems.Add($"{f.Path}: changed since the import");
        foreach (var a in Record.Archives)
            if (HashFile(Path.Combine(DataFolder, a.Path)) != a.Sha256) problems.Add($"{a.Path}: changed since the import");
        return problems;
    }

    /// <summary>
    /// Verify, as the launcher's Modules page asks for it: <see cref="Verify"/>, and when anything is wrong, writes the mark
    /// (<see cref="DamagedName"/>), so that the module is an error at every check until it is removed and added again. Returns the
    /// problems, none when it is as imported. A good verification doesn't remove an earlier one's mark (only importing the module does).
    /// </summary>
    public IReadOnlyList<string> VerifyAndMark()
    {
        var problems = Verify().Where(p => !p.EndsWith("(found by Verify): remove the module and add it again", StringComparison.Ordinal)).ToList();
        if (problems.Count > 0) File.WriteAllLines(Path.Combine(Folder, DamagedName), problems);
        return problems;
    }

    /// <summary>
    /// Returns the content hash: SHA-256, in hex, over each loose data file's 1.1 path (lower case) and SHA-256, and each archive's name and
    /// SHA-256, one per line, sorted. Two imports of the same files give the same hash, wherever they came from.
    /// </summary>
    public static string ContentHashOf(IEnumerable<ModuleFileRecord> files, IEnumerable<ModuleArchiveRecord> archives,
                                       IEnumerable<ModuleArchiveRecord>? code = null)
    {
        // A module's code is part of what it is (since 1.2.0): each of its files is a line, so two machines with different code differ. With
        // no code, the hash is as it always was.
        var lines = files.Where(f => f.In is null).Select(f => $"{f.Path.ToLowerInvariant()}\t{f.Sha256}")
            .Concat(archives.Select(a => $"archive {a.Path.ToLowerInvariant()}\t{a.Sha256}"))
            .Concat((code ?? []).Select(c => $"code {c.Path.ToLowerInvariant()}\t{c.Sha256}"))
            .Order(StringComparer.Ordinal);
        return Hash(Encoding.UTF8.GetBytes(string.Join('\n', lines)));
    }

    /// <summary>Returns the SHA-256 of bytes, in hex.</summary>
    public static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    /// <summary>Returns the SHA-256 of a file, in hex.</summary>
    public static string HashFile(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }

    internal static void WriteRecord(string folder, ModuleRecord record)
    {
        FileReplace.WriteAllText(Path.Combine(folder, RecordName), JsonSerializer.Serialize(record, Json));
    }
}
