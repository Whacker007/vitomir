// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A player module as the game reads it: its layer of the game's files, its kinds and its code. The import, the checks and the store
// stay with the platform; this is what the game is given of a module.
using System.Security.Cryptography;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// The kinds of files in a player module (a module can be several kinds). <see cref="Look"/>: textures, materials, skin sets, sounds,
/// text strings and films, which only affect each player's own view. <see cref="World"/>: chronicles and their files, levels, scenes,
/// templates, conversations, quests, stores, paths, the game's tables, the models (a model's bounding box is its thing's collision
/// box and reach) and their motions, which change what is played. <see cref="Interface"/>: the interface's layouts (<c>.nui</c>),
/// pictures and fonts (<c>ui\</c>). A module with any <see cref="World"/> file is a <b>rules module</b>
/// (<see cref="PackKindWords.IsRules"/>): every machine in a network game must have it, and a save names it.
/// </summary>
[Flags]
[Preview]
public enum PackKinds { Look = 1, World = 2, Interface = 4 }

/// <summary>The kinds as written in the manifest and in the log lines.</summary>
[Preview]
public static class PackKindWords
{
    /// <summary>Returns one kind from its word (<c>look</c>, <c>world</c>, <c>interface</c>), or null.</summary>
    public static PackKinds? Parse(string? word) => word switch
    {
        "look" => PackKinds.Look,
        "world" => PackKinds.World,
        "interface" => PackKinds.Interface,
        _ => null,
    };

    /// <summary>Returns the kinds in a set, in the order look, world, interface.</summary>
    public static IEnumerable<string> List(PackKinds kinds)
    {
        if (kinds.HasFlag(PackKinds.Look)) yield return "look";
        if (kinds.HasFlag(PackKinds.World)) yield return "world";
        if (kinds.HasFlag(PackKinds.Interface)) yield return "interface";
    }

    /// <summary>Returns the kinds as one word list (<c>look, interface</c>), or <c>no data</c>.</summary>
    public static string Words(PackKinds kinds) => kinds == 0 ? "no data" : string.Join(", ", List(kinds));

    /// <summary>Returns whether a module of these kinds changes the rules or the world (a network game's machines must agree on it).</summary>
    public static bool IsRules(PackKinds kinds) => kinds.HasFlag(PackKinds.World);
}

/// <summary>
/// A player module's code (the module SDK, since 1.2.0): its assembly's path in the module (under <c>bin/</c>), the type in it that
/// implements <c>Vitomir.Classic.Sdk.IClassicMod</c>, and the SDK version it was built for.
/// </summary>
[Preview]
public sealed record ModuleCode(string Assembly, string Type, ModuleVersion Sdk)
{
    /// <summary>The folder that holds a module's code; everything the code needs is under it.</summary>
    public const string Folder = "bin";

    /// <summary>Returns what is wrong with an assembly's path, or null when it is valid: a relative <c>.dll</c> path under <c>bin/</c>, with no <c>..</c>, using only letters, digits and <c>._-/</c>.</summary>
    public static string? AssemblyProblem(string? path)
    {
        if (path is not { Length: > 0 }) return "the path of the module's assembly, such as \"bin/MyMod.dll\"";
        string p = path.Replace('\\', '/');
        if (!p.StartsWith(Folder + "/", StringComparison.OrdinalIgnoreCase) || !p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            return $"'{path}' must be a .dll in the module's {Folder}/ folder, such as \"bin/MyMod.dll\"";
        if (p.Length > 120 || p.Split('/').Any(part => part is "" or "." or "..") || p.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or '/')))
            return $"'{path}' must be a plain path: up to 120 characters, letters, digits, '.', '_', '-' and '/', no '..'";
        return null;
    }

    /// <summary>Returns what is wrong with a type's name, or null when it is valid: a full .NET type name of letters, digits, <c>_</c> and dots.</summary>
    public static string? TypeProblem(string? type)
    {
        if (type is not { Length: > 0 }) return "the full name of the type that implements IClassicMod, such as \"MyMod.Mod\"";
        if (type.Length > 200 || type.Split('.').Any(part => part.Length == 0 || char.IsAsciiDigit(part[0]) || part.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '_'))))
            return $"'{type}' is not a type's full name (namespaces and the type, separated by dots)";
        return null;
    }
}

/// <summary>
/// One layer of the game's files from a player module, as passed to the engine's files (<c>--player-module &lt;folder&gt;</c>): its id,
/// version and content hash, whether it is a rules module, its loose files' folder (<c>Data\</c>) and its archives. Created by the
/// platform's import from an imported module, or read back from its folder (the platform's <c>PlayerModule.OpenLayer</c>). The game
/// reads its files and bindings, never its import.
/// </summary>
[Preview]
public sealed record PlayerModuleLayer(string Id, string Version, string ContentHash, PackKinds Kinds, string DataFolder, IReadOnlyList<string> Archives)
{
    /// <summary>The scripts folder inside a module's folder (since 1.2.0): Java sources and compiled classes laid out like 1.1's Codex folder.</summary>
    public const string ScriptsFolderName = "Codex";

    /// <summary>The folder a module's scripts read as the game's folder (since 1.2.0): its own settings and archives, as 1.1's mods kept them.</summary>
    public const string ScriptFilesFolderName = "Files";

    /// <summary>Its interface elements bound to Vitomir's own actions, as written in its manifest (<see cref="InterfaceActions"/>).</summary>
    public IReadOnlyDictionary<string, string> Actions { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Its code (the module SDK, since 1.2.0), or null for a data-only module.</summary>
    public ModuleCode? Code { get; init; }

    /// <summary>The interface actions its code provides (its manifest's <c>provides</c>).</summary>
    public IReadOnlyDictionary<string, InterfaceAction> Provides { get; init; } = new Dictionary<string, InterfaceAction>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Its own saves folder (its manifest's <c>saves</c>), or null.</summary>
    public string? Saves { get; init; }

    /// <summary>The chronicle a new game starts (its manifest's <c>chronicle</c>), or null.</summary>
    public string? Chronicle { get; init; }

    /// <summary>
    /// The templates it keeps off the Storyteller's object list (its manifest's <c>storytellerHide</c>, since 2.0.1): lines of a name list
    /// (<see cref="NameList"/>), read after the game's own and before the player's file, so a player's line wins. A list, not a rule:
    /// nothing reads it but the host's own list, so it is no part of the rules hash.
    /// </summary>
    public IReadOnlyList<string> StorytellerHide { get; init; } = [];

    /// <summary>The module's own folder (its <c>module.json</c>, <c>bin\</c> and <c>Data\</c>).</summary>
    public string ModuleFolder => Path.GetDirectoryName(DataFolder.TrimEnd('\\', '/')) ?? DataFolder;

    /// <summary>
    /// Whether it changes the rules or the world: it has a world file (<see cref="PackKindWords.IsRules"/>), a binding that opens the
    /// advancement screen or the vault where 1.1 wouldn't (<see cref="InterfaceActions.ChangeRules"/>), or code (which can change
    /// anything, so everyone in a network game must have the same).
    /// </summary>
    public bool Rules => PackKindWords.IsRules(Kinds) || Code is not null || Scripts || InterfaceActions.ChangeRules(Actions, Provides);

    /// <summary>Whether it has scripts (since 1.2.0: a <c>Codex</c> folder in its module folder, <see cref="ScriptsFolderName"/>), which also change the rules.</summary>
    public bool Scripts => Directory.Exists(Path.Combine(ModuleFolder, ScriptsFolderName));

    /// <summary>Its name in a network game's identity and in a save: <c>id version hash</c>, where hash is the first sixteen hex digits of the rules hash (<see cref="RulesHash"/>).</summary>
    public string Stamp => $"{Id} {Version} {RulesHash[..Math.Min(16, RulesHash.Length)]}";

    /// <summary>
    /// Everything that decides its rules, as one hash. It is the content hash when the module binds no interface element (so a
    /// look-only or data-only module's stamp is its content hash, as before bindings existed). Otherwise it is a hex SHA-256 over the
    /// content hash and a canonical form of its <see cref="Actions"/> (<see cref="CanonicalActions"/>), so two machines with the same
    /// files but different bindings differ.
    /// </summary>
    public string RulesHash => RulesHashOf(ContentHash, Actions);

    /// <summary>Returns the rules hash of a content hash and bindings (<see cref="RulesHash"/>).</summary>
    public static string RulesHashOf(string contentHash, IReadOnlyDictionary<string, string> actions) =>
        actions.Count == 0 ? contentHash
            : Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(contentHash + "\nactions " + CanonicalActions(actions))));

    /// <summary>
    /// Returns bindings as one canonical text: a JSON object with element names and actions in lowercase (both are read
    /// case-insensitively), keys sorted ordinally, and no spaces: <c>{"sblvlup":"open-advancement","sbvault":"open-vault"}</c>.
    /// </summary>
    public static string CanonicalActions(IReadOnlyDictionary<string, string> actions)
    {
        using var stream = new MemoryStream();
        using (var w = new System.Text.Json.Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            foreach (var (element, action) in actions.Select(a => (a.Key.ToLowerInvariant(), a.Value.ToLowerInvariant())).OrderBy(a => a.Item1, StringComparer.Ordinal))
                w.WriteString(element, action);
            w.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}

/// <summary>
/// The player's modules, a platform service (provided at the services door): an imported module's folder, read the way the game
/// reads it (<see cref="PlayerModuleLayer"/>). The import, the checks and the store stay with the platform.
/// </summary>
[Preview]
public interface IPlayerModules
{
    /// <summary>Returns the layer of the imported module in <paramref name="folder"/>, or null when it isn't one (adding what is wrong to <paramref name="problems"/>).</summary>
    PlayerModuleLayer? Open(string folder, List<string>? problems = null);
}
