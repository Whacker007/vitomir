// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The story's model (<see cref="Story"/>): a trigger's handlers run at once, in order, inside its place's scope, nesting; the
/// story's named state raises a change, is digested, and is kept in a save with the world.
/// </summary>
public sealed class StoryTests
{
    static (World World, Story Story, PlaceScopes Places, Timers Timers) Make()
    {
        var places = new PlaceScopes();
        var b = new WorldBuilder(5);
        var timers = new Timers(b.Peek, places);
        var story = new Story(places);
        b.Service(places).Service(timers).Service(story);
        return (b.Build(), story, places, timers);
    }

    [Fact]
    public void A_trigger_s_handlers_run_at_once_in_order_inside_its_place_and_a_handler_s_own_trigger_runs_inside_it()
    {
        var (world, story, places, timers) = Make();
        var crypt = places.Place("crypt");
        var nave = places.Place("nave");
        var heard = new List<string>();
        timers.On("test.toll", (_, _) => { });
        story.On("test:opened", t =>
        {
            heard.Add($"first {places.NameOf(places.Current)} {t.A} depth {story.Depth}");
            timers.Set("test.toll", 10);                                          // the place's: the crypt's
            story.Raise(new Trigger("test:echo", nave) { Word = "bell" });
            heard.Add($"back in {places.NameOf(places.Current)}");
        });
        story.On("test:opened", _ => heard.Add("second"));
        story.On("test:echo", t => heard.Add($"echo {t.Word} in {places.NameOf(places.Current)} depth {story.Depth}"));

        var door = world.Create();
        Assert.Equal(2, story.Raise(new Trigger("test:opened", crypt) { Subject = door, A = 3 }));
        Assert.Equal(["first crypt 3 depth 1", "echo bell in nave depth 2", "back in crypt", "second"], heard);
        Assert.Equal(places.Default, places.Current);                            // the scope given back
        Assert.Equal(0, story.Depth);
        Assert.Single(timers.Waiting(crypt));                                     // the timer the handler set is the crypt's
        Assert.Empty(timers.Waiting(nave));

        Assert.Equal(0, story.Raise(new Trigger("test:nobody", crypt)));        // a kind nothing handles does nothing
        Assert.False(story.Handles("test:nobody"));
    }

    [Fact]
    public void A_handler_that_raises_itself_for_ever_is_stopped_with_its_kind_named()
    {
        var (_, story, places, _) = Make();
        var here = places.Place("here");
        story.On("test:loop", t => story.Raise(t));
        var e = Assert.Throws<InvalidOperationException>(() => story.Raise(new Trigger("test:loop", here)));
        Assert.Contains("test:loop", e.Message);
        Assert.Equal(0, story.Depth);
    }

    [Fact]
    public void The_story_s_state_raises_a_change_only_when_it_changes_and_is_digested()
    {
        var (world, story, places, _) = Make();
        var changed = new List<string>();
        story.On(Story.StateChanged, t => changed.Add(t.Word!));
        story.SetFlag("test:met_anezka", true);
        story.SetFlag("test:met_anezka", true);                                 // the same value: no change
        story.SetNumber("test:bells", 3);
        story.SetWord("test:chapter", "prague");
        Assert.Equal(["test:met_anezka", "test:bells", "test:chapter"], changed);
        Assert.True(story.Flag("test:met_anezka"));
        Assert.Equal(3, story.Number("test:bells"));
        Assert.Equal("prague", story.Word("test:chapter"));
        Assert.Equal((false, 0d, (string?)null), (story.Flag("test:never"), story.Number("test:never"), story.Word("test:never")));
        Assert.Equal(["test:bells", "test:chapter", "test:met_anezka"], story.Names);
        world.Step();
        ulong before = world.Digest();
        story.SetNumber("test:bells", 4);
        world.Step();
        Assert.NotEqual(before, world.Digest());
        story.Clear("test:bells");
        Assert.False(story.Has("test:bells"));
        Assert.Equal("test:bells", changed[^1]);
    }

    [Fact]
    public void Saved_with_the_world_and_loaded_the_story_s_state_is_as_it_was()
    {
        var (world, story, _, _) = Make();
        story.SetFlag("test:gate_open", true);
        story.SetNumber("test:bells", 2.5);
        story.SetWord("test:chapter", "vienna");
        world.Step();
        string saved = new WorldSection(world).Save();

        var (fresh, freshStory, _, _) = Make();
        freshStory.SetNumber("test:other", 1);                                 // taken away by the load
        new WorldSection(fresh).Load(saved, 1);
        Assert.Equal(world.Digest(), fresh.Digest());
        Assert.Equal(["test:bells", "test:chapter", "test:gate_open"], freshStory.Names);
        Assert.Equal((true, 2.5, "vienna"), (freshStory.Flag("test:gate_open"), freshStory.Number("test:bells"), freshStory.Word("test:chapter")));
    }
}
