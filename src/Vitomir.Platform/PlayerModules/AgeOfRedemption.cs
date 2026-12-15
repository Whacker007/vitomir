// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Age of Redemption (Javokis, e-mods.net), recognized when it is added: a 1.1 mod of data and scripts whose scripts read their rules
// from files next to the game. None of AoR's content is in Vitomir: only where its own files go, by their names.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// Age of Redemption, recognized on import: a bare pack whose data starts with an <c>AoR.nob</c> at its top (the files its installer
/// carries, all side by side, or the <c>AoR</c> folder of a game it was installed into, with its rules in <c>Config\</c>). 1.1 runs it
/// with <c>-user aor -chron aor_sp</c> and a copy of its program whose saves folder is <c>AoR_Saves</c>. Its scripts open
/// <c>AoR\Config\*.txt</c> (its rules and the settings its configuration program writes), <c>AoR\Config\Animations\*.txt</c> and
/// <c>AoR\AoR.nob</c>, and write their logs to <c>AoR\systemlog_*.txt</c>, all from the game's folder. (Its installer, an MSI, lays it
/// out like this: the program in the game's folder; <c>AoR.nob</c>, <c>Codex.nob</c>, the settings program and the readme in
/// <c>AoR\</c>; the rules in <c>AoR\Config\</c> and <c>AoR\Config\Animations\</c>; and three dialogue lines in <c>Sounds\Dialog\</c>.)
/// So the module gets its own id and name; <c>"saves": "AoR_Saves"</c> and <c>"chronicle": "aor_sp"</c>; <c>AoR.nob</c> as its data,
/// with a copy in <c>Files\AoR\</c> and its rules in <c>Files\AoR\Config\</c> (what its scripts read as the game's folder); and its
/// <c>Codex.nob</c>'s classes as its scripts. Its two programs are left out.
/// </summary>
public static class AgeOfRedemption
{
    public const string Id = "age-of-redemption";
    public const string Name = "Age of Redemption";
    /// <summary>Its saves folder (1.1's, renamed in its copy of the program).</summary>
    public const string Saves = "AoR_Saves";
    /// <summary>The single-player chronicle a new game starts (its <c>-chron aor_sp</c>).</summary>
    public const string Chronicle = "aor_sp";
    /// <summary>Its data, and the archive its scripts also open by name.</summary>
    public const string Archive = "AoR.nob";

    /// <summary>Its builds by their <c>Codex.nob</c>'s SHA-256: 2017 v1.1 build 8 (2018-04-08) is 2017.1.8.</summary>
    static readonly Dictionary<string, ModuleVersion> Builds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["1fd3c3d8c59abbadaeb0b283469672419fee084b8a774f5f04d6367d9bb8ff72"] = new(2017, 1, 8),
    };

    /// <summary>Returns whether a bare pack (its files by their paths under its data's root) is Age of Redemption: an <c>AoR.nob</c> at its top.</summary>
    public static bool Is(IEnumerable<string> rels) => rels.Any(r => r.Equals(Archive, StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns the build that a <c>Codex.nob</c> with that SHA-256 is, or null.</summary>
    public static ModuleVersion? Build(string codexSha) => Builds.TryGetValue(codexSha, out var v) ? v : null;

    /// <summary>
    /// Returns where one of its files goes in the module's <c>Files</c> folder (a module path, <c>Files/AoR/…</c>), or null when it doesn't go
    /// there: <c>AoR.nob</c> (which is also its data); an installed game's <c>Config\…</c> and <c>Animations\…</c> as they are; and its
    /// installer's side-by-side rules by their names: <c>config*.txt</c>, <c>ammoOverhaul_*.txt</c> and <c>recipes_*.txt</c> into
    /// <c>Config\</c>, and <c>global_*.txt</c> (the animation lists) into <c>Config\Animations\</c>, where its scripts look for them.
    /// </summary>
    public static string? FilesTarget(string rel)
    {
        rel = rel.Replace('\\', '/');
        string files = PlayerModule.ScriptFilesFolderName + "/AoR/";
        if (rel.Equals(Archive, StringComparison.OrdinalIgnoreCase)) return files + Archive;
        var parts = rel.Split('/');
        if (parts.Length > 1 && parts[0].Equals("Config", StringComparison.OrdinalIgnoreCase)) return files + "Config/" + string.Join('/', parts[1..]);
        if (parts.Length > 1 && parts[0].Equals("Animations", StringComparison.OrdinalIgnoreCase)) return files + "Config/Animations/" + string.Join('/', parts[1..]);
        if (parts.Length != 1 || !rel.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) return null;
        if (rel.StartsWith("config", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("ammoOverhaul_", StringComparison.OrdinalIgnoreCase)
            || rel.StartsWith("recipes_", StringComparison.OrdinalIgnoreCase))
            return files + "Config/" + rel;
        if (rel.StartsWith("global_", StringComparison.OrdinalIgnoreCase)) return files + "Config/Animations/" + rel;
        return null;
    }

    /// <summary>
    /// Returns where one of its files goes in the module's data, or null: its installer puts its three dialogue lines (an <c>.mp3</c>, with
    /// the <c>.nlp</c> mouth track next to each) in the game's <c>Sounds\Dialog\</c>, where 1.1 looks for a line's recording.
    /// </summary>
    public static string? DataTarget(string rel) =>
        !rel.Contains('/') && (rel.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".nlp", StringComparison.OrdinalIgnoreCase))
            ? "sounds/dialog/" + rel : null;

    /// <summary>Its two programs, by name, with what each one was for.</summary>
    public static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Vampire_aor.exe"] = "Age of Redemption's copy of the game's program (its saves folder renamed AoR_Saves, the disc check taken out): "
                              + "Vitomir runs the game itself, and the module keeps its saves in AoR_Saves",
        ["AgeOfRedemptionConfig.exe"] = "Age of Redemption's settings program: it writes AoR\\Config\\config.txt, which the module keeps in its "
                                        + "Files\\AoR\\Config folder",
        ["Age Of Redemption Config.exe"] = "Age of Redemption's settings program, as its installer names it: it writes AoR\\Config\\config.txt, "
                                           + "which the module keeps in its Files\\AoR\\Config folder",
    };

    /// <summary>What the import says about it.</summary>
    public const string Note =
        "Age of Redemption: its data (AoR.nob) and its scripts (Codex.nob's classes, run in Vitomir's script sandbox) are imported; "
        + "a new game starts its chronicle aor_sp and its saves are kept in AoR_Saves, apart from the base game's; its rules and settings "
        + "are in the module's Files\\AoR\\Config folder, where its scripts read them; its own program and its settings program are left out";
}
