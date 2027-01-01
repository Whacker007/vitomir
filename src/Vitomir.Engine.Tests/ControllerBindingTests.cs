// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;
using Vitomir.Platform.Modules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// <b>A controller's inputs as bindings</b> (Vitomir's own; GitHub #21): named for the ini and the key page and read back, clear of
/// the keys' and the mouse's numbers, nothing of 1.1's keys on them, and a command's three keys kept apart from its two
/// controller inputs.
/// </summary>
public class ControllerBindingTests
{
    [Fact]
    public void A_controllers_inputs_are_named_and_read_back_long_and_short()
    {
        (KeyChord Chord, string Name, string Short)[] all =
        [
            (ControlNames.Pad(LoopControl.South), "Pad A", "Pad A"),
            (ControlNames.Pad(LoopControl.North), "Pad Y", "Pad Y"),
            (ControlNames.Pad(LoopControl.LeftShoulder), "Pad LB", "Pad LB"),
            (ControlNames.Pad(LoopControl.DpadLeft), "Pad Left", "Pad Left"),
            (ControlNames.Pad(LoopControl.RightStick), "Pad R3", "Pad R3"),
            (ControlNames.PadWay(LoopControl.LeftY, positive: false), "Pad LS Up", "LS Up"),
            (ControlNames.PadWay(LoopControl.RightX, positive: true), "Pad RS Right", "RS Right"),
            (ControlNames.PadWay(LoopControl.RightTrigger, positive: true), "Pad RT", "Pad RT"),
            (KeyChord.Control(LoopControl.JoystickButton(1, 2)), "Joy 1 Button 3", "J1 B3"),
            (KeyChord.Control(LoopControl.JoystickAxis(2, 1), 1), "Joy 2 Axis 2-", "J2 A2-"),
            (KeyChord.Control(LoopControl.JoystickAxis(1, 0), 2), "Joy 1 Axis 1+", "J1 A1+"),
            (KeyChord.Control(LoopControl.JoystickHat(1, 0), 3), "Joy 1 Hat 1 Left", "J1 H1 Left"),
        ];
        foreach (var (chord, name, brief) in all)
        {
            Assert.True(chord.IsControl);
            Assert.False(chord.IsMouse);
            Assert.Equal(name, chord.ToString());
            Assert.Equal(brief, chord.Short);
            Assert.Equal(chord, KeyChord.Parse(name));
            Assert.Equal(chord, KeyChord.Parse(brief));
            Assert.Equal(chord, KeyChord.Parse(name.ToLowerInvariant()));
        }
        Assert.Null(KeyChord.Parse("Pad Q"));
        Assert.Null(KeyChord.Parse("Joy 0 Button 1"));
        Assert.Equal(new KeyChord(KeyNames.Letter('A')), KeyChord.Parse("A"));           // a key's name is still the key's
        Assert.Equal(KeyChord.Mouse(3), KeyChord.Parse("Right Click"));
        Assert.False(KeyBindings.AnyDefault(ControlNames.Pad(LoopControl.South).Input));  // no 1.1 key is a controller's
    }

    [Fact]
    public void A_command_keeps_three_keys_and_two_controller_inputs_written_and_read_in_the_ini()
    {
        var keys = new KeyBindings();
        Assert.All(KeyBindings.All, i => Assert.Empty(keys.Chords(i.Command, controller: true)));   // nothing mapped by default
        var a = ControlNames.Pad(LoopControl.South);
        var down = ControlNames.PadWay(LoopControl.LeftY, positive: true);
        var y = ControlNames.Pad(LoopControl.North);
        keys.Set(KeyCommand.Stop, [new KeyChord(KeyNames.Space), a, new KeyChord(KeyNames.Letter('K')), down, y,
                                   new KeyChord(KeyNames.Letter('J')), new KeyChord(KeyNames.Letter('L'))]);
        Assert.Equal([new KeyChord(KeyNames.Space), new KeyChord(KeyNames.Letter('K')), new KeyChord(KeyNames.Letter('J'))],
                     keys.Chords(KeyCommand.Stop, controller: false));
        Assert.Equal([a, down], keys.Chords(KeyCommand.Stop, controller: true));                      // the third controller input dropped
        var line = keys.Values().Single(v => v.Key == "stop").Value;
        Assert.Equal("Space, K, J, Pad A, Pad LS Down", line);
        var back = new KeyBindings();
        back.Apply(Vitomir.Engine.Diagnostics.IniFile.Parse($"[keys]\nstop = {line}\n"));
        Assert.Equal(keys[KeyCommand.Stop], back[KeyCommand.Stop]);
        // A press of the button is the command's, as a key's is, and a stick's way is too.
        Assert.Equal([KeyCommand.Stop], keys.Pressed(a.Input, KeyMods.None, driving: false).Select(p => p.Command));
        Assert.Equal([KeyCommand.Stop], keys.Pressed(down.Input, KeyMods.None, driving: false).Select(p => p.Command));
        Assert.True(keys.Held(KeyCommand.Stop, input => input == down.Input, KeyMods.None));
    }
}
