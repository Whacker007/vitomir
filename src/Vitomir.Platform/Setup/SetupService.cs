// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The setup and import tool's logic, as one service: what the command line and the launcher's Setup page both call.
using System.Globalization;
using System.Text.RegularExpressions;

namespace Vitomir.Platform.Setup;

/// <summary>One of 1.1's things to import, by its name (<c>SP4</c>), into another slot when <see cref="As"/> names one (<c>SP12</c>).</summary>
public sealed record OriginalPick(string Id, string? As = null)
{
    /// <summary>Parses a pick as the command line writes it: <c>SP4</c>, or <c>SP4=SP12</c> for another slot.</summary>
    public static OriginalPick Parse(string text) =>
        text.IndexOf('=') is var eq and > 0 ? new(text[..eq].Trim(), text[(eq + 1)..].Trim()) : new(text.Trim());
}

/// <summary>
/// The setup and import tool's logic: finding the player's 1.1, checking it against the manifest, importing its data into the user
/// folder, listing 1.1's own saves and importing them into the Classic module's folder, and finding FFmpeg. It prints nothing: each step
/// returns a report (and its progress through <see cref="IProgress{T}"/>), with refusals among its results, so that the command line
/// (<c>vitomir-platform --setup</c>) reports them in text and the launcher's Setup page shows them. The two imports are two calls:
/// <see cref="ImportData"/> and <see cref="ImportOriginals"/>. Vitomir's own old user data (<c>%LOCALAPPDATA%\Vitomir</c>) is never read.
/// </summary>
public sealed class SetupService(string userData, DataManifest manifest, ISetupMachine machine, ISaveImporter importer, string madeBy)
{
    /// <summary>The platform's user data (<c>%LOCALAPPDATA%\Vitomir</c>, or <c>VITOMIR_USERDATA</c>).</summary>
    public string UserData { get; } = Path.GetFullPath(userData);

    /// <summary>Returns the same service for another user folder (the launcher's, once the player has chosen or moved it), keeping its importer.</summary>
    public SetupService With(string otherUserData) => new(otherUserData, Manifest, Machine, importer, madeBy);

    /// <summary>The manifest the install is checked against (this program's, <see cref="DataManifest.Builtin"/>, unless a developer's is given).</summary>
    public DataManifest Manifest { get; } = manifest;

    public ISetupMachine Machine { get; } = machine;

    /// <summary>Where the base game's data is imported: <c>&lt;user data&gt;\Imported\vtmr-1.1</c>.</summary>
    public string DataFolder => ImportedData.Folder(UserData);

    /// <summary>The Classic module's own folder in the user data (<c>Modules\classic</c>, <c>LoopCommand.UserFolderOf</c>).</summary>
    public string ClassicFolder => Path.Combine(UserData, "Modules", "classic");

    /// <summary>Its saves folder (<c>SP0.vsave</c>, the autosave, to <c>SP29.vsave</c>, and the network games' <c>MP&lt;n&gt;.vsave</c>).</summary>
    public string SavesFolder => Path.Combine(ClassicFolder, "Saves");

    /// <summary>Its multiplayer characters (<c>&lt;name&gt;.vplayer</c>; <c>NetPlay.CryptFolder</c>, <c>Net.Crypt</c>).</summary>
    public string CryptFolder => Path.Combine(ClassicFolder, "Crypt");

    /// <summary>Returns where one of 1.1's things would be imported to: its slot in <see cref="SavesFolder"/> or its file in <see cref="CryptFolder"/>; null when it can't be imported.</summary>
    public string? TargetOf(OriginalItem item) => item.ImportsAs is not { } file ? null
        : Path.Combine(item.Kind == OriginalKind.Character ? CryptFolder : SavesFolder, file);

    /// <summary>
    /// Returns the character file kept in <see cref="CryptFolder"/> under <paramref name="file"/>'s name, compared ignoring case (as the game
    /// finds a character by its name: <c>NetPlay</c>, and Windows' own folders), or null.
    /// </summary>
    public string? KeptCharacter(string file)
    {
        string exact = Path.Combine(CryptFolder, file);
        if (File.Exists(exact)) return exact;
        if (!Directory.Exists(CryptFolder)) return null;
        return Directory.EnumerateFiles(CryptFolder, "*" + OriginalGames.CharacterExtension)
            .FirstOrDefault(f => Path.GetFileName(f).Equals(file, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Step 1: finds every install, with its store and how it was found (<see cref="InstallFinder"/>).</summary>
    public IReadOnlyList<InstallCandidate> Find(string? named = null) => InstallFinder.Find(Machine, named);

    /// <summary>Returns the install to use among those found: the one named, or else the first GOG or Steam copy, or else the first.</summary>
    public static InstallCandidate? Choose(IReadOnlyList<InstallCandidate> found, string? named = null)
    {
        if (named is not null)
        {
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(named));
            return found.FirstOrDefault(c => c.Folder.Equals(full, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        }
        return found.FirstOrDefault(c => c.Supported) ?? found.FirstOrDefault();
    }

    /// <summary>Step 2: checks an install (<see cref="DataCheck"/>).</summary>
    public DataCheckReport Check(string install, CheckDepth depth, IProgress<SetupProgress>? progress = null, CancellationToken cancel = default) =>
        DataCheck.Run(install, Manifest, depth, progress, cancel);

    /// <summary>
    /// Step 3: imports the base game's data (<see cref="DataImport"/>), then recooks its templates, scenes and camera paths as text next to it
    /// (<see cref="Vitomir.Formats.Recooked"/>). A recooking that fails leaves the import accepted: the game then reads the original files, and
    /// makes the recooked ones at its next start.
    /// </summary>
    public DataImportReport ImportData(string install, IProgress<SetupProgress>? progress = null, CancellationToken cancel = default)
    {
        var report = DataImport.Run(install, DataFolder, Manifest, Machine, madeBy, progress, cancel);
        if (report.Accepted && Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(DataFolder)) is { } imported)
        {
            try { Vitomir.Formats.Recooked.Make(DataFolder, Path.Combine(imported, Vitomir.Formats.Recooked.FolderName), madeBy); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or Vitomir.Formats.NodFormatException) { }
        }
        return report;
    }

    /// <summary>Verify Files: reads the imported game files whole, checks them against their manifest, and finds extra files (<see cref="DataVerify.Run"/>).</summary>
    public DataVerifyReport Verify(IProgress<SetupProgress>? progress = null, CancellationToken cancel = default) => DataVerify.Run(UserData, progress, cancel);

    /// <summary>Repair: copies again what a verification found, from the copy of the game the files came from (<see cref="DataVerify.Repair"/>).</summary>
    public DataRepairReport Repair(DataVerifyReport verified, IProgress<SetupProgress>? progress = null, CancellationToken cancel = default) =>
        DataVerify.Repair(verified, progress, cancel);

    /// <summary>Returns the imported data as a start finds it (<see cref="ImportedData.Open"/>).</summary>
    public ImportedState Imported(bool developer = false) => ImportedData.Open(UserData, DataManifest.Builtin, developer);

    /// <summary>Step 4: lists 1.1's own saves, network games and characters in an install (<see cref="OriginalGames"/>).</summary>
    public IReadOnlyList<OriginalItem> Originals(string install) => OriginalGames.List(install);

    static readonly Regex SlotName = new("^(SP|MP)([0-9]{1,2})$", RegexOptions.IgnoreCase);

    /// <summary>
    /// Step 5: imports the chosen ones into the Classic module's saves, each through the game's own save import (<see cref="ISaveImporter"/>),
    /// with the game's files from the imported data when it is ready, or else the install's own. <b>Nothing is written over without
    /// <paramref name="replace"/></b>: a save already in the slot refuses the import, naming it; with it, the old one is kept next to it as
    /// <c>.previous</c>, as a save over a slot keeps one (<c>SaveArchive.Write</c>). A save goes to the slot of its own number (1.1's
    /// <c>SP4</c> to <c>SP4.vsave</c>; 1.1's slot 0 is its autosave, as Vitomir's is), or to the one its pick names, of the same family (a
    /// network game's save to <c>MP&lt;n&gt;</c>). <b>A character</b> goes to the Classic module's Crypt as <c>&lt;its name&gt;.vplayer</c>,
    /// or under the name its pick gives (<c>npf000000=Anna</c>), by the same rule: one of that name already kept there (ignoring case) refuses
    /// it, and <paramref name="replace"/> replaces it, keeping it as <c>.previous</c>. One whose file can't be read is refused, with the reason
    /// (<see cref="OriginalItem.Why"/>).
    /// </summary>
    public IReadOnlyList<SaveImportResult> ImportOriginals(string install, IEnumerable<OriginalPick> picks, bool replace, CancellationToken cancel = default)
    {
        var items = Originals(install);
        var state = Imported();
        string data = state.Ready ? state.Folder : Path.GetFullPath(install);
        var results = new List<SaveImportResult>();
        foreach (var pick in picks)
        {
            cancel.ThrowIfCancellationRequested();
            var item = items.FirstOrDefault(i => i.Id.Equals(pick.Id, StringComparison.OrdinalIgnoreCase));
            SaveImportResult Refuse(OriginalItem it, string why, string? target = null) => new(it, target, false, true, why, []);
            if (item is null)
            {
                results.Add(Refuse(new(OriginalKind.Save, pick.Id, "", default, "", null),
                    $"{pick.Id}: no such save or character in {Path.Combine(install, "SaveGames")} or {Path.Combine(install, "Crypt")}"));
                continue;
            }
            if (item.ImportsAs is null) { results.Add(Refuse(item, $"{item.Id}: not imported: {item.Why ?? "it cannot be read"}")); continue; }
            if (item.Kind == OriginalKind.Character)
            {
                string? renamed = pick.As is null ? null : OriginalGames.CleanName(pick.As);
                if (renamed is { Length: 0 }) { results.Add(Refuse(item, $"{item.Id}: a character needs a name to be kept by ({item.Id}=<name>)")); continue; }
                string file = renamed is null ? item.ImportsAs : OriginalGames.CharacterFile(renamed);
                string as_ = renamed ?? item.Name ?? item.Id;
                if (KeptCharacter(file) is { } kept && !replace)
                {
                    results.Add(Refuse(item, $"{item.Id}: a character called {as_} is kept already ({kept}): not written over (--replace replaces it, "
                                             + $"keeping it as {Path.GetFileName(kept)}.previous; or import it under another name, {item.Id}=<name>)", kept));
                    continue;
                }
                string target = KeptCharacter(file) ?? Path.Combine(CryptFolder, file);
                results.Add(Place(item, target, CryptFolder, ".tmp", replace, $"imported as {as_}, {target}",
                                  temp => importer.Import(item.Path, temp, data, renamed, cancel)));
                continue;
            }
            string slot = pick.As ?? Path.GetFileNameWithoutExtension(item.ImportsAs);
            var m = SlotName.Match(slot);
            string family = item.Kind == OriginalKind.NetworkSave ? "MP" : "SP";
            if (!m.Success || int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) >= OriginalGames.Slots || !m.Groups[1].Value.Equals(family, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(Refuse(item, $"{item.Id}: {slot} is not a slot for it ({family}0 to {family}{OriginalGames.Slots - 1}" +
                                         (family == "MP" ? ", a network game's" : ", a single-player game's") + ")"));
                continue;
            }
            string saveTarget = Path.Combine(SavesFolder, family + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + ".vsave");
            if (File.Exists(saveTarget) && !replace)
            {
                results.Add(Refuse(item, $"{item.Id}: {Path.GetFileName(saveTarget)} is there already ({saveTarget}): not written over (--replace replaces it, "
                                         + $"keeping it as {Path.GetFileName(saveTarget)}.previous; or import it into another slot, {item.Id}={family}<n>)", saveTarget));
                continue;
            }
            results.Add(Place(item, saveTarget, SavesFolder, ".vsave", replace, $"imported as {saveTarget}", temp => importer.Import(item.Path, temp, data, cancel)));
        }
        return results;
    }

    /// <summary>
    /// Runs one import into a file of its own next to <paramref name="target"/>, and moves it over the target when it is done: the existing one
    /// (only with <paramref name="replace"/>) is kept as <c>.previous</c>; one that appeared meanwhile, without it, is left alone; and nothing is
    /// left behind.
    /// </summary>
    static SaveImportResult Place(OriginalItem item, string target, string folder, string extension, bool replace, string done, Func<string, (int Code, IReadOnlyList<string> Lines)> run)
    {
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, $".setup-{Guid.NewGuid():N}{extension}");
        try
        {
            var (code, lines) = run(temp);
            if (code != 0 || !File.Exists(temp)) return new(item, target, false, false, $"{item.Id}: the import failed (exit code {code})", lines);
            if (File.Exists(target))
            {
                if (!replace) return new(item, target, false, true, $"{item.Id}: {Path.GetFileName(target)} appeared while it was imported: not written over", lines);
                File.Copy(target, target + ".previous", overwrite: true);
            }
            File.Move(temp, target, overwrite: replace);
            return new(item, target, true, false, $"{item.Id} \"{item.Description}\" {done}", lines);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(item, target, false, false, $"{item.Id}: {e.Message}", []); }
        finally
        {
            foreach (var leftover in new[] { temp, temp + ".writing" })
                try { if (File.Exists(leftover)) File.Delete(leftover); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Step 6: finds the player's FFmpeg where the game looks for it (<see cref="FFmpegSearch"/>), or returns null, in which case the movies are skipped.</summary>
    public static FFmpegFound? FFmpeg(string? told = null) => FFmpegSearch.Find(told);
}
