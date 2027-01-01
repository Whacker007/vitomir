// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The key page: Vitomir's own screen, reached from the Options screen's keybinds row (the Controls screen
// before), where every command's keys are moved. Nothing here is 1.1's; like the
// Fixes page it is drawn with 1.1's own art, fonts and controls so it sits among the Options screens as one of them.
using System.Text;
using System.Text.RegularExpressions;
using Vitomir.Formats;

namespace Vitomir.Engine.Ui;

/// <summary>
/// The key page (ours). <b>One list that scrolls</b> (<i>"let's make the list scrollable, so
/// there's no need for the 'more' option"</i>): a heading for each group of commands, then the commands, each a name
/// and three cells, one per chord. A click on a cell waits for the next key or button — with Shift, Ctrl or Alt if
/// they are held — and binds it there; <b>Escape while a cell waits unmaps it</b> (<i>"If a person clicks on a command
/// slot to remap it, have a tooltip at the very bottom underneath the normal key tooltip say 'press esc to unmap'"</i>;
/// Escape is the one key never bound), and a click on the waiting cell again leaves it as it was. <b>A key may be shared</b>
/// (<i>"where functions don't conflict, one should be able to bind the same key without it conflicting"</i>): a chord
/// another command has asks whether to move it (OK) or keep it on both (Cancel) only when the two contradict each other
/// (<see cref="KeyBindings.Contradictions"/>); otherwise it is bound without a question, and a cell whose key one press of
/// it also does another command with is marked <see cref="SharedMark"/>, the hint box naming the other (<i>"just an FYI
/// notification next to the key bindings"</i>). <b>defaults</b> puts back 1.1's keys. OK writes
/// <c>[keys]</c> in the player's own <c>vitomir.ini</c> and puts the keys in force at once; Cancel and Escape keep
/// nothing.
/// </summary>
public sealed class KeysPage(FrontEnd menus)
{
    /// <summary>The page's name as a pane (Vitomir's own).</summary>
    public const string File = "vitomirKeys";

    /// <summary>
    /// The page's title on the plate (Vitomir's own), in lower case as 1.1's own screens' titles are: the view it shows, the
    /// keyboard's (and the mouse's) as the page opens and the controller's after the controller button (GitHub #21).
    /// </summary>
    public const string Title = "keyboard bindings", ControllerTitle = "controller bindings";

    /// <summary>
    /// The groups: a heading and the commands in it, in order (Vitomir's own). The camera's and driving's are two since the
    /// swivel lock; the quick save and load are with the characters and quick items, with the full-screen
    /// toggle; the free camera's are next, its moves and the way in and out, then its turns; the network game's chat
    /// line, and the Storyteller's (his move, the host's two keys and the seat's six). Pages of fourteen until then; one list since.
    /// </summary>
    public static readonly (string Heading, KeyCommand[] Commands)[] Groups =
    [
        ("Clicks at the Cursor", [KeyCommand.Act, KeyCommand.Cast, KeyCommand.Secondary, KeyCommand.Party, KeyCommand.Alt, KeyCommand.Hold,
                       KeyCommand.SecondaryClick, KeyCommand.PartyClick, KeyCommand.AltClick, KeyCommand.HoldClick]),
        ("The Game", [KeyCommand.SkipLine, KeyCommand.Stop, KeyCommand.Pause, KeyCommand.Screenshot, KeyCommand.Console, KeyCommand.DeveloperWindow,
                       KeyCommand.DeveloperCapture]),
        ("The Camera", [KeyCommand.TurnLeft, KeyCommand.TurnRight, KeyCommand.TiltUp, KeyCommand.TiltDown,
                       KeyCommand.ZoomOut, KeyCommand.ZoomIn, KeyCommand.FirstPerson, KeyCommand.Swivel,
                       KeyCommand.DragSwivel, KeyCommand.SwivelLock,
                       KeyCommand.ShowObjects]),
        ("Driving", [KeyCommand.Forward, KeyCommand.Back, KeyCommand.StepLeft, KeyCommand.StepRight, KeyCommand.Run]),
        ("The Coterie and the Panes", [KeyCommand.Regroup, KeyCommand.Ungroup, KeyCommand.Group, KeyCommand.StanceAttack,
                       KeyCommand.StanceNeutral, KeyCommand.StanceDefense, KeyCommand.NextCharacter, KeyCommand.CharacterSheet,
                       KeyCommand.Inventory, KeyCommand.Quests, KeyCommand.Disciplines, KeyCommand.Map,
                       KeyCommand.ClosePanes, KeyCommand.StatusBar]),
        ("Characters, Items, Saves, Screen", [KeyCommand.Character1, KeyCommand.Character2, KeyCommand.Character3, KeyCommand.Character4,
                       KeyCommand.Quick1, KeyCommand.Quick2, KeyCommand.Quick3, KeyCommand.Quick4, KeyCommand.Quick5,
                       KeyCommand.QuickSave, KeyCommand.QuickLoad, KeyCommand.FullScreen]),
        ("Disciplines", [KeyCommand.Discipline1, KeyCommand.Discipline2, KeyCommand.Discipline3, KeyCommand.Discipline4,
                       KeyCommand.Discipline5, KeyCommand.Discipline6, KeyCommand.Feed, KeyCommand.Heal]),
        ("The Free Camera: Moving", [KeyCommand.FlyForward, KeyCommand.FlyBack, KeyCommand.FlyLeft, KeyCommand.FlyRight,
                       KeyCommand.FlyUp, KeyCommand.FlyDown, KeyCommand.FlyCamera]),
        ("The Free Camera: Turning", [KeyCommand.FlyTurnLeft, KeyCommand.FlyTurnRight, KeyCommand.FlyLookDown, KeyCommand.FlyLookUp,
                       KeyCommand.FlyDrag, KeyCommand.FlyRollLeft, KeyCommand.FlyRollRight, KeyCommand.FlyLevel, KeyCommand.FlyLevelView]),
        ("The Chat Line", [KeyCommand.Chat, KeyCommand.ChatEmote, KeyCommand.ChatWhisper]),
        ("The Storyteller", [KeyCommand.StoryMove, KeyCommand.StorySeat, KeyCommand.StoryHome, KeyCommand.StoryActors,
                       KeyCommand.StoryObjects, KeyCommand.StoryControls, KeyCommand.StoryLocations, KeyCommand.StoryScenes,
                       KeyCommand.StoryPossess]),
        ("The Cursor and the Menus", [KeyCommand.PointerHold, KeyCommand.MenuUp, KeyCommand.MenuDown, KeyCommand.MenuLeft, KeyCommand.MenuRight,
                                       KeyCommand.Menu]),
    ];

    /// <summary>One line of the list: a group's heading, a command, or one of a controller's settings (<see cref="Setting"/>).</summary>
    public readonly record struct Row(string Heading, KeyCommand? Command, string? Setting = null)
    {
        /// <summary>Whether this is a group's heading.</summary>
        public bool IsHeading => Command is null && Setting is null;
    }

    /// <summary>
    /// A controller's settings at the foot of the list (Vitomir's own; GitHub #21): each its key in <c>[controller]</c>, the name
    /// the row shows, and what the hint box says. Their first cell shows the setting and a click on it turns it to the next.
    /// </summary>
    public static readonly (string Key, string Name, string What)[] Settings =
    [
        ("pointer", "Cursor Stick", "Which stick moves the cursor: None, Left or Right. A stick does one job, so this takes it from the camera or walking. Click to change it."),
        ("pointerspeed", "Cursor Speed", "How fast the cursor moves with its stick pushed all the way. Click to change it."),
        ("camera", "Camera Stick", "Which stick turns and tilts the camera: None, Left or Right. In the menus, or with Cursor Hold held, it moves the cursor. Click to change it."),
        ("cameraspeed", "Camera Speed", "How fast the camera turns with its stick pushed all the way. Click to change it."),
        ("inverttilt", "Invert Tilt", "Off: pushing the camera stick up tilts as Tilt Up does. On: the other way. Click to change it."),
        ("invertturn", "Invert Turn", "Off: pushing the camera stick right turns as Turn Right does. On: the other way. Click to change it."),
        ("move", "Movement Stick", "Which stick walks the character you control, the way it points from the camera; Run or Always Run makes him run. Click to change it."),
        ("analog", "Speed by Push", "Off: a stick past its dead zone turns at full speed and walks. On: the further you push it, the faster it turns, and a far push runs. Click to change it."),
        ("deadzone", "Dead Zone", "How far a stick must be pushed before it counts at all. Click to change it."),
        ("holdtime", "Long Press", "How long a button must be held for its long press (Hold Pad Y): Short, Normal or Long. Let go sooner for a tap. Click to change it."),
    ];

    /// <summary>
    /// A keyboard's settings (Vitomir's own; <see cref="KeyboardSettings"/>), rows under <i>A Keyboard</i> as the controller's are: the
    /// key each has, the name the row shows, and what the hint box says.
    /// </summary>
    public static readonly (string Key, string Name, string What)[] KeyboardRows =
    [
        ("numberpad", "Number Pad", "Whether your keyboard has a number pad; the game can't detect it. No shows number pad bindings in red. Click to change it."),
        ("keyboardwarn", "Keyboard Warning", "On: the game warns at startup about a keyboard your bindings weren't made with, or bindings on a missing number pad. Off: no warning."),
    ];

    /// <summary>A setting row's key, name and hint, a keyboard's or a controller's.</summary>
    public static (string Key, string Name, string What) SettingInfo(string key) =>
        Array.Find(KeyboardRows, s => s.Key == key) is { Key: not null } k ? k : Array.Find(Settings, s => s.Key == key);

    /// <summary>The list, top to bottom: each group's heading and its commands, then a keyboard's settings, then a controller's.</summary>
    public static readonly Row[] Rows =
        [.. Groups.SelectMany(g => new[] { new Row(g.Heading, null) }.Concat(g.Commands.Select(c => new Row("", c)))),
         new Row("A Keyboard", null), .. KeyboardRows.Select(s => new Row("", null, s.Key)),
         new Row("A Controller", null), .. Settings.Select(s => new Row("", null, s.Key))];

    /// <summary>The list box the rows fill: the Fixes page's (the load screen's, 193,106 246 x 312).</summary>
    public const int BoxX = FixesPage.BoxX, BoxY = FixesPage.BoxY, BoxW = FixesPage.BoxW, BoxH = FixesPage.BoxH;
    /// <summary>One row's height, and where the first row's foot sits.</summary>
    public const int RowH = 17, TopY = BoxY + BoxH - RowH - 4;
    /// <summary>The room over a group's heading (the Fixes page's).</summary>
    public const int HeadingGap = FixesPage.HeadingGap;
    /// <summary>The name column's width, and the three cells' left edges and width.</summary>
    public const int NameW = 94, CellX = BoxX + 98, CellW = 48;
    /// <summary>The box for the hovered command's description, at the foot of the list box, and the line under it that says what a waiting cell takes.</summary>
    public const int HintY = BoxY + 4, HintH = 44, PromptH = 12;
    /// <summary>The lowest a row's foot may sit and still be on show: the top of the hint box.</summary>
    public const int Floor = HintY + HintH;

    /// <summary>
    /// Vitomir's buttons along the bottom: <b>defaults</b> beside 1.1's Cancel and OK, <b>controller</b>, which turns the cells
    /// to a controller's two and back to the keys' three (GitHub #21), and <b>saved bindings</b>, the sets kept under names
    /// (<see cref="LayoutsPage"/>).
    /// </summary>
    public const string DefaultsButton = "kbdefaultsbutton", OkButton = "kbokbutton", CancelButton = "kbcancelbutton",
                        ControllerButton = "kbcontrollerbutton", SavedButton = "kbsavedbutton";

    /// <summary>The saved bindings' word.</summary>
    public const string SavedWord = "saved bindings";

    /// <summary>The saved bindings' page, opened over this one for the view it shows.</summary>
    public LayoutsPage Layouts => layouts ??= MakeLayouts();
    LayoutsPage? layouts;

    /// <summary>The controllers a loaded controller set was made with, kept with the bindings on OK when none is plugged in.</summary>
    IReadOnlyList<ControllerRecord>? loadedDevices;

    LayoutsPage MakeLayouts()
    {
        var page = new LayoutsPage(menus)
        {
            // Saved as the page has them now, the controllers they are made with beside a controller's.
            Current = (name, controller) => BindingLayouts.From(name, controller, Editing, EditingControls,
                                                                ControllerDevices.RecordsFor(Editing, loadedDevices),
                                                                numberPad: EditingKeyboard.NumberPad,
                                                                keyboards: KeyboardDevices.Connected.Count > 0 ? KeyboardDevices.Connected : KeyboardDevices.Seen),
        };
        page.Loaded += set =>
        {
            if (Capturing) CancelCapture();
            BindingLayouts.Apply(set, Editing);
            if (set.Controller)
            {
                if (set.Settings is { } settings) EditingControls = settings;
                loadedDevices = set.Devices;
            }
            else if (set.NumberPad is { } pad) EditingKeyboard = EditingKeyboard with { NumberPad = pad };
            Fill();
            Pane.Texts["kbhint"] = $"\"{set.Name}\" loaded; OK to keep the changes, Cancel to revert.";
        };
        return page;
    }

    /// <summary>What the controller button says, by the cells it would turn to.</summary>
    public const string ToController = "controller", ToKeyboard = "keyboard";

    /// <summary>What the hint box says when the cells turn to a controller's (Vitomir's own): nothing is a controller's until bound.</summary>
    public const string ControllerNote = "Two cells for controller buttons, empty until you bind them. Click a cell, then press, hold or pair buttons, or push a stick or trigger.";
    /// <summary>The scroll bar and its slider: the load screen's own, where the Fixes page has them.</summary>
    public const string BarName = "kbscrollbar", SliderName = "kbscrollslider";

    /// <summary>A cell's control name.</summary>
    public static string Cell(int row, int col) => $"kbcell{row}_{col}";
    /// <summary>A row's name box (a command's name, or a heading).</summary>
    public static string Label(int row) => $"kbname{row}";

    /// <summary>Returns where a row's foot sits with the list at its top: <see cref="RowH"/> a row, <see cref="HeadingGap"/> more over each heading but the first.</summary>
    public static int RowY(int index)
    {
        int y = TopY - index * RowH;
        for (int i = 1; i <= index && i < Rows.Length; i++)
            if (Rows[i].IsHeading) y -= HeadingGap;
        return y;
    }

    /// <summary>How far the rows are raised with the list scrolled to <paramref name="scroll"/>.</summary>
    public static int LiftAt(int scroll) => TopY - RowY(Math.Clamp(scroll, 0, Rows.Length - 1));

    /// <summary>Returns whether a row is in the box with the list scrolled to <paramref name="scroll"/>.</summary>
    public static bool Fits(int index, int scroll) => index >= scroll && index < Rows.Length && RowY(index) + LiftAt(scroll) >= Floor;

    /// <summary>How many rows are on show with the list scrolled to <paramref name="scroll"/>.</summary>
    public static int ShownAt(int scroll)
    {
        int n = 0;
        while (Fits(scroll + n, scroll)) n++;
        return n;
    }

    /// <summary>The furthest the list scrolls: the first row from which the last is on show.</summary>
    public static int ScrollEnd
    {
        get
        {
            int s = 0;
            while (s < Rows.Length - 1 && !Fits(Rows.Length - 1, s)) s++;
            return s;
        }
    }

    /// <summary>The page's layout, in the `.nui` language: the Fixes page's frame and list box, a name and three cells a command.</summary>
    public NuiPane Layout()
    {
        var nui = new StringBuilder();
        nui.AppendLine("name=vitomirkeys");
        nui.AppendLine("pos=0,0");
        foreach (var (mat, qx, qy, w, h) in FixesPage.FrameTiles) nui.AppendLine($"quad mat={mat} pos={qx},{qy} size={w},{h}");
        nui.AppendLine($"quad mat=consoleline.tga pos={FixesPage.TitleX},{FixesPage.TitleY} size=128,16");
        nui.AppendLine($"quad mat=consoleline2.tga pos={FixesPage.TitleX + 128},{FixesPage.TitleY} size=128,16");
        nui.AppendLine($"element textbox name=kbtitle pos={FixesPage.TitleX},{FixesPage.TitleY} size=256,16 font=morpheus15 textboxflags=0x03 maxitems=1 tbtextcolor={FixesPage.Gold}");
        nui.AppendLine($"element scrollslider name={SliderName} pos={FixesPage.BarX},{FixesPage.BarY} size=8,8 bitmap=statusbarslider");
        nui.AppendLine($"element scrollbar name={BarName} pos={FixesPage.BarX},{FixesPage.BarY} size=8,{FixesPage.BarH} flags=0x02 vertical=1 slider={SliderName}");
        for (int row = 0; row < Rows.Length; row++)
        {
            int y = RowY(row);
            if (Rows[row].IsHeading)
            {
                nui.AppendLine($"element textbox name={Label(row)} pos={BoxX + 2},{y} size={BoxW - 4},{RowH} font=defaultfont10 textboxflags=0x02 maxitems=1 tbtextcolor={FixesPage.Gold}");
                continue;
            }
            nui.AppendLine($"element textbox name={Label(row)} pos={BoxX + 4},{y} size={NameW},{RowH} font=defaultfont10 textboxflags=0x02 maxitems=1");
            for (int col = 0; col < KeyBindings.MaxBindings; col++)
                nui.AppendLine($"element button name={Cell(row, col)} pos={CellX + col * (CellW + 2)},{y} size={CellW},{RowH} font=defaultfont10");
        }
        nui.AppendLine($"element textbox name=kbhint pos={BoxX + 4},{HintY + PromptH} size={BoxW - 8},{HintH - PromptH} font=defaultfont10 textboxflags=0x04");
        nui.AppendLine($"element textbox name=kbprompt pos={BoxX + 4},{HintY} size={BoxW - 8},{PromptH} font=defaultfont10 textboxflags=0x02 maxitems=1 tbtextcolor={FixesPage.Gold} {MenuText.FaceKey}={MenuText.SentenceWord}");
        nui.AppendLine($"element button name={OkButton} pos=332,12 size=91,41 flags=0x02 rollover=opsdisadvokbuttonover depressed=opsdisadvokbuttondep");
        nui.AppendLine($"element button name={CancelButton} pos=220,12 size=91,41 flags=0x02 rollover=opsdisadvcancelbuttonover depressed=opsdisadvcancelbuttondep");
        nui.AppendLine($"element button name={DefaultsButton} pos=129,20 size=91,34 font=morpheus20");
        nui.AppendLine($"element button name={ControllerButton} pos=34,20 size=95,34 font=morpheus20");
        nui.AppendLine($"element button name={SavedButton} pos=460,20 size=130,34 font=morpheus20");
        return FixesPage.Spaced(NuiPane.Parse(nui.ToString(), File + ".nui"), "kbhint");
    }

    /// <summary>The page's pane, built on first use from <see cref="Layout"/>.</summary>
    public MenuPane Pane => menus.Pane(File, Layout);

    /// <summary>The keys being edited.</summary>
    public KeyBindings Editing { get; private set; } = new();
    /// <summary>A controller's settings being edited (Vitomir's own; GitHub #21).</summary>
    public ControllerSettings EditingControls { get; private set; } = new();

    /// <summary>A keyboard's settings as the page has them (OK puts them in force).</summary>
    public KeyboardSettings EditingKeyboard { get; private set; } = new();
    /// <summary>The first row on show (Vitomir's own, the list scrolls a row at a time).</summary>
    public int Scroll { get; private set; }
    /// <summary>The cell last chosen: its command and which of the three it is (of the two, with <see cref="Controller"/>).</summary>
    public (KeyCommand Command, int Col)? Chosen { get; private set; }
    /// <summary>Whether the cells are a controller's two rather than the keys' and the mouse's three (Vitomir's own; GitHub #21).</summary>
    public bool Controller { get; private set; }
    /// <summary>How many cells a row has in the view shown.</summary>
    public int Cells => Controller ? KeyBindings.MaxControlBindings : KeyBindings.MaxBindings;
    /// <summary>Whether the page is waiting for a key for <see cref="Chosen"/>: the host hands it the next one (<see cref="Capture"/>).</summary>
    public bool Capturing { get; private set; }
    /// <summary>Where OK writes, the player's own <c>vitomir.ini</c> unless a test says otherwise.</summary>
    public string? SavePath { get; set; }
    /// <summary>The new keys, for the host to put in force (the page does not write <see cref="KeyBindings.Current"/> itself).</summary>
    public event Action<KeyBindings>? Changed;
    /// <summary>A controller's new settings, for the host to put in force (Vitomir's own).</summary>
    public event Action<ControllerSettings>? ControlsChanged;

    /// <summary>What a cell says while it waits for a key (Vitomir's own).</summary>
    public const string Waiting = "?";
    /// <summary>What an empty cell says, so there is something to click (Vitomir's own).</summary>
    public const string Empty = "-";
    /// <summary>What a cell's key is followed by when one press of it does another command too (Vitomir's own).</summary>
    public const string SharedMark = "*";
    /// <summary>The line at the foot of the hint box while a cell waits (Vitomir's own).</summary>
    public const string Prompt = "Press a key to bind it, or Escape to unmap it.";
    /// <summary>The line at the foot of the hint box while a controller's cell waits (Vitomir's own).</summary>
    public const string ControllerPrompt = "Press, hold or pair buttons, or Escape to unmap.";
    /// <summary>
    /// What the hint box adds while a controller's cell waits, in place of <see cref="LeaveIt"/> (which clicking the cell again still
    /// does): its long presses and pairs (Vitomir's own), short enough to fit after the longest description.
    /// </summary>
    public const string ControllerWays = "Hold it, or hold one and press another.";
    /// <summary>What the hint box adds while a cell waits: how to leave it alone.</summary>
    public const string LeaveIt = "Click the cell again to leave it as it was.";

    /// <summary>Opens the page on a layer of its own, with the keys in force now and the list at its top.</summary>
    public void Open()
    {
        Editing = KeyBindings.Current.Clone();
        EditingControls = ControllerSettings.Current;
        EditingKeyboard = KeyboardSettings.Current;
        Chosen = null;
        Capturing = false;
        Controller = false;
        var pane = Pane;
        pane.Texts["kbtitle"] = pane.Texts["kbtitlewords"] = Title;                    // the box's, and its lettered title's
        pane.Texts[DefaultsButton] = "defaults";
        pane.Texts[ControllerButton] = pane.Texts[ControllerButton + "words"] = ToController;   // the button's, and its lettered word's
        pane.Texts[SavedButton] = SavedWord;
        loadedDevices = null;
        pane.Texts["kbhint"] = "";
        pane.Texts["kbprompt"] = "";
        for (int row = 0; row < Rows.Length; row++)
            pane.Texts[Label(row)] = Rows[row].Command is { } c ? KeyBindings.Of(c).Name
                                   : Rows[row].Setting is { } setting ? SettingInfo(setting).Name : Rows[row].Heading;
        Bar?.Release();
        ScrollTo(0);
        Fill();
        menus.PushLayer();
        menus.Show(pane);
    }

    /// <summary>Every cell from <see cref="Editing"/>.</summary>
    void Fill()
    {
        var pane = Pane;
        for (int row = 0; row < Rows.Length; row++)
        {
            if (Rows[row].Setting is { } setting)
            {
                for (int col = 0; col < KeyBindings.MaxBindings; col++) pane.Texts[Cell(row, col)] = col == 0 ? SettingWord(setting) : "";
                continue;
            }
            if (Rows[row].Command is not { } command) continue;
            var chords = Editing.Chords(command, Controller);
            for (int col = 0; col < KeyBindings.MaxBindings; col++)
            {
                string cell = Cell(row, col);
                // A binding to something the controller plugged in lacks: red, and the hint says why (ControllerDevices.Missing).
                bool missing = col < chords.Count && col < Cells && !(Capturing && Chosen == (command, col)) && Lacking(chords[col]) is not null;
                if (missing) pane.Colours[cell] = MissingColour; else pane.Colours.Remove(cell);
                pane.Texts[cell] = col >= Cells ? ""                    // a controller's view has two
                                 : Capturing && Chosen == (command, col) ? Waiting
                                 : missing ? MissingWord
                                 : col < chords.Count ? chords[col].Short + (Editing.AlsoOn(command, chords[col]).Any() ? SharedMark : "")
                                 : Empty;
            }
        }
        pane.Texts["kbprompt"] = Capturing ? (Controller ? ControllerPrompt : Prompt) : "";
    }

    /// <summary>The cell's word for a binding the device plugged in lacks, and its color.</summary>
    public const string MissingWord = "<missing>";
    public const uint MissingColour = 0xFFFF5040u;

    /// <summary>Why a binding is not on the device plugged in, or null (<see cref="ControllerDevices.Missing"/>; a key's, later).</summary>
    public string? Lacking(KeyChord chord) => ControllerDevices.Missing(chord) ?? KeyboardDevices.Missing(chord, EditingKeyboard.NumberPad);

    /// <summary>A row's controls: its name box, and a command's three cells.</summary>
    static IEnumerable<string> Controls(int row) =>
        Rows[row].IsHeading ? [Label(row)] : new[] { Label(row) }.Concat(Enumerable.Range(0, KeyBindings.MaxBindings).Select(c => Cell(row, c)));

    // ---- the scroll (as the Fixes page's, FixesPageScroll) ------------------------------------------------------

    ScrollBar? bar;

    /// <summary>The page's scroll bar and slider (the library's), made from the pane the first time.</summary>
    public ScrollBar? Bar => bar ??= ScrollBar.Of(Pane.Nui, BarName);

    /// <summary>The list scrolled to <paramref name="rows"/>: the rows in the box raised into it and shown, the rest off the pane.</summary>
    public void ScrollTo(int rows)
    {
        Scroll = Math.Clamp(rows, 0, ScrollEnd);
        if (Bar is { } b)
        {
            b.SetRange(-ScrollEnd, 0);
            b.SetValue(-Scroll);
        }
        Lay();
    }

    void Lay()
    {
        var pane = Pane;
        int lift = LiftAt(Scroll);
        for (int row = 0; row < Rows.Length; row++)
        {
            bool on = Fits(row, Scroll);
            foreach (var id in Controls(row))
            {
                pane.Lift[id] = lift;
                if (on) pane.Hidden.Remove(id); else pane.Hidden.Add(id);
            }
        }
        if (Bar is { } b && pane.Element(SliderName) is { } slider)
            pane.Lift[SliderName] = b.Slider.Y - slider.Pos[1];
    }

    /// <summary>Scrolls just far enough that a command's row is in the box.</summary>
    public void Reveal(KeyCommand command)
    {
        int index = RowOf(command);
        if (index < 0) return;
        if (index < Scroll) ScrollTo(index);
        else if (!Fits(index, Scroll))
        {
            int s = Scroll;
            while (s < index && !Fits(index, s)) s++;
            ScrollTo(s);
        }
    }

    /// <summary>The left button down on the page's scroll bar: the track pages, the slider is caught. Returns whether it was the bar's.</summary>
    public bool Press(NuiElement control, float y)
    {
        if (Bar is not { } b) return false;
        if (control.Name.Equals(SliderName, StringComparison.OrdinalIgnoreCase))
        {
            if (ScrollEnd > 0) b.Take(y);
            return true;
        }
        if (!control.Name.Equals(BarName, StringComparison.OrdinalIgnoreCase)) return false;
        ScrollTo(Scroll + (b.PageAt(y) < 0 ? -ShownAt(Scroll) : ShownAt(Scroll)));
        return true;
    }

    /// <summary>Each frame: a held slider follows the pointer and the list follows it.</summary>
    public void Drag(float y)
    {
        if (Bar is not { Held: true } b || !b.DragTo(y)) return;
        Scroll = Math.Clamp(-b.Value, 0, ScrollEnd);
        Lay();
    }

    /// <summary>The button up: a held slider let go.</summary>
    public void Release() => Bar?.Release();

    /// <summary>The wheel on the page: a box's worth a turn.</summary>
    public void Wheel(int turn)
    {
        if (turn != 0) ScrollTo(Scroll + (turn > 0 ? -ShownAt(Scroll) : ShownAt(Scroll)));
    }

    // ---- the cells ------------------------------------------------------------------------------------------------

    /// <summary>The command a cell stands for, or null.</summary>
    public (KeyCommand Command, int Col)? CellAt(string control)
    {
        if (!control.StartsWith("kbcell", StringComparison.OrdinalIgnoreCase)) return null;
        var parts = control[6..].Split('_');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int row) || !int.TryParse(parts[1], out int col)) return null;
        return row >= 0 && row < Rows.Length && Rows[row].Command is { } c ? (c, col) : null;
    }

    /// <summary>The row of the list a command is on.</summary>
    public static int RowOf(KeyCommand command) => Array.FindIndex(Rows, r => r.Command == command);

    /// <summary>A button released over itself on the page.</summary>
    public void Clicked(string button)
    {
        switch (button.ToLowerInvariant())
        {
            case OkButton: Ok(); return;
            case CancelButton: Cancel(); return;
            case DefaultsButton:
                Capturing = false;
                Chosen = null;
                Editing = new KeyBindings();
                EditingControls = new ControllerSettings();
                EditingKeyboard = new KeyboardSettings();
                Fill();
                Pane.Texts["kbhint"] = "Restores the original game's keys and clears every controller binding.";
                return;
            case SavedButton:
                if (Capturing) CancelCapture();
                Layouts.Open(Controller);
                return;
            case ControllerButton:
                Capturing = false;
                Chosen = null;
                Controller = !Controller;
                Pane.Texts[ControllerButton] = Pane.Texts[ControllerButton + "words"] = Controller ? ToKeyboard : ToController;
                Pane.Texts["kbtitle"] = Pane.Texts["kbtitlewords"] = Controller ? ControllerTitle : Title;
                Fill();
                Pane.Texts["kbhint"] = Controller ? ControllerNote : "Three cells for keys and mouse buttons.";
                return;
        }
        if (SettingAt(button) is { } turned)
        {
            Turn(turned);
            return;
        }
        if (CellAt(button) is { } cell)
        {
            if (cell.Col >= Cells) return;                                  // the third cell, blank in a controller's view
            if (Capturing && Chosen == cell)
            {
                CancelCapture();                         // the waiting cell again: left as it was
                return;
            }
            Chosen = cell;
            Capturing = true;
            Fill();
            Pane.Texts["kbhint"] = Controller
                ? $"{Described(KeyBindings.Of(cell.Command).What)} {ControllerWays}"
                : $"{Described(KeyBindings.Of(cell.Command).What)} {LeaveIt}";
        }
    }

    /// <summary>
    /// A command's description as the hint box shows it: without the notes in brackets that are for the code's
    /// readers — a name in the code (<c>(ours, KeyBindings.KeypadZoom)</c>).
    /// </summary>
    public static string Described(string what)
    {
        string shown = Regex.Replace(what, @"\s*\([^()]*(?:0x[0-9a-fA-F]|\bours\b|[A-Z][A-Za-z]*\.[A-Z])[^()]*\)", "");
        return Regex.Replace(shown, @"\s+([.,;:])", "$1").Trim();
    }

    /// <summary>The description of the row under the pointer, for the hint box (called each frame by the front end).</summary>
    public void Hover(MenuPane pane, string? control)
    {
        if (Capturing || control is null) return;
        int? row = null;
        if (control.StartsWith("kbname", StringComparison.OrdinalIgnoreCase) && int.TryParse(control[6..], out int r)) row = r;
        else if (CellAt(control) is { } cell) row = RowOf(cell.Command);
        else if (control.StartsWith("kbcell", StringComparison.OrdinalIgnoreCase) && control[6..].Split('_') is [var r2, _]
                 && int.TryParse(r2, out int at2)) row = at2;
        if (row is { } at && at >= 0 && at < Rows.Length && Rows[at].Command is { } c)
        {
            // A cell shown missing says what is missing, and why, before what the command does.
            string? why = CellAt(control) is { } held && Editing.Chords(c, Controller) is var hc && held.Col < hc.Count
                ? Lacking(hc[held.Col]) : null;
            pane.Texts["kbhint"] = why is not null ? Joined(why, Described(KeyBindings.Of(c).What)) : Joined(Described(KeyBindings.Of(c).What), Shared(c));
        }
        else if (row is { } st && st >= 0 && st < Rows.Length && Rows[st].Setting is { } setting)
            pane.Texts["kbhint"] = SettingInfo(setting).What;
    }

    /// <summary>The setting a control is the first cell of, or null.</summary>
    public static string? SettingAt(string control)
    {
        if (!control.StartsWith("kbcell", StringComparison.OrdinalIgnoreCase) || control[6..].Split('_') is not [var r, "0"]
            || !int.TryParse(r, out int row) || row < 0 || row >= Rows.Length) return null;
        return Rows[row].Setting;
    }

    /// <summary>A setting's word as its cell shows it.</summary>
    public string SettingWord(string setting) => AsLabel(setting switch
    {
        "pointer" or "camera" or "move" => EditingControls.StickOf(setting),
        "pointerspeed" => ControllerSettings.Word(ControllerSettings.Speeds, EditingControls.PointerSpeed),
        "cameraspeed" => ControllerSettings.Word(ControllerSettings.Speeds, EditingControls.CameraSpeed),
        "inverttilt" => EditingControls.InvertTilt ? "on" : "off",
        "invertturn" => EditingControls.InvertTurn ? "on" : "off",
        "analog" => EditingControls.Analog ? "on" : "off",
        "numberpad" => EditingKeyboard.NumberPad ? "yes" : "no",
        "keyboardwarn" => EditingKeyboard.Warn ? "on" : "off",
        "deadzone" => ControllerSettings.Word(ControllerSettings.Zones, EditingControls.DeadZone),
        "holdtime" => ControllerSettings.Word(ControllerSettings.HoldTimes, EditingControls.HoldTime),
        _ => "",
    });

    /// <summary>A value as a label is shown: in Title Case (<c>None</c>, <c>Normal</c>, <c>On</c>), whatever the ini keeps.</summary>
    static string AsLabel(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    /// <summary>A setting turned to the next of its choices (a click on its cell).</summary>
    public void Turn(string setting)
    {
        if (Capturing) CancelCapture();
        if (setting == "numberpad") EditingKeyboard = EditingKeyboard with { NumberPad = !EditingKeyboard.NumberPad };
        if (setting == "keyboardwarn") EditingKeyboard = EditingKeyboard with { Warn = !EditingKeyboard.Warn };
        var s = EditingControls;
        EditingControls = setting switch
        {
            "pointer" or "camera" or "move" => s.WithStick(setting,
                ControllerSettings.Sticks[(Array.IndexOf(ControllerSettings.Sticks, s.StickOf(setting)) + 1) % ControllerSettings.Sticks.Length]),
            "pointerspeed" => s with { PointerSpeed = ControllerSettings.Next(ControllerSettings.Speeds, s.PointerSpeed) },
            "cameraspeed" => s with { CameraSpeed = ControllerSettings.Next(ControllerSettings.Speeds, s.CameraSpeed) },
            "inverttilt" => s with { InvertTilt = !s.InvertTilt },
            "invertturn" => s with { InvertTurn = !s.InvertTurn },
            "analog" => s with { Analog = !s.Analog },
            "deadzone" => s with { DeadZone = ControllerSettings.Next(ControllerSettings.Zones, s.DeadZone) },
            "holdtime" => s with { HoldTime = ControllerSettings.Next(ControllerSettings.HoldTimes, s.HoldTime) },
            _ => s,
        };
        Fill();
        // A stick taken from another job says so (a stick does one thing).
        var taken = ControllerSettings.Jobs.Where(j => j != setting && s.StickOf(j) != "none" && EditingControls.StickOf(j) == "none")
                                           .Select(j => SettingInfo(j).Name).ToList();
        Pane.Texts["kbhint"] = $"{SettingInfo(setting).Name}: {SettingWord(setting)}." +
                               (taken.Count > 0 ? $" {string.Join(" and ", taken)} set to None - a stick does one job." : "");
    }

    /// <summary>
    /// What else one press of each of a command's keys does (Vitomir's own): <i>"Also on Space: Hold, Skip Line."</i>, a
    /// sentence a key, or "" when none is shared.
    /// </summary>
    public string Shared(KeyCommand command) =>
        string.Join(" ", Editing.Chords(command, Controller).Select(chord => (chord, others: Editing.AlsoOn(command, chord).ToList()))
                                         .Where(s => s.others.Count > 0)
                                         .Select(s => $"Also on {s.chord}: {string.Join(", ", s.others.Select(o => KeyBindings.Of(o).Name))}."));

    static string Joined(string first, string then) => then.Length == 0 ? first : $"{first} {then}";

    /// <summary>Stops waiting with nothing bound: the cell back as it was.</summary>
    public void CancelCapture()
    {
        Capturing = false;
        Fill();
        Pane.Texts["kbhint"] = "";
    }

    /// <summary>
    /// Escape while a cell waits: the cell unmapped (Vitomir's own) — its chord taken off the command, the ones after
    /// it moving up, as the <b>clear</b> button did.
    /// </summary>
    public void Unmap()
    {
        if (!Capturing || Chosen is not var (cmd, col)) return;
        Capturing = false;
        var list = Editing.Chords(cmd, Controller).ToList();
        if (col < list.Count) list.RemoveAt(col);
        Editing.Set(cmd, [.. Editing.Chords(cmd, !Controller), .. list]);
        Fill();
        Pane.Texts["kbhint"] = $"{KeyBindings.Of(cmd).Name}: {Describe(Editing.Chords(cmd, Controller))}";
    }

    /// <summary>
    /// The key or button the host read while the page was waiting. Escape unmaps the cell (<see cref="Unmap"/>). A
    /// chord a command that contradicts this one has (<see cref="KeyBindings.Contradicts"/>) asks first: OK takes it from
    /// there, Cancel keeps it on both. Any other is bound at once, shared with whatever else has it.
    /// </summary>
    public void Capture(KeyChord chord)
    {
        if (!Capturing || Chosen is not var (cmd, col)) return;
        if (chord.Input == KeyNames.Escape) { Unmap(); return; }
        if (chord.IsControl != Controller) return;           // a key for a controller's cell, or a controller's for a key's: still waiting
        Capturing = false;
        var against = Editing.BoundTo(chord).Where(c => KeyBindings.Contradicts(cmd, c) is not null).ToList();
        if (against.Count == 0)
        {
            Bind(cmd, col, chord, []);
            return;
        }
        string names = string.Join(" and ", against.Select(c => KeyBindings.Of(c).Name));
        string why = KeyBindings.Contradicts(cmd, against[0])!;
        Fill();
        menus.Message(Title, $"{chord} is {names}'s as well, and {why}. OK moves it here; Cancel keeps it on both.", ok: true, cancel: true,
            result => Bind(cmd, col, chord, result == 1 ? against : []));
    }

    void Bind(KeyCommand cmd, int col, KeyChord chord, List<KeyCommand> takeFrom)
    {
        foreach (var other in takeFrom) Editing.Set(other, Editing[other].Where(b => b != chord));
        var list = Editing.Chords(cmd, Controller).Where(b => b != chord).ToList();
        if (col < list.Count) list[col] = chord; else list.Add(chord);
        Editing.Set(cmd, [.. Editing.Chords(cmd, !Controller), .. list]);
        Fill();
        Pane.Texts["kbhint"] = Joined($"{KeyBindings.Of(cmd).Name}: {Describe(Editing.Chords(cmd, Controller))}.", Shared(cmd));
    }

    static string Describe(IReadOnlyList<KeyChord> chords) => chords.Count == 0 ? "no key" : string.Join(", ", chords.Select(c => c.Shown));

    /// <summary>OK (Vitomir's own): every command written to <c>[keys]</c>, put in force at once, and the page put away.</summary>
    public void Ok()
    {
        // The controllers the bindings are made with now are kept beside them (ControllerDevices.RecordsFor).
        var records = ControllerDevices.RecordsFor(Editing, loadedDevices);
        // And the keyboards: those plugged in now are ones the bindings are made with, beside any seen before.
        var keyboards = KeyboardDevices.SeenWithConnected();
        string path = SavePath ?? Vitomir.Engine.Diagnostics.Diag.UserSettingsPath;
        try
        {
            Editing.Save(SavePath);
            EditingControls.Save(SavePath);
            EditingKeyboard.Save(path);
            ControllerDevices.Save(path, records, ControllerDevices.Records);
            KeyboardDevices.Save(path, keyboards);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        ControllerDevices.Records = records;
        KeyboardDevices.Seen = keyboards;
        KeyboardSettings.Current = EditingKeyboard;
        Changed?.Invoke(Editing);
        ControlsChanged?.Invoke(EditingControls);
        Close();
    }

    /// <summary>Cancel, or Escape when not waiting for a key: nothing kept.</summary>
    public void Cancel() => Close();

    void Close()
    {
        Capturing = false;
        Bar?.Release();
        if (menus.IsUp(Pane)) menus.PopLayer();
    }
}
