// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using Vitomir.Platform.Core;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The platform's own conversation files (<see cref="DialogueFile"/>): read into the model, every kind of step and its keys;
/// a step's conditions (a line passed over, a reply not offered) and effects (as a line is said, as a reply is picked) in the
/// story rules' vocabulary, with the module's hooks; and a wrong file refused, naming the file, the event, the step and what is
/// wrong.
/// </summary>
public sealed class DialogueFileTests
{
    const string Good = """
        // A comment, and trailing commas, as in the story rules.
        {
          "conversation": "test:gate",
          "events": [
            { "name": "ask", "steps": [
                { "line": "test.halt", "speaker": "guard", "extra": 100, "flags": 2 },
                { "line": "test.recognised", "speaker": "guard", "if": [ { "flag": "test:known" } ], "do": [ { "add": "test:greeted" } ] },
                { "pause": 250 },
                { "reply": "test.friend", "goto": "Let_in", "do": [ { "setFlag": "test:friendly" }, { "hook": "test:wave" } ] },
                { "reply": "test.password", "end": 3, "if": [ { "hook": "test:knows_password" } ] },
                { "reply": "test.leave", "end": 1 },
              ] },
            { "name": "let_in", "steps": [ { "line": "test.pass", "speaker": "guard" }, { "jump": "ask" } ] },
          ],
        }
        """;

    static readonly EntityId Guard = new(1, 1), Player = new(2, 1);

    [Fact]
    public void A_file_reads_into_the_model_every_kind_of_step_with_its_keys_and_its_hooks_named()
    {
        var graph = DialogueFile.Parse(Good, "test", "test:gate");
        Assert.Equal("test:gate", graph.Name);
        Assert.Equal(["ask", "let_in"], graph.Events.Select(e => e.Name));
        var ask = graph.Events[0].Steps;
        Assert.Equal([DialogueStepKind.Line, DialogueStepKind.Line, DialogueStepKind.Pause, DialogueStepKind.ReplyGoto, DialogueStepKind.ReplyEnd, DialogueStepKind.ReplyEnd],
                     ask.Select(s => s.Kind));
        Assert.Equal(("test.halt", "guard", 100, 2), (ask[0].Text, ask[0].Speaker, ask[0].ExtraMs, ask[0].Flags));
        Assert.Equal(1, ask[1].If!.Count);
        Assert.Equal(1, ask[1].Do!.Count);
        Assert.Equal(250, ask[2].PauseMs);
        Assert.Equal(1, ask[3].Target);                               // named without regard to case
        Assert.Equal((3, 1), (ask[4].Code, ask[5].Code));
        Assert.Equal((DialogueStepKind.Jump, 0), (graph.Events[1].Steps[1].Kind, graph.Events[1].Steps[1].Target));
        Assert.Equal(["test:knows_password", "test:wave"], graph.Hooks);
    }

    static (Story Story, Dialogue Dialogue, PlaceId Gate, List<string> Waved) Make(bool knowsPassword)
    {
        var places = new PlaceScopes();
        var story = new Story(places);
        var waved = new List<string>();
        var hooks = new StoryHooks()
            .Condition("test:knows_password", (t, a) => knowsPassword)
            .Effect("test:wave", (t, a) => waved.Add($"waved at event {t.B}"));
        var d = new Dialogue(story) { Hooks = hooks, Rules = new DialogueRules { LineMs = 1000, ReplyMs = 500 } };
        return (story, d, places.Place("gate"), waved);
    }

    static readonly Dictionary<string, EntityId> Cast = new() { ["guard"] = Guard, [DialogueRules.PlayerRole] = Player };

    static void Run(Dialogue d, long from, long to)
    {
        for (long t = from; t <= to; t++) d.Step(t);
    }

    [Fact]
    public void A_line_whose_conditions_fail_is_passed_over_a_reply_not_offered_and_effects_are_done_as_a_line_is_said_and_a_reply_picked()
    {
        var graph = DialogueFile.Parse(Good, "test", "test:gate");

        // A stranger, with no password: the recognition passed over, the password not offered.
        var (story, d, gate, waved) = Make(knowsPassword: false);
        var run = d.Start(gate, graph, 1, 0, 0, Cast);
        Run(d, 0, 5000);
        Assert.True(run.Waiting);
        Assert.Equal(["test.friend", "test.leave"], run.Offered.Select(o => o.Step.Text));
        Assert.False(story.Has("test:greeted"));
        Assert.True(d.Pick(gate, 0, 5000));
        Assert.True(story.Flag("test:friendly"));                     // done as the reply is picked
        Assert.Equal(["waved at event 1"], waved);                     // the event after the pick, as the trigger has it

        // Known, and with the password: recognized (and greeted), the password offered.
        var (story2, d2, gate2, _) = Make(knowsPassword: true);
        story2.SetFlag("test:known", true);
        var run2 = d2.Start(gate2, graph, 2, 0, 0, Cast);
        Run(d2, 0, 5000);
        Assert.Equal(1, story2.Number("test:greeted"));                // done as the line is said
        Assert.Equal(["test.friend", "test.password", "test.leave"], run2.Offered.Select(o => o.Step.Text));
        Assert.True(d2.Pick(gate2, 1, 5000));
        Run(d2, 5001, 6000);
        Assert.False(run2.Running);
        Assert.Equal(3, run2.ReturnCode);
    }

    [Fact]
    public void A_conversation_naming_a_hook_the_dialogue_lacks_is_refused_at_its_start()
    {
        var graph = DialogueFile.Parse(Good, "test", "test:gate");
        var places = new PlaceScopes();
        var d = new Dialogue(new Story(places)) { Hooks = new StoryHooks().Effect("test:wave", (t, a) => { }) };
        var refused = Assert.Throws<InvalidOperationException>(() => d.Start(places.Place("gate"), graph, 1, 0, 0, Cast));
        Assert.Contains("names the condition hook \"test:knows_password\", which the dialogue's hooks do not have", refused.Message, StringComparison.Ordinal);
        Assert.Null(d.In(places.Place("gate")));
    }

    [Theory]
    [InlineData("""[]""", "the file is an object with \"conversation\" and \"events\"")]
    [InlineData("""{ "events": [] }""", "the file names its conversation (\"conversation\")")]
    [InlineData("""{ "conversation": "other:gate", "events": [ { "name": "a", "steps": [] } ] }""", "is another module's")]
    [InlineData("""{ "conversation": "test:gate", "events": [] }""", "\"events\" is a list of events, at least one")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [] } ], "more": 1 }""", "the file has no \"more\"")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [] }, { "name": "A", "steps": [] } ] }""", "event 2: the event \"A\" is named twice")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "steps": [] } ] }""", "event 1: an event has a name")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a" } ] }""", "event \"a\": \"steps\" is a list of steps")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "line": "x" } ] } ] }""", "event \"a\", step 1: a line says who says it")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "line": "x", "speaker": "g", "reply": "y" } ] } ] }""", "a step is one of line, reply, jump or pause")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "reply": "x" } ] } ] }""", "a reply either goes on")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "reply": "x", "goto": "nowhere" } ] } ] }""", "event \"a\", step 1: there is no event \"nowhere\" to go to")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "jump": "a", "extra": 3 } ] } ] }""", "a jump has no \"extra\"")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "pause": -1 } ] } ] }""", "\"pause\" is a length in milliseconds, 0 or more")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "pause": 1.5 } ] } ] }""", "\"pause\" is a whole number")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "line": "", "speaker": "g" } ] } ] }""", "a text is an id in the strings")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "line": "x", "speaker": "g", "do": [ { "setFlag": "other:x" } ] } ] } ] }""", "event \"a\", step 1: \"setFlag\" \"other:x\" is another module's")]
    [InlineData("""{ "conversation": "test:gate", "events": [ { "name": "a", "steps": [ { "line": "x", "speaker": "g", "if": { "flag": "test:x" } } ] } ] }""", "\"if\" is a list of conditions")]
    [InlineData("""not json""", "not JSON")]
    public void A_wrong_file_is_refused_naming_the_file_the_event_the_step_and_what_is_wrong(string json, string message)
    {
        var e = Assert.Throws<InvalidDataException>(() => DialogueFile.Parse(json, "test", "test:wrong"));
        Assert.StartsWith("test:wrong: ", e.Message, StringComparison.Ordinal);
        Assert.Contains(message, e.Message, StringComparison.Ordinal);
    }
}
