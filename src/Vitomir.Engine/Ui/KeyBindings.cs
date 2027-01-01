// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Key remapping: a quality-of-life switch decided
//  and built. Nothing here is 1.1's: 1.1 tests every key where it is
// handled — the key-state array indexed by DirectInput scan code,
// the mouse's three bindings — and has no table to remap. What this file holds
// is that table, with 1.1's own keys as its defaults, so that the defaults reproduce 1.1 exactly — but
// the keypad's + and −, which are the quick save's and load's (`KeyBindingsOurs.cs`).
using System.Globalization;
using System.Text;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Ui;

/// <summary>The three keys a binding may be chorded with (Vitomir's own). Space is an ordinary key.</summary>
[Flags]
public enum KeyMods
{
    None = 0,
    Shift = 1,
    Ctrl = 2,
    Alt = 4,
}

/// <summary>
/// One key or mouse button, alone or with Shift, Ctrl or Alt held (Vitomir's own). A key is its USB HID usage
/// number — which is SDL's scan code, and like 1.1's DirectInput scan code names a *position* on
/// the keyboard rather than the letter printed on it — and a mouse button is
/// <see cref="MouseBase"/> plus SDL's button number (1 left, 2 middle, 3 right, 4 and 5 the side
/// buttons). A <b>controller's</b> (Vitomir's own; GitHub #21) is <see cref="ControlBase"/> plus four times the platform's number
/// for its button, axis or hat (<c>LoopControl</c>) plus which of it: 0 a button, 1 and 2 an axis pushed the negative and the
/// positive way, 0 to 3 a hat's up, right, down and left. A controller's chord has no modifiers.
/// </summary>
/// <param name="With">A controller's input held while this one is pressed, for a pair (<c>Pad LB+Pad A</c>; Vitomir's own), or 0.</param>
/// <param name="Long">A controller's long press (<c>Hold Pad Y</c>; Vitomir's own): acts once the input has been held
/// <see cref="ControllerSettings.HoldTime"/>, and the same input's short press is then what a tap acts as.</param>
public readonly record struct KeyChord(int Input, KeyMods Mods = KeyMods.None, int With = 0, bool Long = false)
{
    /// <summary>Where mouse buttons start (Vitomir's own), well clear of every scan code.</summary>
    public const int MouseBase = 0x1000;

    /// <summary>Where a controller's inputs start (Vitomir's own), clear of the mouse's.</summary>
    public const int ControlBase = 0x100000;

    public static KeyChord Mouse(int button, KeyMods mods = KeyMods.None) => new(MouseBase + button, mods);
    public bool IsMouse => Input > MouseBase && Input < ControlBase;
    public int Button => IsMouse ? Input - MouseBase : 0;

    /// <summary>A controller's input: the platform's number for a button, an axis or a hat (<c>LoopControl</c>) and which of it.</summary>
    public static KeyChord Control(int code, int which = 0) => new(ControlBase + code * 4 + which);
    /// <summary>Whether this is a controller's input.</summary>
    public bool IsControl => Input >= ControlBase;
    /// <summary>A controller input's platform number (<c>LoopControl</c>).</summary>
    public int ControlCode => IsControl ? (Input - ControlBase) / 4 : -1;
    /// <summary>Which of it: 0 a button; 1 an axis pushed the negative way, 2 the positive; 0 to 3 a hat's up, right, down, left.</summary>
    public int ControlWhich => IsControl ? (Input - ControlBase) % 4 : 0;

    /// <summary>The name a person reads and the ini holds: <c>Shift+R</c>, <c>Keypad 4</c>, <c>Left Click</c>.</summary>
    public override string ToString() => KeyNames.Format(this);
    /// <summary>The same, shortened to fit a cell of the key page (<c>Kp 4</c>, <c>L Shift</c>).</summary>
    public string Short => KeyNames.Format(this, brief: true, shown: true);
    /// <summary>The long name as the key page and the notices show it: a gamepad's button as the pad plugged in has it printed.</summary>
    public string Shown => KeyNames.Format(this, shown: true);

    /// <summary>This chord alone: without its pair's other input or its long press.</summary>
    public KeyChord Plain => this with { With = 0, Long = false };

    /// <summary>Reads what <see cref="ToString"/> writes, case-insensitively; null when it is not a key.</summary>
    public static KeyChord? Parse(string text)
    {
        var mods = KeyMods.None;
        string rest = text.Trim();
        // A controller's long press, and a controller's pair: "Hold Pad Y", "Pad LB+Pad A" (Vitomir's own).
        bool held = false;
        if (rest.StartsWith("Hold ", StringComparison.OrdinalIgnoreCase)) { held = true; rest = rest[5..].Trim(); }
        // The key page's short names drop the second "Pad" (Pad LB+A, Hold Y): read with it put back.
        static int? Control(string name) => ControlNames.Input(name) ?? ControlNames.Input("Pad " + name.Trim());
        for (int plus = rest.IndexOf('+'); plus > 0 && plus < rest.Length - 1; plus = rest.IndexOf('+', plus + 1))
            if (ControlNames.Input(rest[..plus]) is { } with && Control(rest[(plus + 1)..]) is { } pressed)
                return new KeyChord(pressed, KeyMods.None, with, held);
        if (held) return Control(rest) is { } alone ? new KeyChord(alone, KeyMods.None, 0, true) : null;
        while (true)
        {
            int plus = rest.IndexOf('+');
            // A lone "+" (or "Keypad +") is a key, not a separator.
            if (plus <= 0 || plus == rest.Length - 1) break;
            var head = rest[..plus].Trim();
            KeyMods m = head.ToLowerInvariant() switch { "shift" => KeyMods.Shift, "ctrl" or "control" => KeyMods.Ctrl, "alt" => KeyMods.Alt, _ => KeyMods.None };
            if (m == KeyMods.None) break;
            mods |= m;
            rest = rest[(plus + 1)..].Trim();
        }
        return KeyNames.Input(rest) is { } input ? new KeyChord(input, mods) : null;
    }
}

/// <summary>What a command is, which decides how its key is read.</summary>
public enum CommandKind
{
    /// <summary>A click at the pointer: the world's and the interface's binding 1 or 2.</summary>
    Click,
    /// <summary>Held while clicking: one of the four bits the mouse's input folds into the modifier mask.</summary>
    Flag,
    /// <summary>Read while held, every frame: the camera's keys, first person, driving.</summary>
    Held,
    /// <summary>Acts when its key goes down (and, for the swivel, again when it comes up).</summary>
    Press,
    /// <summary>
    /// The free camera's: read while held, and <b>only while the free camera is up</b>
    /// (camera mode 3). While it is, a chord one of them has is theirs and nothing else's, as 1.1's
    /// mode 3 reads no other key; while it is not, they are nothing and take no key
    /// from anybody — they are never handed on, swallowed or polled for the game.
    /// </summary>
    Fly,
}

/// <summary>Every command a key or button can be bound to (Vitomir's own).</summary>
public enum KeyCommand
{
    // The mouse's own: its three bindings, the left, right and middle buttons, and three of Vitomir's.
    Act, Cast, SecondaryClick, PartyClick, AltClick, HoldClick,
    // The four modifier flags (`InputModifier`).
    Secondary, Party, Alt, Hold,
    // The camera.
    TurnLeft, TurnRight, TiltUp, TiltDown, ZoomOut, ZoomIn, FirstPerson, Swivel,
    // The conversation.
    SkipLine,
    // The coterie.
    Regroup, Ungroup, Group, StanceAttack, StanceNeutral, StanceDefense, Pause,
    // The panes.
    CharacterSheet, Inventory, Quests, Disciplines, Map, ClosePanes, StatusBar,
    // Who you steer.
    NextCharacter, Character1, Character2, Character3, Character4,
    // Quick items and disciplines.
    Quick1, Quick2, Quick3, Quick4, Quick5,
    Discipline1, Discipline2, Discipline3, Discipline4, Discipline5, Discipline6, Feed, Heal,
    // The rest.
    Screenshot, Console,
    // Driving: `[qol] driving`, Vitomir's own.
    Forward, Back, StepLeft, StepRight, Run,
    // The camera's own: `[qol] camera`, Vitomir's own; the swivel lock.
    DragSwivel, SwivelLock,
    // The quick save and load (Vitomir's own).
    QuickSave, QuickLoad,
    // Held, every object on screen glows as under the pointer (Vitomir's own, KeyBindingsShow.cs).
    ShowObjects,
    // Window and full screen, anywhere (Vitomir's own, FullScreen.cs).
    FullScreen,
    // The Storyteller's: the seat's ground move, 1.1's Alt and the right button (the Storyteller's first case).
    StoryMove,
    // The network game's keys, 1.1's own and read as keys there (Vitomir's to move, KeyBindingsNet.cs): the chat line's three,
    // the host's two, and the Storyteller seat's six.
    Chat, ChatEmote, ChatWhisper, StorySeat, StoryHome, StoryActors, StoryObjects, StoryControls, StoryLocations, StoryScenes, StoryPossess,
    // The free camera's own: its six moves, four turns, the roll and the level, and the developer's way in and out.
    FlyForward, FlyBack, FlyLeft, FlyRight, FlyUp, FlyDown, FlyTurnLeft, FlyTurnRight, FlyLookDown, FlyLookUp,
    FlyRollLeft, FlyRollRight, FlyLevel, FlyCamera,
    // The free camera's, Vitomir's and only with `[qol] driving`: the view leveled, and the middle button's look.
    FlyLevelView, FlyDrag,
    // The program's developer window, in developer mode (Vitomir's own, 2.0).
    DeveloperWindow,
    // The developer's capture: a picture with a note of where it was taken (Vitomir's own, 2.0).
    DeveloperCapture,
    // Stop the character you steer (Vitomir's own row: 1.1's Space handler, the same key as the skip, until then).
    Stop,
    // A controller's (Vitomir's own): held, the camera stick moves the pointer; the menus' items stepped through, a way each.
    PointerHold, MenuUp, MenuDown, MenuLeft, MenuRight,
    // The game menu, as Escape (Vitomir's own): for a controller's Start or another key; Escape itself stays the menu's.
    Menu,
}

/// <summary>
/// The key bindings (Vitomir's own): up to <see cref="MaxBindings"/> chords a command, read from the
/// <c>[keys]</c> section of each <c>vitomir.ini</c> over 1.1's own keys, and written back by the key
/// page. Every command is remappable; <b>Escape is not a command</b> and always brings up the menu.
/// The engine's handlers still see 1.1's keys and modifier flags: the host turns a chord into the
/// command's first default and hands that on (<c>src/Vitomir.Classic/Input/KeyInput.cs</c>), so with the defaults
/// nothing behaves differently.
/// </summary>
public sealed partial class KeyBindings
{
    /// <summary>
    /// How many chords a command takes (Vitomir's own). The doc planned two; 1.1's own swivel answers to three
    /// — X, the keypad's 5 and the fifth mouse button — so it is three.
    /// </summary>
    public const int MaxBindings = 3;

    /// <summary>How many of a controller's inputs a command can have, beside its keys (Vitomir's own: three keys and two of a controller's).</summary>
    public const int MaxControlBindings = 2;

    /// <summary>The ini section.</summary>
    public const string Section = "keys";

    /// <summary>What is in force for the running game.</summary>
    public static KeyBindings Current { get => current ??= new(); set => current = value; }
    static KeyBindings? current;

    /// <summary>One command's name, kind, what it does, 1.1's keys for it and where they were read.</summary>
    public readonly record struct Info(KeyCommand Command, string Id, string Name, CommandKind Kind, string What, KeyChord[] Defaults);

    static KeyChord K(int scan, KeyMods mods = KeyMods.None) => new(scan, mods);
    static KeyChord M(int button) => KeyChord.Mouse(button);

    /// <summary>Every command, in the key page's order, with 1.1's keys.</summary>
    public static readonly Info[] All =
    [
        new(KeyCommand.Act, "act", "Act", CommandKind.Click, "Walks, attacks, talks, picks up or uses what is under the cursor. Held, it keeps swinging.", [M(1)]),   // binding 1
        new(KeyCommand.Cast, "cast", "Cast", CommandKind.Click, "Casts the current discipline or uses what is held.", [M(3)]),   // binding 2
        new(KeyCommand.SecondaryClick, "secondaryclick", "Secondary Click", CommandKind.Click, "Clicks as if Secondary were held: a secondary attack on a target, or a run on the ground.", [M(2)]),   // binding 3: the middle button
        new(KeyCommand.PartyClick, "partyclick", "Party Click", CommandKind.Click, "Clicks as if Party were held: a party attack, or the party regroups there (ours).", []),
        new(KeyCommand.AltClick, "altclick", "Alt Click", CommandKind.Click, "Clicks as if Alt were held: fires at the ground, or picks an item up onto the cursor (ours).", []),
        new(KeyCommand.HoldClick, "holdclick", "Hold Click", CommandKind.Click, "Clicks as if Hold were held: holds the attack, turns in place or drops an item here (ours).", []),
        new(KeyCommand.Secondary, "secondary", "Secondary", CommandKind.Flag, "Held with a click, makes it a secondary attack on a target or a run on the ground (bit 0x1 of the click's mask).", [K(KeyNames.LShift), K(KeyNames.RShift)]),
        new(KeyCommand.Party, "party", "Party", CommandKind.Flag, "Held with a click, makes it a party attack, or the party regroups there (bit 0x2).", [K(KeyNames.LCtrl), K(KeyNames.RCtrl)]),
        new(KeyCommand.Alt, "alt", "Alt", CommandKind.Flag, "Held with a click, fires at the ground or picks an item up onto the cursor (bit 0x4).", [K(KeyNames.LAlt), K(KeyNames.RAlt)]),
        new(KeyCommand.Hold, "hold", "Hold", CommandKind.Flag, "Held with a click, holds the attack, turns in place or drops an item at once (bit 0x8).", [K(KeyNames.Space)]),
        new(KeyCommand.TurnLeft, "turnleft", "Turn Left", CommandKind.Held, "Turns the camera left.", [K(KeyNames.Keypad(4))]),
        new(KeyCommand.TurnRight, "turnright", "Turn Right", CommandKind.Held, "Turns the camera right.", [K(KeyNames.Keypad(6))]),
        new(KeyCommand.TiltUp, "tiltup", "Tilt Up", CommandKind.Held, "Tilts the camera.", [K(KeyNames.Keypad(8))]),
        new(KeyCommand.TiltDown, "tiltdown", "Tilt Down", CommandKind.Held, "Tilts the camera the other way.", [K(KeyNames.Keypad(2))]),
        new(KeyCommand.ZoomOut, "zoomout", "Zoom Out", CommandKind.Held, "Moves the camera back. In the original game the number pad - did too; here it is Quick Load by default (ours, KeyBindings.KeypadZoom).", [K(KeyNames.Minus)]),
        new(KeyCommand.ZoomIn, "zoomin", "Zoom In", CommandKind.Held, "Moves the camera in. In the original game the number pad + did too; here it is Quick Save by default (ours, KeyBindings.KeypadZoom).", [K(KeyNames.EqualsKey)]),
        new(KeyCommand.FirstPerson, "firstperson", "First Person", CommandKind.Held, "Held: you look out of the character's eyes.", [K(KeyNames.Letter('Z')), M(4)]),
        new(KeyCommand.Swivel, "swivel", "Swivel", CommandKind.Press, "Held: the mouse swivels the camera.", [K(KeyNames.Letter('X')), K(KeyNames.Keypad(5)), M(5)]),
        new(KeyCommand.DragSwivel, "dragswivel", "Drag Swivel", CommandKind.Press, "Held and dragged, swivels the camera (ours, [qol] camera). With the Camera switch off, it is the secondary click.", [M(2)]),
        new(KeyCommand.SwivelLock, "swivellock", "Swivel Lock", CommandKind.Press, "Turns the swivel on or off without holding a button (ours, [qol] camera). A menu, a cutscene or another camera ends it.", [KeyChord.Mouse(2, KeyMods.Ctrl)]),
        new(KeyCommand.QuickSave, "quicksave", "Quick Save", CommandKind.Press, "Saves to the slot last saved or loaded since the start, or opens the save screen if there is none (ours).", [K(KeyNames.KeypadPlus)]),
        new(KeyCommand.QuickLoad, "quickload", "Quick Load", CommandKind.Press, "Loads that slot, or the load screen if there is none. Confirm Quick Load asks first (ours; not in a network game).", [K(KeyNames.KeypadMinus)]),
        new(KeyCommand.ShowObjects, "showobjects", "Show Objects", CommandKind.Held, "Held: every object on screen that you could use or take glows, as under the cursor; characters don't (ours; [qol] keys).", [K(KeyNames.LAlt)]),
        new(KeyCommand.FullScreen, "fullscreen", "Full Screen", CommandKind.Press, "Switches between full screen and a window, in the menus, a film or a conversation too (ours; kept in vitomir.ini's [window]; 1.1 is full screen unless started with -window).", [K(KeyNames.Return, KeyMods.Alt)]),
        new(KeyCommand.SkipLine, "skipline", "Skip Line", CommandKind.Press, "Skips the line being spoken.", [K(KeyNames.Space)]),
        new(KeyCommand.Stop, "stop", "Stop", CommandKind.Press, "Stops the character you control, in the game camera (ours: 1.1's Space, which skips the line too; a row of its own).", [K(KeyNames.Space)]),
        new(KeyCommand.PointerHold, "pointerhold", "Cursor Hold", CommandKind.Held, "Held: the camera stick moves the cursor, which otherwise stays centered while you use the sticks (ours, for a controller).", []),
        new(KeyCommand.MenuUp, "menuup", "Menu Up", CommandKind.Press, "Moves the cursor to the next item up in a menu, a pane or the conversation replies; Act clicks it (ours, for a controller's d-pad).", []),
        new(KeyCommand.MenuDown, "menudown", "Menu Down", CommandKind.Press, "Moves the cursor to the next item down in a menu, a pane or the conversation replies (ours).", []),
        new(KeyCommand.MenuLeft, "menuleft", "Menu Left", CommandKind.Press, "Moves the cursor to the next item to the left in a menu or a pane (ours).", []),
        new(KeyCommand.MenuRight, "menuright", "Menu Right", CommandKind.Press, "Moves the cursor to the next item to the right in a menu or a pane (ours).", []),
        new(KeyCommand.Menu, "menu", "Game Menu", CommandKind.Press, "Opens the game menu or closes what is open, as Escape does. Escape still works too (ours, for a controller's button).", []),
        new(KeyCommand.Regroup, "regroup", "Regroup", CommandKind.Press, "Brings everybody back into formation.", [K(KeyNames.Letter('R'))]),
        new(KeyCommand.Ungroup, "ungroup", "Ungroup All", CommandKind.Press, "Takes everybody out of formation.", [K(KeyNames.Letter('R'), KeyMods.Shift)]),   // 1.1 only
        new(KeyCommand.Group, "group", "In or Out", CommandKind.Press, "Takes the character you control into or out of the group.", [K(KeyNames.Letter('G'))]),
        new(KeyCommand.StanceAttack, "attackstance", "Attack Stance", CommandKind.Press, "Puts the whole party in the attack stance.", [K(KeyNames.Letter('A'))]),
        new(KeyCommand.StanceNeutral, "neutralstance", "Neutral Stance", CommandKind.Press, "Puts the whole party in the neutral stance.", [K(KeyNames.Letter('N'))]),
        new(KeyCommand.StanceDefense, "defencestance", "Defense Stance", CommandKind.Press, "Puts the whole party in the defense stance.", [K(KeyNames.Letter('E'))]),
        new(KeyCommand.Pause, "pause", "Pause", CommandKind.Press, "Pauses combat, or resumes it.", [K(KeyNames.Pause)]),
        new(KeyCommand.CharacterSheet, "character", "Character", CommandKind.Press, "Opens or closes the character sheet.", [K(KeyNames.Letter('C'))]),
        new(KeyCommand.Inventory, "inventory", "Inventory", CommandKind.Press, "Opens or closes the inventory.", [K(KeyNames.Letter('I'))]),
        new(KeyCommand.Quests, "quests", "Quests", CommandKind.Press, "Opens or closes the quest pane.", [K(KeyNames.Letter('Q'))]),
        new(KeyCommand.Disciplines, "disciplines", "Disciplines", CommandKind.Press, "Opens or closes the discipline pane.", [K(KeyNames.Letter('D'))]),
        new(KeyCommand.Map, "map", "Map", CommandKind.Press, "Opens or closes the map.", [K(KeyNames.Letter('M'))]),
        new(KeyCommand.ClosePanes, "closepanes", "Close Panes", CommandKind.Press, "Closes every open pane.", [K(KeyNames.Backspace)]),
        new(KeyCommand.StatusBar, "statusbar", "Status Bar", CommandKind.Press, "Shows or hides the status bar, in the game camera.", [K(KeyNames.F(11))]),   // the manual's F11
        new(KeyCommand.NextCharacter, "nextcharacter", "Next Character", CommandKind.Press, "Switches control to the next member of the party, in turn.", [K(KeyNames.Tab)]),
        new(KeyCommand.Character1, "character1", "Character 1", CommandKind.Press, "Switches control to the character in the party's first slot.", [K(KeyNames.F(6))]),
        new(KeyCommand.Character2, "character2", "Character 2", CommandKind.Press, "Switches control to the character in the party's second slot.", [K(KeyNames.F(7))]),
        new(KeyCommand.Character3, "character3", "Character 3", CommandKind.Press, "Switches control to the character in the party's third slot.", [K(KeyNames.F(8))]),
        new(KeyCommand.Character4, "character4", "Character 4", CommandKind.Press, "Switches control to the character in the party's fourth slot.", [K(KeyNames.F(9))]),
        new(KeyCommand.Quick1, "quick1", "Quick Item 1", CommandKind.Press, "Uses what is in quick slot 1.", [K(KeyNames.F(1))]),
        new(KeyCommand.Quick2, "quick2", "Quick Item 2", CommandKind.Press, "Uses what is in quick slot 2.", [K(KeyNames.F(2))]),
        new(KeyCommand.Quick3, "quick3", "Quick Item 3", CommandKind.Press, "Uses what is in quick slot 3.", [K(KeyNames.F(3))]),
        new(KeyCommand.Quick4, "quick4", "Quick Item 4", CommandKind.Press, "Uses what is in quick slot 4.", [K(KeyNames.F(4))]),
        new(KeyCommand.Quick5, "quick5", "Quick Item 5", CommandKind.Press, "Uses what is in quick slot 5.", [K(KeyNames.F(5))]),
        new(KeyCommand.Discipline1, "discipline1", "Discipline 1", CommandKind.Press, "Makes quick discipline 1 the one a cast uses.", [K(KeyNames.Digit(1))]),
        new(KeyCommand.Discipline2, "discipline2", "Discipline 2", CommandKind.Press, "Makes quick discipline 2 the one a cast uses.", [K(KeyNames.Digit(2))]),
        new(KeyCommand.Discipline3, "discipline3", "Discipline 3", CommandKind.Press, "Makes quick discipline 3 the one a cast uses.", [K(KeyNames.Digit(3))]),
        new(KeyCommand.Discipline4, "discipline4", "Discipline 4", CommandKind.Press, "Makes quick discipline 4 the one a cast uses.", [K(KeyNames.Digit(4))]),
        new(KeyCommand.Discipline5, "discipline5", "Discipline 5", CommandKind.Press, "Makes quick discipline 5 the one a cast uses.", [K(KeyNames.Digit(5))]),
        new(KeyCommand.Discipline6, "discipline6", "Discipline 6", CommandKind.Press, "Makes quick discipline 6 the one a cast uses.", [K(KeyNames.Digit(6))]),
        new(KeyCommand.Feed, "feed", "Feed", CommandKind.Press, "Makes Feed the one a cast uses.", [K(KeyNames.Letter('F'))]),
        new(KeyCommand.Heal, "heal", "Heal", CommandKind.Press, "Heals with Blood Healing, or with Heal for a human.", [K(KeyNames.Letter('H'))]),
        new(KeyCommand.Screenshot, "screenshot", "Screenshot", CommandKind.Press, "Takes a screenshot.", [K(KeyNames.F(12))]),
        new(KeyCommand.Console, "console", "Console", CommandKind.Press, "Opens the developer console, where there is one.", [K(KeyNames.Grave)]),
        new(KeyCommand.Forward, "forward", "Walk Forward", CommandKind.Held, "With Driving on, walks the way the camera looks (ours, [qol] driving).", [K(KeyNames.Letter('W'))]),
        new(KeyCommand.Back, "back", "Walk Back", CommandKind.Held, "With Driving on, walks back (ours).", [K(KeyNames.Letter('S'))]),
        new(KeyCommand.StepLeft, "stepleft", "Step Left", CommandKind.Held, "With Driving on, steps sideways to the left (ours).", [K(KeyNames.Letter('A'))]),
        new(KeyCommand.StepRight, "stepright", "Step Right", CommandKind.Held, "With Driving on, steps sideways to the right (ours).", [K(KeyNames.Letter('D'))]),
        new(KeyCommand.Run, "run", "Run", CommandKind.Held, "With Driving on, runs rather than walks (ours). In the free camera, flies fast.", [K(KeyNames.LShift), K(KeyNames.RShift)]),
        new(KeyCommand.StoryMove, "storymove", "Storyteller Move", CommandKind.Click, "In the Storyteller's seat, puts the target where you click, or with Space turns it to face there.", [KeyChord.Mouse(3, KeyMods.Alt)]),   // 1.1's Alt and the right button, which is its cast out of the seat
        new(KeyCommand.Chat, "chat", "Chat", CommandKind.Press, "In a network game, opens an empty chat line. In single player it only plays its sound.", [K(KeyNames.Return)]),
        new(KeyCommand.ChatEmote, "chatemote", "Emote", CommandKind.Press, "In a network game, opens the chat line with \":\" for an emote.", [K(KeyNames.Semicolon, KeyMods.Shift)]),
        new(KeyCommand.ChatWhisper, "chatwhisper", "Whisper", CommandKind.Press, "In a network game, opens the chat line with \"/\" for a whisper (/name) or a Storyteller command.", [K(KeyNames.Slash)]),
        new(KeyCommand.StorySeat, "storyseat", "Storyteller Seat", CommandKind.Press, "For the host of a moderated game, takes or leaves the Storyteller's seat.", [K(KeyNames.Backslash)]),
        new(KeyCommand.StoryHome, "storyhome", "Own Character", CommandKind.Press, "In the Storyteller's seat, goes back to the host's own character.", [K(KeyNames.Period)]),
        new(KeyCommand.StoryActors, "storyactors", "Actor Pane", CommandKind.Press, "In the Storyteller's seat, shows or hides the actor pane. With Driving on, A steps left instead.", [K(KeyNames.Letter('A'))]),
        new(KeyCommand.StoryObjects, "storyobjects", "Object Pane", CommandKind.Press, "In the Storyteller's seat, shows or hides the object pane.", [K(KeyNames.Letter('O'))]),
        new(KeyCommand.StoryControls, "storycontrols", "Controls Pane", CommandKind.Press, "In the Storyteller's seat, shows or hides the controls pane.", [K(KeyNames.Letter('V'))]),
        new(KeyCommand.StoryLocations, "storylocations", "Location Pane", CommandKind.Press, "In the Storyteller's seat, shows or hides the location pane.", [K(KeyNames.Letter('L'))]),
        new(KeyCommand.StoryScenes, "storyscenes", "Scene Pane", CommandKind.Press, "In the Storyteller's seat, shows or hides the scene pane. With Driving on, S walks back instead.", [K(KeyNames.Letter('S'))]),
        new(KeyCommand.StoryPossess, "storypossess", "Possess", CommandKind.Press, "In the Storyteller's seat, presses Possess on the Storyteller bar.", [K(KeyNames.Letter('P'))]),
        new(KeyCommand.FlyForward, "flyforward", "Fly Forward", CommandKind.Fly, "In the free camera, flies forward along the view, however it is tilted.", [K(KeyNames.Letter('W'))]),
        new(KeyCommand.FlyBack, "flyback", "Fly Back", CommandKind.Fly, "In the free camera, flies back.", [K(KeyNames.Letter('S'))]),
        new(KeyCommand.FlyLeft, "flyleft", "Fly Left", CommandKind.Fly, "In the free camera, flies sideways to the left.", [K(KeyNames.Letter('A'))]),
        new(KeyCommand.FlyRight, "flyright", "Fly Right", CommandKind.Fly, "In the free camera, flies sideways to the right.", [K(KeyNames.Letter('D'))]),
        new(KeyCommand.FlyUp, "flyup", "Fly Up", CommandKind.Fly, "In the free camera, flies up along the camera's own up.", [K(KeyNames.Letter('X'))]),
        new(KeyCommand.FlyDown, "flydown", "Fly Down", CommandKind.Fly, "In the free camera, flies down.", [K(KeyNames.Letter('C'))]),
        new(KeyCommand.FlyTurnLeft, "flyturnleft", "Fly Turn Left", CommandKind.Fly, "In the free camera, turns left.", [K(KeyNames.Left)]),
        new(KeyCommand.FlyTurnRight, "flyturnright", "Fly Turn Right", CommandKind.Fly, "In the free camera, turns right.", [K(KeyNames.Right)]),
        new(KeyCommand.FlyLookDown, "flylookdown", "Fly Look Down", CommandKind.Fly, "In the free camera, tips the view down, as a plane's stick does.", [K(KeyNames.Up)]),
        new(KeyCommand.FlyLookUp, "flylookup", "Fly Look Up", CommandKind.Fly, "In the free camera, tips the view up.", [K(KeyNames.Down)]),
        new(KeyCommand.FlyRollLeft, "flyrollleft", "Fly Roll Left", CommandKind.Fly, "In the free camera, rolls to the left.", [K(KeyNames.KeypadDivide)]),
        new(KeyCommand.FlyRollRight, "flyrollright", "Fly Roll Right", CommandKind.Fly, "In the free camera, rolls to the right.", [K(KeyNames.KeypadMultiply)]),
        new(KeyCommand.FlyLevel, "flylevel", "Fly Level", CommandKind.Fly, "In the free camera, rolls back to level.", [K(KeyNames.Home)]),
        new(KeyCommand.FlyCamera, "freecamera", "Free Camera", CommandKind.Fly, "Leaves the free camera for the game camera. Enters it only with the developer switch on.", [K(KeyNames.Letter('P'), KeyMods.Ctrl)]),
        new(KeyCommand.FlyLevelView, "flylevelview", "Fly Level View", CommandKind.Fly, "In the free camera, levels the view with the horizon and keeps the heading (ours, [qol] driving; the keypad's 5 is the swivel elsewhere).", [K(KeyNames.Keypad(5))]),
        new(KeyCommand.FlyDrag, "flydraglook", "Fly Drag Look", CommandKind.Fly, "In the free camera: held, the mouse turns and tilts the view, as Drag Swivel turns the game camera (ours, [qol] driving).", [M(2)]),
        new(KeyCommand.DeveloperWindow, "developerwindow", "Developer Window", CommandKind.Press, "Opens the program's developer window, in developer mode (ours).", [K(KeyNames.F(10))]),
        new(KeyCommand.DeveloperCapture, "developercapture", "Developer Capture", CommandKind.Press, "In developer mode, saves a picture to Notes with where it was taken; otherwise a screenshot (ours).", [K(KeyNames.F(12), KeyMods.Shift)]),
    ];

    /// <summary>A command's entry.</summary>
    public static Info Of(KeyCommand c) => All[Index[c]];

    static readonly Dictionary<KeyCommand, int> Index = All.Select((info, i) => (info.Command, i)).ToDictionary(p => p.Command, p => p.i);

    /// <summary>The four flag commands and the bit each sets in the modifier mask.</summary>
    public static readonly (KeyCommand Command, InputModifier Flag)[] Flags =
    [
        (KeyCommand.Secondary, InputModifier.Shift), (KeyCommand.Party, InputModifier.Ctrl),
        (KeyCommand.Alt, InputModifier.Alt), (KeyCommand.Hold, InputModifier.Space),
    ];

    /// <summary>The four direct clicks and the flag each adds.</summary>
    public static readonly (KeyCommand Command, InputModifier Flag)[] FlagClicks =
    [
        (KeyCommand.SecondaryClick, InputModifier.Shift), (KeyCommand.PartyClick, InputModifier.Ctrl),
        (KeyCommand.AltClick, InputModifier.Alt), (KeyCommand.HoldClick, InputModifier.Space),
    ];

    /// <summary>The driving commands (Vitomir's own), live only under <c>[qol] driving</c>.</summary>
    public static readonly KeyCommand[] Driving = [KeyCommand.Forward, KeyCommand.Back, KeyCommand.StepLeft, KeyCommand.StepRight, KeyCommand.Run];

    /// <summary>
    /// The camera's own commands (Vitomir's own), live only under <c>[qol] camera</c>: the drag swivel, the
    /// middle button by default (<i>"Let's bind middle mouse to the camera move
    /// button, so mouse2 can still remain as normal right click."</i>) — and the swivel lock, Ctrl and the
    /// middle button (<see cref="SwivelHold"/>). While the switch is on, a
    /// chord one of them has is theirs and not 1.1's command beside it — the middle button's secondary
    /// click (the mouse's third binding) — as a driving key's is the driving's; with it off they are
    /// read as nothing and the chord is 1.1's again.
    /// </summary>
    public static readonly KeyCommand[] Camera = [KeyCommand.DragSwivel, KeyCommand.SwivelLock];

    /// <summary>The free camera's commands (<see cref="CommandKind.Fly"/>), live only while it is up.</summary>
    public static readonly KeyCommand[] Flying = [.. All.Where(i => i.Kind == CommandKind.Fly).Select(i => i.Command)];

    /// <summary>The free camera's commands that are Vitomir's and live only under <c>[qol] driving</c>: with it off they take no chord, as 1.1's mode 3 has none of them.</summary>
    public static readonly KeyCommand[] FlyingDriven = [KeyCommand.FlyLevelView, KeyCommand.FlyDrag];

    /// <summary>
    /// The 1.1 key a command's chord is handed on as: its own first default — except the drag
    /// swivel, which is handed on as the swivel's (X), so the game's own swivel runs it,
    /// held and let go, pointer pinned, half a degree a mickey.
    /// </summary>
    public static KeyChord HandedOn(KeyCommand c) =>
        c == KeyCommand.Menu ? new KeyChord(KeyNames.Escape)                   // the game menu: Escape, which is no command's
        : c == KeyCommand.DragSwivel ? Of(KeyCommand.Swivel).Defaults[0] : Of(c).Defaults[0];

    /// <summary>
    /// How a click command is handed on (Vitomir's own): the button 1.1 hears and the flags it carries whatever is
    /// held. Act is the left button and cast the right (the mouse's bindings 1 and 2); the four direct flag
    /// clicks are the left button with their flag (<see cref="FlagClicks"/>, the world's alone); and <b>the
    /// Storyteller's move</b> is its own default, <b>the right button with Alt</b> (bit 0x4, which the Storyteller's
    /// move tests) — so a move bound elsewhere is still 1.1's Alt and the right button to everything
    /// that reads the click: in the seat it is the move, out of it the cast with the Alt flag as 1.1's.
    /// </summary>
    public static (int Button, InputModifier Flags, bool WorldOnly) ClickAs(KeyCommand c)
    {
        if (c == KeyCommand.StoryMove) return (3, InputModifier.Alt, false);
        foreach (var (command, flag) in FlagClicks) if (command == c) return (1, flag, true);
        return (c == KeyCommand.Cast ? 3 : 1, InputModifier.None, false);
    }

    /// <summary>The three stance keys, which are live together or not at all.</summary>
    public static readonly KeyCommand[] Stances = [KeyCommand.StanceAttack, KeyCommand.StanceNeutral, KeyCommand.StanceDefense];

    readonly Dictionary<KeyCommand, List<KeyChord>> bound = [];

    /// <summary>1.1's keys.</summary>
    public KeyBindings()
    {
        foreach (var info in All) bound[info.Command] = [.. info.Defaults];
    }

    /// <summary>A command's chords, in their order.</summary>
    public IReadOnlyList<KeyChord> this[KeyCommand c] => bound[c];

    /// <summary>
    /// Replaces a command's chords, duplicates dropped: at most <see cref="MaxBindings"/> keys and mouse buttons, then at most
    /// <see cref="MaxControlBindings"/> of a controller's (Vitomir's own), each in its order.
    /// </summary>
    public void Set(KeyCommand c, IEnumerable<KeyChord> chords)
    {
        var all = chords.Distinct().ToList();
        bound[c] = [.. all.Where(k => !k.IsControl).Take(MaxBindings), .. all.Where(k => k.IsControl).Take(MaxControlBindings)];
        pairs = null;
        longs = null;
    }

    /// <summary>Every controller pair's two inputs bound to anything (<c>Pad LB+Pad A</c>: A with LB), built when first asked.</summary>
    HashSet<(int Input, int With)>? pairs;
    /// <summary>Every input with a long press bound to anything, alone or as a pair's second, built when first asked.</summary>
    HashSet<int>? longs;

    HashSet<(int Input, int With)> Pairs => pairs ??= [.. bound.Values.SelectMany(l => l).Where(b => b.With != 0).Select(b => (b.Input, b.With))];

    /// <summary>
    /// Returns whether a plain binding of <paramref name="input"/> stands aside now: a pair on it is bound to something and the
    /// pair's other input is down (with Pad LB+Pad A bound, A pressed with LB held is the pair's alone).
    /// </summary>
    bool PairDown(int input, Func<int, bool>? down) =>
        down is not null && Pairs.Any(p => p.Input == input && down(p.With));

    /// <summary>
    /// Returns whether a press of <paramref name="input"/> waits to be told short or long (Vitomir's own): something is bound to
    /// its long press as it would answer now: a pair's with its other input down, a lone one's with no pair of the input's down
    /// (with LB held, <c>Hold Pad Y</c> waits for nothing and <c>Pad LB+Pad Y</c> acts at once), so a short one acts only once it is let go.
    /// </summary>
    public bool WaitsForLong(int input, Func<int, bool>? down = null)
    {
        longs ??= [.. bound.Values.SelectMany(l => l).Where(b => b.Long).Select(b => b.Input)];
        return longs.Contains(input) && bound.Values.SelectMany(l => l).Any(b => b.Long && b.Input == input
            && (b.With != 0 ? down?.Invoke(b.With) == true : !PairDown(input, down)));
    }

    /// <summary>
    /// Returns whether a press of <paramref name="input"/> now, with no modifier keys, is one of <paramref name="c"/>'s, long or short
    /// (a pair's when its other input is down): what the menus ask, which act at once.
    /// </summary>
    public bool Answers(KeyCommand c, int input, Func<int, bool>? down) =>
        bound[c].Any(b => Answers(b, input, KeyMods.None, down, b.Long));

    /// <summary>
    /// Returns whether a binding answers a press of <paramref name="input"/> now: its input, its modifiers held, its pair's
    /// other input down (or, for a plain one, no pair of its input's standing in front of it), and long or short as asked.
    /// </summary>
    bool Answers(KeyChord b, int input, KeyMods held, Func<int, bool>? down, bool longPress) =>
        b.Input == input && (b.Mods & ~held) == 0 && b.Long == longPress
        && (b.With != 0 ? down?.Invoke(b.With) == true : !PairDown(input, down));

    /// <summary>A command's keys and mouse buttons (the key page's three cells), or its controller's (the other two).</summary>
    public IReadOnlyList<KeyChord> Chords(KeyCommand c, bool controller) => [.. bound[c].Where(k => k.IsControl == controller)];

    /// <summary>A copy, for the key page to edit.</summary>
    public KeyBindings Clone()
    {
        var copy = new KeyBindings();
        foreach (var (c, list) in bound) copy.bound[c] = [.. list];
        return copy;
    }

    /// <summary>Whether every command has 1.1's own keys.</summary>
    public bool AreDefaults => All.All(i => bound[i.Command].SequenceEqual(i.Defaults));

    /// <summary>Every command a chord is bound to, exactly.</summary>
    public IEnumerable<KeyCommand> BoundTo(KeyChord chord) =>
        All.Where(i => bound[i.Command].Contains(chord)).Select(i => i.Command);

    // ---- reading a key ---------------------------------------------------------------------------

    /// <summary>
    /// The commands a chord pressed now acts as: every <see cref="CommandKind.Press"/> or
    /// <see cref="CommandKind.Click"/> command with a binding on that input whose modifiers are all
    /// held, the most specific first — so with R on regroup and Shift+R on ungroup, Shift+R is
    /// ungroup and Ctrl+R is still regroup, as in 1.1, which tests the letter and then the shift.
    /// While <paramref name="driving"/>, a chord a driving command has goes to the driving (it is
    /// read as held) and not to the command beside it, and the three stance keys are off together
    /// when any of them shares a key with the driving — which is what Vitomir did with A, N, E and D
    /// before the keys could be moved. While <paramref name="camera"/>, a
    /// chord a <see cref="Camera"/> command has goes to it alone (the middle button to the drag
    /// swivel, not the secondary click); without, those commands are read as nothing. While
    /// <paramref name="flying"/> — the free camera is up — a chord one of its commands has is
    /// the free camera's and acts as nothing here (the host polls it), as 1.1's mode 3 reads only
    /// The camera's keys; a free-camera command is never one this returns. The network game's keys are live only where
    /// 1.1 reads them (<paramref name="net"/>, <see cref="Live"/>), and <b>in the Storyteller's seat a chord one of the
    /// seat's six has is theirs alone</b> (not the attack stance's A beside it), after driving's: with driving on, A and S
    /// drive there as everywhere.
    /// </summary>
    public List<(KeyCommand Command, KeyChord Chord)> Pressed(int input, KeyMods held, bool driving, bool camera = false, bool flying = false,
                                                              NetPlace net = default, Func<int, bool>? down = null, bool longPress = false)
    {
        var found = new List<(KeyCommand, KeyChord)>();
        if (flying && Flies(input, held, driving)) return found;
        int best = -1;
        bool drivingHas = driving && Driving.Any(d => bound[d].Any(b => Answers(b, input, held, down, longPress)));
        bool cameraHas = camera && Camera.Any(c => bound[c].Any(b => Answers(b, input, held, down, longPress)));
        bool seatHas = net.Seat && Seat.Any(c => bound[c].Any(b => Answers(b, input, held, down, longPress)));
        bool stancesOff = driving && StancesCollide();
        foreach (var info in All)
        {
            if (info.Kind is not (CommandKind.Press or CommandKind.Click) || IsHostFirst(info.Command)) continue;
            if (!Live(info.Command, net)) continue;
            if (Camera.Contains(info.Command) != cameraHas) continue;
            if (drivingHas) continue;
            if (seatHas && !IsSeat(info.Command)) continue;
            if (stancesOff && Stances.Contains(info.Command)) continue;
            foreach (var b in bound[info.Command])
            {
                if (!Answers(b, input, held, down, longPress)) continue;
                // A pair is the most specific of all: with Pad LB+Pad A bound, A with LB held is the pair's.
                int score = System.Numerics.BitOperations.PopCount((uint)b.Mods) + (b.With != 0 ? 8 : 0);
                if (score > best) { best = score; found.Clear(); }
                if (score == best) found.Add((info.Command, b));
                break;
            }
        }
        return found;
    }

    /// <summary>Returns whether a chord pressed now is one of the free camera's (<see cref="Flying"/>; <see cref="FlyingDriven"/> only while <paramref name="driving"/>).</summary>
    public bool Flies(int input, KeyMods held, bool driving = true) =>
        Flying.Any(c => (driving || !FlyingDriven.Contains(c)) && bound[c].Any(b => b.Input == input && (b.Mods & ~held) == 0));

    /// <summary>Returns whether any stance key is also a driving key, which takes all three off while driving.</summary>
    public bool StancesCollide() =>
        Stances.Any(s => bound[s].Any(b => Driving.Any(d => bound[d].Contains(b))));

    /// <summary>Returns whether a held command is down: any of its chords with its input down and its modifiers held.</summary>
    public bool Held(KeyCommand c, Func<int, bool> down, KeyMods held, Func<int, bool>? longDown = null) =>
        bound[c].Any(b => (b.Long ? longDown?.Invoke(b.Input) == true : down(b.Input)) && (b.Mods & ~held) == 0
                          && (b.With != 0 ? down(b.With) : !PairDown(b.Input, down)));

    /// <summary>
    /// Returns whether a click is held <b>as that click</b> — what the end of a swing and held
    /// automatic fire read as the button still down: as <see cref="Held"/>, less any chord
    /// whose input the camera's drag has taken while <c>[qol] camera</c> is on. The middle button is
    /// 1.1's secondary click (the mouse's third binding), but with the switch on it is the
    /// drag swivel, 1.1's X handed on, and holding X asks 1.1 for no swing. Vitomir counted
    /// the drag as the middle button held until then, so a swivel in a fight swung the second attack.
    /// </summary>
    public bool HeldClick(KeyCommand c, Func<int, bool> down, KeyMods held, bool camera) =>
        bound[c].Any(b => down(b.Input) && (b.Mods & ~held) == 0 && !b.Long && (b.With != 0 ? down(b.With) : !PairDown(b.Input, down))
                          && !(camera && Camera.Any(k => bound[k].Any(x => x.Input == b.Input && (x.Mods & ~held) == 0))));

    /// <summary>The modifier mask 1.1 would build from the flag commands held.</summary>
    public InputModifier Mask(Func<int, bool> down, KeyMods held)
    {
        var mask = InputModifier.None;
        foreach (var (c, flag) in Flags)
            if (Held(c, down, held)) mask |= flag;
        return mask;
    }

    /// <summary>Returns whether an input is one of 1.1's keys for a command that is read while held — the keys the game polls.</summary>
    public static bool PolledDefault(int input) =>
        All.Any(i => i.Kind is CommandKind.Held or CommandKind.Flag && i.Defaults.Any(d => d.Input == input));

    /// <summary>
    /// Returns whether an input is one of 1.1's keys for any command at all — but the free camera's, which
    /// take nothing from anybody (the arrows, Home and the keypad's / and * stay the harness's and
    /// the reader's when the free camera is not up), the full-screen toggle's Enter, which is not a
    /// key of 1.1's (<see cref="HostFirst"/>), and the network game's (<see cref="Network"/>), which go on as pressed and
    /// are named rather than handed on, so a key of theirs that has moved is the other readers' as it was (a dialog's Enter).
    /// </summary>
    public static bool AnyDefault(int input) => All.Any(i => i.Kind != CommandKind.Fly && !IsHostFirst(i.Command) && !IsNetwork(i.Command)
                                                             && i.Defaults.Any(d => d.Input == input));

    // ---- the ini ---------------------------------------------------------------------------------

    /// <summary>
    /// A <c>[keys]</c> section over what is already bound: <c>regroup = R</c>, <c>swivel = X, Keypad 5,
    /// Mouse 5</c>, <c>secondaryclick = none</c>. A name that is not a command, or a chord that is not
    /// a key, is reported and skipped, and the command keeps what it had.
    /// </summary>
    public void Apply(IniFile ini, Action<string>? complain = null)
    {
        foreach (var (key, value) in ini.Section(Section))
        {
            var info = All.FirstOrDefault(i => i.Id.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (info.Id is null) { complain?.Invoke($"[keys] {key}: no such command"); continue; }
            var chords = new List<KeyChord>();
            bool ok = true;
            foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (part.Equals("none", StringComparison.OrdinalIgnoreCase)) continue;
                if (KeyChord.Parse(part) is { } chord) chords.Add(chord);
                else { complain?.Invoke($"[keys] {key}: \"{part}\" is not a key"); ok = false; }
            }
            if (ok) Set(info.Command, chords);
        }
    }

    /// <summary>What goes into <c>[keys]</c>: every command, so the file says plainly what is bound.</summary>
    public IEnumerable<KeyValuePair<string, string>> Values() =>
        All.Select(i => new KeyValuePair<string, string>(i.Id,
            bound[i.Command].Count == 0 ? "none" : string.Join(", ", bound[i.Command].Select(b => b.ToString()))));

    /// <summary>Reads 1.1's keys, then <c>vitomir.ini</c>'s <c>[keys]</c> (a caller's installed one when named, then the player's own). No side effect.</summary>
    public static KeyBindings Parse(string? installedDir = null, string? userPath = null, Action<string>? complain = null)
    {
        var keys = new KeyBindings();
        var installed = Diag.InstalledSettings(installedDir);
        if (installed is not null) keys.Apply(IniFile.Read(installed), complain);
        var user = userPath ?? Diag.UserSettingsPath;
        if (!string.Equals(user, installed, StringComparison.OrdinalIgnoreCase)) keys.Apply(IniFile.Read(user), complain);
        return keys;
    }

    /// <summary>
    /// Reads the chain and installs it as <see cref="Current"/>, the player's file first brought past the
    /// quick keys' arrival (<see cref="KeypadMigration"/>). <b>Only the program calls this.</b>
    /// </summary>
    public static KeyBindings Configure(string? installedDir = null, Action<string>? complain = null)
    {
        if (KeypadMigration.Run(Diag.UserSettingsPath) is { } moved) complain?.Invoke(moved);
        return Current = Parse(installedDir, complain: complain);
    }

    /// <summary>Writes <see cref="Values"/> into the player's own <c>vitomir.ini</c> (or <paramref name="path"/>).</summary>
    public void Save(string? path = null) => SettingsFile.Set(path ?? Diag.UserSettingsPath, Section, Values());

    public override string ToString()
    {
        var changed = All.Where(i => !bound[i.Command].SequenceEqual(i.Defaults)).ToList();
        if (changed.Count == 0) return "1.1's own";
        var sb = new StringBuilder();
        foreach (var i in changed)
            sb.Append(sb.Length > 0 ? "; " : "").Append(i.Id).Append(" = ")
              .Append(bound[i.Command].Count == 0 ? "none" : string.Join(", ", bound[i.Command]));
        return sb.ToString();
    }
}

/// <summary>
/// The names of the keys (Vitomir's own): US names for the HID usage numbers SDL calls scan codes, which is
/// what the ini holds and the key page shows. A key's name is its position's, so on a layout that
/// is not the US one the name is the US key in that place — as 1.1, whose DirectInput scan codes are
/// positions too.
/// </summary>
public static class KeyNames
{
    public const int Return = 40, Escape = 41, Backspace = 42, Tab = 43, Space = 44, Minus = 45, EqualsKey = 46,
                     LeftBracket = 47, RightBracket = 48, Backslash = 49, Semicolon = 51, Apostrophe = 52, Grave = 53,
                     Comma = 54, Period = 55, Slash = 56, CapsLock = 57, PrintScreen = 70, ScrollLock = 71, Pause = 72,
                     Insert = 73, Home = 74, PageUp = 75, Delete = 76, End = 77, PageDown = 78,
                     Right = 79, Left = 80, Down = 81, Up = 82, NumLock = 83,
                     KeypadDivide = 84, KeypadMultiply = 85, KeypadMinus = 86, KeypadPlus = 87, KeypadEnter = 88, KeypadPeriod = 99,
                     LCtrl = 224, LShift = 225, LAlt = 226, LGui = 227, RCtrl = 228, RShift = 229, RAlt = 230, RGui = 231;

    public static int Letter(char c) => 4 + (char.ToUpperInvariant(c) - 'A');
    /// <summary>The row of digits: 1 to 9, then 0.</summary>
    public static int Digit(int d) => d == 0 ? 39 : 29 + d;
    public static int F(int n) => n <= 12 ? 57 + n : 104 + (n - 13);
    /// <summary>The keypad's digits: 1 to 9 are 89 to 97, 0 is 98.</summary>
    public static int Keypad(int d) => d == 0 ? 98 : 88 + d;

    /// <summary>Returns whether an input is Shift, Ctrl or Alt itself.</summary>
    public static bool IsModifier(int input) => input is LCtrl or LShift or LAlt or RCtrl or RShift or RAlt;

    static readonly Dictionary<int, (string Name, string Short)> Named = Build();

    static Dictionary<int, (string, string)> Build()
    {
        var d = new Dictionary<int, (string, string)>();
        for (char c = 'A'; c <= 'Z'; c++) d[Letter(c)] = (c.ToString(), c.ToString());
        for (int i = 0; i <= 9; i++) d[Digit(i)] = (i.ToString(CultureInfo.InvariantCulture), i.ToString(CultureInfo.InvariantCulture));
        for (int i = 1; i <= 24; i++) d[F(i)] = ($"F{i}", $"F{i}");
        for (int i = 0; i <= 9; i++) d[Keypad(i)] = ($"Keypad {i}", $"Kp {i}");
        void N(int k, string name, string brief) => d[k] = (name, brief);
        N(Return, "Enter", "Enter"); N(Escape, "Escape", "Esc"); N(Backspace, "Backspace", "Bksp"); N(Tab, "Tab", "Tab");
        N(Space, "Space", "Space"); N(Minus, "-", "-"); N(EqualsKey, "=", "="); N(LeftBracket, "[", "["); N(RightBracket, "]", "]");
        N(Backslash, "\\", "\\"); N(Semicolon, ";", ";"); N(Apostrophe, "'", "'"); N(Grave, "`", "`"); N(Comma, "Comma", ",");
        N(Period, ".", "."); N(Slash, "/", "/"); N(CapsLock, "Caps Lock", "Caps"); N(PrintScreen, "Print Screen", "PrtSc");
        N(ScrollLock, "Scroll Lock", "ScrLk"); N(Pause, "Pause", "Pause"); N(Insert, "Insert", "Ins"); N(Home, "Home", "Home");
        N(PageUp, "Page Up", "PgUp"); N(Delete, "Delete", "Del"); N(End, "End", "End"); N(PageDown, "Page Down", "PgDn");
        N(Right, "Right", "Right"); N(Left, "Left", "Left"); N(Down, "Down", "Down"); N(Up, "Up", "Up"); N(NumLock, "Num Lock", "NumLk");
        N(KeypadDivide, "Keypad /", "Kp /"); N(KeypadMultiply, "Keypad *", "Kp *"); N(KeypadMinus, "Keypad -", "Kp -");
        N(KeypadPlus, "Keypad +", "Kp +"); N(KeypadEnter, "Keypad Enter", "Kp Ent"); N(KeypadPeriod, "Keypad .", "Kp .");
        N(LCtrl, "Left Ctrl", "L Ctrl"); N(LShift, "Left Shift", "L Shift"); N(LAlt, "Left Alt", "L Alt"); N(LGui, "Left Win", "L Win");
        N(RCtrl, "Right Ctrl", "R Ctrl"); N(RShift, "Right Shift", "R Shift"); N(RAlt, "Right Alt", "R Alt"); N(RGui, "Right Win", "R Win");
        N(KeyChord.MouseBase + 1, "Left Click", "L Click"); N(KeyChord.MouseBase + 2, "Middle Click", "M Click");
        N(KeyChord.MouseBase + 3, "Right Click", "R Click"); N(KeyChord.MouseBase + 4, "Mouse 4", "Mouse 4");
        N(KeyChord.MouseBase + 5, "Mouse 5", "Mouse 5");
        return d;
    }

    /// <summary>A chord's name: its modifiers, then its key; an unnamed key is <c>Key 123</c>.</summary>
    public static string Format(KeyChord chord, bool brief = false, bool shown = false)
    {
        if (chord.IsControl)
        {
            string? family = shown ? ControllerDevices.Family : null;
            string name = ControlNames.Format(chord.Plain, brief, family);
            // A cell is narrow: there the pair's and the long press's second "Pad" goes (Pad LB+A, Hold Y).
            string Cut(string n) => brief && n.StartsWith("Pad ", StringComparison.Ordinal) ? n[4..] : n;
            if (chord.With != 0) name = ControlNames.Format(new KeyChord(chord.With), brief, family) + "+" + Cut(name);
            return chord.Long ? "Hold " + (chord.With != 0 ? name : Cut(name)) : name;
        }
        string key = Named.TryGetValue(chord.Input, out var n) ? (brief ? n.Short : n.Name)
                   : chord.IsMouse ? $"Mouse {chord.Button}" : $"Key {chord.Input}";
        var sb = new StringBuilder();
        if ((chord.Mods & KeyMods.Ctrl) != 0) sb.Append("Ctrl+");
        if ((chord.Mods & KeyMods.Alt) != 0) sb.Append("Alt+");
        if ((chord.Mods & KeyMods.Shift) != 0) sb.Append("Shift+");
        return sb.Append(key).ToString();
    }

    /// <summary>The input a name stands for, the long or the short one, ignoring case; null when it names nothing.</summary>
    public static int? Input(string name)
    {
        name = name.Trim();
        if (ControlNames.Input(name) is { } control) return control;
        foreach (var (k, (full, brief)) in Named)
            if (full.Equals(name, StringComparison.OrdinalIgnoreCase) || brief.Equals(name, StringComparison.OrdinalIgnoreCase)) return k;
        if (name.StartsWith("Mouse ", StringComparison.OrdinalIgnoreCase) && int.TryParse(name[6..], out int b) && b is > 0 and < 32)
            return KeyChord.MouseBase + b;
        if (name.StartsWith("Key ", StringComparison.OrdinalIgnoreCase) && int.TryParse(name[4..], out int s) && s is > 0 and < 512)
            return s;
        return null;
    }
}
