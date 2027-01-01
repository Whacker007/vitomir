// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.Ui;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Modules;

namespace Vitomir.Engine.Tests;

/// <summary>The controllers plugged in are the program's one state, so these run alone (the names the key page shows follow them).</summary>
[CollectionDefinition(nameof(ControllerDeviceTests), DisableParallelization = true)]
public class ControllerDeviceCollection;

/// <summary>
/// <b>The controllers plugged in against the ones the bindings were made with</b> (Vitomir's own; GitHub #21): a gamepad of the same
/// kind just works, another kind is matched by where its buttons are and the player told, a joystick follows its make rather than
/// its plug-in order, a binding the controller lacks is said exactly, and a pad's buttons are named as its kind has them printed.
/// </summary>
[Collection(nameof(ControllerDeviceTests))]
public class ControllerDeviceTests
{
    static readonly int[] XboxInputs =
    [
        LoopControl.South, LoopControl.East, LoopControl.West, LoopControl.North, LoopControl.Back, LoopControl.Guide, LoopControl.Start,
        LoopControl.LeftStick, LoopControl.RightStick, LoopControl.LeftShoulder, LoopControl.RightShoulder, LoopControl.DpadUp,
        LoopControl.DpadDown, LoopControl.DpadLeft, LoopControl.DpadRight,
        LoopControl.LeftX, LoopControl.LeftY, LoopControl.RightX, LoopControl.RightY, LoopControl.LeftTrigger, LoopControl.RightTrigger,
    ];

    static LoopController Pad(string family, string name, string guid, params int[] extra) =>
        new() { Joystick = 0, Family = family, Name = name, Guid = guid, Inputs = [.. XboxInputs, .. extra] };

    static LoopController Stick(int number, string name, string guid, int buttons, int axes, int hats) =>
        new() { Joystick = number, Family = LoopControllerFamily.Joystick, Name = name, Guid = guid, Buttons = buttons, Axes = axes, Hats = hats };

    static KeyBindings With(params (KeyCommand Command, KeyChord Chord)[] bound)
    {
        var keys = new KeyBindings();
        foreach (var (command, chord) in bound) keys.Set(command, [.. keys[command], chord]);
        return keys;
    }

    [Fact]
    public void A_pad_of_the_same_kind_just_works_and_another_kind_is_matched_by_place_and_said_once()
    {
        try
        {
            ControllerDevices.Reset();
            var keys = With((KeyCommand.Stop, ControlNames.Pad(LoopControl.East)));
            ControllerDevices.Records = [new ControllerRecord(0, LoopControllerFamily.XboxOne, "aa11", "Xbox Series X Controller")];
            // Another Xbox One pad, another make: nothing to say, the bindings are the bindings.
            ControllerDevices.Set([Pad(LoopControllerFamily.XboxOne, "Xbox One S Controller", "bb22")]);
            Assert.Empty(ControllerDevices.Notices(keys));
            // An Xbox 360 pad is the same kind, laid out and lettered alike: nothing to say either.
            ControllerDevices.Set([Pad(LoopControllerFamily.Xbox360, "Xbox 360 Controller", "dd44")]);
            Assert.Empty(ControllerDevices.Notices(keys));
            // A PlayStation pad: matched by place, and said once, naming both.
            ControllerDevices.Set([Pad(LoopControllerFamily.PlayStation5, "DualSense Wireless Controller", "cc33", LoopControl.Touchpad, LoopControl.Misc1)]);
            string said = Assert.Single(ControllerDevices.Notices(keys));
            Assert.Contains("Xbox Series X Controller (Xbox One)", said);
            Assert.Contains("DualSense Wireless Controller (PlayStation 5)", said);
            Assert.Contains("matched to your bindings by where they are", said);
            Assert.Empty(ControllerDevices.Notices(keys));
            // And named as it is printed: the right button is the circle; the ini keeps the place.
            Assert.Equal("Pad Circle", ControlNames.Pad(LoopControl.East).Short);
            Assert.Equal("Pad B", ControlNames.Pad(LoopControl.East).ToString());
            Assert.Equal(ControlNames.Pad(LoopControl.East), KeyChord.Parse("Pad Circle"));
            Assert.Equal("Pad Create", ControlNames.Pad(LoopControl.Back).Short);               // a DualSense's, not a DualShock 4's Share
            // A GameCube pad: its own letters, not the Switch's (SDL's labels): X on the right, B on the left.
            ControllerDevices.Set([Pad(LoopControllerFamily.GameCube, "GameCube Controller", "gc77")]);
            Assert.Equal(("Pad X", "Pad B", "Pad A"), (ControlNames.Pad(LoopControl.East).Short, ControlNames.Pad(LoopControl.West).Short,
                                                       ControlNames.Pad(LoopControl.South).Short));
        }
        finally { ControllerDevices.Reset(); }
    }

    [Fact]
    public void A_binding_the_pad_plugged_in_lacks_is_said_exactly_and_nothing_is_said_with_no_controller()
    {
        try
        {
            ControllerDevices.Reset();
            var paddle = ControlNames.Pad(LoopControl.RightPaddle1);
            var keys = With((KeyCommand.Feed, paddle), (KeyCommand.Stop, ControlNames.Pad(LoopControl.South)));
            Assert.Null(ControllerDevices.Missing(paddle));                                   // nothing plugged in: nothing can be said
            ControllerDevices.Set([Pad(LoopControllerFamily.Xbox360, "Xbox 360 Controller", "dd44")]);
            Assert.Equal("Pad P1: the Xbox 360 Controller has no such button.", ControllerDevices.Missing(paddle));
            Assert.Null(ControllerDevices.Missing(ControlNames.Pad(LoopControl.South)));
            string said = Assert.Single(ControllerDevices.Notices(keys));
            Assert.Contains("lacks something bound to Feed", said);
            // A pad's binding with only a joystick plugged in: no gamepad to have it.
            ControllerDevices.Set([Stick(1, "T.16000M", "ee55", 16, 4, 1)]);
            Assert.StartsWith("Pad A: no gamepad is plugged in, only T.16000M", ControllerDevices.Missing(ControlNames.Pad(LoopControl.South)));
        }
        finally { ControllerDevices.Reset(); }
    }

    [Fact]
    public void A_joystick_follows_its_make_not_its_plug_in_order_and_one_past_its_buttons_is_said()
    {
        try
        {
            ControllerDevices.Reset();
            var trigger = KeyChord.Control(LoopControl.JoystickButton(2, 0));
            var hat = KeyChord.Control(LoopControl.JoystickHat(1, 1), 0);
            var keys = With((KeyCommand.Act, trigger), (KeyCommand.TurnLeft, hat));
            ControllerDevices.Records =
            [
                new ControllerRecord(1, LoopControllerFamily.Joystick, "aa", "Throttle", 14, 5, 2),
                new ControllerRecord(2, LoopControllerFamily.Joystick, "bb", "Stick", 16, 4, 1),
            ];
            // Plugged in the other way round: the host calls the stick 1 and the throttle 2; the bindings follow the makes.
            ControllerDevices.Set([Stick(1, "Stick", "bb", 16, 4, 1), Stick(2, "Throttle", "aa", 14, 5, 2)]);
            Assert.Equal(LoopControl.JoystickButton(2, 0), ControllerDevices.Bound(LoopControl.JoystickButton(1, 0)));
            Assert.Equal(LoopControl.JoystickHat(1, 1), ControllerDevices.Bound(LoopControl.JoystickHat(2, 1)));
            Assert.Empty(ControllerDevices.Notices(keys));
            // Another stick in the throttle's place: by order, and said; its one hat leaves the second hat missing.
            ControllerDevices.Set([Stick(1, "Stick", "bb", 16, 4, 1), Stick(2, "Gladiator", "cc", 30, 6, 1)]);
            Assert.Equal(LoopControl.JoystickButton(1, 4), ControllerDevices.Bound(LoopControl.JoystickButton(2, 4)));
            Assert.Equal("Joy 1 Hat 2 Up: the Gladiator has 1 hat, so no hat 2.", ControllerDevices.Missing(hat));
            var said = ControllerDevices.Notices(keys);
            Assert.Contains(said, s => s.Contains("joystick 1 were made with the Throttle; the Gladiator is in its place now"));
            Assert.Contains(said, s => s.Contains("lacks something bound to Turn Left"));
        }
        finally { ControllerDevices.Reset(); }
    }

    [Fact]
    public void The_records_are_kept_beside_the_bindings_in_the_ini_and_a_record_no_longer_wanted_is_emptied()
    {
        string path = Path.Combine(Path.GetTempPath(), $"vitomir-records-{Guid.NewGuid():N}.ini");
        try
        {
            ControllerDevices.Reset();
            ControllerDevices.Set([Pad(LoopControllerFamily.PlayStation4, "Wireless Controller", "ff66"), Stick(1, "T.16000M", "ee55", 16, 4, 1)]);
            var keys = With((KeyCommand.Stop, ControlNames.Pad(LoopControl.South)), (KeyCommand.Act, KeyChord.Control(LoopControl.JoystickButton(1, 0))));
            var records = ControllerDevices.RecordsFor(keys);
            ControllerDevices.Save(path, records, []);
            var read = ControllerDevices.Read(IniFile.Read(path));
            Assert.Equal(records, read);
            Assert.Equal("ps4 | ff66 | Wireless Controller", IniFile.Read(path)["controller.gamepad"]);
            Assert.Equal("ee55 | 16 buttons, 4 axes, 1 hats | T.16000M", IniFile.Read(path)["controller.joystick1"]);
            // The joystick's bindings gone: its record is emptied, and reads as none.
            var fewer = ControllerDevices.RecordsFor(With((KeyCommand.Stop, ControlNames.Pad(LoopControl.South))));
            ControllerDevices.Save(path, fewer, read);
            Assert.Equal(fewer, ControllerDevices.Read(IniFile.Read(path)));
        }
        finally { ControllerDevices.Reset(); File.Delete(path); }
    }

    static (FrontEnd Menus, OptionsMenu Options, string Ini) Open(GameFiles files)
    {
        var assets = new UiAssets(files);
        var text = new Strings(files);
        var menus = new FrontEnd(n => assets.Pane(n), n => assets.Font(n), text.Find);
        var ini = Path.Combine(Path.GetTempPath(), $"vitomir-keys-{Guid.NewGuid():N}.ini");
        var screen = new OptionsMenu(menus, text.Find, new GameOptions()) { SavePath = ini };
        screen.Keys.SavePath = ini;
        menus.Options = screen;
        return (menus, screen, ini);
    }

    static void Click(FrontEnd menus, MenuPane pane, string control)
    {
        var e = pane.Element(control)!;
        var (x, y) = pane.At(e);
        menus.PointerAt(x + e.Size[0] / 2f, y + e.Size[1] / 2f);
        menus.Frame(menus.NowMs);
        menus.LeftHeld = true;
        menus.Press();
        menus.LeftHeld = false;
        menus.Release();
        menus.Frame(menus.NowMs);
        menus.Drawn();
    }

    [Fact]
    public void The_key_page_shows_a_binding_the_pad_lacks_in_red_and_its_hint_says_why()
    {
        using var files = Install.Open();
        try
        {
            ControllerDevices.Reset();
            ControllerDevices.Set([Pad(LoopControllerFamily.Xbox360, "Xbox 360 Controller", "dd44")]);
            var (menus, options, ini) = Open(files);
            options.Open();
            var keys = options.Keys;
            keys.Open();
            keys.Editing.Set(KeyCommand.Feed, [.. keys.Editing[KeyCommand.Feed], ControlNames.Pad(LoopControl.RightPaddle1), ControlNames.Pad(LoopControl.West)]);
            Click(menus, keys.Pane, KeysPage.ControllerButton);
            int row = KeysPage.RowOf(KeyCommand.Feed);
            Assert.Equal(KeysPage.MissingWord, keys.Pane.Texts[KeysPage.Cell(row, 0)]);
            Assert.Equal(KeysPage.MissingColour, keys.Pane.Colours[KeysPage.Cell(row, 0)]);
            Assert.Equal("Pad X", keys.Pane.Texts[KeysPage.Cell(row, 1)]);
            Assert.False(keys.Pane.Colours.ContainsKey(KeysPage.Cell(row, 1)));
            keys.Hover(keys.Pane, KeysPage.Cell(row, 0));
            Assert.StartsWith("Pad P1: the Xbox 360 Controller has no such button.", keys.Pane.Texts["kbhint"]);
            File.Delete(ini);
        }
        finally { ControllerDevices.Reset(); }
    }

    [Fact]
    public void A_step_goes_to_the_nearest_item_that_way_and_none_when_there_is_none()
    {
        using var files = Install.Open();
        var (menus, options, ini) = Open(files);
        options.Open();
        var keys = options.Keys;
        keys.Open();
        var pane = keys.Pane;
        var cancel = pane.Element(KeysPage.CancelButton)!;
        var (cx, cy) = pane.At(cancel);
        float x = cx + cancel.Size[0] / 2f, y = cy + cancel.Size[1] / 2f;
        Assert.Equal(KeysPage.OkButton, MenuSteps.Next(pane, x, y, 1, 0)?.Control);
        Assert.Equal(KeysPage.DefaultsButton, MenuSteps.Next(pane, x, y, -1, 0)?.Control);
        var ok = pane.Element(KeysPage.OkButton)!;
        var (ox, oy) = pane.At(ok);
        Assert.Equal(KeysPage.SavedButton, MenuSteps.Next(pane, ox + ok.Size[0] / 2f, oy + ok.Size[1] / 2f, 1, 0)?.Control);
        var saved = pane.Element(KeysPage.SavedButton)!;
        var (sx, sy) = pane.At(saved);
        Assert.Null(MenuSteps.Next(pane, sx + saved.Size[0] / 2f, sy + saved.Size[1] / 2f, 1, 0));   // nothing right of the last word
        // Up from the row of words: a cell of the list.
        Assert.StartsWith("kbcell", MenuSteps.Next(pane, x, y, 0, 1)?.Control);
        File.Delete(ini);
    }

    [Fact]
    public void The_saved_bindings_page_lists_a_kinds_sets_and_one_loaded_goes_onto_the_key_page_until_ok()
    {
        using var files = Install.Open();
        string folder = Path.Combine(Path.GetTempPath(), $"vitomir-layouts-{Guid.NewGuid():N}");
        try
        {
            ControllerDevices.Reset();
            var pad = new KeyBindings();
            pad.Set(KeyCommand.Stop, [ControlNames.Pad(LoopControl.East)]);
            BindingLayouts.Write(folder, BindingLayouts.From("Couch", true, pad, new ControllerSettings().WithStick("camera", "right"),
                                                             [new ControllerRecord(0, LoopControllerFamily.PlayStation5, "cc33", "DualSense Wireless Controller")]));
            BindingLayouts.Write(folder, BindingLayouts.From("Desk", false, new KeyBindings()));
            var (menus, options, ini) = Open(files);
            options.Open();
            var keys = options.Keys;
            keys.Open();
            keys.Layouts.Folder = folder;
            Click(menus, keys.Pane, KeysPage.ControllerButton);
            Click(menus, keys.Pane, KeysPage.SavedButton);
            var page = keys.Layouts;
            Assert.True(menus.IsUp(page.Pane));
            Assert.Equal(LayoutsPage.ControllerTitle, page.Pane.Texts[LayoutsPage.TitleBox + "words"]);
            Assert.Equal(["Couch"], page.Listed.Select(l => l.Name));                        // a controller's sets only
            page.Clicked(LayoutsPage.LoadButton);                                              // nothing chosen: said, not loaded
            Assert.StartsWith("Select a set", page.Pane.Texts[LayoutsPage.HintBox]);
            page.Pane.Lists[LayoutsPage.ListName].Select(0);
            page.Clicked(LayoutsPage.LoadButton);
            Assert.False(menus.IsUp(page.Pane));
            Assert.Equal([ControlNames.Pad(LoopControl.East)], keys.Editing.Chords(KeyCommand.Stop, controller: true));
            Assert.Equal("right", keys.EditingControls.CameraStick);
            Assert.Contains("\"Couch\" loaded", keys.Pane.Texts["kbhint"]);
            // OK keeps it, and the controller it was made with, there being none plugged in.
            Click(menus, keys.Pane, KeysPage.OkButton);
            Assert.Equal("ps5 | cc33 | DualSense Wireless Controller", IniFile.Read(ini)["controller.gamepad"]);
            File.Delete(ini);
        }
        finally { ControllerDevices.Reset(); if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void A_stick_does_one_job_and_the_new_settings_go_through_the_ini()
    {
        var s = new ControllerSettings().WithStick("pointer", "right").WithStick("camera", "right");
        Assert.Equal(("none", "right"), (s.PointerStick, s.CameraStick));
        s = s.WithStick("move", "left").WithStick("pointer", "left");
        Assert.Equal(("left", "right", "none"), (s.PointerStick, s.CameraStick, s.MoveStick));
        Assert.False(s.Analog);                                                                // how far pushed sets no speed until ticked
        s = s with { CameraSpeed = 2f, InvertTilt = true, Analog = true };
        var ini = IniFile.Parse("[controller]\n" + string.Join("\n", s.Values().Select(v => $"{v.Key} = {v.Value}")) + "\n");
        Assert.Equal(s, new ControllerSettings().Over(ini));
        var complaints = new List<string>();
        new ControllerSettings().Over(IniFile.Parse("[controller]\ninverttilt = maybe\ncamera = up\n"), complaints.Add);
        Assert.Equal(2, complaints.Count);
    }
}
