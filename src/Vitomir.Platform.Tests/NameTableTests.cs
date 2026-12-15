// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The world's words (<see cref="NameTable"/>): a component that means a word (a model's file, a motion set) holds its number,
/// so it stays plain data; the table gives the word back, is digested, and is kept in a save with the world.
/// </summary>
public sealed class NameTableTests
{
    public struct Looks
    {
        public NameId Model;
        public uint Flags;
    }

    static (World World, NameTable Names) Make()
    {
        var names = new NameTable();
        var b = new WorldBuilder(3).Component<Looks>();
        b.Service(names);
        return (b.Build(), names);
    }

    [Fact]
    public void Words_are_numbered_in_the_order_first_asked_for_and_give_their_word_back()
    {
        var names = new NameTable();
        Assert.Equal(1, names.Count);                                           // the empty word, 0
        Assert.Equal(NameId.Empty, names.Of(""));
        var christof = names.Of("christof.nod");
        var human = names.Of("christof_human.nod");
        Assert.Equal((1, 2), (christof.Number, human.Number));
        Assert.Equal(christof, names.Of("christof.nod"));                       // the same word, the same number
        Assert.NotEqual(christof, names.Of("Christof.nod"));                   // words are told apart by case, as file names are kept
        Assert.Equal("christof_human.nod", names.Text(human));
        Assert.Equal("", names.Text(NameId.Empty));
        Assert.False(names.TryFind("never.nod", out _));
        Assert.Equal(4, names.Count);                                           // looking added nothing
        Assert.True(names.TryFind("christof.nod", out var found));
        Assert.Equal(christof, found);
        Assert.Throws<ArgumentOutOfRangeException>(() => names.Text(new NameId(99)));
        Assert.Throws<ArgumentNullException>(() => names.Of(null!));
    }

    [Fact]
    public void Two_worlds_that_meet_the_same_words_digest_the_same_and_another_word_does_not()
    {
        ulong Run(string second)
        {
            var (world, names) = Make();
            var looks = world.Store<Looks>();
            looks.Set(world.Create(), new Looks { Model = names.Of("tzimisce.nod"), Flags = 2 });
            looks.Set(world.Create(), new Looks { Model = names.Of(second) });
            world.Step();
            return world.Digest();
        }
        Assert.Equal(Run("ghoul.nod"), Run("ghoul.nod"));
        Assert.NotEqual(Run("ghoul.nod"), Run("ghoul2.nod"));
    }

    [Fact]
    public void Saved_with_the_world_and_loaded_a_component_s_number_means_the_same_word()
    {
        var (world, names) = Make();
        var looks = world.Store<Looks>();
        var a = world.Create();
        var b = world.Create();
        looks.Set(a, new Looks { Model = names.Of("christof.nod"), Flags = 5 });
        looks.Set(b, new Looks { Model = names.Of("ecaterina.nod") });
        world.Step();
        string saved = new WorldSection(world).Save();

        var (fresh, freshNames) = Make();
        freshNames.Of("something.nod");                                         // a world built again may have met other words
        new WorldSection(fresh).Load(saved, 1);
        Assert.Equal(world.Digest(), fresh.Digest());
        var kept = fresh.Store<Looks>();
        Assert.Equal(("christof.nod", 5u), (freshNames.Text(kept.Get(a).Model), kept.Get(a).Flags));
        Assert.Equal("ecaterina.nod", freshNames.Text(kept.Get(b).Model));
        Assert.Equal(names.Of("raven.nod"), freshNames.Of("raven.nod"));        // and both go on numbering alike
    }
}
