// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Formats;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The Classic game's conversations are had through the platform's dialogue (<see cref="Conversations.Run"/>): in the place's
/// slot of the game's platform world, with 1.1's rules, the conversation's own object their presentation; its script hears each
/// step, a pick and the end, in 1.1's order and with its speaker's GUID; its pane hears it close once it is over; and a stop, an
/// abandon and another start do to it what they did.
/// </summary>
public class ClassicDialogueTests
{
    static Location Place(GameFiles files) =>
        Location.Load(files, "P1_UNIV", things: true, sky: false, scene: "UNIV_7_7", player: "Christof");

    static NcoConversation Read(string text) =>
        NcoFile.Read(Encoding.Latin1.GetBytes(text.ReplaceLineEndings("\r\n")), "Test.nco").Conversations[0];

    static readonly string Asked = """
        CONVERSATION: T 0
        EVENT: ev_0
        	LINE: a Christof
        	DELAY: 0.25
        	ANSWERGOTO: b ev_1
        	ANSWERRETURN: c 2
        EVENT: ev_1
        	LINE: d Christof
        """;

    static (Conversations Talk, Conversation Made, List<string> Heard) Start(Location place, string text)
    {
        var talk = new Conversations();
        new Simulation(place) { Talk = talk };
        var made = talk.Run(place, Read(text), ConversationFlag.Callbacks, 77, place.Milliseconds);
        var heard = new List<string>();
        made.Reached += (id, ev, step, ms, who) => heard.Add($"reached {id} {ev}.{step} {ms} {who}");
        made.Chosen += (id, ev, answer, ms, who) => heard.Add($"chosen {id} {ev} {answer} {ms} {who}");
        made.Ended += (id, aborted, code) => heard.Add($"ended {id} {aborted} {code}");
        made.Closed += () => heard.Add($"closed, running {made.Running}");
        return (talk, made, heard);
    }

    static void Run(Conversations talk, int from, int to)
    {
        for (int t = from; t <= to; t += 10) talk.Tick(t);
    }

    [Fact]
    public void A_conversation_the_game_starts_is_had_in_its_place_s_slot_of_the_platform_s_dialogue_and_its_script_hears_it_in_1_1_s_order()
    {
        using var files = Install.Open();
        var place = Place(files);
        var (talk, made, heard) = Start(place, Asked);
        var world = place.Guids.Platform;
        Assert.True(made.OnPlatform);
        var run = world.Dialogue.In(world.PlaceOf(place));
        Assert.NotNull(run);
        Assert.Same(made, run.Tag);
        int christof = place.Player!.Thing.Guid;

        int now = place.Milliseconds;
        Run(talk, now, now + 30_000);
        Assert.True(made.Waiting);
        Assert.Equal(2, made.Offered.Count);
        Assert.True(made.Pick(0, now + 30_000));                       // b: on to ev_1
        Assert.Empty(made.Offered);                                   // gone at once
        Run(talk, now + 30_000, now + 90_000);
        Assert.False(made.Running);
        Assert.Null(talk.Current);
        Assert.Null(world.Dialogue.In(world.PlaceOf(place)));

        Assert.Equal(8, heard.Count);
        Assert.StartsWith("reached 77 0.0 ", heard[0], StringComparison.Ordinal);
        Assert.EndsWith($" {christof}", heard[0], StringComparison.Ordinal);
        Assert.Equal("reached 77 0.1 250 0", heard[1]);                 // the delay: no speaker
        Assert.Equal($"reached 77 0.2 50 {christof}", heard[2]);        // the replies: the player's
        Assert.Equal($"reached 77 0.3 50 {christof}", heard[3]);
        Assert.StartsWith("chosen 77 1 0 ", heard[4], StringComparison.Ordinal);   // the event it goes to
        Assert.StartsWith("reached 77 1.0 ", heard[5], StringComparison.Ordinal);
        Assert.Equal(["closed, running False", "ended 77 False 0"], heard[6..]);   // the panes first, then the script
    }

    [Fact]
    public void A_reply_that_ends_ends_it_with_its_code_End_stops_it_untold_and_Abandon_tells_it_aborted()
    {
        using var files = Install.Open();
        var place = Place(files);
        int now = place.Milliseconds;

        var (talk, made, heard) = Start(place, Asked);
        Run(talk, now, now + 30_000);
        Assert.True(made.Pick(1, now + 30_000));                       // c: ends with 2
        Run(talk, now + 30_000, now + 60_000);
        Assert.Equal(["closed, running False", "ended 77 False 2"], heard.TakeLast(2));
        Assert.Equal(2, made.ReturnCode);

        var (talk2, made2, heard2) = Start(place, Asked);
        Run(talk2, now, now + 100);
        Assert.True(talk2.End(place));
        Assert.False(made2.Running);
        Assert.DoesNotContain(heard2, h => h.StartsWith("ended", StringComparison.Ordinal));
        Assert.Equal("closed, running False", heard2[^1]);

        var (talk3, made3, heard3) = Start(place, Asked);
        Run(talk3, now, now + 100);
        Assert.True(talk3.Abandon(place));
        Assert.Null(talk3.Current);
        Assert.Equal(["closed, running False", "ended 77 True 0"], heard3.TakeLast(2));
        Assert.Null(place.Guids.Platform.Dialogue.In(place.Guids.Platform.PlaceOf(place)));
    }

    [Fact]
    public void Another_start_stops_the_one_running_untold_and_closes_it_before_the_new_one_begins()
    {
        using var files = Install.Open();
        var place = Place(files);
        var talk = new Conversations();
        new Simulation(place) { Talk = talk };
        var order = new List<string>();
        talk.Started += c => order.Add($"started {c.Id}");
        var first = talk.Run(place, Read(Asked), ConversationFlag.Callbacks, 1, place.Milliseconds);
        first.Closed += () => order.Add("first closed");
        first.Ended += (_, _, _) => order.Add("first told");
        var second = talk.Run(place, Read(Asked), ConversationFlag.Callbacks, 2, place.Milliseconds);
        Assert.False(first.Running);
        Assert.True(second.Running);
        Assert.Same(second, talk.Current);
        Assert.Equal(["started 1", "first closed", "started 2"], order);
    }
}
