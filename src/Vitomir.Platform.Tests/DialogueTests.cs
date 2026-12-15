// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Text.Json.Nodes;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The dialogue (<see cref="Dialogue"/>, <see cref="DialogueGraph"/>, <see cref="IDialogueRules"/>): conversations had one per
/// place and stepped on the module's clock; every kind of step and every way out, the story told as they go and in what order; a
/// pick, a skip, a stop that tells no one and a place lost; and a conversation kept in the middle of a line and loaded again, playing
/// on the same.
/// </summary>
public sealed class DialogueTests
{
    static readonly EntityId Anna = new(1, 1), Bors = new(2, 1), Player = new(3, 1);

    static DialogueStep Line(string text, string speaker, int extra = 0) => new(DialogueStepKind.Line) { Text = text, Speaker = speaker, ExtraMs = extra };

    static DialogueStep Goto(string text, int target) => new(DialogueStepKind.ReplyGoto) { Text = text, Target = target };

    static DialogueStep Ends(string text, int code) => new(DialogueStepKind.ReplyEnd) { Text = text, Code = code };

    /// <summary>Hello, a choice of going on or leaving; going on, two more lines (one after a pause) and a jump back to the choice.</summary>
    static DialogueGraph Talk() => new("test:greeting",
    [
        new DialogueEvent("ev_0", [Line("hi", "anna"), Goto("tell me more", 1), Ends("goodbye", 2)]),
        new DialogueEvent("ev_1", [Line("well", "bors", extra: 200), new(DialogueStepKind.Pause) { PauseMs = 700 }, Line("there it is", "anna"),
                                   new(DialogueStepKind.Jump) { Target = 2 }]),
        new DialogueEvent("ev_2", [Line("anything else?", "anna"), Ends("no", 1)]),
    ]);

    static readonly Dictionary<string, EntityId> Cast = new() { ["anna"] = Anna, ["bors"] = Bors, [DialogueRules.PlayerRole] = Player };

    sealed class Heard
    {
        public readonly List<string> Lines = [];

        public Heard(Story story, Dialogue dialogue)
        {
            story.On(Dialogue.Started, t => Lines.Add(F($"started {t.Word} {t.A}")));
            story.On(Dialogue.StepReached, t => Lines.Add(F($"step {t.B}.{t.C} {t.D} ms by {Who(t.Subject)}")));
            story.On(Dialogue.Chosen, t => Lines.Add(F($"chosen {t.C} into {t.B} {t.D} ms by {Who(t.Subject)}")));
            story.On(Dialogue.Ended, t => Lines.Add(F($"ended {t.A} aborted {t.B} code {t.C}")));
        }

        static string Who(EntityId e) => e == Anna ? "anna" : e == Bors ? "bors" : e == Player ? "player" : "none";

        static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    }

    static (Story Story, Dialogue Dialogue, PlaceId Hall, Heard Heard) Make()
    {
        var places = new PlaceScopes();
        var story = new Story(places);
        var dialogue = new Dialogue(story) { Rules = new DialogueRules { LineMs = 1000, ReplyMs = 400 }, Graphs = n => n == "test:greeting" ? Talk() : null };
        return (story, dialogue, places.Place("hall"), new Heard(story, dialogue));
    }

    /// <summary>Steps the clock a millisecond at a time from <paramref name="from"/> to <paramref name="to"/>, as a game's frames would.</summary>
    static void Run(Dialogue d, long from, long to)
    {
        for (long t = from; t <= to; t++) d.Step(t);
    }

    [Fact]
    public void Steps_go_in_order_on_the_clock_a_reply_waits_for_a_pick_and_a_reply_that_ends_ends_it_with_its_code()
    {
        var (_, d, hall, heard) = Make();
        var run = d.Start(hall, Talk(), id: 77, flags: 4, now: 100, Cast);
        Assert.Same(run, d.In(hall));
        Assert.Equal(["started test:greeting 77"], heard.Lines);

        Assert.True(d.Step(hall, 100));                                   // due at once
        Assert.Equal((0, 0, 1100L, Anna), (run.Event, run.Step, run.NextAt, run.Speaking));
        Assert.False(d.Step(hall, 1099));                                 // not yet
        Assert.True(d.Step(hall, 1100));                                  // the first reply goes on offer: 50 ms
        Assert.True(d.Step(hall, 1150));                                  // the second, last in its event: wait
        Assert.True(run.Waiting);
        Assert.Equal(["tell me more", "goodbye"], run.Offered.Select(o => o.Step.Text));
        Assert.False(d.Step(hall, 99_999));                               // nothing moves while it waits

        Assert.False(d.Pick(hall, 2, 2000));                               // not on offer
        Assert.True(d.Pick(hall, 1, 2000));                                // goodbye: ends once heard
        Assert.False(d.Pick(hall, 0, 2000));                               // one pick
        Assert.True(d.Step(hall, 2400));
        Assert.False(run.Running);
        Assert.Null(d.In(hall));
        Assert.Equal(
        [
            "started test:greeting 77",
            "step 0.0 1000 ms by anna",
            "step 0.1 50 ms by player",
            "step 0.2 50 ms by player",
            "chosen 1 into 0 400 ms by player",                          // a reply that ends reports the event it was offered in
            "ended 77 aborted 0 code 2",
        ], heard.Lines);
    }

    [Fact]
    public void A_reply_that_goes_on_reports_the_event_it_goes_to_a_pause_is_heard_with_no_speaker_and_a_jump_takes_a_millisecond()
    {
        var (_, d, hall, heard) = Make();
        var run = d.Start(hall, Talk(), id: 5, flags: 0, now: 0, Cast);
        Run(d, 0, 1200);
        Assert.True(d.Pick(hall, 0, 1200));                                // tell me more: to ev_1
        Run(d, 1201, 6000);
        Assert.True(run.Waiting);                                          // ev_2's "no" on offer
        Assert.True(d.Pick(hall, 0, 6000));
        Run(d, 6001, 7000);
        Assert.Equal(
        [
            "started test:greeting 5",
            "step 0.0 1000 ms by anna",
            "step 0.1 50 ms by player",
            "step 0.2 50 ms by player",
            "chosen 0 into 1 400 ms by player",
            "step 1.0 1200 ms by bors",                                      // its 200 ms more
            "step 1.1 700 ms by none",
            "step 1.2 1000 ms by anna",
            "step 2.0 1000 ms by anna",                                      // after the jump, one millisecond on
            "step 2.1 50 ms by player",
            "chosen 0 into 2 400 ms by player",
            "ended 5 aborted 0 code 1",
        ], heard.Lines);
    }

    [Fact]
    public void A_last_line_ends_it_once_heard_and_a_handler_may_start_the_next_there_and_then()
    {
        var (story, d, hall, heard) = Make();
        var single = new DialogueGraph("test:one", [new DialogueEvent("only", [Line("once", "anna")])]);
        bool again = true;
        story.On(Dialogue.Ended, t => { if (again) { again = false; d.Start(hall, single, 9, 0, 0, Cast); } });
        var first = d.Start(hall, single, 8, 0, 10, Cast);
        Run(d, 10, 1010);
        Assert.False(first.Running);
        var second = d.In(hall);
        Assert.NotNull(second);                                            // the one the handler started is kept
        Assert.Equal(9, second.Id);
        Run(d, 1011, 3000);
        Assert.Null(d.In(hall));
        Assert.Equal(["started test:one 8", "step 0.0 1000 ms by anna", "ended 8 aborted 0 code 0",
                      "started test:one 9", "step 0.0 1000 ms by anna", "ended 9 aborted 0 code 0"], heard.Lines);
    }

    [Fact]
    public void Another_start_and_End_stop_one_untold_Abort_and_Abandon_tell_it_aborted_and_Skip_brings_the_next_step_on()
    {
        var (_, d, hall, heard) = Make();
        var rules = new Recording();
        d.Rules = rules;
        var first = d.Start(hall, Talk(), 1, 0, 0, Cast);
        Assert.Equal(1, first.NextAt);                                    // never 0, the clock's "not running"
        Assert.False(d.Step(hall, 0));
        Assert.True(d.Step(hall, 1));
        var second = d.Start(hall, Talk(), 2, 0, 5, Cast);                // the first stopped, untold
        Assert.False(first.Running);
        Assert.True(d.Skip(hall, 5));
        Assert.Equal(6, second.NextAt);
        d.Step(hall, 6);
        Assert.True(d.Skip(hall, 10));
        Assert.Equal(11, second.NextAt);
        Assert.True(d.End(hall));                                          // untold
        Assert.Null(d.In(hall));
        Assert.False(d.End(hall));

        d.Start(hall, Talk(), 3, 0, 20, Cast);
        Assert.True(d.Abort(hall));
        d.Start(hall, Talk(), 4, 0, 30, Cast);
        Assert.True(d.Abandon(hall));
        Assert.Null(d.In(hall));
        Assert.Equal(["started test:greeting 1", "step 0.0 3000 ms by anna", "started test:greeting 2", "step 0.0 3000 ms by anna",
                      "started test:greeting 3", "ended 3 aborted 1 code 0", "started test:greeting 4", "ended 4 aborted 1 code 0"], heard.Lines);
        Assert.Equal(["began 1", "say hi", "closed 1 Stopped", "began 2", "skipped 2", "say hi", "skipped 2", "closed 2 Stopped",
                      "began 3", "closed 3 Aborted", "began 4", "closed 4 Abandoned"], rules.Said);
    }

    sealed class Recording : DialogueRules
    {
        public readonly List<string> Said = [];
        public override void Began(DialogueRun run) => Said.Add($"began {run.Id}");
        public override int Say(DialogueRun run, DialogueStep line, EntityId speaker) { Said.Add($"say {line.Text}"); return base.Say(run, line, speaker); }
        public override void Skipped(DialogueRun run) => Said.Add($"skipped {run.Id}");
        public override void Closed(DialogueRun run, DialogueClose how) => Said.Add($"closed {run.Id} {how}");
    }

    [Fact]
    public void A_conversation_kept_in_the_middle_of_a_line_and_loaded_again_plays_on_the_same_and_digests_the_same()
    {
        var (_, d, hall, heard) = Make();
        d.Start(hall, Talk(), 7, 4, 0, Cast);
        Run(d, 0, 1200);
        Assert.True(d.Pick(hall, 0, 1200));
        Run(d, 1201, 2000);                                                // in the middle of bors's line

        JsonNode kept = ((IKeptState)d).Keep();
        var (_, again, hall2, heard2) = Make();
        Assert.Equal(hall, hall2);
        ((IKeptState)again).Restore(JsonNode.Parse(kept.ToJsonString())!);
        Assert.Equal(Hash(d), Hash(again));
        var run = again.In(hall2)!;
        Assert.Equal((1, 0, Bors), (run.Event, run.Step, run.Speaking));

        int before = heard.Lines.Count;
        Run(d, 2001, 9000);
        Run(again, 2001, 9000);
        Assert.Equal(heard.Lines.Skip(before), heard2.Lines);              // the same steps, at the same times
        Assert.Equal(Hash(d), Hash(again));
        Assert.True(run.Waiting);

        var (_, lost, _, _) = Make();
        lost.Graphs = _ => null;
        var refused = Assert.Throws<InvalidDataException>(() => ((IKeptState)lost).Restore(JsonNode.Parse(kept.ToJsonString())!));
        Assert.Contains("the save's conversation \"test:greeting\" is not one this game has", refused.Message, StringComparison.Ordinal);
    }

    static ulong Hash(Dialogue d)
    {
        var h = new Fnv1a64();
        d.Digest(ref h);
        return h.Value;
    }

    [Fact]
    public void A_conversation_with_no_event_or_going_to_an_event_it_does_not_have_is_refused()
    {
        Assert.Contains("has no event", Assert.Throws<InvalidDataException>(() => new DialogueGraph("test:empty", [])).Message, StringComparison.Ordinal);
        var bad = Assert.Throws<InvalidDataException>(() => new DialogueGraph("test:bad", [new DialogueEvent("ev_0", [Goto("on", 3)])]));
        Assert.Contains("event 0 (ev_0), step 0 goes to event 3, which it does not have", bad.Message, StringComparison.Ordinal);
        Assert.Equal(1, Talk().IndexOf("EV_1"));
        Assert.Equal(-1, Talk().IndexOf("nowhere"));
    }
}
