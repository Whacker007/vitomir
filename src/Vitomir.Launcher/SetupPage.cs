// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The launcher's Setup page: the setup, step by step, through its SetupService.
using System.Globalization;
using Vitomir.Platform.Host;
using Vitomir.Platform.Setup;

namespace Vitomir.Launcher;

/// <summary>A line of a page's words: plain, or a warning (shown in amber).</summary>
public readonly record struct PageLine(string Text, bool Warn = false, bool Detail = false, bool Caution = false);

/// <summary>
/// The Setup page: the setup, step by step, <b>through <see cref="SetupService"/></b> (never by reading <c>--setup</c>'s output), so it
/// does what the command line does, with the same calls:
/// <list type="number">
/// <item>finding the copies of the game (<see cref="SetupService.Find"/>: GOG's and Steam's own copies) and selecting one
/// (<see cref="SetupService.Choose"/> first), or a folder typed or browsed to (<see cref="UseFolder"/>);</item>
/// <item>the check (<see cref="StartCheck"/>, by size) and its result in words (<see cref="CheckWords"/>); the import
/// (<see cref="StartImport"/>) with its progress, which can be stopped (<see cref="Cancel"/>) and continues where it stopped on the
/// next import (DataImport keeps every file that is already there and correct);</item>
/// <item>listing 1.1's own saves (<see cref="SetupService.Originals"/>) and importing the selected ones (<see cref="StartSaves"/>), never
/// over an existing save without asking (<see cref="AskReplace"/>, then <see cref="Replace"/>, by <c>--replace</c>'s rule: the old one
/// is kept as <c>.previous</c>; or <see cref="CancelReplace"/>);</item>
/// <item>finding FFmpeg (<see cref="SetupService.FFmpeg"/>), or offering <c>winget install --exact --id Gyan.FFmpeg</c>, run in a
/// console window the player sees, only when the button is pressed (<see cref="InstallFFmpeg"/>).</item>
/// </list>
/// The long steps run on a thread of their own, and <see cref="Poll"/> takes their progress and their end on the launcher's thread.
/// Nothing here knows SDL or the screen: the launcher fills its data from this.
/// </summary>
public sealed class SetupPage(SetupService service, ILauncherShell shell, Action<string> say)
{
    /// <summary>Returns the same page over another service (the launcher's, once the player has chosen or moved the user folder), keeping its shell and its log.</summary>
    public SetupPage For(SetupService other) => new(other, shell, say);

    readonly object gate = new();
    Task? task;
    CancellationTokenSource? cancel;
    Action? done;
    SetupProgress? progress;
    string busy = "";

    /// <summary>The service it works through.</summary>
    public SetupService Service => service;

    /// <summary>The installs found by the last search.</summary>
    public IReadOnlyList<InstallCandidate> Installs { get; private set; } = [];

    /// <summary>The copy of the game selected (the one the steps work on), or null when none was found.</summary>
    public InstallCandidate? Chosen { get; private set; }

    /// <summary>The folder box's words (set them through <see cref="Typed"/> when the player types).</summary>
    public string Path { get; set; } = "";

    /// <summary>
    /// Whether <b>Another Folder</b> is selected (the folder box's radio, in the same group as the copies found) rather than one of the
    /// copies found. Its folder, once used (<see cref="UseFolder"/>), is then the copy of the game the steps work on.
    /// </summary>
    public bool Other { get; private set; }

    /// <summary>Whether game files are imported (a marker in the user folder), so that Verify Files has something to verify.</summary>
    public bool HasImport => Kept().HasImport;

    // Whether something is imported, and whether it is ready, read from the disk once after a step's end or a search and kept: the
    // launcher fills its screen every frame, and reading the imported files' record each time took most of a frame.
    (int At, bool HasImport, bool Ready, bool ReadyDeveloper)? kept;
    int looks;

    (int At, bool HasImport, bool Ready, bool ReadyDeveloper) Kept()
    {
        int at = Ends * 100_000 + looks;
        if (kept is { } k && k.At == at) return k;
        var now = (at, ImportedData.ReadMarker(service.DataFolder) is not null, service.Imported(false).Ready, service.Imported(true).Ready);
        kept = now;
        return now;
    }

    /// <summary>The last verification of the imported game files, or null.</summary>
    public DataVerifyReport? VerifyReport { get; private set; }

    /// <summary>Whether Repair is offered: the last verification found something wrong that it can fix (missing, changed or extra files).</summary>
    public bool CanRepair => VerifyReport is { Refusal: null, AllGood: false };

    /// <summary>Why the typed folder wasn't accepted, or null.</summary>
    public string? PathWhy { get; private set; }

    /// <summary>The last check's report, or null.</summary>
    public DataCheckReport? CheckReport { get; private set; }

    /// <summary>The last import's report, or null.</summary>
    public DataImportReport? ImportReport { get; private set; }

    /// <summary>The result of the last check or import, in words.</summary>
    public IReadOnlyList<PageLine> Result { get; private set; } = [];

    /// <summary>1.1's own saves and characters in the selected copy of the game.</summary>
    public IReadOnlyList<OriginalItem> Saves { get; private set; } = [];

    /// <summary>The saves selected to import (by id).</summary>
    public HashSet<string> Picked { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The result of the last import of saves.</summary>
    public IReadOnlyList<PageLine> SaveResult { get; private set; } = [];

    /// <summary>The saves for which the last import found a save already in the slot (to be asked about), or empty.</summary>
    public IReadOnlyList<SaveImportResult> AskReplace { get; private set; } = [];

    /// <summary>FFmpeg as found by the last search, or null.</summary>
    public FFmpegFound? FFmpeg { get; private set; }

    /// <summary>What the FFmpeg line says besides whether it was found (winget's result), or empty.</summary>
    public string FFmpegNote { get; private set; } = "";

    /// <summary>Whether a step is running now (the check, the import, the saves' import, or winget).</summary>
    public bool Busy { get { lock (gate) return task is { IsCompleted: false } || done is not null; } }

    /// <summary>What is running now (<c>check</c>, <c>import</c>, <c>saves</c>, <c>winget</c>), or empty.</summary>
    public string BusyWith { get { lock (gate) return Busy ? busy : ""; } }

    /// <summary>
    /// The running step's progress (0 to 1), the part it is in (an import first checks every size, <c>check</c>, then copies,
    /// <c>import</c>) and the file it is at, or null.
    /// </summary>
    public (float Share, string Step, string Item)? Progress
    {
        get
        {
            lock (gate)
            {
                if (progress is not { Total: > 0 } p) return null;
                return ((float)Math.Clamp(p.Done / (double)p.Total, 0, 1), p.Step, p.Item);
            }
        }
    }

    /// <summary>A test's hook: called with each progress report on the step's own thread (it may <see cref="Cancel"/>).</summary>
    internal Action<SetupProgress>? OnProgress { get; set; }

    /// <summary>Returns whether the imported data is ready now (a start would play from it).</summary>
    public bool Imported(bool developer) => developer ? Kept().ReadyDeveloper : Kept().Ready;

    // ---- searching ------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Searches again: finds the copies of the game (the typed folder among them when it is one), keeps the selected one when it is
    /// still found (otherwise the first of a store's), lists its saves, and looks for FFmpeg.
    /// </summary>
    public void Refresh()
    {
        looks++;
        // The copies the stores and the usual folders give are the radios; a typed folder stays with the Another Folder radio.
        Installs = service.Find();
        if (Other)
        {
            string typed = Path.Trim().Trim('"');
            Chosen = typed.Length > 0 && InstallFinder.IsInstall(typed) && Chosen is not null ? OfFolder(typed, service.Find(typed)) : null;
        }
        else
        {
            var keep = Chosen is null ? null : Installs.FirstOrDefault(c => Same(c.Folder, Chosen.Folder));
            Chosen = keep ?? SetupService.Choose(Installs);
            Other = Installs.Count == 0;            // nothing found: the folder box is the one choice, selected
        }
        ListSaves();
        LookForFFmpeg();
        say($"setup page: {Installs.Count} copies of the game found" + (Chosen is null ? "" : $", {Chosen.Folder} selected"));
    }

    /// <summary>Selects the copy of the game at <paramref name="index"/> among those found (and clears the folder box, which is a different choice).</summary>
    public void Choose(int index)
    {
        if (Busy || index < 0 || index >= Installs.Count) return;
        Chosen = Installs[index];
        Other = false;
        Path = "";
        PathWhy = null;
        CheckReport = null;
        ImportReport = null;
        Result = [];
        ListSaves();
        say($"setup page: selected {Chosen.Folder}");
    }

    /// <summary>
    /// Selects Another Folder (its radio): the folder box's folder becomes the copy of the game once it is used. Until then nothing is
    /// selected, and the steps wait for Use This Folder.
    /// </summary>
    public void ChooseOther()
    {
        if (Busy || Other) return;
        Other = true;
        Chosen = null;
        CheckReport = null;
        ImportReport = null;
        Result = [];
        ListSaves();
        say("setup page: Another folder selected");
    }

    /// <summary>Handles typing in the folder box: selects Another Folder; the folder isn't used until Use This Folder (or Enter).</summary>
    public void Typed(string text)
    {
        if (text == Path) return;
        Path = text;
        PathWhy = null;
        if (Other && Chosen is null) return;
        Other = true;
        Chosen = null;
        CheckReport = null;
        ImportReport = null;
        Result = [];
        ListSaves();
    }

    /// <summary>Returns which copy of the game a typed folder is, among those <paramref name="found"/> (as <c>--from</c> finds it), or null when it is none.</summary>
    static InstallCandidate? OfFolder(string typed, IReadOnlyList<InstallCandidate> found) => SetupService.Choose(found, typed);

    /// <summary>
    /// Uses the typed (or browsed-to) folder. It is refused, with the reason, when it isn't a copy of the game (it has no
    /// <c>Resource.nob</c>). Otherwise it is selected: as that copy's own radio when it is one of the copies found (and the box is
    /// cleared), or else as Another Folder.
    /// </summary>
    public bool UseFolder(string? folder = null)
    {
        if (Busy) return false;
        if (folder is not null) Path = folder;
        string typed = Path.Trim().Trim('"');
        Other = true;
        if (typed.Length == 0) { PathWhy = "Type the folder of your copy of the game (the one that holds Resource.nob), or click 'Browse\u2026' to find it."; Chosen = null; return false; }
        if (!Directory.Exists(typed)) { PathWhy = $"{typed} is not a folder on this computer."; Chosen = null; return false; }
        if (!InstallFinder.IsInstall(typed)) { PathWhy = $"{typed} is not a copy of Vampire: The Masquerade - Redemption: it has no Resource.nob."; Chosen = null; return false; }
        PathWhy = null;
        Path = typed;
        Installs = service.Find();
        if (SetupService.Choose(Installs, typed) is { } listed)
        {
            // One of the copies found: select its own radio, and clear the box.
            Chosen = listed;
            Other = false;
            Path = "";
        }
        else Chosen = OfFolder(typed, service.Find(typed));
        CheckReport = null;
        ImportReport = null;
        Result = [];
        ListSaves();
        say($"setup page: the folder {typed} used and selected");
        return true;
    }

    void ListSaves()
    {
        Picked.Clear();
        AskReplace = [];
        SaveResult = [];
        try { Saves = Chosen is null ? [] : service.Originals(Chosen.Folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Saves = []; SaveResult = [new($"The original game's saves could not be read: {e.Message}", true)]; }
    }

    /// <summary>Returns names joined as a sentence says them: <c>SP0</c>, <c>SP0 and SP1</c>, <c>SP0, SP1 and SP2</c>.</summary>
    static string Join(IEnumerable<string> names)
    {
        var all = names.ToList();
        return all.Count <= 1 ? string.Concat(all) : string.Join(", ", all.Take(all.Count - 1)) + " and " + all[^1];
    }

    /// <summary>Looks for FFmpeg again (where the game looks for it).</summary>
    public void LookForFFmpeg()
    {
        try { FFmpeg = SetupService.FFmpeg(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception) { FFmpeg = null; }
    }

    // ---- the steps ------------------------------------------------------------------------------------------------------------

    /// <summary>Starts the check of the selected copy of the game, by size (the import checks every file's SHA-256 as it copies it).</summary>
    public bool StartCheck()
    {
        if (Chosen is not { } install) return false;
        return Start("check", (p, c) =>
        {
            var report = service.Check(install.Folder, CheckDepth.Sizes, p, c);
            return () =>
            {
                CheckReport = report;
                Result = CheckWords(report);
                say($"setup page: checked {install.Folder}: {(report.GameWhole ? "whole" : $"{report.Problems.Count} problems")}");
                foreach (var line in Result) say($"setup page:   {line.Text.Trim()}");
            };
        }, stopped: "Check canceled - nothing was changed.");
    }

    /// <summary>
    /// Starts importing the selected copy's game files into the user folder, showing its progress. <see cref="Cancel"/> stops it, and the
    /// next import continues (each file that is already there and correct is kept).
    /// </summary>
    public bool StartImport()
    {
        if (Chosen is not { } install) return false;
        return Start("import", (p, c) =>
        {
            var report = service.ImportData(install.Folder, p, c);
            return () =>
            {
                ImportReport = report;
                Result = ImportWords(report, install);
                if (report.Accepted) ListSaves();
                say($"setup page: import from {install.Folder}: {(report.Accepted ? $"{report.Copied} copied, {report.Kept} kept" : report.Refusal.ToString())}");
                foreach (var line in Result) say($"setup page:   {line.Text.Trim()}");
            };
        }, stopped: "Import canceled - files imported so far are kept. Click 'Import' again to resume.");
    }

    /// <summary>
    /// Verify Files: reads the imported game files whole and checks each against its manifest's size and SHA-256 (<see cref="SetupService.Verify"/>),
    /// with its progress and Cancel. The result in words is that all is well, or each file that is missing, changed or extra, with Repair offered.
    /// </summary>
    public bool StartVerify()
    {
        if (!HasImport) return false;
        VerifyReport = null;
        return Start("verify", (p, c) =>
        {
            var report = service.Verify(p, c);
            return () =>
            {
                VerifyReport = report;
                Result = VerifyWords(report);
                say($"setup page: verified the imported game files: {(report.Refusal ?? (report.AllGood ? "all good" : $"{report.Missing.Count()} missing, {report.Changed.Count()} changed, {report.Extra.Count} extra"))}");
                foreach (var line in SetupCommand.VerifyLines(report).Skip(1)) say($"setup page: {line.Trim()}");
            };
        }, stopped: "Verify canceled - nothing was changed.");
    }

    /// <summary>
    /// Repair: copies again the files the last verification found missing or changed, from the copy of the game they were imported from
    /// (when it is there and its own files match the manifest), and sets the extra ones aside; otherwise it says what to do (which copy to
    /// select, or Import Again).
    /// </summary>
    public bool StartRepair()
    {
        if (VerifyReport is not { } verified || !CanRepair) return false;
        return Start("repair", (p, c) =>
        {
            var report = service.Repair(verified, p, c);
            return () =>
            {
                VerifyReport = null;
                Result = report.Repaired
                    ? [new($"Repaired: {N(report.Copied.Count)} {(report.Copied.Count == 1 ? "file" : "files")} copied again"
                           + (report.SetAside > 0 ? $", {N(report.SetAside)} extra set aside" : "") + ".")]
                    : [new($"Not repaired: {SetupWords.Plain(report.Refusal!)}.", true)];
                say($"setup page: repair: {(report.Repaired ? $"{report.Copied.Count} copied again from {report.Source}, {report.SetAside} set aside" : report.Refusal)}");
            };
        }, stopped: "Repair canceled - files repaired so far are kept. Click 'Repair' again to resume.");
    }

    /// <summary>Returns a verification's result in the page's words.</summary>
    public static IReadOnlyList<PageLine> VerifyWords(DataVerifyReport report)
    {
        if (report.Refusal is { } why) return [new($"Not verified: {SetupWords.Plain(why)}.", true)];
        if (report.AllGood)
            return [new($"All {N(report.Files)} files are as they should be.")];
        // What happened and what to do first; each file is behind Details, and its SHA-256 is only in launcher.log. [D1]
        int count = report.Problems.Count + report.Extra.Count;
        string what = report.Extra.Count == 0 ? "missing or changed" : report.Problems.Count == 0 ? "extra, over the game's own" : "missing, changed or extra";
        var lines = new List<PageLine> { new($"{N(count)} {(count == 1 ? "file is" : "files are")} {what} - click 'Repair'.", true) };
        lines.AddRange(report.Missing.Take(10).Select(p => new PageLine($"    Missing: {p.Path}", false, true)));
        lines.AddRange(report.Changed.Take(10).Select(p => new PageLine($"    Changed: {p.Path}", false, true)));
        lines.AddRange(report.Extra.Take(10).Select(e => new PageLine($"    Extra: {e}", false, true)));
        int more = Math.Max(0, report.Missing.Count() - 10) + Math.Max(0, report.Changed.Count() - 10) + Math.Max(0, report.Extra.Count - 10);
        if (more > 0) lines.Add(new($"    and {N(more)} more (each named in launcher.log)", false, true));
        return lines;
    }

    /// <summary>Imports the selected saves, each into its slot; a slot that already holds a save isn't written over (<see cref="AskReplace"/>).</summary>
    public bool StartSaves()
    {
        if (Chosen is not { } install || Picked.Count == 0) return false;
        var picks = Saves.Where(s => Picked.Contains(s.Id)).Select(s => new OriginalPick(s.Id)).ToList();
        say($"setup page: importing the saves selected, {string.Join(", ", picks.Select(p => p.Id))}, from {install.Folder}");
        return Start("saves", (_, c) =>
        {
            var results = service.ImportOriginals(install.Folder, picks, replace: false, c);
            return () => Took(results, asked: true);
        }, stopped: "Save import canceled - saves imported so far are kept.");
    }

    /// <summary>
    /// Answers <see cref="AskReplace"/>: imports those saves over the existing ones (each kept as <c>.previous</c>), or keeps the existing
    /// ones (those saves aren't imported, and are taken off the selection).
    /// </summary>
    public bool Replace(bool yes)
    {
        var asked = AskReplace;
        AskReplace = [];
        if (!yes || asked.Count == 0 || Chosen is not { } install)
        {
            if (asked.Count > 0)
            {
                SaveResult = [.. SaveResult, new($"Kept the existing {Join(asked.Select(a => a.Item.Id))}.")];
                foreach (var a in asked)
                {
                    Picked.Remove(a.Item.Id);
                    say($"setup page: {a.Item.Id}: not imported: {a.Target} kept as it was (the player kept the existing one)");
                }
            }
            return false;
        }
        var picks = asked.Select(a => new OriginalPick(a.Item.Id)).ToList();
        say($"setup page: replacing with {string.Join(", ", picks.Select(p => p.Id))} (the player selected Replace; each one there kept as .previous)");
        return Start("saves", (_, c) =>
        {
            var results = service.ImportOriginals(install.Folder, picks, replace: true, c);
            return () => Took(results, asked: false);
        }, stopped: "Save import canceled - saves imported so far are kept.");
    }

    /// <summary>
    /// Cancels the replace notice: nothing is written for the saves asked about, and they stay selected (the player may change the
    /// selection and import again).
    /// </summary>
    public void CancelReplace()
    {
        var asked = AskReplace;
        AskReplace = [];
        if (asked.Count == 0) return;
        SaveResult = [.. SaveResult, new($"{Join(asked.Select(a => a.Item.Id))} not imported.")];
        foreach (var a in asked) say($"setup page: {a.Item.Id}: not imported: the player cancelled the replace notice; {a.Target} kept as it was, the save still selected");
    }

    /// <summary>Selects every save that can be imported.</summary>
    public void SelectAll()
    {
        if (Busy) return;
        foreach (var s in Saves) if (s.ImportsAs is not null) Picked.Add(s.Id);
    }

    /// <summary>Empties the selection.</summary>
    public void ClearSelection()
    {
        if (Busy) return;
        Picked.Clear();
    }

    void Took(IReadOnlyList<SaveImportResult> results, bool asked)
    {
        var lines = asked ? new List<PageLine>() : [.. SaveResult.Where(l => !l.Warn)];
        var taken = new List<SaveImportResult>();
        // The imported saves are named in one short line; where each went is in launcher.log. [E2]
        var imported = results.Where(r => r.Imported).Select(r => r.Item.Id).ToList();
        if (imported.Count > 0) lines.Add(new($"Imported {Join(imported)}."));
        foreach (var r in results)
        {
            if (r.Imported) continue;
            else if (r.Refused && asked && r.Target is not null && File.Exists(r.Target)) taken.Add(r);
            else lines.Add(new(SetupWords.Plain(r.Refused ? "Not imported: " + r.Why : "Failed: " + r.Why), true));
        }
        SaveResult = lines;
        AskReplace = taken;
        // Each one goes in the launcher's log (the log once had no line for them): what, into which slot or name, and whether it replaced one.
        foreach (var r in results)
        {
            string what = $"{r.Item.Id} \"{SetupWords.Plain(r.Item.Description)}\"";
            if (r.Imported)
                say($"setup page: {what}: imported into {r.Target}" + (File.Exists(r.Target + ".previous") && !asked ? $", replacing the one there (kept as {System.IO.Path.GetFileName(r.Target)}.previous)" : ""));
            else if (r.Refused && asked && r.Target is not null && File.Exists(r.Target)) say($"setup page: {what}: {r.Target} already exists: the player is asked whether to replace it");
            else say($"setup page: {what}: {(r.Refused ? "refused" : "failed")}: {SetupWords.Plain(r.Why)}");
            if (!r.Imported && !r.Refused) foreach (var line in r.Lines.TakeLast(4)) say($"setup page:   {SetupWords.Plain(line)}");
        }
        // The imported saves come off the selection; those asked about stay selected until answered.
        foreach (var r in results) if (r.Imported) Picked.Remove(r.Item.Id);
        if (taken.Count == 0 && asked) Picked.RemoveWhere(id => results.Any(r => r.Item.Id.Equals(id, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Runs winget in a console window the player sees (<see cref="FFmpegSearch.WingetLine"/>), and looks for FFmpeg again when it ends.</summary>
    public bool InstallFFmpeg()
    {
        Task<int> running;
        try { running = shell.RunVisible(FFmpegSearch.WingetLine); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            FFmpegNote = $"winget could not be started ({e.Message}): install it from the Microsoft Store (App Installer), or run {FFmpegSearch.WingetLine} yourself.";
            return false;
        }
        say($"setup page: running {FFmpegSearch.WingetLine} in a console window");
        return Start("winget", (_, c) =>
        {
            int code = running.GetAwaiter().GetResult();
            return () =>
            {
                LookForFFmpeg();
                FFmpegNote = FFmpeg is not null ? "" : code == 0
                    ? "winget finished, but FFmpeg was not found yet - click 'Check Again', or restart the launcher."
                    : $"winget ended with {code}.";
            };
        }, stopped: "");
    }

    /// <summary>Cancels the running step (the import continues from there the next time).</summary>
    public void Cancel()
    {
        lock (gate) cancel?.Cancel();
    }

    bool Start(string what, Func<IProgress<SetupProgress>, CancellationToken, Action> work, string stopped)
    {
        lock (gate)
        {
            if (task is { IsCompleted: false } || done is not null) return false;
            busy = what;
            progress = null;
            if (what is "check" or "import" or "verify" or "repair") Result = [];
            cancel?.Dispose();
            cancel = new CancellationTokenSource();
            var token = cancel.Token;
            var reports = new Reports(this);
            task = Task.Run(() =>
            {
                Action end;
                try { end = work(reports, token); }
                catch (OperationCanceledException) { end = () => { if (stopped.Length > 0) Result = [new(stopped, true)]; say($"setup page: {what} stopped"); }; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
                {
                    end = () => { Result = [new($"The {what} stopped: {SetupWords.Plain(e.Message)}", true)]; say($"setup page: {what} failed: {e.Message}"); };
                }
                lock (gate) done = end;
            }, CancellationToken.None);
        }
        return true;
    }

    sealed class Reports(SetupPage page) : IProgress<SetupProgress>
    {
        public void Report(SetupProgress value)
        {
            lock (page.gate) page.progress = value;
            page.OnProgress?.Invoke(value);
        }
    }

    /// <summary>How many steps' ends have been taken (by <see cref="Poll"/> or <see cref="Wait"/>); the launcher looks again when this changes.</summary>
    public int Ends { get; private set; }

    /// <summary>Takes a step's end on the launcher's thread and sets its words. Returns whether one ended.</summary>
    public bool Poll()
    {
        Action? end;
        lock (gate)
        {
            if (done is null) return false;
            end = done;
            done = null;
            task = null;
            busy = "";
            progress = null;
        }
        end();
        Ends++;
        return true;
    }

    /// <summary>Waits for the running step and takes its end (for tests and the launcher's scripted steps).</summary>
    public void Wait(TimeSpan? within = null)
    {
        Task? t;
        lock (gate) t = task;
        if (t is not null && !t.Wait(within ?? TimeSpan.FromMinutes(15))) throw new TimeoutException($"the setup's {busy} did not end");
        Poll();
    }

    // ---- the words ------------------------------------------------------------------------------------------------------------

    static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    static bool Same(string a, string b) => a.Equals(b, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>
    /// Returns what a check found, in the page's words: whether the game's files are all there as Vitomir needs them (or which aren't,
    /// so the copy can't be used), the store's note, the SDK's sources, the files left out, sorted into those that would replace one of
    /// 1.1's own files and the additions, and the rest passed over.
    /// </summary>
    public static IReadOnlyList<PageLine> CheckWords(DataCheckReport report)
    {
        var lines = new List<PageLine>();
        var game = report.Manifest.Of(DataManifest.Game).ToList();
        if (report.GameWhole)
            lines.Add(new($"All {N(game.Count)} game files found ({SetupWords.Size(report.Manifest.Bytes(DataManifest.Game))}) - ready to import."));
        else
        {
            lines.Add(new($"{N(report.Problems.Count)} of {N(game.Count)} game files don't match what Vitomir expects - this copy can't be used:", true));
            foreach (var p in report.Problems.Take(6)) lines.Add(new("    " + SetupWords.Plain(p.ToString()), true));
            if (report.Problems.Count > 6) lines.Add(new($"    ... and {N(report.Problems.Count - 6)} more (vitomir-platform --setup check lists them all)", true));
        }
        if (report.Store == Store.Unknown) lines.Add(new("This is not a GOG or Steam copy, so it is not supported.", true));
        if (report.Replacing.Count > 0)
        {
            lines.Add(new($"Skipped {N(report.Replacing.Count)} mod {(report.Replacing.Count == 1 ? "file that replaces an original game file" : "files that replace original game files")} - add mods on the Modules page instead."));
            lines.Add(new($"    Skipped: {SetupCommand.LeftOutFolders(report.Replacing)}", false, true));
        }
        // What doesn't change what the player does goes behind Details, and in launcher.log. [H3, D1]
        if (report.Adding.Count > 0)
            lines.Add(new($"    Skipped: {N(report.Adding.Count)} {(report.Adding.Count == 1 ? "file" : "files")} added by a mod - {SetupCommand.LeftOutFolders(report.Adding)}", false, true));
        lines.Add(new("    " + report.Scripts switch
        {
            PartState.Whole => $"Skipped: {N(report.Manifest.Of(DataManifest.Scripts).Count())} SDK script sources - not needed, the game uses the compiled scripts in Codex.nob",
            PartState.Broken => $"Skipped: SDK Codex folder - {N(report.ScriptProblems.Count)} sources changed or missing, likely from a mod",
            _ => "Scripts: the compiled scripts in Codex.nob",
        }, false, true));
        lines.Add(new($"    Not read: {N(report.Ignored)} other files - programs, store files, saves and the SDK", false, true));
        return lines;
    }

    /// <summary>Returns what an import did, in the page's words.</summary>
    public IReadOnlyList<PageLine> ImportWords(DataImportReport report, InstallCandidate install)
    {
        var lines = new List<PageLine>();
        if (!report.Accepted)
        {
            lines.Add(new(report.Refusal switch
            {
                ImportRefusal.DataNotWhole => $"Not imported - {N(report.Problems.Count)} game files don't match what Vitomir expects:",
                ImportRefusal.NoRoom => "Not imported - not enough disk space.",
                _ => "Not imported:",
            }, true));
            foreach (var p in report.Problems.Take(6)) lines.Add(new("    " + SetupWords.Plain(p), true));
            if (report.Problems.Count > 6) lines.Add(new($"    ... and {N(report.Problems.Count - 6)} more", true));
            if (report.Refusal == ImportRefusal.DataNotWhole && !install.Supported) lines.Add(new($"This folder is {SetupWords.Unsupported}.", true));
            return lines;
        }
        var m = report.Marker!;
        lines.Add(new($"Imported {N(m.Files)} files ({SetupWords.Size(m.Bytes)}). The game is ready - go to the Play page."));
        lines.Add(new($"    {N(report.Copied)} copied, {N(report.Kept)} already there - all checked, in {service.DataFolder}", false, true));
        if (report.OptionsCopied) lines.Add(new("    Also imported: the original game's options (masquerade.ini)", false, true));
        if (report.Overriding.Count > 0) lines.Add(new($"    Skipped: {N(report.Overriding.Count)} files that aren't part of the original game - click 'Check Files' to list them", false, true));
        if (report.SetAside > 0) lines.Add(new($"    Moved aside: {N(report.SetAside)} extra files from the imported folder - nothing was deleted", false, true));
        return lines;
    }

    /// <summary>
    /// Returns what a save or character of 1.1's would be imported as, in words: its slot, or the character's file in the Crypt, or that
    /// one already exists there (the player is asked before it is replaced), or why it can't be imported.
    /// </summary>
    public string Into(OriginalItem item) =>
        item.ImportsAs is null ? "cannot be imported: " + SetupWords.Plain(item.Why ?? "it cannot be read")
        : item.Kind == OriginalKind.Character
            ? service.KeptCharacter(item.ImportsAs) is not null ? "already imported" : ""
        : File.Exists(System.IO.Path.Combine(service.SavesFolder, item.ImportsAs)) ? "already imported"
        : "";
}
