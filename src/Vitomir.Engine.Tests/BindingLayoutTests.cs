// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;
using Vitomir.Platform.Modules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// <b>Saved bindings</b> (Vitomir's own; GitHub #21): a keyboard's set and a controller's set in files of their own kinds, read back
/// as written; a set loaded replaces only its own device's bindings; a command a set does not name keeps its own; and what does not
/// read is said and passed over.
/// </summary>
public class BindingLayoutTests
{
    [Fact]
    public void A_controllers_set_is_written_and_read_back_with_its_settings_and_devices_and_loads_over_only_the_controllers_bindings()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"vitomir-layouts-{Guid.NewGuid():N}");
        try
        {
            var keys = new KeyBindings();
            keys.Set(KeyCommand.Stop, [new KeyChord(KeyNames.Space), ControlNames.Pad(LoopControl.East), ControlNames.PadWay(LoopControl.LeftY, true)]);
            var settings = new ControllerSettings().WithStick("camera", "right").WithStick("move", "left") with { InvertTilt = true };
            var devices = new[] { new ControllerRecord(0, LoopControllerFamily.XboxOne, "aa11", "Xbox Series X Controller") };
            var set = BindingLayouts.From("Couch", true, keys, settings, devices);
            string path = BindingLayouts.Write(folder, set);
            Assert.EndsWith("Couch.vpad", path);
            var read = BindingLayouts.Read(path)!;
            Assert.True(read.Controller);
            Assert.Equal("Couch", read.Name);
            Assert.Equal(settings, read.Settings);
            Assert.Equal(devices, read.Devices);
            Assert.Equal([ControlNames.Pad(LoopControl.East), ControlNames.PadWay(LoopControl.LeftY, true)], read.Bindings[KeyCommand.Stop]);
            Assert.Empty(read.Bindings[KeyCommand.Act]);
            Assert.Equal("Couch   (Xbox Series X Controller)", read.Line);
            // Loaded over other bindings: the controller's go in, the keys stay.
            var other = new KeyBindings();
            other.Set(KeyCommand.Stop, [new KeyChord(KeyNames.Letter('X')), ControlNames.Pad(LoopControl.South)]);
            other.Set(KeyCommand.Act, [KeyChord.Mouse(1), ControlNames.Pad(LoopControl.North)]);
            BindingLayouts.Apply(read, other);
            Assert.Equal([new KeyChord(KeyNames.Letter('X')), ControlNames.Pad(LoopControl.East), ControlNames.PadWay(LoopControl.LeftY, true)], other[KeyCommand.Stop]);
            Assert.Equal([KeyChord.Mouse(1)], other[KeyCommand.Act]);                         // named empty: its controller binding goes
            // Listed by kind only.
            BindingLayouts.Write(folder, BindingLayouts.From("Keys", false, keys));
            Assert.Equal(["Couch"], BindingLayouts.List(folder, controller: true).Select(l => l.Name));
            Assert.Equal(["Keys"], BindingLayouts.List(folder, controller: false).Select(l => l.Name));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void A_keyboards_set_keeps_its_keys_only_and_a_command_it_does_not_name_keeps_its_own()
    {
        string text = "[layout]\nkind = keyboard\nname = Lefty\n[bindings]\nstop = K, Pad A, Nonsense Key\nforward = Up\n";
        var problems = new List<string>();
        var set = BindingLayouts.Parse(text, "Lefty.vkeys", problems)!;
        Assert.False(set.Controller);
        Assert.Equal([new KeyChord(KeyNames.Letter('K'))], set.Bindings[KeyCommand.Stop]);
        Assert.Equal(2, problems.Count);                                                       // a pad's in a keyboard's set, and a name unknown
        Assert.False(set.Bindings.ContainsKey(KeyCommand.Act));
        var keys = new KeyBindings();
        var act = keys[KeyCommand.Act];
        keys.Set(KeyCommand.Stop, [new KeyChord(KeyNames.Space), ControlNames.Pad(LoopControl.East)]);
        BindingLayouts.Apply(set, keys);
        Assert.Equal([new KeyChord(KeyNames.Letter('K')), ControlNames.Pad(LoopControl.East)], keys[KeyCommand.Stop]);
        Assert.Equal(act, keys[KeyCommand.Act]);
        Assert.Null(BindingLayouts.Parse("[layout]\nkind = mouse\n", "x.vkeys", problems));
        // A keyboard's set keeps whether the keyboard had a number pad, and the keyboards it was made with.
        var made = BindingLayouts.From("Laptop", false, keys, numberPad: false, keyboards: ["Laptop Keyboard", "Mini 60"]);
        var back = BindingLayouts.Parse(BindingLayouts.Text(made), "Laptop.vkeys")!;
        Assert.False(back.NumberPad);
        Assert.Equal(["Laptop Keyboard", "Mini 60"], back.Keyboards!);
        Assert.Null(back.Settings);
        Assert.Contains("[keyboard]\nnumberpad = off", BindingLayouts.Text(made).ReplaceLineEndings("\n"));
        Assert.Equal("bindings", BindingLayouts.FileName("  ..  "));
        Assert.Equal("My pad 2", BindingLayouts.FileName("My: pad? 2"));
    }
}
