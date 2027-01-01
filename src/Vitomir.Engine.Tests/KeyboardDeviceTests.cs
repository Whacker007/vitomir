// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.Ui;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Tests;

/// <summary>
/// <b>The keyboards plugged in against the ones the key bindings were made with</b> (Vitomir's own): the system names keyboards but
/// not their keys, so a keyboard the bindings were not made with is told of, the player says whether there is a number pad, and a
/// binding on one there isn't shows red; all of it hushed by the warning's switch. The keyboards are the program's one state, so
/// these run alone with the controllers' tests.
/// </summary>
[Collection(nameof(ControllerDeviceTests))]
public class KeyboardDeviceTests
{
    [Fact]
    public void A_keyboard_not_seen_is_told_once_none_is_before_any_is_recorded_and_the_switch_hushes_it()
    {
        try
        {
            KeyboardDevices.Reset();
            KeyboardSettings.Current = new();
            var keys = new KeyBindings();
            // Nothing recorded: the ones there at the start stand for them, for the run, and nothing is said.
            KeyboardDevices.Set(["Razer BlackWidow", "Razer BlackWidow", " "]);
            Assert.Equal(["Razer BlackWidow"], KeyboardDevices.Connected);            // a keyboard's parts share a name: once
            Assert.Empty(KeyboardDevices.Notices(keys));
            Assert.True(KeyboardDevices.Baseline());
            Assert.Equal(["Razer BlackWidow"], KeyboardDevices.Seen);
            Assert.False(KeyboardDevices.Baseline());
            // Another plugged in: said once, naming it.
            Assert.True(KeyboardDevices.Set(["Razer BlackWidow", "Laptop Keyboard"]));
            Assert.False(KeyboardDevices.Set(["Laptop Keyboard", "Razer BlackWidow"]));
            string said = Assert.Single(KeyboardDevices.Notices(keys));
            Assert.StartsWith("A keyboard your key bindings were not made with is plugged in: Laptop Keyboard.", said);
            Assert.Contains("Number Pad row", said);
            Assert.Empty(KeyboardDevices.Notices(keys));
            // Recorded on OK, those seen and those plugged in, and read back.
            string path = Path.Combine(Path.GetTempPath(), $"vitomir-kb-{Guid.NewGuid():N}.ini");
            KeyboardDevices.Save(path, KeyboardDevices.SeenWithConnected());
            Assert.Equal(["Laptop Keyboard", "Razer BlackWidow"], KeyboardDevices.Read(IniFile.Read(path)));
            File.Delete(path);
            // The switch off: nothing is said, a new keyboard or not.
            KeyboardSettings.Current = new(Warn: false);
            KeyboardDevices.Set(["Razer BlackWidow", "Mini 60"]);
            Assert.Empty(KeyboardDevices.Notices(keys));
        }
        finally { KeyboardDevices.Reset(); KeyboardSettings.Current = new(); }
    }

    [Fact]
    public void Number_pad_keys_are_missing_only_when_the_player_says_there_is_no_number_pad_and_that_is_said_once()
    {
        try
        {
            KeyboardDevices.Reset();
            var pad8 = new KeyChord(KeyNames.Keypad(8));
            var keys = new KeyBindings();
            foreach (var info in KeyBindings.All) keys.Set(info.Command, [.. keys[info.Command].Where(k => k.IsControl || !KeyboardDevices.OnNumberPad(k.Input))]);
            keys.Set(KeyCommand.Stop, [pad8, new KeyChord(KeyNames.Space)]);               // 1.1's own camera keys are on the pad: taken off
            KeyboardSettings.Current = new();
            Assert.Null(KeyboardDevices.Missing(pad8));
            Assert.DoesNotContain(KeyboardDevices.Notices(keys), n => n.Contains("number pad keys"));
            KeyboardSettings.Current = new(NumberPad: false);
            Assert.Equal("Keypad 8: no number pad - the Number Pad row is set to No.", KeyboardDevices.Missing(pad8));
            Assert.Null(KeyboardDevices.Missing(new KeyChord(KeyNames.Space)));
            Assert.Null(KeyboardDevices.Missing(new KeyChord(KeyNames.Up)));                  // the arrows are not the number pad
            Assert.All(new[] { KeyNames.NumLock, KeyNames.KeypadEnter, KeyNames.KeypadPeriod, KeyNames.Keypad(0), KeyNames.Keypad(1) },
                       k => Assert.True(KeyboardDevices.OnNumberPad(k)));
            var said = KeyboardDevices.Notices(keys).Where(n => n.Contains("number pad keys")).ToList();
            Assert.Equal("Your key bindings put Stop on number pad keys, and your keyboard has none. Those bindings show in red in Options > keybinds.",
                         Assert.Single(said));
            Assert.Empty(KeyboardDevices.Notices(keys));
            // The settings' own lines.
            var ini = IniFile.Parse("[keyboard]\n" + string.Join("\n", new KeyboardSettings(false, false).Values().Select(v => $"{v.Key} = {v.Value}")) + "\n");
            Assert.Equal(new KeyboardSettings(false, false), new KeyboardSettings().Over(ini));
            var complaints = new List<string>();
            new KeyboardSettings().Over(IniFile.Parse("[keyboard]\nnumberpad = sometimes\n"), complaints.Add);
            Assert.Single(complaints);
        }
        finally { KeyboardDevices.Reset(); KeyboardSettings.Current = new(); }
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
    public void The_key_pages_keyboard_rows_turn_number_pad_cells_red_and_ok_keeps_them_and_the_keyboards()
    {
        using var files = Install.Open();
        try
        {
            KeyboardDevices.Reset();
            KeyboardSettings.Current = new();
            KeyboardDevices.Set(["Mini 60"]);
            var (menus, options, ini) = Open(files);
            options.Open();
            var keys = options.Keys;
            keys.Open();
            keys.Editing.Set(KeyCommand.Stop, [new KeyChord(KeyNames.Keypad(5)), new KeyChord(KeyNames.Space)]);
            int row = KeysPage.RowOf(KeyCommand.Stop);
            int padRow = Array.FindIndex(KeysPage.Rows, r => r.Setting == "numberpad");
            int warnRow = Array.FindIndex(KeysPage.Rows, r => r.Setting == "keyboardwarn");
            Assert.Equal("A Keyboard", KeysPage.Rows[padRow - 1].Heading);
            Assert.True(warnRow == padRow + 1 && KeysPage.Rows[warnRow + 1].Heading == "A Controller");
            keys.Turn("numberpad");                                                           // no number pad
            Assert.Equal("No", keys.SettingWord("numberpad"));
            Assert.Equal(KeysPage.MissingWord, keys.Pane.Texts[KeysPage.Cell(row, 0)]);
            Assert.Equal(KeysPage.MissingColour, keys.Pane.Colours[KeysPage.Cell(row, 0)]);
            Assert.False(keys.Pane.Colours.ContainsKey(KeysPage.Cell(row, 1)));
            keys.Hover(keys.Pane, KeysPage.Cell(row, 0));
            Assert.StartsWith("Keypad 5: no number pad", keys.Pane.Texts["kbhint"]);
            keys.Hover(keys.Pane, KeysPage.Cell(warnRow, 0));
            Assert.StartsWith("On: the game warns at startup about a keyboard your bindings weren't made with", keys.Pane.Texts["kbhint"]);
            keys.Turn("keyboardwarn");
            Assert.Equal("Off", keys.SettingWord("keyboardwarn"));
            Click(menus, keys.Pane, KeysPage.OkButton);
            var read = IniFile.Read(ini);
            Assert.Equal(("off", "off", "Mini 60"), (read["keyboard.numberpad"], read["keyboard.warn"], read["keyboard.seen"]));
            Assert.Equal(new KeyboardSettings(false, false), KeyboardSettings.Current);
            Assert.Equal(["Mini 60"], KeyboardDevices.Seen);
            // Defaults put both back.
            keys.Open();
            Click(menus, keys.Pane, KeysPage.DefaultsButton);
            Assert.Equal(("Yes", "On"), (keys.SettingWord("numberpad"), keys.SettingWord("keyboardwarn")));
            File.Delete(ini);
        }
        finally { KeyboardDevices.Reset(); KeyboardSettings.Current = new(); }
    }
}
