// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;

namespace Vitomir.Engine.Tests;

/// <summary>
/// <b>One key, more than one command</b> (Vitomir's own; GitHub #22): Stop is a row of its own beside Skip Line, both on 1.1's
/// Space; a press does every command bound to it that applies; two commands that contradict each other on one key are the only
/// ones the key page asks about; and which commands one press does together is what the binding layer keeps apart.
/// </summary>
public class KeySharingTests
{
    [Fact]
    public void Stop_is_a_command_of_its_own_on_space_beside_skip_line_and_space_presses_both()
    {
        var keys = new KeyBindings();
        Assert.Equal([new KeyChord(KeyNames.Space)], keys[KeyCommand.Stop]);
        Assert.Equal(CommandKind.Press, KeyBindings.Of(KeyCommand.Stop).Kind);
        Assert.Equal(new KeyChord(KeyNames.Space), KeyBindings.HandedOn(KeyCommand.Stop));   // 1.1's key, as Skip Line's
        Assert.Equal([KeyCommand.SkipLine, KeyCommand.Stop],
                     keys.Pressed(KeyNames.Space, KeyMods.None, driving: false).Select(p => p.Command));
        // Moved apart, each is pressed alone, and a key both are on presses both.
        keys.Set(KeyCommand.SkipLine, [new KeyChord(KeyNames.Letter('J'))]);
        keys.Set(KeyCommand.Stop, [new KeyChord(KeyNames.Space), new KeyChord(KeyNames.Letter('K'))]);
        Assert.Equal([KeyCommand.Stop], keys.Pressed(KeyNames.Space, KeyMods.None, driving: false).Select(p => p.Command));
        Assert.Equal([KeyCommand.Stop], keys.Pressed(KeyNames.Letter('K'), KeyMods.None, driving: false).Select(p => p.Command));
        Assert.Equal([KeyCommand.SkipLine], keys.Pressed(KeyNames.Letter('J'), KeyMods.None, driving: false).Select(p => p.Command));
        // On the page beside Skip Line, written and read back by its id.
        var row = KeysPage.RowOf(KeyCommand.Stop);
        Assert.Equal(KeysPage.RowOf(KeyCommand.SkipLine) + 1, row);
        Assert.Contains(keys.Values(), v => v.Key == "stop" && v.Value == "Space, K");
        Assert.True(KeyBindings.Original()[KeyCommand.Stop].SequenceEqual([new KeyChord(KeyNames.Space)]));   // [qol] keys off: 1.1's
    }

    [Fact]
    public void Only_the_surveys_pairs_contradict_and_in_either_order()
    {
        (KeyCommand, KeyCommand)[] against =
        [
            (KeyCommand.TurnLeft, KeyCommand.TurnRight), (KeyCommand.ZoomIn, KeyCommand.ZoomOut), (KeyCommand.Back, KeyCommand.Forward),
            (KeyCommand.FlyRollLeft, KeyCommand.FlyRollRight), (KeyCommand.Regroup, KeyCommand.Ungroup),
            (KeyCommand.StanceAttack, KeyCommand.StanceDefense), (KeyCommand.Character2, KeyCommand.NextCharacter),
            (KeyCommand.QuickSave, KeyCommand.QuickLoad), (KeyCommand.Act, KeyCommand.HoldClick), (KeyCommand.Map, KeyCommand.ClosePanes),
        ];
        foreach (var (a, b) in against)
        {
            Assert.NotNull(KeyBindings.Contradicts(a, b));
            Assert.Equal(KeyBindings.Contradicts(a, b), KeyBindings.Contradicts(b, a));
        }
        (KeyCommand, KeyCommand)[] fine =
        [
            (KeyCommand.Hold, KeyCommand.SkipLine), (KeyCommand.SkipLine, KeyCommand.Stop), (KeyCommand.Map, KeyCommand.Inventory),
            (KeyCommand.Quick1, KeyCommand.Quick2), (KeyCommand.Discipline1, KeyCommand.Feed), (KeyCommand.Cast, KeyCommand.Hold),
            (KeyCommand.Pause, KeyCommand.Screenshot), (KeyCommand.TurnLeft, KeyCommand.TiltUp), (KeyCommand.Stop, KeyCommand.Stop),
        ];
        foreach (var (a, b) in fine) Assert.Null(KeyBindings.Contradicts(a, b));
        Assert.All(KeyBindings.Contradictions, c => Assert.Equal(c.Commands.Length, c.Commands.Distinct().Count()));
    }

    [Fact]
    public void A_press_does_together_only_what_the_binding_layer_does_not_keep_apart()
    {
        Assert.True(KeyBindings.Together(KeyCommand.Hold, KeyCommand.SkipLine));            // a flag and a press: Space's
        Assert.True(KeyBindings.Together(KeyCommand.Stop, KeyCommand.Swivel));               // two presses
        Assert.True(KeyBindings.Together(KeyCommand.Secondary, KeyCommand.Run));             // a flag and driving's held Shift
        Assert.False(KeyBindings.Together(KeyCommand.StanceAttack, KeyCommand.StepLeft));    // driving takes the chord from a press
        Assert.False(KeyBindings.Together(KeyCommand.FlyUp, KeyCommand.Swivel));             // the free camera's keys are its own
        Assert.False(KeyBindings.Together(KeyCommand.StoryActors, KeyCommand.StanceAttack)); // the seat's are its own
        Assert.False(KeyBindings.Together(KeyCommand.DragSwivel, KeyCommand.SecondaryClick));// [qol] camera's are its own
        Assert.False(KeyBindings.Together(KeyCommand.FullScreen, KeyCommand.Chat));          // the toggle is taken first
        Assert.False(KeyBindings.Together(KeyCommand.Stop, KeyCommand.Stop));
        // 1.1's own keys share Space three ways and nothing else among the defaults contradicts.
        var keys = new KeyBindings();
        Assert.Equal([KeyCommand.Hold, KeyCommand.SkipLine], keys.AlsoOn(KeyCommand.Stop, new KeyChord(KeyNames.Space)));
        foreach (var info in KeyBindings.All)
            foreach (var chord in info.Defaults)
                foreach (var other in keys.AlsoOn(info.Command, chord))
                    Assert.True(KeyBindings.Contradicts(info.Command, other) is null, $"{info.Name} and {KeyBindings.Of(other).Name} on {chord}");
    }
}
