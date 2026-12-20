// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Net;
using Vitomir.Engine.Ui;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Formats;
using Vitomir.Platform.Net;
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The Storyteller's hide list (issue 18, Vitomir's own): the templates kept off the object list — Vitomir's own lines, then each
/// module's, then the player's file, the last line naming a template deciding; <c>@carried</c> for every character's own weapon
/// that 1.1's list leaves out; and the chronicle's quick list left whole.
/// </summary>
public class StoryHidesTests
{
    static bool Never() => false;
    static bool Carried() => true;

    [Fact]
    public void The_last_line_naming_a_template_decides()
    {
        var list = new StoryHides().Add(["Claw_*", "!Claw_gargoyle", "Punch", "punch_?olem"]);
        Assert.True(list.Hidden("Claw_werewolf", Never));
        Assert.True(list.Hidden("claw_WEREWOLF", Never));                           // case does not matter
        Assert.False(list.Hidden("Claw_gargoyle", Never));                          // shown again by a later line
        Assert.True(list.Hidden("Punch", Never));
        Assert.True(list.Hidden("Punch_Golem", Never));                             // ? is one character
        Assert.False(list.Hidden("Punch_Elemental", Never));
        Assert.False(list.Hidden("garouClaw", Never));                              // named by no line
        Assert.False(list.Add(["!*"]).Hidden("Claw_werewolf", Never));              // a later "!*" shows everything
        Assert.True(new StoryHides().Add(["!*", "Punch"]).Hidden("Punch", Never));  // and an earlier one does not
    }

    [Fact]
    public void Carried_is_asked_only_when_a_line_says_it()
    {
        int asked = 0;
        bool Carried() { asked++; return true; }
        Assert.True(new StoryHides().Add([StoryHides.Carried]).Hidden("Bite", Carried));
        Assert.False(new StoryHides().Add([StoryHides.Carried, "!@carried"]).Hidden("Bite", Carried));
        Assert.Equal(2, asked);                                                      // once a template, however many lines
        Assert.False(new StoryHides().Add(["Claw"]).Hidden("Bite", Carried));
        Assert.Equal(2, asked);
    }

    [Fact]
    public void A_files_comments_are_skipped_and_its_bad_lines_noted()
    {
        var list = new StoryHides().AddText("# a comment\n\nPunch   # the fist\n two words\n!Punch_Golem\r\n", "mine.txt");
        Assert.Equal(2, list.Count);
        Assert.Equal("mine.txt line 4: 'two words' is not a name or a pattern: letters, digits, '_', '-' and '.', '*' for any run of them "
                   + "and '?' for one, or '@' and a word; a leading '!' undoes it", Assert.Single(list.Notes));
    }

    [Fact]
    public void A_players_file_is_written_when_there_is_none_and_comes_last()
    {
        string folder = Path.Combine(Path.GetTempPath(), "vitomir-hides-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(folder, StoryHides.FileName);
        try
        {
            // None there: one is written with how to use it, and changes nothing.
            var first = StoryHides.Load([], file);
            Assert.Equal(StoryHides.Starter, File.ReadAllText(file));
            Assert.Empty(NameList.Lines(StoryHides.Starter));
            Assert.True(first.Hidden("myBite", Carried));                             // Vitomir's own line, @carried
            Assert.False(first.Hidden("target", Never));                              // the base game's: nothing of it
            // The module's lines come after Vitomir's and the player's after the module's.
            var module = new List<string> { "!@carried", "myTestDummy" };
            Assert.False(StoryHides.Load([("my-mod", module)], file).Hidden("myBite", Carried));
            Assert.True(StoryHides.Load([("my-mod", module)], file).Hidden("myTestDummy", Never));
            File.WriteAllText(file, "@carried\n!myTestDummy\n");
            var mine = StoryHides.Load([("my-mod", module)], file);
            Assert.True(mine.Hidden("myBite", Carried));
            Assert.False(mine.Hidden("myTestDummy", Never));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void Vitomirs_own_lines_are_all_lines()
    {
        var notes = new List<string>();
        var lines = NameList.Lines(StoryHides.BuiltIn(), (n, why) => notes.Add($"{n}: {why}"));
        Assert.Empty(notes);
        Assert.Contains(StoryHides.Carried, lines);
    }

    static (GameServer Server, StoryPowers Powers) Seat(GameFiles files)
    {
        var inn = ChronicleSet.Load(files)["MP_CurseDarkness"]!;
        var settings = GameSettings.For(inn, "Test", GameFlags.Moderated);
        var place = Location.Load(files, settings.Level, scene: settings.Scene, player: "MP_Serena", entrance: settings.Entrance);
        var server = new GameServer(settings, new NetPeer(0), new NetCharacter { Name = "Anna", Template = "MP_Serena" });
        server.Enter(place, place.Player?.Thing);
        return (server, new StoryPowers(server, place, new Strings(files)));
    }

    [Fact]
    public void The_object_list_leaves_out_what_the_list_hides_and_keeps_the_rest()
    {
        using var files = Install.Open();
        var (server, st) = Seat(files);
        using var _ = server;
        // The base game as 1.1 lists it, its test pieces and save points among it, and none of its creatures' own weapons.
        var baseItems = st.Templates(StoryPowers.Kind.Items, null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var baseActors = st.Templates(StoryPowers.Kind.Actors, null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var listed in new[] { "SAVEankh", "SAVEankh_TALL", "SAVEcross", "submachineGun", "garouClaw", "potionHealth" })
            Assert.Contains(listed, baseItems);
        foreach (var listed in new[] { "target", "testEnemy", "Szlachta", "Werewolf" })
            Assert.Contains(listed, baseActors);
        foreach (var unlisted in new[] { "Claw_werewolf", "Bite", "Punch", "BitePoison" })
            Assert.DoesNotContain(unlisted, baseItems);
        Assert.DoesNotContain("Storyteller", baseActors);

        // A module's creature, the bite it carries and a sword it doesn't: all three listed by their type, with no list.
        static NotTemplate T(string name, params NodTag[] tags) => new(name, 0, tags, "");
        st.Place.Templates!.AddFile(NotFile.Read(NotFileWrite.Write([
            T("VTest18_Hound", NodTag.Of(Tags.Type, (uint)ThingType.Actor), NodTag.Of(Tags.Model, "wolf"), NodTag.Of(Tags.ActorWeapon, "VTest18_Bite")),
            T("VTest18_Bite", NodTag.Of(Tags.Type, (uint)ThingType.Weapon), NodTag.Of(Tags.Model, "dflt")),
            T("VTest18_Sword", NodTag.Of(Tags.Type, (uint)ThingType.Weapon), NodTag.Of(Tags.Model, "dflt")),
        ]), "_VTest18.not"));
        Assert.Contains("VTest18_Bite", st.Templates(StoryPowers.Kind.Items, null));
        // Vitomir's own lines keep the carried bite off, and nothing else.
        st.Hides = new StoryHides().AddText(StoryHides.BuiltIn(), "Vitomir's own");
        var items = st.Templates(StoryPowers.Kind.Items, null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("VTest18_Bite", items);
        Assert.Contains("VTest18_Sword", items);
        Assert.Contains("VTest18_Hound", st.Templates(StoryPowers.Kind.Actors, null));
        Assert.True(baseItems.IsSubsetOf(items));
        Assert.True(baseActors.SetEquals(st.Templates(StoryPowers.Kind.Actors, null).Where(n => n != "VTest18_Hound")));
        // A player's lines: the test pieces kept off, and "!@carried" bringing the bite back.
        st.Hides.Add(["target", "testEnemy", "SAVE*", "!@carried"]);
        items = st.Templates(StoryPowers.Kind.Items, null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("VTest18_Bite", items);
        Assert.DoesNotContain("SAVEankh_TALL", items);
        Assert.DoesNotContain("testEnemy", st.Templates(StoryPowers.Kind.Actors, null));
    }

    [Fact]
    public void The_chronicles_quick_list_is_shown_whole()
    {
        using var files = Install.Open();
        var (server, st) = Seat(files);
        using var _ = server;
        st.Hides = new StoryHides().Add(["*"]);
        Assert.Empty(st.Templates(StoryPowers.Kind.Items, null));
        Assert.Equal(["submachinegun"], st.Templates(StoryPowers.Kind.Items, ["submachineGun"]).Select(StoryPowers.SortKey));
    }
}
