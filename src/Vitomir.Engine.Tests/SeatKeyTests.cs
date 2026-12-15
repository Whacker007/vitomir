// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Net;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Platform.Net;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The host's seat, from the keyboard and to the scripts (a review of the docs found them): the two keys
/// of the key handler's host branch — <b>\</b> takes and leaves the Storyteller's seat,
/// <b>.</b> in the seat gives the host their own character back — and the scene index the scene pane grays
/// by, which is the host's and the scripts'. Before this
/// neither key did anything, and the pane kept an index of its own that a script never moved and a place change
/// put back to −1.
/// </summary>
public class SeatKeyTests
{
    /// <summary>The network game's command a key pressed alone is named as (KeyInput.Command), driving off.</summary>
    static KeyCommand? Named(KeyBindings keys, int input, NetPlace net, bool driving = false) =>
        keys.Pressed(input, KeyMods.None, driving, net: net).Select(p => p.Command).Where(KeyBindings.IsNetwork).Select(c => (KeyCommand?)c).FirstOrDefault();

    /// <summary>
    /// The seat's and the host's keys are commands to move (*"If W and D move then A and S should
    /// too. If those keys can be remapped, which they should, then that's the answer for someone who wants to do that"*).
    /// In the seat a chord of the seat's six is theirs alone, not the attack stance's beside it; with driving on a chord
    /// driving has is driving's there too, so A and S drive; moved, each acts where it was put and the key it left is what
    /// it is elsewhere; out of the seat they take nothing (a key no other command has goes on as it was, untouched).
    /// </summary>
    [Fact]
    public void The_seats_keys_are_commands_to_move_and_with_driving_on_A_and_S_drive_in_the_seat()
    {
        var keys = new KeyBindings();
        var seat = new NetPlace(Host: true, Seat: true);
        var out_ = new NetPlace(Host: true, Seat: false);
        int a = KeyNames.Letter('A'), s = KeyNames.Letter('S'), k = KeyNames.Letter('K');
        Assert.Equal([KeyCommand.StoryActors], keys.Pressed(a, KeyMods.None, driving: false, net: seat).Select(p => p.Command));   // not the stance
        Assert.Equal([KeyCommand.StanceAttack], keys.Pressed(a, KeyMods.None, driving: false, net: out_).Select(p => p.Command));
        Assert.Empty(keys.Pressed(a, KeyMods.None, driving: true, net: seat));                       // driving's: A side-steps
        Assert.Empty(keys.Pressed(s, KeyMods.None, driving: true, net: seat));                       // and S walks back
        Assert.Equal([KeyCommand.StoryScenes], keys.Pressed(s, KeyMods.None, driving: false, net: seat).Select(p => p.Command));
        Assert.Equal(KeyCommand.StoryObjects, Named(keys, KeyNames.Letter('O'), seat, driving: true));   // O is nobody's but the seat's
        Assert.False(KeyBindings.AnyDefault(KeyNames.Letter('O')));                                     // so out of the seat it goes on as it came
        Assert.False(KeyBindings.AnyDefault(KeyNames.Return));

        keys.Set(KeyCommand.StoryActors, [new KeyChord(k)]);
        Assert.Equal(KeyCommand.StoryActors, Named(keys, k, seat, driving: true));                    // where it was put, driving or not
        Assert.Equal([KeyCommand.StanceAttack], keys.Pressed(a, KeyMods.None, driving: false, net: seat).Select(p => p.Command));
        Assert.Null(Named(keys, k, out_));                                                             // out of the seat: nothing

        keys.Set(KeyCommand.Chat, [new KeyChord(KeyNames.Letter('T'))]);
        Assert.Equal(KeyCommand.Chat, Named(keys, KeyNames.Letter('T'), default));
        Assert.Null(Named(keys, KeyNames.Return, default));                                            // Enter is a dialog's again, not the chat's
        Assert.Contains(KeysPage.Groups, g => g.Commands.SequenceEqual(KeyBindings.ChatLine));
        Assert.All(KeyBindings.Network, c => Assert.Contains(KeysPage.Groups, g => g.Commands.Contains(c)));
    }

    [Fact]
    public void The_keys_are_the_backslash_and_the_period_and_only_a_host_reads_them()
    {
        var keys = new KeyBindings();
        var host = new NetPlace(Host: true, Seat: false);
        Assert.Equal(SeatKey.Seat, SeatKeys.Of(Named(keys, KeyNames.Backslash, host)));
        Assert.Equal(SeatKey.Home, SeatKeys.Of(Named(keys, KeyNames.Period, host)));
        Assert.Equal(SeatKey.None, SeatKeys.Of(Named(keys, KeyNames.Backslash, default)));       // not a host: not read
        Assert.Equal(SeatKey.None, SeatKeys.Of(null));
        Assert.Equal(0, SeatKeys.Sound);
        Assert.True(SeatKeys.Read(host: true, hookReads: true));
        Assert.False(SeatKeys.Read(host: false, hookReads: true));                    // a host only
        Assert.False(SeatKeys.Read(host: true, hookReads: false));                    // the hook's gates (the key handler's start)
    }

    /// <summary>
    /// The seat's own six (built after GitHub #12 said P did nothing, as 1.1 has them): in the seat, A, O,
    /// V, L and S put the actor, object, controls, location and scene panes up or away — the boxes on the Storyteller bar
    /// that do the same — and P presses the bar's Possess. Out of the seat they are not read at all: no sound, nothing.
    /// </summary>
    [Fact]
    public void In_the_seat_A_O_V_L_S_toggle_its_panes_and_P_presses_Possess()
    {
        var keys = new KeyBindings();
        var seat = new NetPlace(Host: true, Seat: true);
        Assert.Equal(SeatKey.Actors, SeatKeys.Of(Named(keys, KeyNames.Letter('A'), seat)));
        Assert.Equal(SeatKey.Objects, SeatKeys.Of(Named(keys, KeyNames.Letter('O'), seat)));
        Assert.Equal(SeatKey.Controls, SeatKeys.Of(Named(keys, KeyNames.Letter('V'), seat)));
        Assert.Equal(SeatKey.Locations, SeatKeys.Of(Named(keys, KeyNames.Letter('L'), seat)));
        Assert.Equal(SeatKey.Scenes, SeatKeys.Of(Named(keys, KeyNames.Letter('S'), seat)));
        Assert.Equal(SeatKey.Possess, SeatKeys.Of(Named(keys, KeyNames.Letter('P'), seat)));
        Assert.Equal(SeatKey.None, SeatKeys.Of(Named(keys, KeyNames.Letter('Q'), seat)));
        Assert.Equal(SeatKey.None, SeatKeys.Of(Named(keys, KeyNames.Letter('O'), new NetPlace(Host: true, Seat: false))));   // out of the seat
        Assert.Equal("sbActorPaneCheck", SeatKeys.PaneBox(SeatKey.Actors));
        Assert.Equal("sbObjectPaneCheck", SeatKeys.PaneBox(SeatKey.Objects));
        Assert.Equal("sbControlsPaneCheck", SeatKeys.PaneBox(SeatKey.Controls));
        Assert.Equal("sbLocationPaneCheck", SeatKeys.PaneBox(SeatKey.Locations));
        Assert.Equal("sbScenePaneCheck", SeatKeys.PaneBox(SeatKey.Scenes));
        Assert.Null(SeatKeys.PaneBox(SeatKey.Possess));
        foreach (var k in new[] { SeatKey.Actors, SeatKey.Objects, SeatKey.Controls, SeatKey.Locations, SeatKey.Scenes, SeatKey.Possess })
        {
            Assert.True(SeatKeys.SeatOnly(k));
            Assert.True(SeatKeys.Sounds(k, inSeat: true));
            Assert.False(SeatKeys.Sounds(k, inSeat: false));                         // out of the seat: not read
        }
        Assert.True(SeatKeys.Sounds(SeatKey.Seat, inSeat: false));                   // \ and . whatever follows
        Assert.True(SeatKeys.Sounds(SeatKey.Home, inSeat: false));
        Assert.False(SeatKeys.Sounds(SeatKey.None, inSeat: true));
    }

    /// <summary>
    /// . in the seat: the body the Storyteller possessed is let go, the host's own character is steered again
    /// and made the target, and the ghost, in the world, is taken out of it. Out of the seat
    /// the key does nothing.
    /// </summary>
    [Fact]
    public void The_period_in_the_seat_gives_the_host_their_own_character_back()
    {
        using var files = Install.Open();
        var chronicle = ChronicleSet.Load(files)["MP_CurseDarkness"]!;
        var settings = GameSettings.For(chronicle, "Test", GameFlags.Moderated);
        var place = Location.Load(files, settings.Level, scene: settings.Scene, player: "MP_Serena", entrance: settings.Entrance);
        place.Awaken(new Ai.AiClasses(files), 1, new Rpg.EffectDefinitions(files), new Rpg.DisciplineDefinitions(files));
        using var server = new GameServer(settings, new NetPeer(0), new NetCharacter { Name = "Anna", Template = "MP_Serena" });
        server.Enter(place, place.Player?.Thing);
        var own = server.Slots[0]!.Avatar!;
        var st = new StoryPowers(server, place, new Strings(files));

        st.SetGhost(own);                                                            // the ghost in the world, steered
        var ghost = st.Ghost!;
        Assert.True(ghost.InWorld);
        st.Create("Rat");
        var rat = st.Target!;
        st.Possess(rat);
        Assert.Same(rat, server.Possessed);
        Assert.Same(rat, place.Steered);

        Assert.False(SeatKeys.Home(st, inSeat: false, camera: null));               // out of the seat: nothing
        Assert.Same(rat, server.Possessed);

        Assert.True(SeatKeys.Home(st, inSeat: true, camera: null));
        Assert.Null(server.Possessed);
        Assert.Same(own, place.Steered);                                             // the control
        Assert.Same(own, st.Target);                                                 // the target
        Assert.False(ghost.InWorld);
        Assert.True(rat.InWorld);
    }

    /// <summary>
    /// The index is read once a chronicle (−1 and the count), moved by the scripts within the steps
    /// and by the pane's Advance as far as the slot past the list, and grays every row at or
    /// before it. The pane is made again on each of the host's place changes; the same chronicle's list
    /// read again keeps where the story is.
    /// </summary>
    [Fact]
    public void The_scene_index_is_the_hosts_moved_by_scripts_and_buttons_and_greys_the_steps_reached()
    {
        var index = new SceneIndex();
        index.Read("MP_CurseDarkness", 3);
        Assert.Equal(SceneIndex.None, index.Reached);
        Assert.False(index.Greyed(0));

        index.Set(1);
        Assert.Equal([true, true, false], Enumerable.Range(0, 3).Select(index.Greyed));
        index.Set(3);                                                                 // out of the list: nothing
        index.Set(-2);
        Assert.Equal(1, index.Reached);

        index.Read("MP_CurseDarkness", 3);                                            // the pane made again
        Assert.Equal(1, index.Reached);

        int at = index.Reached;                                                       // Advance, twice
        Assert.NotNull(StoryPowers.Advance(ref at, index.Count, i => new StoryPowers.Step(i, 0, "")));
        Assert.NotNull(StoryPowers.Advance(ref at, index.Count, i => new StoryPowers.Step(i, 0, "")));
        index.Reached = at;
        Assert.Equal(3, index.Reached);                                               // past the list
        Assert.True(index.Greyed(2));

        index.Read("MP_LegacyOfTyranny", 8);                                          // another chronicle's list
        Assert.Equal((8, SceneIndex.None), (index.Count, index.Reached));
    }
}
