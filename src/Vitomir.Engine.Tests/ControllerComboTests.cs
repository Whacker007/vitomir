// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;
using Vitomir.Platform.Modules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// <b>A controller's pairs and long presses</b> (Vitomir's own; GitHub #21): one button held while another is pressed
/// (<c>Pad LB+Pad A</c>) and one button held for a while (<c>Hold Pad Y</c>) are bindings of their own, named and read back, more
/// particular than the button alone, and the game menu is a command a controller's button can have, Escape's own staying put.
/// </summary>
public class ControllerComboTests
{
    static readonly KeyChord A = ControlNames.Pad(LoopControl.South), B = ControlNames.Pad(LoopControl.East),
                             Y = ControlNames.Pad(LoopControl.North), LB = ControlNames.Pad(LoopControl.LeftShoulder),
                             RB = ControlNames.Pad(LoopControl.RightShoulder), Start = ControlNames.Pad(LoopControl.Start);

    static KeyChord Pair(KeyChord held, KeyChord pressed) => new(pressed.Input, KeyMods.None, held.Input);
    static KeyChord Long(KeyChord c) => c with { Long = true };

    [Fact]
    public void Pairs_and_long_presses_are_named_and_read_back_long_and_short()
    {
        (KeyChord Chord, string Name, string Short)[] all =
        [
            (Pair(LB, A), "Pad LB+Pad A", "Pad LB+A"),
            (Long(Y), "Hold Pad Y", "Hold Y"),
            (Long(Pair(LB, Start)), "Hold Pad LB+Pad Start", "Hold Pad LB+Start"),
            (Pair(LB, ControlNames.PadWay(LoopControl.RightTrigger, positive: true)), "Pad LB+Pad RT", "Pad LB+RT"),
            (Pair(RB, ControlNames.PadWay(LoopControl.LeftY, positive: false)), "Pad RB+Pad LS Up", "Pad RB+LS Up"),
        ];
        foreach (var (chord, name, brief) in all)
        {
            Assert.Equal(name, chord.ToString());
            Assert.Equal(brief, chord.Short);
            Assert.Equal(chord, KeyChord.Parse(name));
            Assert.Equal(chord, KeyChord.Parse(brief));
            Assert.Equal(chord, KeyChord.Parse(name.ToLowerInvariant()));
            Assert.Equal(chord.Plain, new KeyChord(chord.Input));
        }
        // Only a controller's: a key's long press is no binding, and Shift+A is still a key and its modifier.
        Assert.Null(KeyChord.Parse("Hold Space"));
        Assert.Equal(new KeyChord(KeyNames.Letter('A'), KeyMods.Shift), KeyChord.Parse("Shift+A"));
        Assert.Equal(new KeyChord(KeyNames.KeypadPlus), KeyChord.Parse("Keypad +"));
        Assert.Null(KeyChord.Parse("Pad LB+Space"));
    }

    [Fact]
    public void A_pair_is_more_particular_than_its_button_and_the_button_alone_is_not_the_pairs()
    {
        var keys = new KeyBindings();
        keys.Set(KeyCommand.Act, [KeyChord.Mouse(1), A]);
        keys.Set(KeyCommand.Cast, [KeyChord.Mouse(3), Pair(LB, A)]);
        keys.Set(KeyCommand.Pause, [new KeyChord(KeyNames.Space), Pair(RB, A)]);
        bool None(int i) => false;
        Func<int, bool> Holding(params KeyChord[] held) => i => held.Any(h => h.Input == i);

        Assert.Equal([KeyCommand.Act], keys.Pressed(A.Input, KeyMods.None, false, down: None).Select(p => p.Command));
        Assert.Equal([KeyCommand.Cast], keys.Pressed(A.Input, KeyMods.None, false, down: Holding(LB)).Select(p => p.Command));
        Assert.Equal([KeyCommand.Pause], keys.Pressed(A.Input, KeyMods.None, false, down: Holding(RB)).Select(p => p.Command));
        // LB pressed on its own is nothing here; LB is not A.
        Assert.Empty(keys.Pressed(LB.Input, KeyMods.None, false, down: None));

        // Held: a held command's pair is down with both; its button alone is down only while no pair of it is.
        keys.Set(KeyCommand.TurnLeft, [new KeyChord(KeyNames.Left), Pair(LB, B)]);
        keys.Set(KeyCommand.TurnRight, [new KeyChord(KeyNames.Right), B]);
        Assert.True(keys.Held(KeyCommand.TurnLeft, Holding(LB, B), KeyMods.None));
        Assert.False(keys.Held(KeyCommand.TurnRight, Holding(LB, B), KeyMods.None));
        Assert.False(keys.Held(KeyCommand.TurnLeft, Holding(B), KeyMods.None));
        Assert.True(keys.Held(KeyCommand.TurnRight, Holding(B), KeyMods.None));

        // What the menus ask: a press as the command's, its pair's other button down or not.
        Assert.True(keys.Answers(KeyCommand.Cast, A.Input, Holding(LB, A)));
        Assert.False(keys.Answers(KeyCommand.Act, A.Input, Holding(LB, A)));
        Assert.True(keys.Answers(KeyCommand.Act, A.Input, Holding(A)));
    }

    [Fact]
    public void A_long_press_waits_and_its_tap_is_the_buttons_short_press()
    {
        var keys = new KeyBindings();
        keys.Set(KeyCommand.Inventory, [new KeyChord(KeyNames.Letter('I')), Y]);
        keys.Set(KeyCommand.CharacterSheet, [new KeyChord(KeyNames.Letter('C')), Long(Y)]);
        keys.Set(KeyCommand.Pause, [new KeyChord(KeyNames.Space), B]);
        Assert.True(keys.WaitsForLong(Y.Input));
        Assert.False(keys.WaitsForLong(B.Input));
        Assert.Equal([KeyCommand.Inventory], keys.Pressed(Y.Input, KeyMods.None, false).Select(p => p.Command));
        Assert.Equal([KeyCommand.CharacterSheet], keys.Pressed(Y.Input, KeyMods.None, false, longPress: true).Select(p => p.Command));
        Assert.Empty(keys.Pressed(B.Input, KeyMods.None, false, longPress: true));

        // With a pair of the button's held, its lone long press is not the one pressed, and nothing waits.
        keys.Set(KeyCommand.Quests, [new KeyChord(KeyNames.Letter('Q')), Pair(LB, Y)]);
        Assert.True(keys.WaitsForLong(Y.Input, i => false));
        Assert.False(keys.WaitsForLong(Y.Input, i => i == LB.Input));
        Assert.Equal([KeyCommand.Quests], keys.Pressed(Y.Input, KeyMods.None, false, down: i => i == LB.Input).Select(p => p.Command));

        // A pair's long press waits only with its other button down.
        keys.Set(KeyCommand.Map, [new KeyChord(KeyNames.Letter('M')), Long(Pair(LB, B))]);
        Assert.False(keys.WaitsForLong(B.Input, i => false));
        Assert.True(keys.WaitsForLong(B.Input, i => i == LB.Input));

        // A held command's long press is down once the button has been held its time.
        keys.Set(KeyCommand.FirstPerson, [new KeyChord(KeyNames.Letter('Z')), Long(A)]);
        Assert.False(keys.Held(KeyCommand.FirstPerson, i => i == A.Input, KeyMods.None, longDown: i => false));
        Assert.True(keys.Held(KeyCommand.FirstPerson, i => i == A.Input, KeyMods.None, longDown: i => i == A.Input));
    }

    [Fact]
    public void Pairs_and_long_presses_are_kept_in_the_ini_and_a_saved_controller_set()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"vitomir-combos-{Guid.NewGuid():N}");
        try
        {
            var keys = new KeyBindings();
            keys.Set(KeyCommand.Act, [KeyChord.Mouse(1), A, Pair(LB, A)]);
            keys.Set(KeyCommand.CharacterSheet, [new KeyChord(KeyNames.Letter('C')), Long(Y)]);
            keys.Set(KeyCommand.Menu, [Start]);
            var line = keys.Values().First(v => v.Key == "act").Value;
            Assert.Equal("Left Click, Pad A, Pad LB+Pad A", line);
            Assert.Equal("Hold Pad Y", keys.Values().First(v => v.Key == "character").Value.Split(", ")[^1]);
            Assert.Equal("Pad Start", keys.Values().First(v => v.Key == "menu").Value);

            var settings = new ControllerSettings() with { HoldTime = 0.8f };
            var set = BindingLayouts.From("Combos", true, keys, settings, []);
            var read = BindingLayouts.Read(BindingLayouts.Write(folder, set))!;
            Assert.Equal([A, Pair(LB, A)], read.Bindings[KeyCommand.Act]);
            Assert.Equal([Long(Y)], read.Bindings[KeyCommand.CharacterSheet]);
            Assert.Equal([Start], read.Bindings[KeyCommand.Menu]);
            Assert.Equal(0.8f, read.Settings!.HoldTime);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void The_game_menu_is_a_command_handed_on_as_Escape_which_stays_no_commands()
    {
        var info = KeyBindings.Of(KeyCommand.Menu);
        Assert.Equal("menu", info.Id);
        Assert.Equal(CommandKind.Press, info.Kind);
        Assert.Empty(info.Defaults);                                     // nothing bound to it at first: Escape is the menu's anyway
        Assert.Equal(new KeyChord(KeyNames.Escape), KeyBindings.HandedOn(KeyCommand.Menu));
        Assert.Contains(KeysPage.Groups, g => g.Commands.Contains(KeyCommand.Menu));
        // Escape is still not a key a command can have: the key page's waiting cell takes it as unmap.
        Assert.All(KeyBindings.All, i => Assert.DoesNotContain(new KeyChord(KeyNames.Escape), new KeyBindings()[i.Command]));
    }
}
