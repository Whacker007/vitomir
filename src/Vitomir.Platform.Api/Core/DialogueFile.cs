// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Text.Json;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// The platform's own conversation files: a conversation in JSON, read into the dialogue model (<see cref="DialogueGraph"/>).
/// <code>
/// {
///   "conversation": "tactical:parley",
///   "events": [
///     { "name": "start", "steps": [
///       { "line": "tactical.parley.halt", "speaker": "first" },
///       { "pause": 300 },
///       { "reply": "tactical.parley.yield", "goto": "yielded" },
///       { "reply": "tactical.parley.fight", "end": 1, "do": [ { "setFlag": "tactical:defiant" } ] }
///     ] },
///     { "name": "yielded", "steps": [ { "line": "tactical.parley.wise", "speaker": "first" } ] }
///   ]
/// }
/// </code>
/// <para>A step is one of: <c>{"line": text, "speaker": role}</c>; <c>{"reply": text, "goto": event}</c> or <c>{"reply": text, "end":
/// code}</c>; <c>{"jump": event}</c>; <c>{"pause": milliseconds}</c>. A line or reply can have <c>"extra"</c> (additional
/// milliseconds), <c>"flags"</c> (a number for the module's own use), <c>"if"</c> (conditions: unless they hold, a line is skipped
/// and a reply isn't offered) and <c>"do"</c> (effects: when a line is spoken or a reply is picked), in the story rules' vocabulary
/// (<see cref="StoryRules"/>), with set, clear and raise limited to the module's own names. A text is an id in the strings; events
/// are named, and <c>goto</c> and <c>jump</c> name one of the conversation's events. The conversation's name is in the module's own
/// namespace (<c>module:name</c>). The file is read strictly, like the story rules: a key not in the vocabulary, a value of the
/// wrong type, an event named twice, or a jump to an event the file doesn't have is refused, naming the file, the event, the step
/// and what is wrong. Comments and trailing commas are allowed.</para>
/// </summary>
[Preview]
public static class DialogueFile
{
    /// <summary>Reads <paramref name="json"/>, a conversation of <paramref name="module"/>; throws an <see cref="InvalidDataException"/> naming <paramref name="source"/>.</summary>
    public static DialogueGraph Parse(string json, string module, string source)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentException.ThrowIfNullOrEmpty(module);
        ArgumentException.ThrowIfNullOrEmpty(source);
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
        catch (JsonException e) { throw new InvalidDataException($"{source}: not JSON ({e.Message})", e); }
        using (doc)
        {
            var reader = new StoryRules.Reader(module, source);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw reader.Fail("the file is an object with \"conversation\" and \"events\"");
            reader.Keys(root, "the file", "conversation", "events", "note");
            if (!root.TryGetProperty("conversation", out var named)) throw reader.Fail("the file names its conversation (\"conversation\")");
            string name = reader.Own(named, "\"conversation\"");
            if (!root.TryGetProperty("events", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
                throw reader.Fail("\"events\" is a list of events, at least one");

            // Read the event names first, so a step can jump to an event further on.
            var names = new List<string>();
            foreach (var ev in list.EnumerateArray())
            {
                reader.Where = string.Create(CultureInfo.InvariantCulture, $"event {names.Count + 1}");
                if (ev.ValueKind != JsonValueKind.Object) throw reader.Fail("an event is an object with \"name\" and \"steps\"");
                reader.Keys(ev, "an event", "name", "steps", "note");
                if (!ev.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(n.GetString()))
                    throw reader.Fail("an event has a name (\"name\", a word)");
                string evName = n.GetString()!;
                if (names.Any(x => string.Equals(x, evName, StringComparison.OrdinalIgnoreCase))) throw reader.Fail($"the event \"{evName}\" is named twice");
                names.Add(evName);
            }

            var events = new List<DialogueEvent>();
            int e = 0;
            foreach (var ev in list.EnumerateArray())
            {
                string evName = names[e++];
                if (!ev.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
                {
                    reader.Where = $"event \"{evName}\"";
                    throw reader.Fail("\"steps\" is a list of steps");
                }
                var read = new List<DialogueStep>();
                foreach (var st in steps.EnumerateArray())
                {
                    reader.Where = string.Create(CultureInfo.InvariantCulture, $"event \"{evName}\", step {read.Count + 1}");
                    read.Add(Step(reader, st, names));
                }
                events.Add(new DialogueEvent(evName, read));
            }
            reader.Where = null;
            try { return new DialogueGraph(name, events); }
            catch (InvalidDataException x) { throw reader.Fail(x.Message); }
        }
    }

    static DialogueStep Step(StoryRules.Reader reader, JsonElement st, List<string> events)
    {
        if (st.ValueKind != JsonValueKind.Object) throw reader.Fail("a step is an object");
        string[] kinds = ["line", "reply", "jump", "pause"];
        var given = kinds.Where(k => st.TryGetProperty(k, out _)).ToList();
        if (given.Count != 1) throw reader.Fail("a step is one of line, reply, jump or pause");
        switch (given[0])
        {
            case "line":
            {
                reader.Keys(st, "a line", "line", "speaker", "extra", "flags", "if", "do", "note");
                if (!st.TryGetProperty("speaker", out var who) || who.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(who.GetString()))
                    throw reader.Fail("a line says who says it (\"speaker\", a role)");
                return new DialogueStep(DialogueStepKind.Line)
                {
                    Text = Text(reader, st.GetProperty("line")),
                    Speaker = who.GetString()!,
                    ExtraMs = Number(reader, st, "extra"),
                    Flags = Number(reader, st, "flags"),
                    If = reader.Conditions(st, "if"),
                    Do = reader.Effects(st, "do"),
                };
            }
            case "reply":
            {
                reader.Keys(st, "a reply", "reply", "goto", "end", "extra", "flags", "if", "do", "note");
                bool goes = st.TryGetProperty("goto", out var to), ends = st.TryGetProperty("end", out var code);
                if (goes == ends) throw reader.Fail("a reply either goes on (\"goto\", an event) or ends the conversation (\"end\", a code)");
                var text = Text(reader, st.GetProperty("reply"));
                var step = goes
                    ? new DialogueStep(DialogueStepKind.ReplyGoto) { Text = text, Target = Event(reader, to, events) }
                    : new DialogueStep(DialogueStepKind.ReplyEnd) { Text = text, Code = Whole(reader, code, "\"end\"") };
                return step with
                {
                    ExtraMs = Number(reader, st, "extra"),
                    Flags = Number(reader, st, "flags"),
                    If = reader.Conditions(st, "if"),
                    Do = reader.Effects(st, "do"),
                };
            }
            case "jump":
                reader.Keys(st, "a jump", "jump", "note");
                return new DialogueStep(DialogueStepKind.Jump) { Target = Event(reader, st.GetProperty("jump"), events) };
            default:
            {
                reader.Keys(st, "a pause", "pause", "note");
                int ms = Whole(reader, st.GetProperty("pause"), "\"pause\"");
                if (ms < 0) throw reader.Fail("\"pause\" is a length in milliseconds, 0 or more");
                return new DialogueStep(DialogueStepKind.Pause) { PauseMs = ms };
            }
        }
    }

    static string Text(StoryRules.Reader reader, JsonElement e) =>
        e.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(e.GetString()) ? e.GetString()! : throw reader.Fail("a text is an id in the strings (a word)");

    static int Event(StoryRules.Reader reader, JsonElement e, List<string> events)
    {
        if (e.ValueKind != JsonValueKind.String) throw reader.Fail("an event is named by a word");
        string name = e.GetString()!;
        int i = events.FindIndex(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
        return i >= 0 ? i : throw reader.Fail($"there is no event \"{name}\" to go to");
    }

    static int Number(StoryRules.Reader reader, JsonElement st, string key) =>
        st.TryGetProperty(key, out var v) ? Whole(reader, v, $"\"{key}\"") : 0;

    static int Whole(StoryRules.Reader reader, JsonElement v, string what) =>
        v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : throw reader.Fail($"{what} is a whole number");
}
