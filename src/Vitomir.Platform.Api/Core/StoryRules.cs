// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Text.Json;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// The arguments a story rule passes to a hook (<see cref="StoryHooks"/>): its <c>args</c>, each a literal word, number or yes/no,
/// read by name. A name the rule didn't give reads as the fallback the caller asks for.
/// </summary>
public sealed class StoryArgs
{
    readonly SortedDictionary<string, object> values;

    internal StoryArgs(SortedDictionary<string, object> values) { this.values = values; }

    /// <summary>No arguments.</summary>
    public static StoryArgs None { get; } = new([]);

    /// <summary>The names given, in order.</summary>
    public IReadOnlyList<string> Names => [.. values.Keys];

    /// <summary>Returns whether <paramref name="name"/> was given.</summary>
    public bool Has(string name) => values.ContainsKey(name);

    /// <summary>Returns the word given, or <paramref name="otherwise"/> (also when the name holds a number or a yes/no).</summary>
    public string? Word(string name, string? otherwise = null) => values.TryGetValue(name, out var v) && v is string s ? s : otherwise;

    /// <summary>Returns the number given, or <paramref name="otherwise"/>.</summary>
    public double Number(string name, double otherwise = 0) => values.TryGetValue(name, out var v) && v is double d ? d : otherwise;

    /// <summary>Returns the yes/no given, or <paramref name="otherwise"/>.</summary>
    public bool Flag(string name, bool otherwise = false) => values.TryGetValue(name, out var v) && v is bool b ? b : otherwise;
}

/// <summary>
/// A module's named hooks for its story rules (<see cref="StoryRules"/>): conditions and effects its rules can name that the rules'
/// own vocabulary doesn't have (whether a token is resting; make one rest), each named in the module's namespace
/// (<c>tactical:resting</c>). A condition answers yes or no for the trigger the rule received; an effect acts on it. Each one is
/// given the rule's arguments (<see cref="StoryArgs"/>) and runs inside the trigger's place's scope, like every handler.
/// </summary>
public sealed class StoryHooks
{
    readonly Dictionary<string, Func<Trigger, StoryArgs, bool>> conditions = new(StringComparer.Ordinal);
    readonly Dictionary<string, Action<Trigger, StoryArgs>> effects = new(StringComparer.Ordinal);

    /// <summary>Registers a named condition; a name already in use is refused.</summary>
    public StoryHooks Condition(string name, Func<Trigger, StoryArgs, bool> test)
    {
        StoryRules.Check(name, "a hook");
        ArgumentNullException.ThrowIfNull(test);
        if (!conditions.TryAdd(name, test)) throw new ArgumentException($"the condition hook \"{name}\" is named already", nameof(name));
        return this;
    }

    /// <summary>Registers a named effect; a name already in use is refused.</summary>
    public StoryHooks Effect(string name, Action<Trigger, StoryArgs> act)
    {
        StoryRules.Check(name, "a hook");
        ArgumentNullException.ThrowIfNull(act);
        if (!effects.TryAdd(name, act)) throw new ArgumentException($"the effect hook \"{name}\" is named already", nameof(name));
        return this;
    }

    /// <summary>Returns whether a condition named <paramref name="name"/> is registered.</summary>
    public bool HasCondition(string name) => conditions.ContainsKey(name);

    /// <summary>Returns whether an effect named <paramref name="name"/> is registered.</summary>
    public bool HasEffect(string name) => effects.ContainsKey(name);

    internal bool Test(string name, in Trigger t, StoryArgs args) => conditions[name](t, args);

    internal void Act(string name, in Trigger t, StoryArgs args) => effects[name](t, args);
}

/// <summary>
/// The story as data: a module's story rules, read from its own JSON file. Each rule listens for a kind of trigger and does what it
/// says when its conditions hold. A rule (<c>{"on": "tactical:sighted", "if": [...], "do": [...]}</c>) is registered on its kind
/// (<see cref="Story.On"/>) in file order, so it runs like every handler: immediately, inside the trigger's place's scope, nested
/// in whatever raised it.
/// <para><b>Conditions</b> (all must hold, checked in order; the first that fails stops the check): <c>{"flag": name}</c>,
/// <c>{"has": name}</c>, <c>{"not": condition}</c>, <c>{"any": [conditions]}</c>, <c>{"compare": value, "is" | "isNot" | "below" |
/// "atMost" | "above" | "atLeast": value}</c> (both of one type; the ordering tests work on numbers only) and <c>{"hook": name, "args":
/// {...}}</c>. <b>Effects</b>, in order: <c>{"setFlag": name, "to": value}</c> (yes when not given), <c>{"setNumber": name, "to":
/// value}</c>, <c>{"add": name, "by": value}</c> (1 when not given), <c>{"setWord": name, "to": value}</c>, <c>{"clear": name}</c>,
/// <c>{"raise": kind, "word": value, "a" ... "d": value, "subject": "subject" | "other" | "none", "other": ...}</c> (in the
/// trigger's place, with the received trigger's subject and other unless given) and <c>{"hook": name, "args": {...}}</c>.
/// <b>Values</b>: a literal number, word or yes/no; <c>{"trigger": "a" ... "d"}</c> (numbers) or <c>{"trigger": "word"}</c>;
/// <c>{"number": name}</c>, <c>{"word": name}</c>, <c>{"flag": name}</c>, a state's value read as that type (an unset one reads as
/// 0, the empty word, or no). Every value's type is known when the file is read, and a value in the wrong place is refused then.</para>
/// <para>Names and kinds are namespaced (<c>module:name</c>). A module's rules can read any state and listen for any kind, but can
/// set, clear and raise only their own (<see cref="Module"/>'s namespace). A file is read strictly: a key not in the vocabulary, a
/// value of the wrong type or a name outside the module is refused, naming the file, the rule and what is wrong; a hook nobody
/// registered is refused when the rules are attached (<see cref="Attach"/>). Comments and trailing commas are allowed, as in the
/// screens and strings files.</para>
/// </summary>
[Preview]
public sealed class StoryRules
{
    readonly List<Rule> rules;

    StoryRules(string module, string source, List<Rule> rules)
    {
        Module = module;
        Source = source;
        this.rules = rules;
    }

    /// <summary>The module the rules belong to (the namespace they set, clear and raise in).</summary>
    public string Module { get; }

    /// <summary>Where they were read from, for a person to read (a file's id or path).</summary>
    public string Source { get; }

    /// <summary>How many rules there are.</summary>
    public int Count => rules.Count;

    /// <summary>The kinds the rules listen for, each once, in the order of their first rule.</summary>
    public IReadOnlyList<string> Kinds => [.. rules.Select(r => r.On).Distinct(StringComparer.Ordinal)];

    /// <summary>The hooks the rules name (conditions and effects), each once, in order.</summary>
    public IReadOnlyList<string> Hooks => [.. rules.SelectMany(r => r.HookNames()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>
    /// Reads <paramref name="json"/>, the rules of <paramref name="module"/>; throws an <see cref="InvalidDataException"/> naming
    /// <paramref name="source"/>, the rule and what is wrong.
    /// </summary>
    public static StoryRules Parse(string json, string module, string source)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentException.ThrowIfNullOrEmpty(module);
        ArgumentException.ThrowIfNullOrEmpty(source);
        if (module.Contains(':', StringComparison.Ordinal)) throw new ArgumentException($"a module's id has no colon: \"{module}\"", nameof(module));
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
        catch (JsonException e) { throw new InvalidDataException($"{source}: not JSON ({e.Message})", e); }
        using (doc)
        {
            var reader = new Reader(module, source);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw reader.Fail("the file is an object with \"rules\"");
            reader.Keys(root, "the file", "rules");
            if (!root.TryGetProperty("rules", out var list) || list.ValueKind != JsonValueKind.Array) throw reader.Fail("\"rules\" is a list of rules");
            var rules = new List<Rule>();
            foreach (var r in list.EnumerateArray())
            {
                reader.Index = rules.Count + 1;
                rules.Add(reader.ReadRule(r));
            }
            return new StoryRules(module, source, rules);
        }
    }

    /// <summary>
    /// Registers every rule on <paramref name="story"/>, in order, using <paramref name="hooks"/> for the hooks they name (not needed
    /// when they name none). A hook nobody registered is refused before any rule is registered.
    /// </summary>
    public void Attach(Story story, StoryHooks? hooks = null)
    {
        ArgumentNullException.ThrowIfNull(story);
        for (int i = 0; i < rules.Count; i++)
            foreach (var (name, condition) in rules[i].Hooked())
                if (condition ? hooks?.HasCondition(name) != true : hooks?.HasEffect(name) != true)
                    throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                        $"{Source}: rule {i + 1} ({rules[i].On}): no {(condition ? "condition" : "effect")} hook is named \"{name}\""));
        foreach (var rule in rules)
        {
            var r = rule;
            story.On(r.On, t => r.Run(story, t, hooks));
        }
    }

    /// <summary>The form of a name or kind: a namespace, a colon, then the rest.</summary>
    internal static void Check(string name, string what)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (!Namespaced(name)) throw new ArgumentException($"{what} is namespaced (module:name): \"{name}\"", nameof(name));
    }

    static bool Namespaced(string name)
    {
        int colon = name.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && colon < name.Length - 1 && !name.Any(char.IsWhiteSpace);
    }

    // ---- the rules as read --------------------------------------------------------------------------------------------

    enum Type : byte { Number, Word, Flag }

    enum From : byte { Literal, Trigger, State }

    readonly record struct Value(Type Type, From From, double Number, string? Word)
    {
        public double NumberOf(Story s, in Trigger t) => From switch
        {
            From.Literal => Number,
            From.Trigger => Word switch { "a" => t.A, "b" => t.B, "c" => t.C, _ => t.D },
            _ => s.Number(Word!),
        };

        public string WordOf(Story s, in Trigger t) => From switch
        {
            From.Literal => Word!,
            From.Trigger => t.Word ?? "",
            _ => s.Word(Word!) ?? "",
        };

        public bool FlagOf(Story s) => From == From.Literal ? Number != 0 : s.Flag(Word!);
    }

    enum Test : byte { Is, IsNot, Below, AtMost, Above, AtLeast }

    internal abstract class Condition
    {
        public abstract bool Holds(Story s, in Trigger t, StoryHooks? hooks);
        public virtual IEnumerable<string> Hooks() => [];
    }

    sealed class FlagIs(string name) : Condition
    {
        public override bool Holds(Story s, in Trigger t, StoryHooks? hooks) => s.Flag(name);
    }

    sealed class Has(string name) : Condition
    {
        public override bool Holds(Story s, in Trigger t, StoryHooks? hooks) => s.Has(name);
    }

    sealed class Not(Condition inner) : Condition
    {
        public override bool Holds(Story s, in Trigger t, StoryHooks? hooks) => !inner.Holds(s, t, hooks);
        public override IEnumerable<string> Hooks() => inner.Hooks();
    }

    sealed class Any(List<Condition> any) : Condition
    {
        public override bool Holds(Story s, in Trigger t, StoryHooks? hooks)
        {
            foreach (var c in any) if (c.Holds(s, t, hooks)) return true;
            return false;
        }

        public override IEnumerable<string> Hooks() => any.SelectMany(c => c.Hooks());
    }

    sealed class Compare(Value left, Test test, Value right) : Condition
    {
        public override bool Holds(Story s, in Trigger t, StoryHooks? hooks)
        {
            switch (left.Type)
            {
                case Type.Word:
                    bool same = string.Equals(left.WordOf(s, t), right.WordOf(s, t), StringComparison.Ordinal);
                    return test == Test.Is ? same : !same;
                case Type.Flag:
                    bool equal = left.FlagOf(s) == right.FlagOf(s);
                    return test == Test.Is ? equal : !equal;
                default:
                    double a = left.NumberOf(s, t), b = right.NumberOf(s, t);
                    return test switch
                    {
                        Test.Is => a == b,
                        Test.IsNot => a != b,
                        Test.Below => a < b,
                        Test.AtMost => a <= b,
                        Test.Above => a > b,
                        _ => a >= b,
                    };
            }
        }
    }

    sealed class HookTest(string name, StoryArgs args) : Condition
    {
        public string Name => name;
        public override bool Holds(Story s, in Trigger t, StoryHooks? hooks) => hooks!.Test(name, t, args);
        public override IEnumerable<string> Hooks() => [name];
    }

    internal abstract class Effect
    {
        public abstract void Run(Story s, in Trigger t, StoryHooks? hooks);
    }

    sealed class SetFlag(string name, Value to) : Effect
    {
        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => s.SetFlag(name, to.FlagOf(s));
    }

    sealed class SetNumber(string name, Value to) : Effect
    {
        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => s.SetNumber(name, to.NumberOf(s, t));
    }

    sealed class Add(string name, Value by) : Effect
    {
        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => s.SetNumber(name, s.Number(name) + by.NumberOf(s, t));
    }

    sealed class SetWord(string name, Value to) : Effect
    {
        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => s.SetWord(name, to.WordOf(s, t));
    }

    sealed class Clear(string name) : Effect
    {
        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => s.Clear(name);
    }

    enum Who : byte { Subject, Other, None }

    sealed class Raise(string kind, Value? word, Value?[] numbers, Who subject, Who other) : Effect
    {
        static EntityId Of(Who who, in Trigger t) => who switch { Who.Subject => t.Subject, Who.Other => t.Other, _ => EntityId.None };

        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => s.Raise(new Trigger(kind, t.Place)
        {
            Subject = Of(subject, t),
            Other = Of(other, t),
            Word = word?.WordOf(s, t),
            A = numbers[0]?.NumberOf(s, t) ?? 0,
            B = numbers[1]?.NumberOf(s, t) ?? 0,
            C = numbers[2]?.NumberOf(s, t) ?? 0,
            D = numbers[3]?.NumberOf(s, t) ?? 0,
        });
    }

    internal sealed class HookAct(string name, StoryArgs args) : Effect
    {
        public string Name => name;
        public override void Run(Story s, in Trigger t, StoryHooks? hooks) => hooks!.Act(name, t, args);
    }

    internal sealed class Rule(string on, List<Condition> conditions, List<Effect> effects)
    {
        public string On => on;

        public void Run(Story s, Trigger t, StoryHooks? hooks)
        {
            foreach (var c in conditions) if (!c.Holds(s, t, hooks)) return;
            foreach (var e in effects) e.Run(s, t, hooks);
        }

        /// <summary>Every hook it names, with whether it is a condition.</summary>
        public IEnumerable<(string Name, bool Condition)> Hooked() =>
            conditions.SelectMany(c => c.Hooks()).Select(n => (n, true))
                .Concat(effects.OfType<HookAct>().Select(e => (e.Name, false)));

        public IEnumerable<string> HookNames() => Hooked().Select(h => h.Name);
    }

    // ---- reading -------------------------------------------------------------------------------------------------------

    internal sealed class Reader(string module, string source)
    {
        public int Index;
        string on = "";

        /// <summary>Where in another kind of file the reader is (a conversation's event and step), used instead of a rule's number.</summary>
        public string? Where;

        public InvalidDataException Fail(string what) => new(Where is { } where
            ? $"{source}: {where}: {what}"
            : Index == 0
            ? $"{source}: {what}"
            : string.Create(CultureInfo.InvariantCulture, $"{source}: rule {Index}{(on.Length > 0 ? $" ({on})" : "")}: {what}"));

        /// <summary>Refuses a key of <paramref name="e"/> not among <paramref name="allowed"/>.</summary>
        public void Keys(JsonElement e, string what, params string[] allowed)
        {
            foreach (var p in e.EnumerateObject())
                if (Array.IndexOf(allowed, p.Name) < 0)
                    throw Fail($"{what} has no \"{p.Name}\" (it may have {string.Join(", ", allowed.Select(a => $"\"{a}\""))})");
        }

        internal string Name(JsonElement e, string what)
        {
            if (e.ValueKind != JsonValueKind.String || e.GetString() is not { } s || !Namespaced(s))
                throw Fail($"{what} is a namespaced name (module:name)");
            return s;
        }

        /// <summary>Checks a name this module may set, clear or raise: one in its own namespace.</summary>
        internal string Own(JsonElement e, string what)
        {
            string s = Name(e, what);
            if (!s.StartsWith(module + ":", StringComparison.Ordinal))
                throw Fail($"{what} \"{s}\" is another module's: a module's rules set, clear and raise only its own ({module}:...)");
            return s;
        }

        public Rule ReadRule(JsonElement r)
        {
            on = "";
            if (r.ValueKind != JsonValueKind.Object) throw Fail("a rule is an object with \"on\" and \"do\"");
            if (r.TryGetProperty("on", out var kind)) on = kind.ValueKind == JsonValueKind.String ? kind.GetString() ?? "" : "";
            Keys(r, "a rule", "on", "if", "do", "note");
            if (!r.TryGetProperty("on", out kind)) throw Fail("a rule says what it hears (\"on\")");
            string heard = Name(kind, "\"on\"");
            if (r.TryGetProperty("note", out var note) && note.ValueKind != JsonValueKind.String) throw Fail("\"note\" is a word");
            var conditions = new List<Condition>();
            if (r.TryGetProperty("if", out var ifs))
            {
                if (ifs.ValueKind != JsonValueKind.Array) throw Fail("\"if\" is a list of conditions");
                foreach (var c in ifs.EnumerateArray()) conditions.Add(ReadCondition(c));
            }
            if (!r.TryGetProperty("do", out var dos) || dos.ValueKind != JsonValueKind.Array || dos.GetArrayLength() == 0)
                throw Fail("a rule does something (\"do\", a list of effects)");
            var effects = new List<Effect>();
            foreach (var e in dos.EnumerateArray()) effects.Add(ReadEffect(e));
            return new Rule(heard, conditions, effects);
        }

        /// <summary>Reads the conditions under <paramref name="key"/> of <paramref name="e"/> (a list), or null when not given.</summary>
        internal StoryConditions? Conditions(JsonElement e, string key)
        {
            if (!e.TryGetProperty(key, out var list)) return null;
            if (list.ValueKind != JsonValueKind.Array) throw Fail($"\"{key}\" is a list of conditions");
            return new StoryConditions([.. list.EnumerateArray().Select(ReadCondition)]);
        }

        /// <summary>Reads the effects under <paramref name="key"/> of <paramref name="e"/> (a list), or null when not given.</summary>
        internal StoryEffects? Effects(JsonElement e, string key)
        {
            if (!e.TryGetProperty(key, out var list)) return null;
            if (list.ValueKind != JsonValueKind.Array) throw Fail($"\"{key}\" is a list of effects");
            return new StoryEffects([.. list.EnumerateArray().Select(ReadEffect)]);
        }

        static readonly string[] Tests = ["is", "isNot", "below", "atMost", "above", "atLeast"];

        internal Condition ReadCondition(JsonElement c)
        {
            if (c.ValueKind != JsonValueKind.Object) throw Fail("a condition is an object");
            if (c.TryGetProperty("flag", out var flag)) { Keys(c, "a flag condition", "flag"); return new FlagIs(Name(flag, "\"flag\"")); }
            if (c.TryGetProperty("has", out var has)) { Keys(c, "a has condition", "has"); return new Has(Name(has, "\"has\"")); }
            if (c.TryGetProperty("not", out var not)) { Keys(c, "a not condition", "not"); return new Not(ReadCondition(not)); }
            if (c.TryGetProperty("any", out var any))
            {
                Keys(c, "an any condition", "any");
                if (any.ValueKind != JsonValueKind.Array || any.GetArrayLength() == 0) throw Fail("\"any\" is a list of conditions");
                return new Any([.. any.EnumerateArray().Select(ReadCondition)]);
            }
            if (c.TryGetProperty("hook", out var hook))
            {
                Keys(c, "a hook condition", "hook", "args");
                return new HookTest(Name(hook, "a hook"), Args(c));
            }
            if (c.TryGetProperty("compare", out var compare))
            {
                Keys(c, "a compare condition", ["compare", .. Tests]);
                var given = Tests.Where(t => c.TryGetProperty(t, out _)).ToList();
                if (given.Count != 1) throw Fail($"a compare condition has one test of {string.Join(", ", Tests)}");
                var test = (Test)Array.IndexOf(Tests, given[0]);
                var left = ReadValue(compare, "\"compare\"");
                var right = ReadValue(c.GetProperty(given[0]), $"\"{given[0]}\"");
                if (left.Type != right.Type) throw Fail($"a compare condition compares two of one type (a {Of(left.Type)} and a {Of(right.Type)})");
                if (left.Type != Type.Number && test is not (Test.Is or Test.IsNot)) throw Fail($"\"{given[0]}\" compares numbers only");
                return new Compare(left, test, right);
            }
            throw Fail("a condition is one of flag, has, not, any, compare or hook");
        }

        static readonly string[] Verbs = ["setFlag", "setNumber", "add", "setWord", "clear", "raise", "hook"];

        internal Effect ReadEffect(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object) throw Fail("an effect is an object");
            var verbs = Verbs.Where(v => e.TryGetProperty(v, out _)).ToList();
            if (verbs.Count != 1) throw Fail($"an effect is one of {string.Join(", ", Verbs)}");
            var target = e.GetProperty(verbs[0]);
            switch (verbs[0])
            {
                case "setFlag":
                    Keys(e, "a setFlag effect", "setFlag", "to");
                    return new SetFlag(Own(target, "\"setFlag\""), Typed(e, "to", Type.Flag) ?? new Value(Type.Flag, From.Literal, 1, null));
                case "setNumber":
                    Keys(e, "a setNumber effect", "setNumber", "to");
                    return new SetNumber(Own(target, "\"setNumber\""), Typed(e, "to", Type.Number) ?? throw Fail("\"setNumber\" says what \"to\""));
                case "add":
                    Keys(e, "an add effect", "add", "by");
                    return new Add(Own(target, "\"add\""), Typed(e, "by", Type.Number) ?? new Value(Type.Number, From.Literal, 1, null));
                case "setWord":
                    Keys(e, "a setWord effect", "setWord", "to");
                    return new SetWord(Own(target, "\"setWord\""), Typed(e, "to", Type.Word) ?? throw Fail("\"setWord\" says what \"to\""));
                case "clear":
                    Keys(e, "a clear effect", "clear");
                    return new Clear(Own(target, "\"clear\""));
                case "raise":
                    Keys(e, "a raise effect", "raise", "word", "a", "b", "c", "d", "subject", "other");
                    return new Raise(Own(target, "\"raise\""), Typed(e, "word", Type.Word),
                        [Typed(e, "a", Type.Number), Typed(e, "b", Type.Number), Typed(e, "c", Type.Number), Typed(e, "d", Type.Number)],
                        WhoOf(e, "subject", Who.Subject), WhoOf(e, "other", Who.Other));
                default:
                    Keys(e, "a hook effect", "hook", "args");
                    return new HookAct(Name(target, "a hook"), Args(e));
            }
        }

        Who WhoOf(JsonElement e, string key, Who otherwise)
        {
            if (!e.TryGetProperty(key, out var v)) return otherwise;
            return v.ValueKind == JsonValueKind.String ? v.GetString() switch
            {
                "subject" => Who.Subject,
                "other" => Who.Other,
                "none" => Who.None,
                _ => throw Fail($"\"{key}\" is \"subject\", \"other\" or \"none\""),
            } : throw Fail($"\"{key}\" is \"subject\", \"other\" or \"none\"");
        }

        /// <summary>Reads a value under <paramref name="key"/> of the type expected there, or null when not given.</summary>
        Value? Typed(JsonElement e, string key, Type type)
        {
            if (!e.TryGetProperty(key, out var v)) return null;
            var value = ReadValue(v, $"\"{key}\"");
            if (value.Type != type) throw Fail($"\"{key}\" is a {Of(type)}, not a {Of(value.Type)}");
            return value;
        }

        static string Of(Type type) => type switch { Type.Number => "number", Type.Word => "word", _ => "yes or no" };

        Value ReadValue(JsonElement v, string what)
        {
            switch (v.ValueKind)
            {
                case JsonValueKind.Number:
                    double d = v.GetDouble();
                    if (!double.IsFinite(d)) throw Fail($"{what} is a finite number");
                    return new Value(Type.Number, From.Literal, d, null);
                case JsonValueKind.True: return new Value(Type.Flag, From.Literal, 1, null);
                case JsonValueKind.False: return new Value(Type.Flag, From.Literal, 0, null);
                case JsonValueKind.String: return new Value(Type.Word, From.Literal, 0, v.GetString()!);
                case JsonValueKind.Object:
                    var props = v.EnumerateObject().ToList();
                    if (props.Count == 1)
                    {
                        var p = props[0];
                        switch (p.Name)
                        {
                            case "trigger":
                                return p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() switch
                                {
                                    "a" or "b" or "c" or "d" => new Value(Type.Number, From.Trigger, 0, p.Value.GetString()),
                                    "word" => new Value(Type.Word, From.Trigger, 0, "word"),
                                    _ => throw Fail($"{what}: a trigger's value is \"a\", \"b\", \"c\", \"d\" or \"word\""),
                                } : throw Fail($"{what}: a trigger's value is \"a\", \"b\", \"c\", \"d\" or \"word\"");
                            case "number": return new Value(Type.Number, From.State, 0, Name(p.Value, what));
                            case "word": return new Value(Type.Word, From.State, 0, Name(p.Value, what));
                            case "flag": return new Value(Type.Flag, From.State, 0, Name(p.Value, what));
                        }
                    }
                    break;
            }
            throw Fail($"{what} is a number, a word, yes or no, or one of {{\"trigger\": ...}}, {{\"number\": name}}, {{\"word\": name}}, {{\"flag\": name}}");
        }

        StoryArgs Args(JsonElement e)
        {
            if (!e.TryGetProperty("args", out var args)) return StoryArgs.None;
            if (args.ValueKind != JsonValueKind.Object) throw Fail("\"args\" is an object of words, numbers and yes or no");
            var values = new SortedDictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in args.EnumerateObject())
                values[p.Name] = p.Value.ValueKind switch
                {
                    JsonValueKind.String => p.Value.GetString()!,
                    JsonValueKind.Number when double.IsFinite(p.Value.GetDouble()) => p.Value.GetDouble(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    _ => throw Fail($"the argument \"{p.Name}\" is a word, a finite number or yes or no"),
                };
            return new StoryArgs(values);
        }
    }
}

/// <summary>
/// Conditions in the story rules' vocabulary, read from another kind of file (a conversation's step: <see cref="DialogueFile"/>).
/// They hold when every one holds, checked in order.
/// </summary>
public sealed class StoryConditions
{
    readonly List<StoryRules.Condition> conditions;

    internal StoryConditions(List<StoryRules.Condition> conditions) => this.conditions = conditions;

    /// <summary>How many there are.</summary>
    public int Count => conditions.Count;

    /// <summary>The condition hooks they name, each once, in order.</summary>
    public IReadOnlyList<string> Hooks => [.. conditions.SelectMany(c => c.Hooks()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Returns whether every condition holds, given <paramref name="trigger"/> (its values), the story's state and <paramref name="hooks"/>.</summary>
    public bool Holds(Story story, in Trigger trigger, StoryHooks? hooks)
    {
        ArgumentNullException.ThrowIfNull(story);
        foreach (var c in conditions) if (!c.Holds(story, trigger, hooks)) return false;
        return true;
    }
}

/// <summary>
/// Effects in the story rules' vocabulary, read from another kind of file (a conversation's step: <see cref="DialogueFile"/>) and
/// carried out in order. A module's effects set, clear and raise only its own names, as its rules do.
/// </summary>
public sealed class StoryEffects
{
    readonly List<StoryRules.Effect> effects;

    internal StoryEffects(List<StoryRules.Effect> effects) => this.effects = effects;

    /// <summary>How many there are.</summary>
    public int Count => effects.Count;

    /// <summary>The effect hooks they name, each once, in order.</summary>
    public IReadOnlyList<string> Hooks => [.. effects.OfType<StoryRules.HookAct>().Select(h => h.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Carries out every effect in order, for <paramref name="trigger"/> (its place and values), using <paramref name="hooks"/>.</summary>
    public void Run(Story story, in Trigger trigger, StoryHooks? hooks)
    {
        ArgumentNullException.ThrowIfNull(story);
        foreach (var e in effects) e.Run(story, trigger, hooks);
    }
}
