// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The launcher's bug report (About's Make Bug Report…): the report itself, and the package a player attaches on GitHub [Q396–Q399].
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Vitomir.Platform.Host;
using Vitomir.Platform.Reports;
using Vitomir.Platform.Setup;

namespace Vitomir.Launcher;

public sealed partial class Launcher
{
    /// <summary>The GitHub page where a bug report is made (the repository's bug report form).</summary>
    public const string BugFormUrl = SourceUrl + "/issues/new?template=bug_report.yml";

    /// <summary>
    /// The graphics device the launcher's own window draws with (<c>vulkan: &lt;adapter&gt;, driver &lt;name&gt; &lt;version&gt;</c>), set
    /// by the window once it is open; null without one (in a test, or when the window couldn't be drawn).
    /// </summary>
    public string? DrewWith { get; set; }

    /// <summary>The connected displays as a report lists them (from the window, through SDL), or null without a window.</summary>
    public Func<IReadOnlyList<string>>? Displays { get; set; }

    /// <summary>The package being made, or null.</summary>
    Task<BugReportResult>? bugMaking;
    bool bugSave, bugDesktop;

    /// <summary>The bug report package's last result (for tests), or null.</summary>
    public BugReportResult? BugReportMade { get; private set; }

    /// <summary>Whether a bug report package is being made.</summary>
    public bool MakingBugReport => bugMaking is { IsCompleted: false };

    /// <summary>The save folder the game uses now: the one of the enabled module that keeps its own saves (Age of Redemption's), or else <c>Saves</c>.</summary>
    string SavesFolderNow => Modules.SavesOn is { Manifest.Saves: { } own } ? Path.Combine(Setup.Service.ClassicFolder, own) : Setup.Service.SavesFolder;

    /// <summary>
    /// Make Bug Report…: shows a notice saying what the package holds and what it leaves out, with <b>Include Most Recent Save</b> and
    /// <b>Copy Package to Desktop</b>, and the buttons <b>Make Package</b>, <b>Copy Details</b> (the report alone, for the form's own box)
    /// and <b>Cancel</b>.
    /// </summary>
    void AskBugReport()
    {
        Notice = new("bugreport", "Make Bug Report",
            [new("This makes a zip file to attach to a bug report on GitHub. It holds a report on your computer and on Vitomir's settings, the five most recent logs of each kind, and, if you choose, your most recent save."),
             new("Your Windows user name, your computer's name and network addresses are removed from every file in it. In a network game, the chat lines and the names of the characters stay in the logs. The README.txt in the zip lists everything it holds."),
             new("Packages are kept in the Bug Reports folder in your user folder, which keeps the ten most recent. Copy Details copies the report alone, to paste into the bug report form.")],
            [("Make Package", MakeBugReport),
             ("Copy Details", CopyDetails),
             ("Cancel", () => Notice = null)], Default: 0, Cancel: 2);
    }

    /// <summary>Copy Details: puts the report alone on the clipboard, for the bug report form's own box, and closes the notice.</summary>
    void CopyDetails()
    {
        clipboard = BugReport();
        if (Notice is { Kind: "bugreport" }) Notice = null;
        aboutResult = "Copied.";
        say("launcher: the details for a bug report copied to the clipboard");
    }

    /// <summary>Starts the package on its own thread; a notice says it is being made, and <see cref="Poll"/> takes its end.</summary>
    void MakeBugReport()
    {
        var request = new BugReportRequest(options.UserData, BugReport(), options.Redaction(), DateTime.Now, PlatformVersion.Record)
        {
            SavesFolder = bugSave ? SavesFolderNow : null,
            CopyTo = bugDesktop ? options.Desktop : null,
        };
        Notice = new("bugmaking", "Making Bug Report Package", [new("Collecting the report, the settings and the logs…")], [], Default: 0, Cancel: -1);
        bugMaking = Task.Run(() => BugReportPackage.Make(request));
        say($"launcher: making a bug report package (save {(bugSave ? "included" : "not included")}, {(bugDesktop ? "copied to the desktop" : "not copied")})");
    }

    /// <summary>Takes a package's end: shows a notice with where it is, what was skipped, and buttons to open its folder and GitHub. Returns whether one ended.</summary>
    bool PollBugReport()
    {
        if (bugMaking is not { IsCompleted: true } done) return false;
        bugMaking = null;
        if (done.Exception?.GetBaseException() is { } failed)
        {
            say($"launcher: the bug report package could not be made: {failed.Message}");
            Notice = new("failed", "Bug Report Package Not Made",
                [new($"The package could not be written: {SetupWords.Plain(failed.Message)}", true)], [("Close", () => Notice = null)], Default: 0, Cancel: 0);
            return true;
        }
        var made = done.Result;
        BugReportMade = made;
        say($"launcher: a bug report package made: {made.Path} ({made.Files} files, {made.Bytes} bytes{(made.Skipped.Count > 0 ? $", {made.Skipped.Count} skipped for size" : "")}){(made.Copied is { } c ? $", copied to {c}" : "")}");
        var lines = new List<PageLine>
        {
            new($"Saved as {Path.GetFileName(made.Path)} ({MachineFacts.Size(made.Bytes)}) in the Bug Reports folder in your user folder."),
        };
        if (made.Copied is not null) lines.Add(new("A copy is on your desktop."));
        if (made.CopyProblem is { } why) lines.Add(new($"Could not copy it to your desktop: {SetupWords.Plain(why)}", Caution: true));
        if (bugSave && made.Save is null && !made.Skipped.Any(s => s.Contains("the save", StringComparison.Ordinal))) lines.Add(new("No save was found to include."));
        if (made.Skipped.Count > 0)
            lines.Add(new($"Skipped - {made.Skipped.Count} of the oldest files, to keep the package under {MachineFacts.Size(BugReportPackage.Limit)}. The README.txt in the zip lists them.", Caution: true));
        lines.Add(new("Attach the zip file to your bug report on GitHub: drag it into the comment box, or click the bar under the box and choose it."));
        string folder = BugReportPackage.FolderIn(options.UserData);
        Notice = new("bugmade", "Bug Report Package Made", lines,
            [("Open Folder", () => OpenFromNotice(shell.OpenFolder(folder))),
             ("Report Bug on GitHub", () => OpenFromNotice(shell.OpenLink(BugFormUrl))),
             ("Close", () => Notice = null)], Default: 1, Cancel: 2);
        return true;
    }

    /// <summary>Handles the answer from opening the folder or the link: says so in the notice when it couldn't.</summary>
    void OpenFromNotice(string? problem)
    {
        if (problem is null || Notice is not { } n) return;
        Notice = n with { After = [new($"Could not open it: {SetupWords.Plain(problem)}.", true)] };
    }

    /// <summary>Fills the bug report notice's boxes: whether each is checked, and which save Include Most Recent Save would take.</summary>
    void FillBugReport(Vitomir.Platform.Interface.ScreenData d)
    {
        bool asking = Notice is { Kind: "bugreport" };
        d.Set("noticeBug", asking);
        d.Set("bugSave", bugSave);
        d.Set("bugDesktop", bugDesktop);
        if (!asking) return;
        // The newest save in the folder the game uses now (read while the notice is up: only a few files' times).
        var newest = BugReportPackage.NewestSave(SavesFolderNow, options.UserData);
        string whose = Modules.SavesOn is { } keeper ? $" ({keeper.Manifest.Name}'s saves)" : "";
        d.Set("bugSaveFound", newest is not null);
        d.Set("bugSaveWhy", newest is null ? "No saves yet." : "");
        d.Set("bugSaveNote", newest is null
            ? "Most Recent Save: None yet."
            : $"Most Recent Save: {Path.GetFileNameWithoutExtension(newest.Path)}{whose} - {newest.WrittenUtc.ToLocalTime().ToString("MMMM d, yyyy h:mm tt", CultureInfo.InvariantCulture)}");
    }

    /// <summary>
    /// Returns the report for a bug report (Make Bug Report's <b>Copy Details</b>, and the package's <c>report.txt</c>), one item per line:
    /// Vitomir's version, the system, .NET, the processor, memory, display adapters and displays, where it runs from, the user folder and
    /// how it was chosen, <c>vitomir.ini</c>'s state, the free space, the imported original game files, the enabled modules, the graphics
    /// settings, and FFmpeg. A report is posted in public, so the player's own Windows folder (which holds their user name) is written as
    /// <c>%USERPROFILE%</c>, and their user name and the computer's name are removed (<see cref="Redaction"/>).
    /// </summary>
    public string BugReport() => options.Redaction().Apply(Details(), addresses: false);

    /// <summary>
    /// Returns <paramref name="text"/> with every path in the player's own Windows folder (<paramref name="profile"/>, any case) written
    /// from <c>%USERPROFILE%</c>, so that no user name is in it. A folder whose name merely begins the same way (Anna's and Annabel's) is
    /// left alone.
    /// </summary>
    internal static string WithoutTheUser(string text, string? profile) => new Redaction(profile, null, null).Apply(text, addresses: false);

    string Details()
    {
        var facts = options.Facts();
        var lines = new List<string>
        {
            $"Version: {PlatformVersion.Record}",
            $"System: {RuntimeInformation.OSDescription.Trim()}",
            $".NET: {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()})",
        };
        lines.AddRange(facts.Lines());
        lines.Add($"Graphics Device: {DrewWith ?? "Not known"}{(DrewWith is null ? "" : " (the launcher's window)")}");
        var displays = Displays?.Invoke() ?? [];
        lines.Add(displays.Count == 0 ? "Displays: Not known" : $"Displays: {string.Join("; ", displays)}");
        lines.Add($"Runs From: {options.ProgramFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)}");
        lines.Add($"User Folder: {(UserFolder.Choice.Problem is { } bad ? $"not set: {bad}" : $"{options.UserData} ({UserFolder.Choice.How})")}");
        lines.AddRange(UserFolder.IniLines().Select(l => (l.Warn ? "  ! " : "  ") + l.Text.Trim()));
        string userDrive = MachineFacts.FreeSpace(options.UserData), programDrive = MachineFacts.FreeSpace(options.ProgramFolder);
        lines.Add(userDrive == programDrive || Path.GetPathRoot(Path.GetFullPath(options.UserData)) == Path.GetPathRoot(Path.GetFullPath(options.ProgramFolder))
            ? $"Free Space: {userDrive}"
            : $"Free Space: {userDrive} (the user folder's drive); {programDrive} (the program folder's drive)");
        lines.Add($"Original Game Files: {ImportedWords()}");
        lines.Add($"Enabled Player Modules: {ModuleWords()}");
        lines.Add($"Graphics: {GraphicsWords(Path.Combine(options.UserData, "settings.json"), WindowSettingsPath)}");
        lines.Add($"Developer Mode: {(Settings.DeveloperMode ? "Enabled" : "Disabled")}");
        lines.Add($"FFmpeg: {(Setup.FFmpeg is { } ff ? $"{ff.FFmpeg} ({SetupWords.Plain(ff.Version)})" : "Not found")}");
        foreach (var w in Location.Words(location)) lines.Add("Its Folder: " + w);
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    /// <summary>Returns the imported original game files as a report describes them: when, from which store, how many, and whether every file is there.</summary>
    string ImportedWords()
    {
        if (UserFolder.Choice.Problem is not null) return "Not known (no user folder)";
        var state = Setup.Service.Imported(options.Developer);
        if (state.Marker is not { } m) return "Not imported";
        string what = string.Create(CultureInfo.InvariantCulture,
            $"Imported {m.MadeUtc.ToLocalTime():yyyy-MM-dd} from {(m.Store.Length > 0 ? m.Store : "unknown")} ({m.Files:N0} files, {MachineFacts.Size(m.Bytes)})");
        string check = state.Problems.Count == 0 ? "every file at its expected size" : $"{state.Problems.Count} problems, the first: {state.Problems[0]}";
        if (Setup.VerifyReport is { } v)
            check += v.AllGood ? "; verified this session: every file matches" : $"; verified this session: {v.Problems.Count} files differ";
        return $"{what} - {check}";
    }

    /// <summary>Returns the enabled player modules with their versions, and whether the game is modded.</summary>
    string ModuleWords()
    {
        var on = Modules.Rows.Where(r => r.On).ToList();
        if (on.Count == 0) return "None - the original game, unmodded";
        return string.Join("; ", on.Select(r => r.Module is { } m
                   ? $"{m.Manifest.Name} {m.Manifest.Version} ({Platform.PlayerModules.PackKindWords.Words(m.Kinds)}{(m.Rules ? ", changes the rules" : "")})"
                   : $"{r.Id} ({r.Broken ?? "cannot be read"})"))
               + " - modded";
    }

    /// <summary>
    /// Returns the graphics settings as a report describes them, read from the files as they are (never written): the display mode, window
    /// size, VSync and frame limit from the game's window file (<paramref name="windowFile"/>, shared by the Play page and the game), then
    /// the advanced rows that are set and the interface scale from the program's settings file (<paramref name="settingsFile"/>).
    /// </summary>
    internal static string GraphicsWords(string settingsFile, string windowFile)
    {
        var parts = new List<string>(WindowWords(windowFile));
        if (!File.Exists(settingsFile)) return string.Join(", ", parts);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(settingsFile), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement;
            string? Get(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var v) && v.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
                ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText() : null;
            foreach (var (key, label) in new[] { ("anisotropy", "Anisotropy"), ("ambientOcclusion", "Ambient Occlusion"), ("antiAliasing", "Anti-Aliasing"),
                                                 ("bloom", "Bloom"), ("sharpen", "Sharpen"), ("renderScale", "Render Scale"), ("multisample", "Multisample"),
                                                 ("drawDistance", "Draw Distance") })
                if (Get(key) is { } value) parts.Add($"{label} {value}");
            if (Get("interfaceScale") is { } scale && scale != "1") parts.Add($"Interface Scale {scale}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { parts.Add($"the program's settings not read ({e.Message})"); }
        return string.Join(", ", parts);
    }

    /// <summary>
    /// Returns the game's window as a report describes it: its display mode (by the four modes' names), the window's size when it is a
    /// window, VSync and the frame limit; "Defaults" for each when the game hasn't saved a window yet (on a first start).
    /// </summary>
    static IEnumerable<string> WindowWords(string windowFile)
    {
        var kept = new Vitomir.Platform.Windowing.GameWindowSettings(windowFile);
        if (!kept.Kept)
        {
            yield return "Display Mode Default (no window file yet), VSync Enabled, Frame Limit None";
            yield break;
        }
        var keys = kept.Read();
        var full = Vitomir.Platform.Windowing.FullScreen.Read(keys);
        bool borderless = Vitomir.Platform.Windowing.FullScreen.ReadBorderless(keys);
        int row = Vitomir.Platform.Windowing.FullScreen.WindowModeOf(full.On, full.Mode is not null, borderless);
        yield return $"Display Mode {Vitomir.Platform.Windowing.WindowModes.Names[row]}";
        if (!full.On) yield return keys["width"] is { } w && keys["height"] is { } h ? $"Window {w}x{h}" : "Window Default";
        else if (full.Mode is { } mode) yield return $"Screen Mode {mode}";
        yield return $"VSync {(Vitomir.Platform.Windowing.FrameKeys.VSyncOn(keys) ? "Enabled" : "Disabled")}";
        int limit = Vitomir.Platform.Windowing.FrameKeys.Limit(keys);
        yield return $"Frame Limit {(limit > 0 ? limit.ToString(CultureInfo.InvariantCulture) : "None")}";
    }
}
