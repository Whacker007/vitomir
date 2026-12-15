// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using Vitomir.Platform.Core;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The story as data (<see cref="StoryRules"/>, <see cref="StoryHooks"/>, <see cref="StoryArgs"/>): a module's rules read from
/// JSON, each heard on its kind in the file's order, inside the trigger's place; their conditions, effects and values; the
/// module's hooks; and a file read strictly, a wrong one refused naming the file, the rule and what is wrong.
/// </summary>
public sealed class StoryRulesTests
{
    static (Story Story, PlaceScopes Places) Make()
    {
        var places = new PlaceScopes();
        return (new Story(places), places);
    }

    static StoryRules Rules(string rules, string module = "test") => StoryRules.Parse($$"""{ "rules": [ {{rules}} ] }""", module, "test:rules");

    [Fact]
    public void Rules_run_in_the_file_s_order_inside_the_trigger_s_place_their_effects_in_order_and_their_values_read_where_they_say()
    {
        var (story, places) = Make();
        var hall = places.Place("hall");
        var heard = new List<string>();
        story.On("test:rang", t => heard.Add($"code first, {story.Number("test:count")}"));
        var rules = StoryRules.Parse("""
            // A comment, and a trailing comma: the screens' and strings' files allow both.
            {
              "rules": [
                { "note": "counted", "on": "test:rang", "do": [ { "add": "test:count" }, { "add": "test:count", "by": { "trigger": "b" } } ] },
                { "on": "test:rang", "do": [
                    { "setNumber": "test:last", "to": { "trigger": "a" } },
                    { "setWord": "test:bell", "to": { "trigger": "word" } },
                    { "setWord": "test:also", "to": { "word": "test:bell" } },
                    { "setNumber": "test:twice", "to": { "number": "test:count" } },
                    { "setFlag": "test:rung" },
                    { "setFlag": "test:quiet", "to": false },
                    { "setFlag": "test:copied", "to": { "flag": "test:rung" } },
                    { "clear": "test:gone" },
                ] },
              ],
            }
            """, "test", "test:rules");
        Assert.Equal(2, rules.Count);
        Assert.Equal(["test:rang"], rules.Kinds);
        story.SetNumber("test:gone", 1);
        rules.Attach(story);
        story.On("test:rang", t => heard.Add($"code after, {story.Number("test:count")}"));
        story.On(Story.StateChanged, t => heard.Add($"changed {t.Word} in {places.NameOf(places.Current)}"));

        Assert.Equal(4, story.Raise(new Trigger("test:rang", hall) { Word = "tenor", A = 7, B = 2 }));
        Assert.Equal(3, story.Number("test:count"));                // 1, then the trigger's b
        Assert.Equal(7, story.Number("test:last"));
        Assert.Equal("tenor", story.Word("test:bell"));
        Assert.Equal("tenor", story.Word("test:also"));
        Assert.Equal(3, story.Number("test:twice"));
        Assert.True(story.Flag("test:rung"));
        Assert.True(story.Has("test:quiet") && !story.Flag("test:quiet"));
        Assert.True(story.Flag("test:copied"));
        Assert.False(story.Has("test:gone"));
        Assert.Equal("code first, 0", heard[0]);
        Assert.Equal("code after, 3", heard[^1]);                   // the rules between, in the file's order
        Assert.Contains("changed test:count in hall", heard);       // inside the trigger's place
        Assert.Equal(places.Default, places.Current);
    }

    [Fact]
    public void Conditions_ask_in_order_and_compare_numbers_words_and_yes_or_no()
    {
        var (story, places) = Make();
        var rules = Rules("""
            { "on": "test:go", "if": [ { "flag": "test:open" } ], "do": [ { "add": "test:flag" } ] },
            { "on": "test:go", "if": [ { "has": "test:any" } ], "do": [ { "add": "test:has" } ] },
            { "on": "test:go", "if": [ { "not": { "has": "test:any" } } ], "do": [ { "add": "test:not" } ] },
            { "on": "test:go", "if": [ { "any": [ { "flag": "test:open" }, { "compare": { "trigger": "a" }, "above": 5 } ] } ], "do": [ { "add": "test:any_of" } ] },
            { "on": "test:go", "if": [ { "compare": { "trigger": "a" }, "is": 3 }, { "compare": { "trigger": "b" }, "isNot": 3 } ], "do": [ { "add": "test:both" } ] },
            { "on": "test:go", "if": [ { "compare": { "trigger": "a" }, "below": 3 } ], "do": [ { "add": "test:below" } ] },
            { "on": "test:go", "if": [ { "compare": { "trigger": "a" }, "atMost": 3 } ], "do": [ { "add": "test:at_most" } ] },
            { "on": "test:go", "if": [ { "compare": { "trigger": "a" }, "atLeast": 3 } ], "do": [ { "add": "test:at_least" } ] },
            { "on": "test:go", "if": [ { "compare": { "trigger": "word" }, "is": "north" } ], "do": [ { "add": "test:north" } ] },
            { "on": "test:go", "if": [ { "compare": { "word": "test:unset" }, "is": "" } ], "do": [ { "add": "test:empty" } ] },
            { "on": "test:go", "if": [ { "compare": { "flag": "test:open" }, "isNot": true } ], "do": [ { "add": "test:shut" } ] },
            """);
        rules.Attach(story);
        var p = places.Place("p");
        story.Raise(new Trigger("test:go", p) { A = 3, B = 4, Word = "north" });
        story.SetFlag("test:open", true);
        story.SetNumber("test:any", 1);
        story.Raise(new Trigger("test:go", p) { A = 1, B = 3, Word = "south" });
        Assert.Equal(1, story.Number("test:flag"));
        Assert.Equal(1, story.Number("test:has"));
        Assert.Equal(1, story.Number("test:not"));
        Assert.Equal(1, story.Number("test:any_of"));       // the second time, by its flag
        Assert.Equal(1, story.Number("test:both"));          // the first: a 3, b not 3
        Assert.Equal(1, story.Number("test:below"));
        Assert.Equal(2, story.Number("test:at_most"));
        Assert.Equal(1, story.Number("test:at_least"));
        Assert.Equal(1, story.Number("test:north"));
        Assert.Equal(2, story.Number("test:empty"));
        Assert.Equal(1, story.Number("test:shut"));
    }

    [Fact]
    public void A_rule_raises_its_own_module_s_kinds_nested_in_the_place_with_the_subject_and_other_it_says()
    {
        var (story, places) = Make();
        var yard = places.Place("yard");
        var heard = new List<Trigger>();
        story.On("test:echo", heard.Add);
        Rules("""
            { "on": "test:call", "do": [ { "raise": "test:echo", "word": "once", "a": { "trigger": "a" }, "d": 4 } ] },
            { "on": "test:call", "do": [ { "raise": "test:echo", "subject": "other", "other": "subject" } ] },
            { "on": "test:call", "do": [ { "raise": "test:echo", "subject": "none", "other": "none", "word": { "trigger": "word" } } ] },
            """).Attach(story);
        var (a, b) = (new EntityId(3, 1), new EntityId(5, 2));
        story.Raise(new Trigger("test:call", yard) { Subject = a, Other = b, A = 9, Word = "w" });
        Assert.Equal(3, heard.Count);
        Assert.Equal(new Trigger("test:echo", yard) { Subject = a, Other = b, Word = "once", A = 9, D = 4 }, heard[0]);
        Assert.Equal(new Trigger("test:echo", yard) { Subject = b, Other = a }, heard[1]);
        Assert.Equal(new Trigger("test:echo", yard) { Word = "w" }, heard[2]);

        // A rule that raises its own kind runs until the story's depth stops it.
        var (loop, around) = Make();
        Rules("""{ "on": "test:loop", "do": [ { "raise": "test:loop" } ] }""").Attach(loop);
        Assert.Throws<InvalidOperationException>(() => loop.Raise(new Trigger("test:loop", around.Default)));
    }

    [Fact]
    public void A_module_s_hooks_are_given_the_trigger_and_the_rule_s_arguments_and_one_no_one_named_is_refused_as_the_rules_are_attached()
    {
        var (story, places) = Make();
        var asked = new List<string>();
        var hooks = new StoryHooks()
            .Condition("test:even", (t, args) => { asked.Add($"even {t.A} {args.Word("why")}"); return t.A % 2 == 0; })
            .Effect("test:note", (t, args) => asked.Add(
                $"note {args.Word("what")} {args.Number("times")} {args.Flag("loud")} {args.Number("absent", -1)} {string.Join(",", args.Names)}"));
        var rules = Rules("""
            { "on": "test:n", "if": [ { "hook": "test:even", "args": { "why": "parity" } } ],
              "do": [ { "hook": "test:note", "args": { "what": "it", "times": 2, "loud": true } } ] },
            """);
        Assert.Equal(["test:even", "test:note"], rules.Hooks);
        rules.Attach(story, hooks);
        story.Raise(new Trigger("test:n", places.Place("p")) { A = 3 });
        story.Raise(new Trigger("test:n", places.Place("p")) { A = 4 });
        Assert.Equal(["even 3 parity", "even 4 parity", "note it 2 True -1 loud,times,what"], asked);

        // A hook no one named: refused before any rule is registered.
        var (bare, _) = Make();
        var missing = Assert.Throws<InvalidDataException>(() => Rules("""
            { "on": "test:x", "do": [ { "add": "test:n" } ] },
            { "on": "test:x", "do": [ { "hook": "test:nobody" } ] },
            """).Attach(bare, hooks));
        Assert.Equal("test:rules: rule 2 (test:x): no effect hook is named \"test:nobody\"", missing.Message);
        Assert.False(bare.Handles("test:x"));
        Assert.Throws<InvalidDataException>(() => Rules("""{ "on": "test:x", "if": [ { "hook": "test:note" } ], "do": [ { "add": "test:n" } ] }""").Attach(bare, hooks));
        Assert.Throws<InvalidDataException>(() => Rules("""{ "on": "test:x", "do": [ { "hook": "test:note" } ] }""").Attach(bare));

        // Hooks are named in a namespace, once each.
        Assert.Throws<ArgumentException>(() => new StoryHooks().Effect("plain", (_, _) => { }));
        Assert.Throws<ArgumentException>(() => hooks.Condition("test:even", (_, _) => true));
    }

    [Theory]
    [InlineData("""[]""", "test:rules: the file is an object with \"rules\"")]
    [InlineData("""{ "rules": [], "extra": 1 }""", "test:rules: the file has no \"extra\" (it may have \"rules\")")]
    [InlineData("""{ "rule": [] }""", "test:rules: the file has no \"rule\" (it may have \"rules\")")]
    [InlineData("""{ "rules": {} }""", "test:rules: \"rules\" is a list of rules")]
    [InlineData("""{ "rules": [ 1 ] }""", "test:rules: rule 1: a rule is an object with \"on\" and \"do\"")]
    [InlineData("""{ "rules": [ { "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1: a rule says what it hears (\"on\")")]
    [InlineData("""{ "rules": [ { "on": "sighted", "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1 (sighted): \"on\" is a namespaced name (module:name)")]
    [InlineData("""{ "rules": [ { "on": "test:x" } ] }""", "test:rules: rule 1 (test:x): a rule does something (\"do\", a list of effects)")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [] } ] }""", "test:rules: rule 1 (test:x): a rule does something (\"do\", a list of effects)")]
    [InlineData("""{ "rules": [ { "on": "test:x", "then": [], "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1 (test:x): a rule has no \"then\" (it may have \"on\", \"if\", \"do\", \"note\")")]
    [InlineData("""{ "rules": [ { "on": "test:x", "if": [ { "when": 1 } ], "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1 (test:x): a condition is one of flag, has, not, any, compare or hook")]
    [InlineData("""{ "rules": [ { "on": "test:x", "if": [ { "compare": 1, "is": 1, "above": 0 } ], "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1 (test:x): a compare condition has one test of is, isNot, below, atMost, above, atLeast")]
    [InlineData("""{ "rules": [ { "on": "test:x", "if": [ { "compare": 1, "is": "one" } ], "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1 (test:x): a compare condition compares two of one type (a number and a word)")]
    [InlineData("""{ "rules": [ { "on": "test:x", "if": [ { "compare": "a", "below": "b" } ], "do": [ { "add": "test:n" } ] } ] }""", "test:rules: rule 1 (test:x): \"below\" compares numbers only")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "setNumber": "test:n", "to": "seven" } ] } ] }""", "test:rules: rule 1 (test:x): \"to\" is a number, not a word")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "setNumber": "test:n" } ] } ] }""", "test:rules: rule 1 (test:x): \"setNumber\" says what \"to\"")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "add": "other:n" } ] } ] }""", "test:rules: rule 1 (test:x): \"add\" \"other:n\" is another module's: a module's rules set, clear and raise only its own (test:...)")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "raise": "platform:state.changed" } ] } ] }""", "test:rules: rule 1 (test:x): \"raise\" \"platform:state.changed\" is another module's: a module's rules set, clear and raise only its own (test:...)")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "add": "test:n", "clear": "test:m" } ] } ] }""", "test:rules: rule 1 (test:x): an effect is one of setFlag, setNumber, add, setWord, clear, raise, hook")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "add": "test:n", "by": { "trigger": "e" } } ] } ] }""", "test:rules: rule 1 (test:x): \"by\": a trigger's value is \"a\", \"b\", \"c\", \"d\" or \"word\"")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "setWord": "test:w", "to": { "state": "test:v" } } ] } ] }""", "test:rules: rule 1 (test:x): \"to\" is a number, a word, yes or no, or one of {\"trigger\": ...}, {\"number\": name}, {\"word\": name}, {\"flag\": name}")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "raise": "test:y", "subject": "them" } ] } ] }""", "test:rules: rule 1 (test:x): \"subject\" is \"subject\", \"other\" or \"none\"")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "hook": "test:h", "args": { "list": [] } } ] } ] }""", "test:rules: rule 1 (test:x): the argument \"list\" is a word, a finite number or yes or no")]
    [InlineData("""{ "rules": [ { "on": "test:x", "do": [ { "add": "test:n" } ] }, { "on": "test:y", "do": [ { "clear": "loose" } ] } ] }""", "test:rules: rule 2 (test:y): \"clear\" is a namespaced name (module:name)")]
    public void A_wrong_file_is_refused_naming_the_file_the_rule_and_what_is_wrong(string json, string message)
    {
        var e = Assert.Throws<InvalidDataException>(() => StoryRules.Parse(json, "test", "test:rules"));
        Assert.Equal(message, e.Message);
    }

    [Fact]
    public void Not_json_is_refused_naming_the_file_and_a_module_s_id_has_no_colon()
    {
        Assert.StartsWith("test:rules: not JSON (", Assert.Throws<InvalidDataException>(() => StoryRules.Parse("{ rules", "test", "test:rules")).Message);
        Assert.Throws<ArgumentException>(() => StoryRules.Parse("""{ "rules": [] }""", "te:st", "x"));
        Assert.Equal(0, StoryRules.Parse("""{ "rules": [] }""", "test", "x").Count);
    }
}
