// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The launcher's logic: its pages' data and its actions, with no SDL (LauncherWindow.cs draws it).
using System.Globalization;
using System.Runtime.InteropServices;
using Vitomir.Platform.Host;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using Vitomir.Platform.PlayerModules;
using Vitomir.Platform.Reports;
using Vitomir.Platform.Setup;

namespace Vitomir.Launcher;

/// <summary>How the launcher was started: a developer's switches, the extra words for the game, and its folders.</summary>
public sealed record LauncherOptions
{
    /// <summary><c>--developer</c>: the game is started with it too, and a developer's <c>--manifest</c> and <c>--location</c> are accepted.</summary>
    public bool Developer { get; init; }
    /// <summary>The words after <c>--</c> on its command line, passed to the game after <c>--game classic</c> (for a developer: a still's switches).</summary>
    public IReadOnlyList<string> GameArgs { get; init; } = [];
    /// <summary>The platform's user data (<c>%LOCALAPPDATA%\Vitomir</c>, or <c>VITOMIR_USERDATA</c>).</summary>
    public string UserData { get; init; } = Platform.Host.UserData.Folder;
    /// <summary>The folder the launcher runs from (checked when it starts; the game's program is looked for beside it).</summary>
    public string ProgramFolder { get; init; } = AppContext.BaseDirectory;
    /// <summary>The game's program (<c>vitomir-platform.exe</c> beside the launcher).</summary>
    public string GameProgram { get; init; } = SetupCommand.ProgramPath();
    /// <summary>A developer's install named by <c>VTMR_GAME_DIR</c> (played from when nothing is imported, as the game's start does), or null.</summary>
    public Func<string?> GameDir { get; init; } = () => Environment.GetEnvironmentVariable("VTMR_GAME_DIR");
    /// <summary>The folder the modules are found in (the program's <c>Modules\</c>).</summary>
    public string ModulesFolder { get; init; } = ModuleLoader.ProgramModules;
    /// <summary>The folder of the games' lists (the program's <c>Games\</c>).</summary>
    public string GamesFolder { get; init; } = ModuleLoader.ProgramGames;
    /// <summary>
    /// How the user folder was chosen (<see cref="UserFolderChoice"/>: <c>VITOMIR_USERDATA</c>, <c>vitomir.ini</c>, or the default location),
    /// or null to use <see cref="UserData"/> as given (a test's), treated as <c>VITOMIR_USERDATA</c> would be.
    /// </summary>
    public UserFolderChoice? Folder { get; init; }
    /// <summary>The places on this computer the user folder is checked against (Program Files, synced folders, the drives, the write test).</summary>
    public FolderPlaces Places { get; init; } = FolderPlaces.ThisMachine();
    /// <summary>The computer (the free space on a drive, for a move).</summary>
    public ISetupMachine Machine { get; init; } = ThisMachine.Instance;
    /// <summary>Makes the Setup page for another user folder (the launcher's own makes its save importer for that folder), or null to keep the same page and its importer.</summary>
    public Func<string, SetupPage>? NewSetup { get; init; }

    /// <summary>Makes the Movies page for a user folder (a test's, with stand-in tools; otherwise this computer's).</summary>
    public Func<string, FilmsPage>? NewFilms { get; init; }
    /// <summary>What makes the Desktop and Start Menu shortcuts (on Windows, the shell's ShellLink), or null for no Shortcuts section (a test gives a fake).</summary>
    public IShortcutWriter? ShortcutWriter { get; init; } = Shortcuts.ThisMachine();
    /// <summary>Called with the new user folder once it is in use (the launcher's log goes there), or null.</summary>
    public Action<string>? LogTo { get; init; }
    /// <summary>The folder <b>Copy Package to Desktop</b> copies a bug report package to (Windows' desktop, or a test's own folder).</summary>
    public string Desktop { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    /// <summary>The computer as a bug report describes it (this one's; a test gives fixed facts).</summary>
    public Func<MachineFacts> Facts { get; init; } = MachineFacts.ThisMachine;
    /// <summary>What a bug report removes from its texts (this computer's user and name; a test gives its own).</summary>
    public Func<Redaction> Redaction { get; init; } = () => Platform.Reports.Redaction.ThisMachine();
}

/// <summary>
/// A notice over the pages: a title, its lines and up to three buttons. <see cref="Default"/> is the button Enter activates (it has
/// the focus when the notice appears), and <see cref="Cancel"/> the one Escape activates (the last button when not given).
/// </summary>
public sealed record Notice(string Kind, string Title, IReadOnlyList<PageLine> Lines, IReadOnlyList<(string Label, Action Do)> Buttons, int Default = 0, int? Cancel = null)
{
    /// <summary>The button Escape activates.</summary>
    public int CancelAt => Cancel ?? Buttons.Count - 1;

    /// <summary>Lines in a box of their own under <see cref="Lines"/>, scrolling when there are more than it shows (a list of files), or none.</summary>
    public IReadOnlyList<PageLine> Scrolled { get; init; } = [];

    /// <summary>Lines under <see cref="Scrolled"/>, or none.</summary>
    public IReadOnlyList<PageLine> After { get; init; } = [];
}

/// <summary>A module the launcher found, as its Modules page describes it.</summary>
public sealed record ModuleRow(string Id, string Name, string Version, string What, string Status, bool Warn);

/// <summary>What the window's picker is asked for: a folder or a file, for which page, and where it starts.</summary>
public enum PickFor { SetupFolder, ModuleFolder, ModuleFile, UserFolderExisting, MoveTarget }

/// <summary>
/// The launcher's logic: the pages (<see cref="Pages"/>: Play, Setup, Modules, Movies, Folders, About) as the data of the
/// launcher's screen (<c>Screens/launcher.json</c>, <see cref="Fill"/>), the handling of the screen's actions (<see cref="Handle"/>),
/// and the ends of running steps and of the game (<see cref="Poll"/>). It knows nothing of SDL: the window
/// (<see cref="LauncherWindow"/>) or a still's scripted steps (<see cref="LauncherSteps"/>) drive it, and the tests drive it with fakes.
/// </summary>
public sealed partial class Launcher
{
    /// <summary>The pages, in the order the left side lists them.</summary>
    public static readonly string[] Pages = ["play", "setup", "modules", "films", "folders", "about"];

    /// <summary>The one game a player plays from the launcher: the Classic game.</summary>
    public const string Game = "classic";

    LauncherOptions options;
    readonly Func<GameStart, IRunningGame> startGame;
    readonly ILauncherShell shell;
    readonly Action<string> say;
    readonly Dictionary<string, string> listed = new(StringComparer.Ordinal);
    IReadOnlyList<LocationProblem> location = [];
    string? editWas;
    bool canPlay;
    /// <summary>Whether the Play page's checklist is opened by <b>Details</b> while everything is ready (all well is one line otherwise). [D2]</summary>
    bool readyDetails;
    /// <summary>Whether the details of Setup's result (a check's, an import's, a verification's) are shown. [D1]</summary>
    bool setupDetails;
    /// <summary>Whether the details of the Modules page's result (an add's refused files) are shown. [D1]</summary>
    bool moduleDetails;
    /// <summary>Whether the Folders page's vitomir.ini is shown (it shows by itself when it has a problem). [D1]</summary>
    bool ufDetails;
    int ends;
    string playFrom = "", playWhy = "", playResult = "", openWhy = "", aboutResult = "";
    /// <summary>The result of the Folders page's last search for old files, in words.</summary>
    IReadOnlyList<PageLine> oldFilesResult = [];
    /// <summary>Why the Vitomir folder can't be searched for old files (it has no lists of files), read once, since the lists don't change while the launcher runs.</summary>
    string? oldFilesWhy;
    bool oldFilesWhyRead;
    string? clipboard;
    ReadyItem folderItem = Readiness.Modules(null), filesItem = Readiness.Modules(null), programItem = Readiness.Modules(null);

    public Launcher(LauncherOptions options, SetupPage setup, Func<GameStart, IRunningGame> startGame, ILauncherShell shell, Action<string> say)
    {
        this.options = options;
        this.startGame = startGame;
        this.shell = shell;
        this.say = say;
        Setup = setup;
        TextBox.Register();
        ReadyMark.Register();
        // The launcher's words in its kit's faces and colors (Vitomir Text, Wedge, Knife), at the theme's sizes.
        var loader = new ScreenLoader(say) { Styles = CourtKit.Court.Styles };
        using var s = typeof(Launcher).Assembly.GetManifestResourceStream("Launcher/launcher.json")
                      ?? throw new InvalidOperationException("the launcher's screen (Launcher/launcher.json) is not in vitomir-launcher");
        using var reader = new StreamReader(s);
        Screen = loader.Parse(reader.ReadToEnd(), "launcher", Data);
        Screen.Skin = CourtLook.Court;
        Screen.DropLineColour = CourtKit.Court.Colour("mark_selected");
        Problems = loader.Problems;
        ProgramModules = FindModules(options.ModulesFolder);
        Modules = new ModulesPage(new PlayerModuleStore(options.UserData, Game), BaseFolder, say);
        Films = NewFilms(options.UserData);
        Settings = LauncherSettings.Read(options.UserData);
        UserFolder = new UserFolderPage(options.Folder ?? UserFolderChoice.Resolve(new UserFolderPlace(options.UserData, options.ProgramFolder, "")),
                                        options.Places, options.Machine, PlatformVersion.Record, say);
    }

    /// <summary>The user folder: where it is, the first start's choices, the move.</summary>
    public UserFolderPage UserFolder { get; }

    // ---- the Setup page's shortcuts --------------------------------------------------------------------------------------------

    /// <summary>The Desktop and Start Menu Shortcuts of this Vitomir folder, or null where there are none to make (not Windows).</summary>
    public Shortcuts? Shortcuts => shortcuts ??= options.ShortcutWriter is { } w ? new Shortcuts(w, TopFolder) : null;
    Shortcuts? shortcuts;

    /// <summary>Each place's shortcut as last found on disk (at the start, and after each switch or Update).</summary>
    readonly Dictionary<ShortcutPlace, ShortcutStatus> shortcutFound = [];

    /// <summary>What the last switch or Update did, in words.</summary>
    string shortcutLine = "";

    /// <summary>Looks at the shortcuts on disk again.</summary>
    void LookAtShortcuts()
    {
        if (Shortcuts is not { } s) return;
        foreach (var place in new[] { ShortcutPlace.Desktop, ShortcutPlace.StartMenu })
        {
            shortcutFound[place] = s.Status(place);
            say($"launcher: shortcut {Shortcuts.Word(place)}: {shortcutFound[place].State.ToString().ToLowerInvariant()}{(shortcutFound[place].PointsAt is { } t ? $" ({t})" : "")}");
        }
    }

    /// <summary>Handles a switch turned (its flag written, on or off) or a row's Update: does it at once, then reads back what is on disk.</summary>
    void Shortcut(string word, bool? on)
    {
        if (Shortcuts is not { } s || Shortcuts.Parse(word) is not { } place) return;
        var (status, line) = on is { } want ? s.Set(place, want) : s.Update(place);
        shortcutFound[place] = status;
        shortcutLine = line;
        say($"launcher: shortcut {Shortcuts.Word(place)}: {line}");
    }

    void FillShortcuts()
    {
        var d = Data;
        d.Set("hasShortcuts", Shortcuts is not null);
        foreach (var place in new[] { ShortcutPlace.Desktop, ShortcutPlace.StartMenu })
        {
            string key = place == ShortcutPlace.Desktop ? "shortcutDesktop" : "shortcutStart";
            var found = shortcutFound.GetValueOrDefault(place) ?? new ShortcutStatus(place, ShortcutState.NoFolder, null, null);
            d.Set(key, found.State is ShortcutState.On or ShortcutState.Moved);
            d.Set(key + "Can", found.State is not (ShortcutState.NoFolder or ShortcutState.NotOurs));
            d.Set(key + "Why", found.State is ShortcutState.NoFolder or ShortcutState.NotOurs ? Shortcuts.Note(found) : "");
            d.Set(key + "Note", Shortcuts.Note(found));
            d.Set(key + "Moved", found.State == ShortcutState.Moved);
        }
        d.Set("shortcutLine", shortcutLine);
    }

    /// <summary>The user folder the launcher uses now.</summary>
    public string UserData => options.UserData;

    /// <summary>
    /// Moves the launcher onto another user folder (after a first start's choice or a move): makes the Setup page, the Modules page and
    /// the launcher's settings again for it, moves its log there (<see cref="LauncherOptions.LogTo"/>), and checks everything again.
    /// </summary>
    void Rebind(string folder)
    {
        say($"launcher: the user folder is now {folder}");
        options = options with { UserData = folder };
        Setup = options.NewSetup is { } make ? make(folder) : Setup.For(Setup.Service.With(folder));
        Modules = new ModulesPage(new PlayerModuleStore(folder, Game), BaseFolder, say);
        Films.Shutdown();
        Films = NewFilms(folder);
        skipOpening = null;
        windowKeys = null;
        Settings = LauncherSettings.Read(folder);
        options.LogTo?.Invoke(folder);
        ends = 0;
        Setup.Refresh();
        Modules.Refresh();
        Recheck();
    }

    /// <summary>The launcher's own settings (the user folder's <c>Launcher\settings.json</c>).</summary>
    public LauncherSettings Settings { get; private set; }

    /// <summary>
    /// Returns the base game's files that the modules' checks read, as the game's start finds them: the imported data when it is
    /// ready, or else a developer's <c>VTMR_GAME_DIR</c> install, or null.
    /// </summary>
    string? BaseFolder()
    {
        var state = Setup.Service.Imported(options.Developer);
        if (state.Ready) return state.Folder;
        return options.GameDir() is { Length: > 0 } named && Platform.Assets.GameInstall.Locate(named) is { } dev ? Path.GetFullPath(dev) : null;
    }

    /// <summary>The launcher's screen.</summary>
    public Screen Screen { get; }

    /// <summary>Its data (written by <see cref="Fill"/>).</summary>
    public ScreenData Data { get; } = new();

    /// <summary>The problems in the screen's file (none, as the tests check).</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The Setup page.</summary>
    public SetupPage Setup { get; private set; }

    /// <summary>The program's own modules found beside it (the Classic game's row of the Modules page).</summary>
    public IReadOnlyList<ModuleRow> ProgramModules { get; }

    /// <summary>The Modules page: the player's modules and the problems list.</summary>
    public ModulesPage Modules { get; private set; }

    /// <summary>The page shown now.</summary>
    public string Page { get; private set; } = "play";

    /// <summary>The notice shown now, or null (its default button takes the focus).</summary>
    public Notice? Notice
    {
        get => notice;
        private set
        {
            notice = value;
            focus = value is null ? "tab" + char.ToUpperInvariant(Page[0]) + Page[1..] : "notice" + (char)('A' + value.Default);
        }
    }
    Notice? notice;

    /// <summary>The game while it runs (the launcher is hidden then), or null.</summary>
    public IRunningGame? Running { get; private set; }

    /// <summary>The last game's exit code, or null.</summary>
    public int? LastExit { get; private set; }

    /// <summary>Whether Quit was chosen.</summary>
    public bool QuitAsked { get; private set; }

    /// <summary>
    /// Returns what the window's picker is asked for (a folder for the Setup page; a folder, a zip or a <c>.nob</c> for the Modules page),
    /// or null; the request is returned once. The window shows Windows' dialog and answers with <see cref="Picked"/>.
    /// </summary>
    public PickFor? TakePick()
    {
        var p = pick;
        pick = null;
        if (p is not null) picking = p;
        return p;
    }
    PickFor? pick, picking;

    /// <summary>
    /// Returns the piece to give the keyboard focus to once the screen is laid out (the page's own tab when a page is chosen, or the
    /// notice's first button when one appears), once; null when none is asked for.
    /// </summary>
    public string? TakeFocus()
    {
        string? f = focus;
        focus = null;
        return f;
    }
    string? focus;

    /// <summary>The field being typed in, or null.</summary>
    public string? Editing { get; private set; }

    /// <summary>Whether Play can start the game now.</summary>
    public bool CanPlay => canPlay;

    /// <summary>
    /// The readiness check as the Play page lists it (<see cref="Readiness"/>): the user folder, the game's files, the enabled modules,
    /// Vitomir's own files and FFmpeg. Each item waits while an earlier one it needs isn't ready.
    /// </summary>
    public ReadinessReport Ready
    {
        get
        {
            bool before = folderItem.Stops || filesItem.Stops;
            var modules = before ? Readiness.Modules(null, ready: false)
                : Readiness.Modules(Modules.Checking ? null : Modules.Start, checking: Modules.Checking || Modules.Importing, listProblem: Modules.ListProblem);
            return new([folderItem, filesItem, modules, programItem, Readiness.FFmpeg(Setup.FFmpeg)]);
        }
    }

    /// <summary>Why the user folder holds back anything that would write to it (Setup's steps, adding a module, the settings), or null when it is ready.</summary>
    string? FolderBlock => !folderItem.Stops ? null
        : folderItem.Fix == "choices" ? "Choose your user folder first, on the Play page." : "Fix your user folder first, on the Folders page.";

    /// <summary>Why Move… can't be selected now, or null.</summary>
    string? MoveBlock =>
        UserFolder.Moving ? "Unavailable while the user folder is being moved."
        : Running is not null ? "Unavailable while the game is running: close it first."
        : Setup.Busy ? "Unavailable while Setup " + BusyWords(Setup.BusyWith) + "."
        : Modules.Importing || Modules.Checking || Modules.Verifying is not null ? "Unavailable while the modules are being imported or checked."
        : UserFolder.IniWhy is { } why ? $"Unavailable: {char.ToUpperInvariant(why[0])}{why[1..]}."
        : folderItem.Stops && folderItem.Fix == "choices" ? "There is nothing to move yet: choose your user folder first, on the Play page."
        : UserFolder.Choice.Problem is not null ? "Choose your user folder again first (below)."
        : null;

    /// <summary>The results of checking the folder the launcher runs from (<see cref="Start"/>).</summary>
    public IReadOnlyList<LocationProblem> LocationProblems => location;

    /// <summary>
    /// Starts the launcher: checks the folder it runs from (with a notice saying what to do when anything is wrong), takes the Setup
    /// page's first look, works out whether the game can be played, and shows the first page: <b>Setup when nothing is imported</b>
    /// (and no developer's <c>VTMR_GAME_DIR</c> is set), or else Play.
    /// </summary>
    public void Start(IReadOnlyList<LocationProblem> problems)
    {
        location = problems;
        Setup.Refresh();
        Modules.Refresh();
        LookAtShortcuts();
        Recheck();
        Page = canPlay || folderItem.Stops || programItem.Stops ? "play" : "setup";
        focus = "tab" + char.ToUpperInvariant(Page[0]) + Page[1..];
        say($"launcher: {PlatformVersion.Text}, from {options.ProgramFolder}; user folder {options.UserData}; first page {Page}"
            + (problems.Count == 0 ? "; its folder: all well" : $"; its folder: {string.Join(", ", problems.Select(p => p.Kind))}"));
        if (problems.Count > 0)
            Notice = new("location", "Vitomir should not run from this folder",
                [.. Location.Words(problems).Select(w => new PageLine(w, w != Location.Advice))],
                [("Quit", () => QuitAsked = true), ("Continue Anyway", () => Notice = null)], Default: 0, Cancel: 1);
    }

    /// <summary>
    /// Works out whether the game can be played, and the words for it, by the game start's own rule (<see cref="SetupCommand.Resolve"/>
    /// without a developer's <c>--oneone</c>): the imported data when it is ready, or else a developer's <c>VTMR_GAME_DIR</c>
    /// (<see cref="LauncherOptions.GameDir"/>) when it names an install, or else not, with the reason.
    /// </summary>
    public void Recheck()
    {
        UserFolder.Reload();
        folderItem = UserFolder.Item;
        programItem = Readiness.Program(options.ModulesFolder, options.GamesFolder);
        var state = Setup.Service.Imported(options.Developer);
        string? dev = state.Ready ? null : options.GameDir() is { Length: > 0 } named ? Platform.Assets.GameInstall.Locate(named) : null;
        filesItem = folderItem.Stops ? Readiness.GameFiles(options.UserData, options.Developer, null, userFolderReady: false) : Readiness.GameFiles(state, options.GameDir());
        bool filesReady = state.Ready || dev is not null;
        canPlay = filesReady && !folderItem.Stops && !programItem.Stops;
        // The imported game files need no mention (the Setup page shows them); a developer's other source or manifest is mentioned.
        if (state.Ready) playFrom = string.Join(" ", state.Notes.Where(n => n.Length > 0).Select(n => char.ToUpperInvariant(n[0]) + SetupWords.Plain(n[1..]) + "."));
        else if (dev is not null) playFrom = $"It plays from {Path.GetFullPath(dev)}, VTMR_GAME_DIR's (a developer's: nothing is imported).";
        else playFrom = "";
        // Play's reason names the item only; its row in the checklist says what to do. [H2]
        playWhy = canPlay ? ""
            : folderItem.Stops ? NotReady(folderItem.Name)
            : programItem.Stops ? NotReady(programItem.Name)
            : NotReady(filesItem.Name);
    }

    static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Returns Play's reason: the checklist item named as its row shows it, pointing at the row (<c>Not ready: Your User Folder (below).</c>).</summary>
    static string NotReady(string item) => $"Not ready: {item} (below).";

    /// <summary>Returns the Play page's one line for the modules' problems (the list is on Modules): <c>2 warnings in your modules.</c></summary>
    static string ModulesNote(ModuleStart start)
    {
        int errors = start.Errors.Count(), warnings = start.Warnings.Count();
        string Count(int n, string one) => $"{N(n)} {one}{(n == 1 ? "" : "s")}";
        return (errors > 0 && warnings > 0 ? $"{Count(errors, "error")} and {Count(warnings, "warning")}" : errors > 0 ? Count(errors, "error") : Count(warnings, "warning"))
            + " in your modules.";
    }

    /// <summary>Returns how the user folder was chosen, in one short line: the default location, portable, or named by the ini or the variable. [F1, F11]</summary>
    static string HowShort(UserFolderChoice choice) => choice.Source switch
    {
        UserFolderSource.Variable => $"Named by {UserFolderPlace.VariableName} (a developer's).",
        UserFolderSource.Ini when choice.Portable => "Portable: inside the Vitomir folder.",
        UserFolderSource.Ini => $"Named by {VitomirIni.FileName}.",
        _ => "The default location.",
    };

    /// <summary>The Classic game's one name, wherever the launcher names it. [Q1]</summary>
    public const string GameName = "Vampire: The Masquerade \u2013 Redemption";

    /// <summary>The quiet line under the game's name where it is the thing played (the Play page, its row on Modules).</summary>
    public const string GameLine = "The original 2000 game (version 1.1), played on Vitomir";

    /// <summary>Where Vitomir's source and its updates are (About's link, opened in the browser).</summary>
    public const string SourceUrl = "https://github.com/Whacker007/vitomir";

    /// <summary>About's License text, first: who owns Vitomir, and its license (the README and the zip's README say the same).</summary>
    public const string Licence = "The Vitomir platform and all of its original content are copyright \u00a9 2026 Whacker007, under the "
                                + "Vitomir Licence (LICENSE.txt in the Vitomir folder): free to play, change and share for any noncommercial "
                                + "purpose, never to be sold, and published only from its official page above. The fonts and third-party "
                                + "components below have their own licenses.";

    /// <summary>About's License text, next: the original game Vitomir needs, which the player must own and install.</summary>
    public const string LicenceGame = "Vitomir needs the original game's assets from " + GameName + ", and comes with none of them. You are "
                                    + "responsible for owning and installing a legitimate copy of the original game (GOG or Steam, version 1.1) "
                                    + "for Vitomir to read. Nothing of the original game may ever be shared with Vitomir or anything "
                                    + "made from it.";

    /// <summary>About's License text, last: who owns the game's names and properties (not this project).</summary>
    public const string LicenceRights = "Vampire: The Masquerade, " + GameName + ", White Wolf, World of Darkness and all related names, "
                                      + "characters and properties are trademarks or copyrights of their respective owners, not of this project. "
                                      + "Vitomir is an unofficial fan project, not affiliated with or endorsed by them; their names are used only "
                                      + "to say which game it runs.";

    /// <summary>The license of the fonts the launcher and the game draw their words in.</summary>
    public const string FontsLicence = "SIL Open Font License 1.1";

    /// <summary>The file in the Vitomir folder that lists the third-party components and their licenses.</summary>
    public const string ThirdPartyFile = "THIRD_PARTY.txt";

    /// <summary>The Vitomir folder's top (the folder of <c>vitomir-launcher.exe</c> and <c>vitomir.ini</c>; its programs are in its <c>bin</c> folder).</summary>
    string TopFolder => UserFolderPlace.TopOf(options.ProgramFolder);

    /// <summary>
    /// Returns the words <b>Copy Details</b> put on the clipboard (the window takes them with <see cref="TakeClipboard"/>), or null;
    /// they are returned once.
    /// </summary>
    public string? TakeClipboard()
    {
        string? c = clipboard;
        clipboard = null;
        return c;
    }

    // ---- the actions ----------------------------------------------------------------------------------------------------------

    /// <summary>Performs an action by name (for scripted steps and tests).</summary>
    public void Act(string name, string argument = "") => Handle(new UiAction(name, argument, Data, null));

    /// <summary>Handles the screen's actions since the last call.</summary>
    public void TakeActions()
    {
        foreach (var a in Screen.TakeActions()) Handle(a);
    }

    /// <summary>Handles one of the screen's actions.</summary>
    public void Handle(UiAction a)
    {
        if (a.Name != "edit" && Editing is not null) EndEdit(commit: false);
        // While a notice is shown it takes the keys and the mouse: only its own buttons and boxes, Escape and Quit are handled.
        if (Notice is not null && a.Name is not ("notice" or "escape" or "quit" or "keepold" or "bugsave" or "bugdesktop")) return;
        switch (a.Name)
        {
            case "page" when Pages.Contains(a.Argument):
                // Each page opens at its top, since the pages share one scrolling area. [G3]
                if (Page != a.Argument && Screen.Find("pageArea") is Scroll area) area.Offset = 0f;
                Page = a.Argument;
                focus = "tab" + char.ToUpperInvariant(Page[0]) + Page[1..];
                openWhy = "";
                if (Page == "play") { Recheck(); skipOpening = null; windowKeys = null; }
                if (Page == "films") Films.Opened();
                break;
            case "quit":
                QuitAsked = true;
                break;
            case "escape":
                if (Notice is { } n && n.CancelAt >= 0 && n.CancelAt < n.Buttons.Count) n.Buttons[n.CancelAt].Do();
                break;
            case "notice":
                if (Notice is { } up && "abc".IndexOf(a.Argument, StringComparison.Ordinal) is var i and >= 0 && i < up.Buttons.Count) up.Buttons[i].Do();
                break;
            case "play":
                Play();
                break;
            case var film when film.StartsWith("film", StringComparison.Ordinal) && HandleFilms(a):
                break;
            case "setupdetails":
                setupDetails = a.Argument switch { "on" => true, "off" => false, _ => !setupDetails };
                break;
            case "moduledetails" when a.Argument.Length == 0 || a.Argument is "on" or "off":
                moduleDetails = a.Argument switch { "on" => true, "off" => false, _ => !moduleDetails };
                break;
            case "ufdetails":
                ufDetails = a.Argument switch { "on" => true, "off" => false, _ => !ufDetails };
                break;
            case "readydetails":
                readyDetails = a.Argument switch { "on" => true, "off" => false, _ => !readyDetails };
                break;
            case "choose" when int.TryParse(a.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index):
                Setup.Choose(index);
                break;
            case "edit":
                BeginEdit(a.Argument);
                break;
            case "usefolder":
                Setup.UseFolder();
                break;
            case "chooseother":
                Setup.ChooseOther();
                break;
            case "closeonstart":
                // The checkbox wrote its own "closeOnStart"; it is kept in the launcher's settings (a developer's step names on or off).
                SetCloseOnStart(a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("closeOnStart") });
                break;
            case "developermode":
                // The About page's checkbox wrote its own "developerMode"; it is kept in the launcher's settings (a step names on or off).
                SetDeveloperMode(a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("developerMode") });
                break;
            case "skipopening":
                SetSkipOpening(a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("skipOpening") });
                break;
            case "vsync":
                SetVSync(a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("vsync") });
                break;
            case "framelimit":
                ChooseFrameLimit(a.Argument);
                break;
            case "verify":
                Setup.StartVerify();
                break;
            case "repair":
                Setup.StartRepair();
                break;
            case "browse":
                pick = PickFor.SetupFolder;
                break;
            case "moduleon" when a.Argument.Length > 0:
                // The row's checkbox wrote its own "on", and the module follows it.
                Modules.Toggle(a.Argument, a.Scope.Flag("on"));
                break;
            case "moduletoggle" when Modules.Rows.FirstOrDefault(r => r.Id == a.Argument) is { } toggled:
                // A developer's step (for the stills): the module's checkbox is clicked, as a player would.
                Modules.Toggle(toggled.Id, !toggled.On);
                break;
            case "moduleup":
                Modules.Move(a.Argument, -1);
                break;
            case "moduledown":
                Modules.Move(a.Argument, 1);
                break;
            case "moduleopen" when Modules.Rows.Any(r => r.Id == a.Argument):
                // A row's chevron or name (its checkbox without a mark wrote its own "open"), or a developer's step (which flips it): opens or
                // closes the row's details under it. Several may be open.
                Turn(Modules.Open, a.Argument, a.Source is not null ? a.Scope.Flag("open") : !Modules.Open.Contains(a.Argument));
                break;
            case "overridesopen":
                // Which Module Wins, opened or closed under the checks (its checkbox without a mark wrote its own "overridesOpen"), or a developer's step.
                Modules.OverridesOpen = a.Source is not null ? a.Scope.Flag("overridesOpen") : a.Argument switch { "on" => true, "off" => false, _ => !Modules.OverridesOpen };
                break;
            case "overridesall":
                // Every file and entry that more than one source gives, or the clashes alone.
                Modules.OverridesAll = a.Source is not null ? a.Scope.Flag("overridesAll") : a.Argument switch { "on" => true, "off" => false, _ => !Modules.OverridesAll };
                break;
            case "overridesorder" when a.Argument is "file" or "module":
                // The report's lines in the order of their files, or grouped under the module used.
                Modules.OverridesByModule = a.Argument == "module";
                break;
            case "notusedopen" when Modules.Rows.Any(r => r.Id == a.Argument):
                // A module's folded line of unused files, opened or closed (as for moduleopen).
                Turn(Modules.NotUsedOpen, a.Argument, a.Source is not null ? a.Scope.Flag("notUsedOpen") : !Modules.NotUsedOpen.Contains(a.Argument));
                break;
            case "modulemove" when a.Argument.Split(' ') is [var from, var to]
                                   && int.TryParse(from, NumberStyles.Integer, CultureInfo.InvariantCulture, out int movedFrom) && int.TryParse(to, NumberStyles.Integer, CultureInfo.InvariantCulture, out int movedTo):
                // A row dragged and dropped, or moved with Alt+Up or Alt+Down: from its place to the place it was dropped at.
                Modules.MoveTo(movedFrom, movedTo);
                break;
            case "moduleverify" when a.Argument.Length > 0:
                Modules.StartVerify(a.Argument);
                break;
            case "moduleupdate" when a.Argument.Length > 0 && !Modules.Importing && FolderBlock is null:
                // A module's Update: added again from where it came from, keeping its place and whether it is enabled.
                Modules.StartUpdate(a.Argument);
                break;
            case "moduleremove" when Modules.Rows.FirstOrDefault(r => r.Id == a.Argument) is { } removing:
                AskRemove(removing);
                break;
            case "addmodule":
                AskAdd();
                break;
            case "addfrom" when a.Argument.Length > 0:
                // A developer's step (for the stills): the pack is named, as the picker would answer.
                Modules.StartAdd(a.Argument);
                break;
            case "canceladd":
                Modules.Cancel();
                break;
            case "sortmodules":
                Modules.Sort();
                break;
            case "playanyway":
                PlayAnyway();
                break;
            case "check":
                Setup.StartCheck();
                break;
            case "import":
                Setup.StartImport();
                break;
            case "cancel":
                Setup.Cancel();
                break;
            case "pick" when int.TryParse(a.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n2) && n2 >= 0 && n2 < Setup.Saves.Count:
                {
                    // The row's checkbox wrote its own "selected" (the row's item has it), and the selection follows it.
                    string id = Setup.Saves[n2].Id;
                    if (a.Scope.Flag("selected") && Setup.Saves[n2].ImportsAs is not null) Setup.Picked.Add(id); else Setup.Picked.Remove(id);
                    break;
                }
            case "selectall":
                Setup.SelectAll();
                break;
            case "clearselection":
                Setup.ClearSelection();
                break;
            case "importsaves":
                Setup.StartSaves();
                break;
            case "ffmpeg":
                Setup.InstallFFmpeg();
                break;
            case "shortcut":
                // The switch wrote its own flag (a developer's step may name on or off after the place: "desktop on").
                {
                    var parts = a.Argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0) break;
                    string key = Shortcuts.Parse(parts[0]) == ShortcutPlace.Desktop ? "shortcutDesktop" : "shortcutStart";
                    Shortcut(parts[0], parts.Length > 1 ? parts[1] == "on" : a.Scope.Flag(key));
                }
                break;
            case "shortcutupdate":
                Shortcut(a.Argument, null);
                break;
            case "ffmpeglook":
                Setup.LookForFFmpeg();
                break;
            case "usefolderusual" when FolderChoiceBlock is null:
                Chosen(UserFolder.UseUsual());
                break;
            case "usefolderexisting" when FolderChoiceBlock is null && UserFolder.IniWhy is null:
                if (a.Argument.Length > 0) Chosen(UserFolder.UseExisting(a.Argument));   // a developer's step: the folder as the picker would answer
                else pick = PickFor.UserFolderExisting;
                break;
            case "makeportable" when FolderChoiceBlock is null && UserFolder.IniWhy is null:
                Chosen(UserFolder.MakePortable());
                break;
            case "moveuserfolder" when MoveBlock is null:
                AskMove();
                break;
            case "oldfiles" when OldFilesWhy is null:
                AskOldFiles();
                break;
            case "moveto" when MoveBlock is null && a.Argument.Length > 0:
                // A developer's step (for the stills): the folder, as the picker would answer, or portable.
                MoveTo(a.Argument);
                break;
            case "keepold":
                UserFolder.KeepOld = a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("keepOld") };
                break;
            case "cancelmove":
                UserFolder.CancelMove();
                break;
            case "open":
                openWhy = AllFolders().FirstOrDefault(f => f.Key == a.Argument && (!folderItem.Stops || f.Key == "program")) is { Path.Length: > 0 } f ? shell.OpenFolder(f.Path) ?? "" : "";
                break;
            case "opensource":
                aboutResult = shell.OpenLink(SourceUrl) is { } noLink ? $"Could not open it: {noLink}." : "";
                break;
            case "openthirdparty":
                aboutResult = shell.OpenFile(Path.Combine(TopFolder, ThirdPartyFile)) is { } noFile ? $"Could not open it: {noFile}." : "";
                break;
            case "copydetails":
                CopyDetails();
                break;
            case "bugreport" when bugMaking is null:
                AskBugReport();
                break;
            case "bugsave":
                bugSave = a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("bugSave") };
                break;
            case "bugdesktop":
                bugDesktop = a.Argument switch { "on" => true, "off" => false, _ => a.Scope.Flag("bugDesktop") };
                break;
        }
    }

    static void Turn(HashSet<string> set, string id, bool on)
    {
        if (on) set.Add(id); else set.Remove(id);
    }

    /// <summary>
    /// Takes the picker's answer (null when nothing was selected): for the Setup page, puts it in the folder box and uses it; for the
    /// Modules page, adds the pack.
    /// </summary>
    public void Picked(string? path)
    {
        var whose = picking ?? PickFor.SetupFolder;
        picking = null;
        if (path is null) return;
        if (whose == PickFor.SetupFolder)
        {
            Setup.Path = path;
            Setup.UseFolder();
        }
        else if (whose == PickFor.UserFolderExisting) Chosen(UserFolder.UseExisting(path));
        else if (whose == PickFor.MoveTarget) MoveTo(path);
        else Modules.StartAdd(path);
    }

    /// <summary>
    /// Add Module…: shows a notice asking where the pack is (a folder, or a file: a zip, a <c>.nob</c> or an installer the import reads
    /// without running it); each answer opens the window's picker. The import itself runs on the Modules page (<see cref="ModulesPage.StartAdd"/>).
    /// </summary>
    void AskAdd()
    {
        if (Modules.Importing || FolderBlock is not null) return;
        Notice = new("add", "Add Module",
            [new("Add it from the folder you unpacked it into, or from its file: a zip, a .nob or its installer (.msi, .cab or .exe).")],
            [("Folder…", () => { Notice = null; pick = PickFor.ModuleFolder; }),
             ("File…", () => { Notice = null; pick = PickFor.ModuleFile; }),
             ("Cancel", () => Notice = null)], Default: 0, Cancel: 2);
    }

    /// <summary>Remove Module…: asks first, naming what is removed (the module's imported copy, in the user folder) and what stays (the original pack).</summary>
    void AskRemove(ModuleView row)
    {
        if (Modules.Importing) return;
        string name = row.Module?.Manifest.Name ?? row.Id;
        Notice = new("remove", $"Remove {name}?",
            [new("Its imported copy is deleted from your user folder. The original pack on disk is not touched, so you can add it again.")],
            [("Remove", () =>
              {
                  Notice = null;
                  if (Modules.Remove(row.Id) is { } why)
                      Notice = new("failed", $"{name} could not be removed", [new(char.ToUpperInvariant(why[0]) + why[1..] + ".", true)], [("Close", () => Notice = null)], Default: 0, Cancel: 0);
              }),
             ("Cancel", () => Notice = null)], Default: 1, Cancel: 1);
    }

    /// <summary>
    /// Replace X?: asked when an added pack's module id is already in the list, from another folder or file. Replacing takes this pack's
    /// files and keeps the module's place in the load order and whether it is enabled. <b>Replace</b>, or <b>Cancel</b> (the default),
    /// which changes nothing; with Replace, the old copy's files are removed, and its own folder may be gone.
    /// </summary>
    void AskReplaceModule(ReplaceQuestion q)
    {
        string these = Directory.Exists(q.Source) ? "this folder's files" : "the files of this " + (q.Source.EndsWith(".nob", StringComparison.OrdinalIgnoreCase) ? ".nob" : "zip");
        Notice = new("replacemodule", $"Replace {q.Name}?",
            [new($"The {q.Name} in the list came from another {(Directory.Exists(q.Source) ? "folder" : "place")} ({SetupWords.Plain(q.From)}). "
                 + $"Replacing it takes {these} and keeps its place in the load order and whether it is enabled.")],
            [("Replace", () => { Notice = null; Modules.StartReplace(); }),
             ("Cancel", () => { Notice = null; Modules.ForgetReplace(); })], Default: 1, Cancel: 1);
    }

    /// <summary>
    /// Add X?: asked for a pack that carries code (since 1.2.0, the module SDK). Code runs with the player's rights, so it is accepted
    /// only when the player agrees: <b>Add</b>, or <b>Cancel</b> (the default), which changes nothing.
    /// </summary>
    void AskCodeModule(CodeQuestion q)
    {
        Notice = new("codemodule", $"Add {q.Name}?",
            [new($"{q.Name} carries code ({SetupWords.Plain(q.Assembly)}). Code runs with your rights on this PC, as any program you start does: "
                 + "add it only if you trust where it came from. Everybody in a network game needs the same code.")],
            [("Add", () => { Notice = null; Modules.StartWithCode(); }),
             ("Cancel", () => { Notice = null; Modules.ForgetCode(); })], Default: 1, Cancel: 1);
    }

    /// <summary>Why a first start's choices can't be made now (a move is running), or null.</summary>
    string? FolderChoiceBlock => UserFolder.Moving ? "Unavailable while the user folder is being moved." : Setup.Busy ? "Unavailable while Setup " + BusyWords(Setup.BusyWith) + "." : null;

    /// <summary>Handles the answer to a first start's choice: when it made a user folder, the launcher moves onto it.</summary>
    void Chosen(UserFolderAnswer answer)
    {
        if (answer.Done && answer.Folder is { } folder) Rebind(folder);
        else Recheck();
    }

    /// <summary>
    /// Move…: shows a notice saying what a move does and asking where to: <b>Choose Folder…</b> (Windows' folder dialog), <b>Make Portable</b>
    /// (<c>UserData</c> inside the Vitomir folder), or <b>Cancel</b>.
    /// </summary>
    void AskMove()
    {
        // A refusal's reason is shown when it happens; Keep Old Folder After Move is offered here, where the move is. [F7, F2, Q5]
        Notice = new("move", "Move your user folder",
            [new("Your user folder is copied to the folder you choose, checked, then used."),
             new("Choose an empty or new folder.")],
            [("Choose Folder\u2026", () => { Notice = null; pick = PickFor.MoveTarget; }),
             ("Make Portable", () => { Notice = null; MoveTo("portable"); }),
             ("Cancel", () => Notice = null)], Default: 0, Cancel: 2);
    }

    /// <summary>Checks a move to <paramref name="target"/> (a folder, or <c>portable</c>): refuses it with the reason in a notice, asks first about a synced folder, or else starts it.</summary>
    void MoveTo(string target)
    {
        if (MoveBlock is { } blocked) { playResult = blocked; return; }
        if (UserFolder.Plan(target, out string? refused) is not { } plan)
        {
            Notice = new("failed", "The user folder cannot be moved there", [new(char.ToUpperInvariant(refused![0]) + refused[1..] + ".", true)], [("Close", () => Notice = null)], Default: 0, Cancel: 0);
            return;
        }
        if (plan.Warnings.Count > 0)
        {
            Notice = new("movewarn", "Move it into a synced folder?",
                [.. plan.Warnings.Select(w => new PageLine(char.ToUpperInvariant(w[0]) + w[1..] + ".", Caution: true))],
                [("Move Anyway", () => { Notice = null; StartMove(plan); }), ("Cancel", () => Notice = null)], Default: 1, Cancel: 1);
            return;
        }
        StartMove(plan);
    }

    void StartMove(UserFolderMovePlan plan)
    {
        Page = "folders";
        UserFolder.StartMove(plan, folder => options.LogTo?.Invoke(folder));
    }

    /// <summary>Null when the Vitomir folder can be searched for old files, or else the reason it can't (a build that isn't a release's package).</summary>
    string? OldFilesWhy
    {
        get
        {
            if (!oldFilesWhyRead) { oldFilesWhy = OldProgramFiles.Why(options.ProgramFolder); oldFilesWhyRead = true; }
            return oldFilesWhy;
        }
    }

    /// <summary>
    /// Remove Old Program Files…: finds the files earlier releases left in the Vitomir folder (<see cref="OldProgramFiles.Find"/>). When
    /// there are none, or a list can't be read, it says so under the button; otherwise it shows a notice naming them, with <b>Remove</b>
    /// and <b>Cancel</b> (Enter and Escape cancel).
    /// </summary>
    void AskOldFiles()
    {
        var plan = OldProgramFiles.Find(options.ProgramFolder, UserFolder.Choice.Folder, out string? refused);
        if (plan is null)
        {
            say($"folders page: old files: not looked for: {refused}");
            oldFilesResult = [new($"Nothing was removed: {refused}.", true)];
            return;
        }
        say($"folders page: old files: {plan.Files.Count} found ({SetupWords.Size(plan.Bytes)}) by the lists of {string.Join(", ", plan.Releases)}"
            + string.Concat(plan.Files.Select(f => $"; {f.Path} ({string.Join(", ", f.Releases)})")));
        if (plan.Files.Count == 0)
        {
            oldFilesResult = [new("No unused program files from previous Vitomir versions were found.")];
            return;
        }
        // Every file listed in a box that scrolls.
        bool one = plan.Files.Count == 1;
        Notice = new("oldfiles", one ? "Remove 1 old file?" : $"Remove {plan.Files.Count} old files?",
            [new(one
                ? $"This file ({SetupWords.Size(plan.Bytes)}) in the Vitomir program folders is no longer used by the current version and can be safely removed:"
                : $"These {plan.Files.Count} files ({SetupWords.Size(plan.Bytes)}) in the Vitomir program folders are no longer used by the current version and can be safely removed:")],
            [("Remove", () => { Notice = null; RemoveOldFiles(plan); }), ("Cancel", () => Notice = null)], Default: 1, Cancel: 1)
        {
            Scrolled = [.. plan.Files.Select(f => new PageLine(f.Path.Replace('/', '\\')))],
            After = [new(one ? "It will be deleted and not moved to the Recycle Bin. All other unrecognized files remain untouched."
                             : "These will be deleted and not moved to the Recycle Bin. All other unrecognized files remain untouched.", Caution: true)],
        };
    }

    void RemoveOldFiles(OldProgramFilesPlan plan)
    {
        var report = OldProgramFiles.Remove(plan, line => say("folders page: old files: " + line));
        say($"folders page: old files: {report.Line}");
        oldFilesResult = [new(report.Line), .. report.Kept.Take(4).Select(k => new PageLine($"Could not remove {k.Path.Replace('/', '\\')}: {k.Why.TrimEnd('.')}.", true))];
    }

    /// <summary>The About page's checkbox: starts the game in developer mode (<c>--developer</c>) or not, kept in the launcher's settings.</summary>
    void SetDeveloperMode(bool on)
    {
        Settings = Settings with { DeveloperMode = on };
        aboutResult = Settings.Write(options.UserData) is { } why ? $"Could not save the setting: {SetupWords.Plain(why)}." : "";
        say($"launcher: Developer mode: {(on ? "on" : "off")}");
    }

    /// <summary>The Play page's checkbox: the launcher closes when the game starts (on) or hides and comes back (off), kept in its settings.</summary>
    void SetCloseOnStart(bool on)
    {
        if (FolderBlock is { } blocked) { playResult = blocked; return; }
        Settings = Settings with { CloseOnStart = on };
        if (Settings.Write(options.UserData) is { } why) playResult = $"The setting could not be saved: {SetupWords.Plain(why)}.";
        say($"launcher: Close Launcher When Game Starts: {(on ? "on" : "off")}");
    }

    /// <summary>
    /// The game's own settings file (the Classic module's <c>vitomir.ini</c> in the user folder), where the Play page's Skip Opening
    /// Movies is kept: the same <c>[qol] skipopening</c> setting the game reads and a player may write by hand, so the launcher keeps
    /// no copy of its own.
    /// </summary>
    public string GameSettingsPath => Path.Combine(options.UserData, "Modules", Game, "vitomir.ini");

    /// <summary>
    /// Whether the game's settings skip the opening movies (<c>[qol] skipopening</c>). It is read once and kept, since the screen is
    /// filled every frame and reading the disk each time slowed the launcher; it is read again when the Play page is opened, since
    /// the game or the player may have changed it.
    /// </summary>
    public bool SkipOpening
    {
        get
        {
            if (skipOpening is { } kept) return kept;
            try { skipOpening = File.Exists(GameSettingsPath) && Vitomir.Formats.IniText.On(Vitomir.Formats.IniText.Value(File.ReadAllText(GameSettingsPath), "qol", "skipopening")); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipOpening = false; }
            return skipOpening.Value;
        }
    }

    bool? skipOpening;

    /// <summary>Sets the Play page's Skip Opening Movies: changes one line of the game's settings in place, keeping every other line.</summary>
    void SetSkipOpening(bool on)
    {
        if (FolderBlock is { } blocked) { playResult = blocked; return; }
        try
        {
            string path = GameSettingsPath, text = File.Exists(path) ? File.ReadAllText(path) : "";
            string updated = Vitomir.Formats.IniText.Apply(text, "qol", [new KeyValuePair<string, string>("skipopening", on ? "on" : "off")]);
            if (updated != text)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, updated);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            playResult = $"The setting could not be saved: {SetupWords.Plain(e.Message)}.";
        }
        skipOpening = null;
        say($"launcher: Skip Opening Movies: {(on ? "on" : "off")}");
    }

    /// <summary>Play Anyway: accepts the warnings of this combination of modules (asked again when anything changes), then plays.</summary>
    void PlayAnyway()
    {
        if (Modules.Accept() is { } why)
        {
            playResult = $"Not accepted: {why}.";
            return;
        }
        Page = "play";
        Play();
    }

    // ---- the game's frames ------------------------------------------------------------------------------------------------------

    /// <summary>The id of the frame limit's box (for its Other choice) on the screen.</summary>
    public const string FrameLimitBox = "frameLimitText";

    /// <summary>
    /// The game's window settings (the platform's <c>Games\&lt;game&gt;\window.json</c> in the user folder), where the Play page's VSync
    /// and frame limit are kept (FrameKeys): the same keys the game reads as it starts, which a player may also write by hand.
    /// </summary>
    public string WindowSettingsPath => Vitomir.Platform.Windowing.GameWindowSettings.PathFor(options.UserData, Game);

    Vitomir.Platform.Windowing.WindowKeys? windowKeys;

    /// <summary>The window's keys, read once and kept (and read again when the Play page is opened, as for <see cref="SkipOpening"/>).</summary>
    Vitomir.Platform.Windowing.WindowKeys WindowKeysNow => windowKeys ??= new Vitomir.Platform.Windowing.GameWindowSettings(WindowSettingsPath).Read();

    /// <summary>Whether the game waits for the screen's refresh (the window's <c>vsync</c>; on unless set off).</summary>
    public bool VSync => Vitomir.Platform.Windowing.FrameKeys.VSyncOn(WindowKeysNow);

    /// <summary>The game's frame limit, in frames per second (the window's <c>framelimit</c>; 0 for none).</summary>
    public int FrameLimit => Vitomir.Platform.Windowing.FrameKeys.Limit(WindowKeysNow);

    // The Other choice's box: what has been typed (digits only), and whether Other is chosen while a number is typed in it.
    string frameLimitText = "";
    bool frameOther;

    /// <summary>The frame-limit choice the page shows: one of the offered limits, or <c>other</c>.</summary>
    public string FrameLimitChoice =>
        !frameOther && Vitomir.Platform.Windowing.FrameKeys.Offered.Contains(FrameLimit) ? FrameLimit.ToString(CultureInfo.InvariantCulture) : "other";

    void FillFrames(ScreenData d)
    {
        int limit = FrameLimit;
        if (Editing != FrameLimitBox && FrameLimitChoice == "other" && !frameOther) frameLimitText = limit.ToString(CultureInfo.InvariantCulture);
        d.Set("vsync", VSync);
        d.Set("frameLimit", FrameLimitChoice);
        d.Set("frameLimitText", frameLimitText);
        d.Set("frameNote", FrameNote(VSync, limit));
    }

    /// <summary>Returns the line under the frame settings: what they add up to, and when they take effect.</summary>
    public static string FrameNote(bool vsync, int limit) => (vsync, limit) switch
    {
        (true, 0) => "The game draws a picture for each refresh of your screen. Changes take effect the next time the game starts.",
        (true, _) => $"The game draws at most {limit} pictures a second, and waits for your screen's refresh. Changes take effect the next time the game starts.",
        (false, 0) => "The game draws as many pictures as it can (at most 1,000 a second); pictures may tear. Changes take effect the next time the game starts.",
        _ => $"The game draws at most {limit} pictures a second, without waiting for your screen; pictures may tear. Changes take effect the next time the game starts.",
    };

    /// <summary>Writes the given window keys in place (keeping every other key), then reads the keys again.</summary>
    void WriteWindowKeys(string what, params KeyValuePair<string, string>[] values)
    {
        if (FolderBlock is { } blocked) { playResult = blocked; return; }
        try { new Vitomir.Platform.Windowing.GameWindowSettings(WindowSettingsPath).Write(values); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            playResult = $"The setting could not be saved: {SetupWords.Plain(e.Message)}.";
        }
        windowKeys = null;
        say($"launcher: {what}");
    }

    void SetVSync(bool on) =>
        WriteWindowKeys($"VSync: {Vitomir.Platform.Windowing.FrameKeys.Word(on)}",
            new KeyValuePair<string, string>(Vitomir.Platform.Windowing.FrameKeys.VSync, Vitomir.Platform.Windowing.FrameKeys.Word(on)));

    void SetFrameLimit(int limit) =>
        WriteWindowKeys(limit == 0 ? "frame limit: none" : $"frame limit: {limit} a second",
            new KeyValuePair<string, string>(Vitomir.Platform.Windowing.FrameKeys.FrameLimit, limit.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Handles a frame-limit radio: an offered limit (written at once), or <c>other</c> (the box's number, when it holds one).</summary>
    void ChooseFrameLimit(string choice)
    {
        if (choice == "other") { frameOther = true; UseFrameLimitText(); return; }
        if (!int.TryParse(choice, NumberStyles.Integer, CultureInfo.InvariantCulture, out int limit)) return;
        frameOther = false;
        SetFrameLimit(Vitomir.Platform.Windowing.FrameKeys.Parse(limit.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Handles digits typed into the frame limit's box (anything else is ignored; four at most), which chooses Other.</summary>
    void TypeFrameLimit(string text)
    {
        foreach (char c in text)
            if (c is >= '0' and <= '9' && frameLimitText.Length < 4) frameLimitText += c;
        frameOther = true;
    }

    /// <summary>Writes the box's number as the limit (on Enter, or when Other is chosen): none when it is empty or 0, and at most 1,000.</summary>
    void UseFrameLimitText()
    {
        if (frameLimitText.Length == 0) return;
        int limit = Vitomir.Platform.Windowing.FrameKeys.Parse(frameLimitText);
        frameLimitText = limit.ToString(CultureInfo.InvariantCulture);
        SetFrameLimit(limit);
        frameOther = !Vitomir.Platform.Windowing.FrameKeys.Offered.Contains(limit);
    }

    // ---- typing ---------------------------------------------------------------------------------------------------------------

    void BeginEdit(string field)
    {
        if (field == FrameLimitBox) { Editing = field; editWas = frameLimitText; return; }
        if (field != "path") return;
        Editing = field;
        editWas = Setup.Path;
    }

    /// <summary>Types text into the box being edited (which selects the Another Folder radio, or the frame limit's Other).</summary>
    public void Type(string text)
    {
        if (Editing == FrameLimitBox) { TypeFrameLimit(text); return; }
        if (Editing != "path" || text.Length == 0) return;
        Setup.Typed(Setup.Path + text.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal));
    }

    /// <summary>Handles Backspace in the box (a word at a time with <paramref name="word"/>).</summary>
    public void Backspace(bool word = false)
    {
        if (Editing == FrameLimitBox) { frameLimitText = word || frameLimitText.Length == 0 ? "" : frameLimitText[..^1]; return; }
        if (Editing != "path" || Setup.Path.Length == 0) return;
        if (!word) { Setup.Typed(Setup.Path[..^1]); return; }
        int cut = Setup.Path.TrimEnd('\\', '/', ' ').LastIndexOfAny(['\\', '/', ' ']);
        Setup.Typed(cut < 0 ? "" : Setup.Path[..(cut + 1)]);
    }

    /// <summary>Ends typing in the box: Enter (<paramref name="commit"/>) runs its action and uses the folder; Escape puts it back as it was; anything else keeps it.</summary>
    public void EndEdit(bool commit, bool putBack = false)
    {
        if (Editing is null) return;
        if (Editing == FrameLimitBox)
        {
            Editing = null;
            if (putBack && editWas is not null) frameLimitText = editWas;
            editWas = null;
            if (commit) UseFrameLimitText();
            return;
        }
        Editing = null;
        if (putBack && editWas is not null && editWas != Setup.Path) Setup.Typed(editWas);
        editWas = null;
        if (commit) Setup.UseFolder();
    }

    // ---- the game ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The game's command line: <c>--game classic</c>; with the launcher's <c>--developer</c> or with developer mode on (the About page's
    /// setting), <c>--developer</c> and <c>--devmode</c>, the Classic game's form of 1.1's <c>-devmode</c> (GitHub #12: a Storyteller's
    /// Alt + Right Click moves the controlled or possessed character out of the seat, and Ctrl+P enters the free camera, as with 1.1's
    /// <c>-devmode</c>); then the words after its <c>--</c>.
    /// </summary>
    public IReadOnlyList<string> GameArgs =>
        ["--game", Game, .. options.Developer || Settings.DeveloperMode ? ["--developer", "--devmode"] : Array.Empty<string>(), .. options.GameArgs];

    /// <summary>
    /// Play: starts the game as a process of its own (<see cref="ProcessGame"/>: <c>vitomir-platform --game classic</c>, in a window or
    /// full screen as its own settings say), with its output kept in <c>&lt;user data&gt;\Logs\game-&lt;when&gt;.log</c>. The launcher
    /// hides while the game runs (<see cref="Running"/>) and comes back when it ends (<see cref="Poll"/>); with <b>Close Launcher When
    /// Game Starts</b> on (<see cref="LauncherSettings.CloseOnStart"/>), it starts the game on its own and quits. Does nothing when the
    /// game can't be played: the modules' check runs before the start, so modules with errors, or with warnings not accepted, stop
    /// Play either way.
    /// </summary>
    public void Play()
    {
        if (Films.Working && AskStopFilmsForPlay()) return;
        Recheck();
        if (!canPlay || Running is not null || Setup.Busy || UserFolder.Moving || Modules.PlayBlocked() is not null) return;
        string log = Path.Combine(options.UserData, "Logs", $"game-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.log");
        bool closing = Settings.CloseOnStart;
        var start = new GameStart(options.GameProgram, GameArgs, log, Detached: closing);
        try
        {
            var game = startGame(start);
            playResult = "";
            if (closing)
            {
                say($"launcher: started {options.GameProgram} {string.Join(' ', start.Args)} (process {game.Id}) on its own, and closes (Close Launcher When Game Starts is on; the game keeps its own log)");
                QuitAsked = true;
                return;
            }
            Running = game;
            say($"launcher: started {options.GameProgram} {string.Join(' ', start.Args)} (process {Running.Id}); its lines in {log}");
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            say($"launcher: the game could not be started: {e.Message}");
            Notice = new("failed", "The game could not be started",
                [new($"{options.GameProgram} could not be started: {e.Message}", true), new("It should be beside vitomir-launcher.exe: unzip Vitomir's whole zip again into a folder of your own.")],
                [("Close", () => Notice = null)], Default: 0, Cancel: 0);
        }
    }

    /// <summary>Takes the ends of the steps and of the game (once a frame, on the launcher's thread). Returns whether anything changed.</summary>
    public bool Poll()
    {
        bool changed = Setup.Poll();
        if (Setup.Ends != ends)
        {
            // A step ended (taken here, or by a scripted step's wait): work out whether the game can be played now and whether there is a
            // save to ask about, and check the modules again against the base game's files as they are now.
            ends = Setup.Ends;
            Recheck();
            Modules.Recheck();
            changed = true;
        }
        changed |= Modules.Poll();
        changed |= Films.Poll();
        changed |= PollBugReport();
        if (UserFolder.Poll() is { } moved)
        {
            // A move's end: when it is done, the launcher moves onto the new folder (its log is already there); otherwise the old folder stays in use.
            if (moved.Done && moved.Folder is { } folder) Rebind(folder);
            else Recheck();
            changed = true;
        }
        if (Setup.AskReplace.Count > 0 && Notice is null && !Setup.Busy)
        {
            AskReplace();
            changed = true;
        }
        if (Modules.ReplaceAsked is { } replacing && Notice is null && !Modules.Importing)
        {
            AskReplaceModule(replacing);
            changed = true;
        }
        if (Modules.CodeAsked is { } carrying && Notice is null && !Modules.Importing)
        {
            AskCodeModule(carrying);
            changed = true;
        }
        if (Running is { Ended.IsCompleted: true } game)
        {
            Running = null;
            Ended(game, game.Ended.Result);
            changed = true;
        }
        return changed;
    }

    /// <summary>
    /// Shows the replace notice: the selected saves (or characters) whose slot or name is already taken, listed, and the question:
    /// Replace (the default: each existing one is kept as <c>.previous</c>), Keep Existing (those aren't imported, and the rest are),
    /// or Cancel (nothing is written for them, and they stay selected).
    /// </summary>
    void AskReplace()
    {
        var asked = Setup.AskReplace;
        bool characters = asked.All(a => a.Item.Kind == OriginalKind.Character), saves = asked.All(a => a.Item.Kind != OriginalKind.Character);
        bool one = asked.Count == 1;
        string what = saves ? (one ? "save" : "saves") : characters ? (one ? "character" : "characters") : (one ? "file" : "files");
        // Each one is named plainly (not in the warning red, since nothing went wrong), with no folder path. [N1]
        var lines = new List<PageLine>();
        lines.AddRange(asked.Select(a => new PageLine($"{a.Item.Id} \"{SetupWords.Plain(a.Item.Description)}\"")));
        lines.Add(new(one ? $"This {what} is already imported. Replace it? The one there now is kept as a backup (.previous)."
                          : $"These {what} are already imported. Replace them? The ones there now are kept as backups (.previous)."));
        string title = saves ? (one ? "Replace the existing save?" : "Replace the existing saves?")
            : characters ? (one ? "Replace the existing character?" : "Replace the existing characters?") : (one ? "Replace the existing file?" : "Replace the existing files?");
        Notice = new("replace", title, lines,
            [("Replace", () => { Notice = null; Setup.Replace(true); }),
             (one ? "Keep Existing" : "Keep Existing", () => { Notice = null; Setup.Replace(false); }),
             ("Cancel", () => { Notice = null; Setup.CancelReplace(); })], Default: 0, Cancel: 2);
    }

    void Ended(IRunningGame game, int code)
    {
        LastExit = code;
        Recheck();
        string when = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        say($"launcher: the game ended at {when}, exit code {code}; its lines in {game.LogPath}");
        if (code == 0)
        {
            // A normal end needs no message: the launcher coming back is the news. [E2]
            playResult = "";
            return;
        }
        // No exit code on the page: it is in the log. [E1]
        playResult = $"The game ended with an error at {when}.";
        if (code is 7 or 8)
        {
            // The start refused the enabled modules: their problems are listed again (the start's own check) instead of the general notice.
            playResult = code == 7 ? $"The game did not start at {when}: the enabled modules have errors." : $"The game did not start at {when}: the modules' warnings are not accepted.";
            Modules.Refresh();
            Notice = new("modules", code == 7 ? "The enabled modules have errors" : "The modules' warnings are not accepted",
                [new(code == 7 ? "Fix them, or turn those modules off." : "Accept them with Play Anyway, or change the modules.")],
                [("Go to Modules", () => { Notice = null; Page = "modules"; focus = "tabModules"; }), ("Close", () => Notice = null)], Default: 0, Cancel: 1);
            return;
        }
        // What the game said last, with Open Log (its exit code and the log's path are in launcher.log). [E1]
        string meaning = code switch
        {
            2 => "Its command line or its modules were refused.",
            3 => "The game's files are not set up.",
            _ => "",
        };
        var lines = new List<PageLine>();
        if (meaning.Length > 0) lines.Add(new(meaning, true));
        var last = game.LastLines.Where(l => !string.IsNullOrWhiteSpace(l)).TakeLast(6).ToList();
        if (last.Count > 0)
        {
            lines.Add(new("What it said last:"));
            lines.AddRange(last.Select(l => new PageLine("    " + SetupWords.Plain(l.Length > 300 ? l[..300] + "..." : l))));
        }
        else lines.Add(new("It wrote nothing before it ended: see its log."));
        string logs = Path.Combine(options.UserData, "Logs");
        Notice = new("ended", "The game ended with an error", lines,
            [("Open Log", () => Opened(shell.OpenFile(game.LogPath))), ("Open Logs Folder", () => Opened(shell.OpenFolder(logs))), ("Close", () => Notice = null)], Default: 0, Cancel: 2);
    }

    /// <summary>Handles the answer to opening a log or a folder from a notice: says so in the notice when it couldn't be opened.</summary>
    void Opened(string? why)
    {
        openWhy = why ?? "";
        if (why is not null && Notice is { } n)
            Notice = n with { Lines = [.. n.Lines.Where(l => !l.Text.StartsWith("Could not open", StringComparison.Ordinal)), new($"Could not open it: {why}.", true)] };
    }

    // ---- the pages' data --------------------------------------------------------------------------------------------------------

    /// <summary>Returns the folders the Folders page opens: key, what it is, the folder, and a note.</summary>
    public IReadOnlyList<(string Key, string Label, string Path, string Note)> Folders() => folderItem.Stops
        // With no user folder set (a first start, a bad ini), none of its folders is named, only Vitomir's own. The user folder itself is
        // shown in its panel, with its own Open (mentioned once). [F5]
        ? [.. AllFolders().Where(f => f.Key == "program")]
        : [.. AllFolders().Where(f => f.Key != "user")];

    IReadOnlyList<(string Key, string Label, string Path, string Note)> AllFolders() =>
    [
        ("user", "Your User Folder", options.UserData, "Settings, logs, saves and the original game's files (imported)."),
        ("logs", "Logs", Path.Combine(options.UserData, "Logs"), "launcher.log and each game's log."),
        Modules.SavesOn is { Manifest.Saves: not null } keeper
            ? ("saves", "Your Saves", SavesFolderNow, $"{keeper.Manifest.Name}'s own, while it is on. SP0 is the autosave.")
            : ("saves", "Your Saves", SavesFolderNow, "SP0 is the autosave."),
        ("bugreports", "Bug Reports", BugReportPackage.FolderIn(options.UserData), "Bug report packages from About's Make Bug Report, the ten most recent."),
        ("imported", "Original Game Files (Imported)", Setup.Service.DataFolder, "Setup's copy of them, from your copy of the game."),
        ("program", "Vitomir Program Folder", TopFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), "vitomir-launcher.exe, vitomir.ini when there is one, and its programs in bin."),
    ];

    /// <summary>Fills the screen's data from the launcher's state (every frame; a list is rebuilt only when what it shows has changed).</summary>
    public void Fill()
    {
        var d = Data;
        d.Set("version", Vitomir.Platform.ReleaseVersion.Shown(PlatformVersion.Text));
        d.Set("page", Page);
        foreach (var p in Pages)
        {
            string name = char.ToUpperInvariant(p[0]) + p[1..];
            d.Set("on" + name, Page == p);
            d.Set("mark" + name, Page == p ? "chosenEdge" : "none");
        }
        d.Set("pageTitle", Page switch
        {
            "play" => "Play",
            "setup" => "Setup",
            "modules" => "Modules",
            "films" => "Movies",
            "folders" => "Folders",
            _ => "About",
        });
        d.Set("whereWarn", location.Count > 0);
        d.Set("whereLine", location.Count > 0 ? "This folder is not one Vitomir works from: see About." : "");
        d.Set(TextBox.Editing, Editing ?? "");

        // Play: the button is always there, disabled with its reason when the game can't start now.
        var s = Setup;
        bool busy = s.Busy;
        string? modulesBlock = Modules.PlayBlocked();
        bool playNow = canPlay && Running is null && !busy && !UserFolder.Moving && modulesBlock is null;
        var start = Modules.Checking ? null : Modules.Start;
        bool problems = start is { } st && st.Problems.Any(p => p.Level != ProblemLevel.Note);
        d.Set("playGame", GameName + (start is { Order.Count: > 0 } on ? $", with {N(on.Order.Count)} {(on.Order.Count == 1 ? "module" : "modules")}" : ""));
        d.Set("gameLine", GameLine);
        d.Set("canPlay", playNow);
        d.Set("toSetup", !canPlay && !folderItem.Stops && !programItem.Stops);
        d.Set("playFrom", canPlay ? playFrom : "");
        // The modules' problems: a one-line note with Go to Modules (the list is on Modules only), and Play Anyway beside Play. [Q2]
        bool modulesNote = canPlay && problems && modulesBlock is not null && !Modules.Importing && !Modules.Checking;
        d.Set("playWhy", playNow ? "" : canPlay && UserFolder.Moving ? "Unavailable while the user folder is being moved." : canPlay && busy ? "Unavailable while Setup " + BusyWords(s.BusyWith) + "."
            : canPlay && Running is not null ? "Unavailable while the game is running." : canPlay ? modulesNote ? "" : modulesBlock ?? "" : playWhy);
        d.Set("problemsOnPlay", modulesNote);
        d.Set("playModulesNote", start is null ? "" : ModulesNote(start));
        d.Set("playButtonWhy", modulesNote ? d.Text("playModulesNote") : d.Text("playWhy"));
        d.Set("acceptOnPlay", canPlay && Modules.CanAccept && !busy);
        d.Set("modulesOnlyOnPlay", canPlay && start is { } se && se.Errors.Any());
        d.Set("playResult", playResult);
        d.Set("closeOnStart", Settings.CloseOnStart);
        d.Set("playNote", Settings.CloseOnStart ? "" : "The launcher hides while the game is running.");
        d.Set("canCloseOnStart", FolderBlock is null);
        d.Set("skipOpening", SkipOpening);
        FillFrames(d);
        d.Set("closeOnStartWhy", FolderBlock is null ? "" : folderItem.Fix == "choices" ? "Choose your user folder first (above)." : FolderBlock);
        FillReady(modulesNote);

        // Setup
        string busyWhy = busy ? "Unavailable while Setup " + BusyWords(s.BusyWith) + "." : "";
        d.Set("notBusy", !busy);
        d.Set("busyWhy", busyWhy);
        d.Set("setupIntro", "Import the original game's files from your GOG or Steam copy (1.26 GB). Your copy is only read.");
        int selectedCopy = -1;
        for (int i = 0; i < s.Installs.Count; i++) if (!s.Other && s.Chosen is not null && s.Installs[i].Folder == s.Chosen.Folder) selectedCopy = i;
        d.Set("copySelected", s.Other ? "other" : selectedCopy.ToString(CultureInfo.InvariantCulture));
        d.Set("otherFill", s.Other ? "chosen" : "band");
        d.Set("otherEdge", s.Other ? "chosenEdge" : "none");
        Rows("installs", string.Join("|", s.Installs.Select(c => c.Folder)) + "#" + s.Chosen?.Folder, add =>
        {
            for (int i = 0; i < s.Installs.Count; i++)
            {
                var c = s.Installs[i];
                bool selected = i == selectedCopy;
                add().Set("n", i.ToString(CultureInfo.InvariantCulture)).Set("folder", c.Folder)
                     .Set("store", $"{c.StoreName} copy")
                     .Set("how", c.Supported ? "" : "This is not a GOG or Steam copy, so it is not supported.")
                     .Set("rowFill", selected ? "chosen" : "band").Set("rowEdge", selected ? "chosenEdge" : "none");
            }
        });
        // An empty list, not an error; it goes away once a folder of the player's own is used. [Y1, L5]
        d.Set("installsNone", s.Installs.Count == 0 && !(s.Other && s.Chosen is not null) ? "No GOG or Steam copy found: type its folder below." : "");
        d.Set("path", s.Path);
        d.Set("pathHint", "The folder that holds Resource.nob.");
        d.Set("pathWhy", s.PathWhy ?? "");
        d.Set("copyWhy", busyWhy);
        string? folderBlock = FolderBlock;
        d.Set("canStart", s.Chosen is not null && !busy && folderBlock is null);
        d.Set("startWhy", busy ? busyWhy : folderBlock is not null ? folderBlock : s.Chosen is null ? (s.Other && s.Path.Trim().Length > 0 ? "Click 'Use This Folder' first (step 1)." : "Select a copy of the game first (step 1).") : "");
        bool imported = s.HasImport;
        // Verify Files is offered once something is imported (a command that can't apply is hidden). While a step runs, its reason
        // is shown once, under the first row of buttons. [Q3, G9]
        d.Set("imported", imported);
        d.Set("canVerify", imported && !busy);
        d.Set("verifyWhy", "");
        d.Set("canRepair", s.CanRepair && !busy);
        d.Set("repairWhy", "");
        d.Set("offerRepair", s.CanRepair);
        d.Set("importWord", s.Imported(options.Developer) ? "Import Again" : "Import");
        d.Set("busy", busy);
        d.Set("canCancel", busy && s.BusyWith is "check" or "import" or "verify" or "repair");
        var progress = s.Progress;
        d.Set("progress", progress?.Share ?? 0f);
        // A short -ing phrase and how far along it is. [E4]
        d.Set("progressText", !busy ? "" : s.BusyWith switch
        {
            "check" => "Checking\u2026",
            "import" => "Importing\u2026",
            "verify" => "Verifying\u2026",
            "repair" => "Repairing\u2026",
            "saves" => "Importing the saves\u2026",
            "winget" => "winget is running in its own window\u2026",
            _ => "Working\u2026",
        } + (progress is { } at && s.BusyWith != "winget" ? $" {(int)(at.Share * 100)}% ({SetupWords.Plain(at.Item)})" : ""));
        Lines("result", s.Result, setupDetails);
        bool resultDetails = s.Result.Any(l => l.Detail);
        d.Set("resultHasDetails", resultDetails);
        d.Set("resultDetailsWord", setupDetails ? "Hide Details" : "Details");
        Rows("saves", string.Join("|", s.Saves.Select(i => i.Id + ":" + s.Picked.Contains(i.Id) + ":" + s.Into(i))) + "#" + busy, add =>
        {
            for (int i = 0; i < s.Saves.Count; i++)
            {
                var item = s.Saves[i];
                string kind = item.Kind switch { OriginalKind.Save => "", OriginalKind.NetworkSave => " (network game)", _ => " (character)" };
                bool importable = item.ImportsAs is not null;
                string when = item.WrittenUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), into = s.Into(item);
                add().Set("n", i.ToString(CultureInfo.InvariantCulture)).Set("id", item.Id)
                     .Set("when", when).Set("sub", into.Length > 0 ? $"{when}, {into}" : when)
                     .Set("desc", "\"" + SetupWords.Plain(item.Description) + "\"" + kind).Set("into", s.Into(item))
                     .Set("selected", s.Picked.Contains(item.Id))
                     .Set("importable", importable).Set("canPick", importable && !busy)
                     .Set("pickWhy", !importable ? s.Into(item) : busyWhy);
            }
        });
        d.Set("savesNone", s.Chosen is null ? "Select a copy of the game to list its saves."
            : s.Saves.Count == 0 ? "This copy has no saves or characters." : "");
        int importables = s.Saves.Count(i => i.ImportsAs is not null);
        bool none = s.Picked.Count == 0, all = importables > 0 && s.Saves.Where(i => i.ImportsAs is not null).All(i => s.Picked.Contains(i.Id));
        d.Set("hasSaves", importables > 0);
        d.Set("canSelectAll", !busy && !all);
        d.Set("canClear", !busy && !none);
        d.Set("canImportSaves", !busy && !none && folderBlock is null);
        string selectAllWhy = busy ? busyWhy : all ? "All the saves that can be imported are selected." : "";
        // No reason line right after an import that worked: the result says what happened. [E2]
        string selectFirst = busy ? busyWhy : none && !s.SaveResult.Any(l => !l.Warn) ? "Select the saves to import first." : "";
        d.Set("selectAllWhy", selectAllWhy);
        d.Set("clearWhy", selectFirst);
        d.Set("importSavesWhy", selectFirst.Length == 0 && folderBlock is not null ? folderBlock : selectFirst);
        // The buttons' reasons, under them; none while there is nothing to select (the buttons aren't shown then).
        d.Set("savesWhy", importables == 0 ? "" : string.Join(" ", new[] { selectAllWhy, d.Text("importSavesWhy") }.Where(w => w.Length > 0).Distinct()));
        Lines("saveResult", s.SaveResult);
        d.Set("noFFmpeg", s.FFmpeg is null);
        d.Set("ffmpegWhy", s.FFmpeg is null ? busyWhy : "");
        // Its path and version are on About. [A3]
        d.Set("ffmpegLine", s.FFmpeg is not null ? "FFmpeg found: the movies will play." : "FFmpeg is not found: the movies will be skipped.");
        d.Set("ffmpegNote", (s.FFmpegNote.Length > 0 ? s.FFmpegNote + " " : "") + "Any FFmpeg on your PATH works too.");
        FillShortcuts();

        // Modules: the Classic game first and fixed, the player's modules below in load order, the details of one, and the problems list.
        FillModules(busy);
        FillFilms();

        // Folders
        var folders = Folders();
        Rows("folders", string.Join("|", folders.Select(f => f.Path + Directory.Exists(f.Path))), add =>
        {
            foreach (var f in folders)
            {
                bool there = Directory.Exists(f.Path);
                add().Set("key", f.Key).Set("label", f.Label).Set("path", f.Path).Set("there", there)
                     .Set("note", there ? f.Note : f.Note + " Not there yet.");
            }
        });
        FillUserFolder();
        d.Set("openWhy", openWhy);
        d.Set("canOldFiles", OldFilesWhy is null);
        d.Set("oldFilesWhy", OldFilesWhy is { } noLists ? char.ToUpperInvariant(noLists[0]) + noLists[1..] + "." : "");
        Lines("oldFilesResult", oldFilesResult);

        // About
        var about = About();
        Rows("about", string.Join("|", about.Select(a => a.Value)), add =>
        {
            foreach (var (label, value, warn) in about) add().Set("label", label).Set("value", value).Set("plain", !warn).Set("warn", warn);
        });
        d.Set("sourceUrl", SourceUrl);
        d.Set("licence", Licence);
        d.Set("licenceGame", LicenceGame);
        d.Set("licenceRights", LicenceRights);
        d.Set("fontsLicence", FontsLicence);
        d.Set("thirdPartyFile", ThirdPartyFile);
        d.Set("aboutResult", aboutResult);
        d.Set("developerMode", Settings.DeveloperMode);
        d.Set("aboutResultWarn", aboutResult.StartsWith("Could not", StringComparison.Ordinal));
        d.Set("aboutResultPlain", aboutResult.Length > 0 && !aboutResult.StartsWith("Could not", StringComparison.Ordinal));

        // The notice
        d.Set("notice", Notice is not null);
        d.Set("noticeKeepOld", Notice is { Kind: "move" });
        FillBugReport(d);
        d.Set("noNotice", Notice is null);
        d.Set("noticeTitle", Notice?.Title ?? "");
        Lines("noticeLines", Notice?.Lines ?? []);
        d.Set("noticeScrolledShown", Notice is { Scrolled.Count: > 0 });
        Lines("noticeScrolled", Notice?.Scrolled ?? []);
        Lines("noticeAfter", Notice?.After ?? []);
        for (int i = 0; i < 3; i++)
        {
            string key = "notice" + (char)('A' + i);
            d.Set(key, Notice is { } n && i < n.Buttons.Count ? n.Buttons[i].Label : "");
            d.Set(key + "Default", Notice is { } nd && i < nd.Buttons.Count && nd.Default == i);
            d.Set(key + "Cancel", Notice is { } nc && i < nc.Buttons.Count && nc.CancelAt == i);
        }
    }

    /// <summary>
    /// Fills the Play page's checklist: a row for each item of <see cref="Ready"/> (its mark, ✓ ✗ ! or …, drawn, since the fonts have no
    /// such characters; its name; its line in the style of its weight; and a button to the page that fixes it while it isn't ready).
    /// Under the user folder's row, on a first start, come its three choices (Use Default Location, Use Existing Folder… and Make
    /// Portable, the last two disabled with the reason when the Vitomir folder can't be written).
    /// </summary>
    void FillReady(bool modulesNote = false)
    {
        var d = Data;
        var report = Ready;
        // When everything is ready the checklist folds to one line, and Details opens it; a failing or warning item opens it by itself. [D2]
        bool allWell = report.Ready && report.Items.All(i => i.State == ReadyState.Ready);
        d.Set("readyMark", report.Ready ? allWell ? "ready" : "warning" : "failed");
        d.Set("readyTitle", report.Ready ? "Ready to Play" : "Not Ready Yet");
        d.Set("readyFolds", allWell);
        d.Set("readyOpen", !allWell || readyDetails);
        d.Set("readyDetailsWord", readyDetails ? "Hide Details" : "Details");
        Rows("ready", string.Join("|", report.Items.Select(i => $"{i.Key}:{i.State}:{i.Line}")) + "#" + modulesNote, add =>
        {
            foreach (var item in report.Items)
            {
                bool fixable = item.State is ReadyState.Failed or ReadyState.Warning && item.Fix is "setup" or "modules" or "folders" && !(item.Key == "ffmpeg" && Page == "setup")
                               && !(item.Key == "modules" && modulesNote);   // Go to Modules once, beside the note (H2)
                string label = item.Fix switch { "setup" => "Go to Setup", "modules" => "Go to Modules", "folders" => "Go to Folders", _ => "" };
                add().Set("key", item.Key).Set("mark", item.State.ToString().ToLowerInvariant()).Set("name", item.Name).Set("line", item.Line)
                     .Set("lineReady", item.State == ReadyState.Ready).Set("lineFailed", item.State == ReadyState.Failed)
                     .Set("lineWarning", item.State == ReadyState.Warning).Set("lineWaiting", item.State == ReadyState.Waiting)
                     .Set("hasFix", fixable).Set("fixLabel", label).Set("fixPage", item.Fix);
            }
        });
        bool ask = folderItem.Stops && folderItem.Fix == "choices";
        d.Set("askFolder", ask);
        FillChoices();
    }

    /// <summary>Fills the data for a first start's three choices (on the Play page, and on the Folders page when the user folder has a problem).</summary>
    void FillChoices()
    {
        var d = Data;
        var place = UserFolder.Choice.Place;
        string? block = FolderChoiceBlock, iniWhy = UserFolder.IniWhy;
        // An older Vitomir's folder in the default location is never taken over (nor deleted): Use Default Location waits until it is renamed or deleted.
        string? usualBlock = block ?? (UserFolder.Choice.OlderVitomir ? UserFolderChoice.OlderVitomirWords + "." : null);
        d.Set("canUseUsual", usualBlock is null);
        d.Set("useUsualWhy", usualBlock ?? "");
        string iniBlock = block ?? (iniWhy is null ? "" : $"Unavailable: {char.ToUpperInvariant(iniWhy[0])}{iniWhy[1..]}.");
        d.Set("canUseIni", iniBlock.Length == 0);
        d.Set("useIniWhy", iniBlock);
        d.Set("choicesWhy", string.Join(" ", new[] { usualBlock ?? "", iniBlock }.Where(w => w.Length > 0).Distinct()));
        d.Set("choicesIntro", "Where should Vitomir keep your saves, settings and the original game's files (about 1.3 GB)?");
        d.Set("choiceUsualNote", $"{place.Usual} (recommended).");
        d.Set("choiceExistingNote", "One from another copy of Vitomir, or one you moved.");
        d.Set("choicePortableNote", $"{place.Portable}: everything stays in the Vitomir folder (for a USB drive or another PC).");
        // A choice that worked shows in the checklist's row; only a choice that failed is shown here. [H2, E2]
        Lines("folderResult", [.. UserFolder.Result.Where(l => l.Warn)]);
    }

    /// <summary>
    /// Fills the Folders page's user folder: where it is and how it was chosen, <c>vitomir.ini</c>'s location and what it says, its
    /// problem or warning, <b>Move…</b> (disabled with the reason while it can't be used) with <b>Keep Old Folder After Move</b>, the
    /// move's progress and <b>Cancel</b>, and the choices again when the user folder has a problem.
    /// </summary>
    void FillUserFolder()
    {
        var d = Data;
        var u = UserFolder;
        var item = folderItem;
        bool set = u.Choice.Problem is null && u.Choice.Chosen;
        d.Set("ufPath", set ? u.Choice.Folder : "Not set");
        d.Set("ufThere", set && Directory.Exists(u.Choice.Folder));
        d.Set("ufHow", set ? HowShort(u.Choice) : "");
        // vitomir.ini's text is shown by itself when it has a problem (its bad line in red), and otherwise behind Details. [D1]
        bool iniProblem = u.Choice.Problems.Count > 0 || u.Choice.Ini.Problems.Count > 0;
        d.Set("ufHasDetails", !iniProblem);
        d.Set("ufDetailsWord", ufDetails ? "Hide Details" : "Details");
        Lines("ufIni", iniProblem || ufDetails ? u.IniLines() : []);
        d.Set("ufProblem", item.State is ReadyState.Failed ? item.Line : "");
        d.Set("ufWarning", item.State is ReadyState.Warning ? item.Line : "");
        d.Set("ufChoicesHere", item.Stops && item.Fix == "folders");
        string? block = MoveBlock;
        d.Set("canMove", block is null);
        d.Set("ufMoveWhy", block ?? "");
        d.Set("keepOld", u.KeepOld);
        bool moving = u.Moving;
        d.Set("ufMoving", moving);
        d.Set("canCancelMove", moving);
        var progress = u.Progress;
        d.Set("moveProgress", progress is { Total: > 0 } pr ? (float)pr.Done / pr.Total : 0f);
        d.Set("moveProgressText", !moving ? "" : $"Moving to {u.MovingTo}\u2026" + (progress is { Total: > 0 } at ? $" {(int)(100.0 * at.Done / at.Total)}%" : ""));
        d.Set("keepOldNote", u.KeepOld ? "Delete it yourself once you are sure." : "The old folder is removed once the new one is checked.");
        Lines("moveResult", u.Result);
    }

    /// <summary>Fills the Modules page's data: its buttons and their reasons, the import's progress, the rows, the details, and the problems list.</summary>
    void FillModules(bool setupBusy)
    {
        var d = Data;
        var m = Modules;
        bool importing = m.Importing, checking = m.Checking;
        var rows = m.Rows;
        d.Set("modulesIntro", "Modules load over the game in this order: when two provide the same file, the lower one wins.");
        string importingWhy = importing ? "Unavailable while a module is being imported." : "";
        d.Set("canAddModule", !importing && FolderBlock is null);
        d.Set("addWhy", importing ? importingWhy : FolderBlock ?? "");
        int players = rows.Count;
        // Offered with two or more modules (a command that can't apply is hidden). [Q3]
        d.Set("offerSort", players >= 2);
        d.Set("canSort", !importing && players >= 2);
        string sortWhy = importing && players >= 2 ? importingWhy : "";
        d.Set("sortWhy", sortWhy);
        d.Set("modulesWhy", string.Join(" ", new[] { d.Text("addWhy"), sortWhy }.Where(w => w.Length > 0).Distinct()));
        d.Set("moduleBusy", importing);
        var progress = m.Progress;
        d.Set("moduleProgress", progress?.Share ?? 0f);
        d.Set("moduleProgressText", !importing ? "" : $"Importing {m.AddingName}\u2026" + (progress is { } at ? $" {(int)(at.Share * 100)}%" : ""));
        Lines("moduleResult", m.Result, moduleDetails);
        d.Set("moduleResultHasDetails", m.Result.Any(l => l.Detail));
        d.Set("moduleResultDetailsWord", moduleDetails ? "Hide Details" : "Details");

        var classic = ProgramModules.FirstOrDefault(r => r.Id == Game);
        d.Set("classicOn", true);
        d.Set("classicToggle", false);
        // The game's one name and its line; no version on its row (About has Vitomir's). [Q1]
        d.Set("classicName", GameName);
        d.Set("classicWhy", "Always on, always first.");
        d.Set("classicLine", "Always on, always first.");

        // The list in columns (a checkbox, the handle and the arrows, the name with what it needs under it, the version, the kinds as tags,
        // the chevron), in load order. Each row's details open under it, one or several, all closed at first. A dependency that is missing
        // or disabled is mentioned in the row, in the warning color, with the problem's own line in the checks.
        var current = m.Checking ? null : m.Start;
        var names = rows.ToDictionary(r => r.Id, r => r.Module?.Manifest.Name ?? r.Id, StringComparer.Ordinal);
        string verifying = m.Verifying ?? "";
        bool verifyingNow = verifying.Length > 0;
        string verifyingWhy = verifyingNow ? $"Unavailable while {names.GetValueOrDefault(verifying, verifying)} is being verified." : "";
        string signature = string.Join("|", rows.Select(r => $"{r.Id}:{r.On}:{r.Module?.Record.ContentHash}:{r.Module?.Record.ManifestHash}:{r.Broken}"
                                                             + $":{(r.Module is { } u && Modules.Open.Contains(r.Id) ? ModulesPage.UpdateBlocked(u) : "")}"))
                           + $"#{FolderBlock}"
                           + $"#{string.Join(",", m.Open.Order(StringComparer.Ordinal))}#{string.Join(",", m.NotUsedOpen.Order(StringComparer.Ordinal))}"
                           + $"#{importing}#{m.Ends}#{verifying}#{(current is null ? "" : string.Join(";", current.Problems.Where(p => p.Kind == "dependency").Select(p => p.Line)))}";
        Rows("modules", signature, add =>
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var man = r.Module?.Manifest;
                bool first = i == 0, last = i == rows.Count - 1, open = m.Open.Contains(r.Id);
                string upWhy = importing ? importingWhy : first && last ? OnlyWhy : first ? FirstWhy : "";
                string downWhy = importing ? importingWhy : first && last ? OnlyWhy : last ? LastWhy : "";
                var dependency = current?.Problems.FirstOrDefault(p => p.Module == r.Id && p.Kind == "dependency");
                string needs = man is null || man.Dependencies.Count == 0 ? ""
                    : "needs " + string.Join(", ", man.Dependencies.Select(dep => names.GetValueOrDefault(dep.Id, dep.Id)));
                // A dependency's problem is described once, in the checks; the row's red line points to it. [H2]
                string warn = r.Broken is { } why ? $"Not usable: {why}." : "";
                string verifyWhy = importing ? importingWhy : verifyingWhy.Length > 0 ? verifyingWhy : r.Module is null ? "It was not fully imported: remove it, or add it again." : "";
                string removeWhy = importing ? importingWhy : verifyingWhy;
                string? updateBlocked = r.Module is { } source ? ModulesPage.UpdateBlocked(source) : null;
                string updateWhy = importing ? importingWhy : verifyingWhy.Length > 0 ? verifyingWhy : FolderBlock ?? updateBlocked ?? "";
                var notUsed = r.Module is { } withFiles ? ModulesPage.NotUsed(withFiles) : [];
                bool notUsedOpen = m.NotUsedOpen.Contains(r.Id);
                var item = add().Set("id", r.Id).Set("on", r.On)
                     .Set("name", man?.Name ?? r.Id)
                     .Set("version", man is null ? "" : man.Version.ToString())
                     .Set("needs", needs).Set("needsPlain", needs.Length > 0 && dependency is null).Set("needsWarn", needs.Length > 0 && dependency is not null)
                     .Set("rowWarn", warn).Set("hasRowWarn", warn.Length > 0)
                     .Set("canToggle", !importing).Set("toggleWhy", importingWhy)
                     .Set("canUp", !importing && !first).Set("upWhy", upWhy)
                     .Set("canDown", !importing && !last).Set("downWhy", downWhy)
                     .Set("open", open).Set("chevron", open ? "open" : "closed")
                     .Set("rowFill", i % 2 == 0 ? "bandAlt" : "band")
                     .Set("canVerifyModule", r.Module is not null && !importing && !verifyingNow).Set("verifyModuleWhy", verifyWhy)
                     .Set("canRemoveModule", !importing && !verifyingNow).Set("removeModuleWhy", removeWhy)
                     .Set("offerUpdate", r.Module is not null)
                     .Set("canUpdateModule", r.Module is not null && updateWhy.Length == 0).Set("updateModuleWhy", updateWhy)
                     .Set("detailsWhy", string.Join(" ", new[] { r.Module is null ? "" : updateWhy, verifyWhy, removeWhy }.Where(w => w.Length > 0).Distinct()))
                     .Set("hasNotUsed", notUsed.Count > 0).Set("notUsedOpen", notUsedOpen)
                     .Set("notUsedLine", ModulesPage.NotUsedLine(notUsed.Count)).Set("notUsedChevron", notUsedOpen ? "open" : "closed")
                     .Set("verifyingLine", verifying == r.Id ? $"Verifying {names.GetValueOrDefault(verifying, verifying)}\u2026" : "");
                if (r.Module is { } mod)
                {
                    foreach (var kind in PackKindWords.List(mod.Kinds)) item.Add("tags").Set("tag", kind).Set("plainTag", true).Set("rulesTag", false);
                    if (mod.Rules) item.Add("tags").Set("tag", "rules").Set("plainTag", false).Set("rulesTag", true);
                }
                if (!open) continue;
                foreach (var l in ModulesPage.Details(r)) Line(item.Add("details"), l);
                if (notUsedOpen && r.Module is { } listed)
                    foreach (var l in ModulesPage.NotUsedLines(listed)) Line(item.Add("notUsed"), l);
                if (m.VerifyResult is { } vr && vr.Id == r.Id)
                    foreach (var l in vr.Lines) Line(item.Add("verify"), l);
            }
        });
        d.Set("modulesNone", rows.Count == 0 ? "No modules yet. Click 'Add Module\u2026' to add a texture pack or a mod." : "");

        // The problems list: errors first, then warnings, then notes; live, with the start's own check after every change.
        var start = m.Start;
        var problems = checking || start is null ? [] : start.Problems.OrderBy(p => p.Level).ToList();
        int errors = problems.Count(p => p.Level == ProblemLevel.Error), warnings = problems.Count(p => p.Level == ProblemLevel.Warning);
        string Count(int n, string one) => $"{N(n)} {one}{(n == 1 ? "" : "s")}";
        d.Set("problemsLine", checking ? "Checking the enabled modules\u2026"
            : m.ListProblem is { } bad ? SetupWords.Plain(bad) + "."
            : start is null || start.Order.Count == 0 && problems.Count == 0 ? "No modules are enabled."
            : errors > 0 ? (warnings > 0 ? $"{Count(errors, "error")}, {Count(warnings, "warning")}" : Count(errors, "error"))
                           + $": the game does not start until {(errors == 1 ? "the error is" : "the errors are")} fixed."
            : warnings > 0 ? start.Accepted ? $"{Count(warnings, "warning")}, accepted." : $"{Count(warnings, "warning")}: the game may look wrong."
            : "No problems.");
        Rows("problems", string.Join("\n", problems.Select(p => p.Line)) + "#" + checking, add =>
        {
            foreach (var p in problems)
            {
                var (head, files, todo) = ModulesPage.Words(p, names);
                add().Set("head", head).Set("files", files).Set("todo", todo).Set("hasFiles", files.Length > 0).Set("hasTodo", todo.Length > 0)
                     .Set("error", p.Level == ProblemLevel.Error).Set("warning", p.Level == ProblemLevel.Warning).Set("note", p.Level == ProblemLevel.Note);
            }
        });
        // Which Module Wins (Q164, like the mod loader of MechWarrior 5: Mercenaries): closed at first, under the checks; each module's
        // count, then the clashes, or every file and entry that more than one source gives.
        var report = checking ? null : m.Overrides;
        d.Set("hasOverrides", report is not null && report.Lines.Count > 0);
        d.Set("overridesOpen", m.OverridesOpen).Set("overridesChevron", m.OverridesOpen ? "open" : "closed")
         .Set("overridesHint", m.OverridesOpen ? "Hide" : "Show").Set("overridesOrder", m.OverridesByModule ? "module" : "file");
        d.Set("overridesAll", m.OverridesAll);
        d.Set("overridesLine", report is null ? "" : ModulesPage.OverridesLine(report));
        d.Set("overridesAllLine", report is null ? "" : $"Show every file and entry more than one source gives ({N(report.Lines.Count)})");
        var overrideLines = report is null || !m.OverridesOpen ? [] : ModulesPage.OverrideLines(report, start?.Order ?? [], m.OverridesAll, names, m.OverridesByModule);
        Rows("overrides", string.Join("\n", overrideLines.Select(l => (l.Head ? "h" : l.Caution ? "c" : " ") + l.Text)), add =>
        {
            foreach (var l in overrideLines)
                add().Set("line", l.Text).Set("head", l.Head).Set("caution", l.Caution && !l.Head).Set("plain", !l.Caution && !l.Head);
        });
        d.Set("canAccept", m.CanAccept && !setupBusy);
        d.Set("acceptNote", "Asked again when the modules change.");
    }

    /// <summary>The reasons the arrows at the list's ends are disabled (shown in a line under the list).</summary>
    const string FirstWhy = "The first module cannot move up.", LastWhy = "The last module cannot move down.", OnlyWhy = "The only module cannot move up or down.";

    /// <summary>Returns what a running step is doing, in the words that follow "Unavailable while Setup …".</summary>
    static string BusyWords(string busy) => busy switch
    {
        "check" => "checks the files",
        "import" => "imports the files",
        "verify" => "verifies the files",
        "repair" => "repairs the files",
        "saves" => "imports the saves",
        "winget" => "waits for winget",
        _ => "is working",
    };

    /// <summary>
    /// Returns the About page's list: the version, anything wrong with the folder the launcher runs from (its check), and a developer's
    /// switches. The folders are on Folders (the game's program on Play's checklist); the source, the licenses and <b>Make Bug
    /// Report…</b> (<see cref="BugReport"/>) follow the list on the page.
    /// </summary>
    public IReadOnlyList<(string Label, string Value, bool Warn)> About()
    {
        var list = new List<(string, string, bool)> { ("Version", Vitomir.Platform.ReleaseVersion.Shown(PlatformVersion.Text), false) };
        foreach (var w in Location.Words(location)) list.Add(("", w, true));
        if (options.Developer) list.Add(("Developer", "--developer: the game is started with it too" + (options.GameArgs.Count > 0 ? $", and with {string.Join(' ', options.GameArgs)}" : ""), true));
        return list;
    }

    void Rows(string list, string signature, Action<Func<ScreenData>> fill)
    {
        if (listed.TryGetValue(list, out var was) && was == signature) return;
        listed[list] = signature;
        Data.Clear(list);
        fill(() => Data.Add(list));
    }

    /// <summary>Fills a list of lines; a line of the details (<see cref="PageLine.Detail"/>) is shown only while they are open. [D1]</summary>
    void Lines(string list, IReadOnlyList<PageLine> lines, bool details = false) =>
        Rows(list, string.Join("\n", lines.Select(l => (l.Warn ? "!" : " ") + (l.Detail ? "d" : " ") + (l.Caution ? "c" : " ") + l.Text)) + "#" + details, add =>
        {
            foreach (var l in lines.Where(l => !l.Detail || details)) Line(add(), l);
        });

    /// <summary>Sets one line's data as <see cref="Lines"/> does (for a row's own list of lines: a module's details).</summary>
    static void Line(ScreenData item, PageLine l) =>
        item.Set("line", l.Text).Set("plain", !l.Warn && !l.Detail && !l.Caution).Set("warn", l.Warn && !l.Detail).Set("detail", l.Detail)
            .Set("caution", l.Caution && !l.Warn && !l.Detail);

    /// <summary>Returns the Classic game's module in <paramref name="folder"/> (a folder with its <c>module.json</c>), as the Modules page describes it, and no other.</summary>
    public static IReadOnlyList<ModuleRow> FindModules(string folder)
    {
        var rows = new List<ModuleRow>();
        if (!Directory.Exists(folder)) return rows;
        foreach (var dir in Directory.EnumerateDirectories(folder).Order(StringComparer.OrdinalIgnoreCase))
        {
            var problems = new List<string>();
            if (ModuleManifest.Read(dir, problems) is not { } m)
            {
                if (File.Exists(Path.Combine(dir, ModuleManifest.FileName)) && Path.GetFileName(dir).Equals(Game, StringComparison.OrdinalIgnoreCase))
                    rows.Add(new(Path.GetFileName(dir), Path.GetFileName(dir), "", "", "Its module.json cannot be read: " + string.Join("; ", problems.Take(2)), true));
                continue;
            }
            // The launcher lists only the Classic game and the player's modules: any other module beside the program (a developer's build has
            // more) isn't the player's to play from here, and isn't named.
            if (m.Id != Game) continue;
            rows.Add(new(m.Id, m.Name, $"{m.Version} ({m.Kind.ToString().ToLowerInvariant()})", FirstSentence(m.Description), "The game this release plays: Play starts it.", false));
        }
        return rows;
    }

    static string FirstSentence(string text)
    {
        int at = text.IndexOf(". ", StringComparison.Ordinal);
        return SetupWords.Plain(at > 0 ? text[..(at + 1)] : text);
    }
}
