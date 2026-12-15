// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>The kind of one step in a conversation (<see cref="DialogueStep"/>).</summary>
public enum DialogueStepKind
{
    /// <summary>Someone speaks a line: its text and its speaker's role.</summary>
    Line,

    /// <summary>A reply the player can give that continues to another event (<see cref="DialogueStep.Target"/>).</summary>
    ReplyGoto,

    /// <summary>A reply the player can give that ends the conversation with a code (<see cref="DialogueStep.Code"/>).</summary>
    ReplyEnd,

    /// <summary>Continues to another event immediately, with nothing said (<see cref="DialogueStep.Target"/>).</summary>
    Jump,

    /// <summary>A moment of silence (<see cref="DialogueStep.PauseMs"/>), reported to the story as a step with no speaker.</summary>
    Pause,
}

/// <summary>
/// One step of a conversation's event. Which fields a step uses depends on its <see cref="Kind"/>: a line uses <see cref="Text"/>,
/// <see cref="Speaker"/>, <see cref="Flags"/> and <see cref="ExtraMs"/>; a reply uses its text, flags, extra time and either
/// <see cref="Target"/> or <see cref="Code"/>; a jump uses its target; a pause uses <see cref="PauseMs"/>.
/// </summary>
/// <param name="Kind">The kind of step, which decides which of its other fields it uses.</param>
public sealed record DialogueStep(DialogueStepKind Kind)
{
    /// <summary>A line's or reply's text: an id in the strings, not the words themselves.</summary>
    public string Text { get; init; } = "";

    /// <summary>A line's speaker: a role the module's rules map to whoever says it (<see cref="IDialogueRules.Speaker"/>).</summary>
    public string Speaker { get; init; } = "";

    /// <summary>A line's or reply's flags, for the module's own use (the Classic game's carry the voice's loudness).</summary>
    public int Flags { get; init; }

    /// <summary>Extra milliseconds a line or reply adds to its own length.</summary>
    public int ExtraMs { get; init; }

    /// <summary>The index of the event a <see cref="DialogueStepKind.ReplyGoto"/> or a <see cref="DialogueStepKind.Jump"/> goes to.</summary>
    public int Target { get; init; }

    /// <summary>The code a <see cref="DialogueStepKind.ReplyEnd"/> ends the conversation with.</summary>
    public int Code { get; init; }

    /// <summary>A <see cref="DialogueStepKind.Pause"/>'s length, in milliseconds.</summary>
    public int PauseMs { get; init; }

    /// <summary>Whether it is a reply (either kind).</summary>
    public bool IsReply => Kind is DialogueStepKind.ReplyGoto or DialogueStepKind.ReplyEnd;

    /// <summary>
    /// What must hold for a line to be spoken or a reply to be offered (in the platform's own files: <see cref="DialogueFile"/>). A step
    /// whose conditions fail is skipped. None means always.
    /// </summary>
    public StoryConditions? If { get; init; }

    /// <summary>What a line does when it is spoken, or a reply when it is picked (in the platform's own files). None means nothing.</summary>
    public StoryEffects? Do { get; init; }
}

/// <summary>One event of a conversation: a name and its steps, played in order.</summary>
/// <param name="Name">Its name, used by the conversation's start and by jumps.</param>
/// <param name="Steps">Its steps, in the order they are played.</param>
public sealed record DialogueEvent(string Name, IReadOnlyList<DialogueStep> Steps);

/// <summary>
/// A conversation (the platform's model): named events, each a sequence of steps (<see cref="DialogueStep"/>). It begins at the first
/// event. An event's steps play in order: a line is spoken, a reply is added to the replies on offer, a jump goes to another event,
/// a pause waits. An event ends the conversation unless its last step is a reply; in that case the conversation waits for the
/// player to pick one, and the pick either goes to its event or ends the conversation with its code. Events never fall through to
/// the next one. A module reads its own files into this model (the Classic game its <c>.nco</c> files; other games the platform's
/// own format).
/// </summary>
public sealed class DialogueGraph
{
    /// <summary>
    /// Creates a conversation named <paramref name="name"/> from <paramref name="events"/>. Throws an <see cref="InvalidDataException"/>
    /// when it has no events, or a jump or reply goes to an event it doesn't have.
    /// </summary>
    public DialogueGraph(string name, IReadOnlyList<DialogueEvent> events)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(events);
        if (events.Count == 0) throw new InvalidDataException($"the conversation \"{name}\" has no event");
        for (int e = 0; e < events.Count; e++)
            for (int s = 0; s < events[e].Steps.Count; s++)
                if (events[e].Steps[s] is { Kind: DialogueStepKind.ReplyGoto or DialogueStepKind.Jump } to && (to.Target < 0 || to.Target >= events.Count))
                    throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                        $"the conversation \"{name}\": event {e} ({events[e].Name}), step {s} goes to event {to.Target}, which it does not have"));
        Name = name;
        Events = events;
    }

    /// <summary>Its name, which a save stores so it can be found again (<see cref="Dialogue.Graphs"/>).</summary>
    public string Name { get; }

    /// <summary>Its events; the conversation begins at the first.</summary>
    public IReadOnlyList<DialogueEvent> Events { get; }

    /// <summary>The story hooks named by its steps' conditions and effects (<see cref="Dialogue.Hooks"/> must have them), each once, in order.</summary>
    public IReadOnlyList<string> Hooks => [.. Named().Select(h => h.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    internal IEnumerable<(string Name, bool Condition)> Named() => Events.SelectMany(e => e.Steps).SelectMany(s =>
        (s.If?.Hooks ?? []).Select(n => (n, true)).Concat((s.Do?.Hooks ?? []).Select(n => (n, false))));

    /// <summary>Returns the index of the event named <paramref name="name"/> (case-insensitive), or −1.</summary>
    public int IndexOf(string name)
    {
        for (int i = 0; i < Events.Count; i++)
            if (string.Equals(Events[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
}

/// <summary>A reply on offer (<see cref="DialogueRun.Offered"/>): its step, where it was offered, and how long it takes once picked.</summary>
/// <param name="Step">The reply's step.</param>
/// <param name="Event">The event it was offered in (its index in the graph's events).</param>
/// <param name="StepIndex">Its index among that event's steps.</param>
/// <param name="SpokenMs">How long it takes once picked, in milliseconds.</param>
public readonly record struct DialogueOffer(DialogueStep Step, int Event, int StepIndex, int SpokenMs);

/// <summary>
/// A conversation in progress in a place (<see cref="Dialogue.In"/>): where it is, when its next step is due, the replies on offer
/// and whether it is waiting for a pick. Its state is part of the world (digested and saved), so a game can be saved in the middle
/// of a conversation. Only the <see cref="Dialogue"/> service changes it.
/// </summary>
public sealed class DialogueRun
{
    internal readonly List<DialogueOffer> offers = [];
    internal readonly SortedDictionary<string, EntityId> cast = new(StringComparer.Ordinal);

    internal DialogueRun(PlaceId place, DialogueGraph graph, int id, int flags)
    {
        Place = place;
        Graph = graph;
        Id = id;
        Flags = flags;
    }

    /// <summary>The place it is happening in (one conversation per place).</summary>
    public PlaceId Place { get; }

    /// <summary>The conversation.</summary>
    public DialogueGraph Graph { get; }

    /// <summary>The number its starter gave, carried by every trigger it raises (in the Classic game, the starter's GUID).</summary>
    public int Id { get; }

    /// <summary>The flags its starter gave, for the module's own use (by its rules and presentation).</summary>
    public int Flags { get; }

    /// <summary>The event being played; −1 before the first step.</summary>
    public int Event { get; internal set; } = -1;

    /// <summary>The step within that event; −1 before its first step.</summary>
    public int Step { get; internal set; } = -1;

    /// <summary>When its next step is due (in the module's milliseconds); 0 once it has ended.</summary>
    public long NextAt { get; internal set; }

    /// <summary>The code it ends with: the code of a <see cref="DialogueStepKind.ReplyEnd"/>, or else 0.</summary>
    public int ReturnCode { get; internal set; }

    /// <summary>Whether it is waiting for the player to pick a reply.</summary>
    public bool Waiting { get; internal set; }

    /// <summary>Whether a reply has been picked (or a final line spoken) for the next step to act on.</summary>
    public bool Picked { get; internal set; }

    /// <summary>Whether the next thing it acts on is an ending rather than another event.</summary>
    public bool Returning { get; internal set; }

    /// <summary>Whether it is still in progress.</summary>
    public bool Running { get; internal set; }

    /// <summary>Whoever is speaking now, or none.</summary>
    public EntityId Speaking { get; internal set; } = EntityId.None;

    /// <summary>The replies on offer, in the order they were reached.</summary>
    public IReadOnlyList<DialogueOffer> Offered => offers;

    /// <summary>The roles its starter bound (<see cref="Dialogue.Start"/>), each to an entity.</summary>
    public IReadOnlyDictionary<string, EntityId> Cast => cast;

    /// <summary>The step being played, or null before the first.</summary>
    public DialogueStep? Current => Event >= 0 && Step >= 0 && Step < Graph.Events[Event].Steps.Count ? Graph.Events[Event].Steps[Step] : null;

    /// <summary>The module's own object for it (used by its presentation); never saved or digested.</summary>
    public object? Tag { get; set; }
}

/// <summary>How a conversation stopped (<see cref="IDialogueRules.Closed"/>).</summary>
public enum DialogueClose
{
    /// <summary>It reached its end: its last line was heard, or a reply that ends it was picked.</summary>
    Finished,

    /// <summary>It was aborted (<see cref="Dialogue.Abort"/>), and the story is told.</summary>
    Aborted,

    /// <summary>It was stopped without telling the story (<see cref="Dialogue.End"/>, or another conversation started in its place).</summary>
    Stopped,

    /// <summary>Its place went away (<see cref="Dialogue.Abandon"/>), and the story is told it was aborted.</summary>
    Abandoned,
}

/// <summary>
/// A module's rules for its conversations (the platform's dialogue interface): who a speaker is, what a step does and how long it
/// takes, and what beginning and ending do. This is where a module attaches its presentation (the words on screen, the voices, the
/// speakers' motions); the order and timing of the steps belong to the <see cref="Dialogue"/> service. A world without its own rules
/// gets <see cref="DialogueRules"/>.
/// </summary>
public interface IDialogueRules
{
    /// <summary>Returns who speaks <paramref name="line"/> (none when nobody is bound to its role).</summary>
    EntityId Speaker(DialogueRun run, DialogueStep line);

    /// <summary>Returns who gives the player's replies.</summary>
    EntityId Player(DialogueRun run);

    /// <summary>Called when the conversation begins (before its first step).</summary>
    void Began(DialogueRun run);

    /// <summary>Called when <paramref name="speaker"/> speaks <paramref name="line"/>; does what that does and returns how long it takes (milliseconds).</summary>
    int Say(DialogueRun run, DialogueStep line, EntityId speaker);

    /// <summary>
    /// Called when <paramref name="reply"/> is offered; does what that does and returns how long the offering step takes and how long
    /// the reply takes once picked (milliseconds).
    /// </summary>
    (int StepMs, int SpokenMs) Offer(DialogueRun run, DialogueStep reply);

    /// <summary>Called when the player picks the reply on offer at <paramref name="index"/> (before the conversation moves on).</summary>
    void Picked(DialogueRun run, int index);

    /// <summary>Called when the line being spoken is skipped (<see cref="Dialogue.Skip"/>).</summary>
    void Skipped(DialogueRun run);

    /// <summary>Called when the conversation has stopped, <paramref name="how"/> (it is already over when this runs; the story, if told, is told afterwards).</summary>
    void Closed(DialogueRun run, DialogueClose how);
}

/// <summary>
/// The platform's own dialogue rules: a speaker is the entity the starter bound to the line's role, and the player is the one bound
/// to <see cref="PlayerRole"/>. A line takes <see cref="LineMs"/> (or what <see cref="Length"/> returns) plus its extra time; offering
/// a reply takes <see cref="OfferMs"/>, and a picked reply takes <see cref="ReplyMs"/> plus its extra time. Nothing is shown: a
/// module displays a conversation on its own screen by reading the run.
/// </summary>
[Preview]
public class DialogueRules : IDialogueRules
{
    /// <summary>The role the player's replies are given under.</summary>
    public const string PlayerRole = "player";

    /// <summary>A line's length by default.</summary>
    public int LineMs { get; init; } = 3000;

    /// <summary>How long offering a reply takes, so replies appear one after another.</summary>
    public int OfferMs { get; init; } = 50;

    /// <summary>A picked reply's length by default.</summary>
    public int ReplyMs { get; init; } = 1500;

    /// <summary>A step's length as the module works it out (from its voices or its words), or null for the defaults.</summary>
    public Func<DialogueStep, int?>? Length { get; init; }

    /// <inheritdoc/>
    public virtual EntityId Speaker(DialogueRun run, DialogueStep line) =>
        run.Cast.TryGetValue(line.Speaker, out var who) ? who : EntityId.None;

    /// <inheritdoc/>
    public virtual EntityId Player(DialogueRun run) => run.Cast.TryGetValue(PlayerRole, out var who) ? who : EntityId.None;

    /// <inheritdoc/>
    public virtual void Began(DialogueRun run) { }

    /// <inheritdoc/>
    public virtual int Say(DialogueRun run, DialogueStep line, EntityId speaker) => (Length?.Invoke(line) ?? LineMs) + line.ExtraMs;

    /// <inheritdoc/>
    public virtual (int StepMs, int SpokenMs) Offer(DialogueRun run, DialogueStep reply) => (OfferMs, (Length?.Invoke(reply) ?? ReplyMs) + reply.ExtraMs);

    /// <inheritdoc/>
    public virtual void Picked(DialogueRun run, int index) { }

    /// <inheritdoc/>
    public virtual void Skipped(DialogueRun run) { }

    /// <inheritdoc/>
    public virtual void Closed(DialogueRun run, DialogueClose how) { }
}

/// <summary>
/// The platform's dialogue: conversations in progress, one per place, stepped on the module's clock, telling the story as they go.
/// A module starts one (<see cref="Start"/>) with a conversation, the number every trigger will carry, its flags and the roles it
/// binds. It steps conversations as its time passes (<see cref="Step(long)"/>) and passes on the player's pick (<see cref="Pick"/>),
/// a skip (<see cref="Skip"/>), an abort (<see cref="Abort"/>), a silent stop (<see cref="End"/>) and the loss of its place
/// (<see cref="Abandon"/>). Starting a conversation where one is already in progress stops the first without telling the story.
/// <para><b>The story is told immediately</b>, inside the place's scope (<see cref="Story.Raise"/>): <see cref="Started"/> (word: the
/// conversation's name; a: the number); <see cref="StepReached"/> for every line, reply and pause as it is reached (a: the number,
/// b: the event, c: the step, d: its length; subject: the speaker, none for a pause); <see cref="Chosen"/> when a reply is picked
/// (a: the number, b: the event after the pick, c: the reply's index, d: its length; subject: the player); and <see cref="Ended"/>
/// once, when it finishes, is aborted or loses its place (a: the number, b: 1 when aborted, c: the code). A handler can start the
/// next conversation right away.</para>
/// <para>How a step looks and how long it lasts are up to the module (<see cref="Rules"/>). Conversations are saved with the world
/// and are part of its digest; a save names each conversation, which <see cref="Graphs"/> finds again on load.</para>
/// </summary>
public sealed class Dialogue(Story story) : IDigestedService, IKeptState
{
    /// <summary>The kind raised when a conversation begins.</summary>
    public const string Started = "platform:dialogue.started";

    /// <summary>The kind raised for every line, reply and pause when it is reached.</summary>
    public const string StepReached = "platform:dialogue.step";

    /// <summary>The kind raised when the player picks a reply.</summary>
    public const string Chosen = "platform:dialogue.chosen";

    /// <summary>The kind raised once when a conversation finishes, is aborted or loses its place.</summary>
    public const string Ended = "platform:dialogue.ended";

    readonly SortedDictionary<uint, DialogueRun> running = [];

    /// <summary>The module's rules (<see cref="DialogueRules"/> until it sets its own).</summary>
    public IDialogueRules Rules { get; set; } = new DialogueRules();

    /// <summary>Finds a conversation again by name on load (from the module's own files); returns null when a save names one it can't find.</summary>
    public Func<string, DialogueGraph?>? Graphs { get; set; }

    /// <summary>The module's story hooks, for the conditions and effects its conversations' steps name.</summary>
    public StoryHooks? Hooks { get; set; }

    /// <summary>Returns the conversation in progress in <paramref name="place"/>, or null.</summary>
    public DialogueRun? In(PlaceId place) => running.TryGetValue(place.Number, out var r) ? r : null;

    /// <summary>The places with a conversation in progress now, in order.</summary>
    public IReadOnlyList<PlaceId> Places => [.. running.Keys.Select(n => new PlaceId(n))];

    /// <summary>
    /// Starts <paramref name="graph"/> in <paramref name="place"/> at <paramref name="now"/>. Any conversation already in progress there
    /// is stopped first, without telling its story. The roles in <paramref name="cast"/> are bound and <paramref name="tag"/> is attached
    /// (for the module's presentation, <see cref="DialogueRun.Tag"/>); then the rules' <see cref="IDialogueRules.Began"/> runs and
    /// <see cref="Started"/> is raised. Its first step is due immediately (at the next <see cref="Step(long)"/> at or after
    /// <paramref name="now"/>).
    /// </summary>
    public DialogueRun Start(PlaceId place, DialogueGraph graph, int id, int flags, long now, IReadOnlyDictionary<string, EntityId>? cast = null,
                             object? tag = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        foreach (var (name, condition) in graph.Named())
            if (condition ? Hooks?.HasCondition(name) != true : Hooks?.HasEffect(name) != true)
                throw new InvalidOperationException($"the conversation \"{graph.Name}\" names the {(condition ? "condition" : "effect")} hook \"{name}\", which the dialogue's hooks do not have");
        if (running.TryGetValue(place.Number, out var old) && old.Running) Close(old, DialogueClose.Stopped);
        var run = new DialogueRun(place, graph, id, flags) { Tag = tag };
        if (cast is not null) foreach (var (role, who) in cast) run.cast[role] = who;
        running[place.Number] = run;
        Rules.Began(run);
        run.Running = true;
        // Never 0: 0 means "not running", and a clock may well read 0 when the first conversation starts.
        run.NextAt = Math.Max(1, now);
        story.Raise(new Trigger(Started, place) { Word = graph.Name, A = id });
        return run;
    }

    /// <summary>Steps every conversation whose next step is due at <paramref name="now"/>, in place order. Returns how many moved.</summary>
    public int Step(long now)
    {
        int moved = 0;
        foreach (var place in running.Keys.ToArray())
            if (Step(new PlaceId(place), now)) moved++;
        return moved;
    }

    /// <summary>
    /// Takes one step of the conversation in <paramref name="place"/>, if one is due at <paramref name="now"/>. A conversation that ends
    /// there is removed (unless the story started another there meanwhile). Returns whether it moved.
    /// </summary>
    public bool Step(PlaceId place, long now)
    {
        if (!running.TryGetValue(place.Number, out var run)) return false;
        bool moved = Tick(run, now);
        if (!run.Running && running.TryGetValue(place.Number, out var still) && ReferenceEquals(still, run)) running.Remove(place.Number);
        return moved;
    }

    bool Tick(DialogueRun run, long now)
    {
        if (!run.Running || run.NextAt == 0 || now < run.NextAt) return false;

        if (run.Picked)
        {
            bool ends = run.Returning;
            run.Waiting = false;
            run.Picked = false;
            if (ends) { run.Returning = false; Finish(run, aborted: false); return true; }
        }
        if (run.Waiting) return false;

        if (run.Event == -1)
        {
            run.offers.Clear();
            run.Event = 0;
            run.Step = 0;
        }
        else
        {
            int was = run.Step;
            run.Step = was + 1;
            if (run.Graph.Events[run.Event].Steps.Count <= was + 1) { Finish(run, aborted: false); return true; }
        }
        var steps = run.Graph.Events[run.Event].Steps;
        if (run.Step >= steps.Count) { Finish(run, aborted: false); return true; }     // an event with no steps

        var step = steps[run.Step];
        switch (step.Kind)
        {
            case DialogueStepKind.Jump:
                run.Event = step.Target;
                run.Step = -1;
                run.offers.Clear();
                run.NextAt = now + 1;
                return true;

            case DialogueStepKind.Pause:
                run.NextAt = now + step.PauseMs;
                Reached(run, step.PauseMs, EntityId.None);
                return true;
        }

        EntityId who = step.Kind == DialogueStepKind.Line ? Rules.Speaker(run, step) : Rules.Player(run);
        var here = new Trigger(StepReached, run.Place) { Subject = who, A = run.Id, B = run.Event, C = run.Step };
        if (step.If is { } cond && !cond.Holds(story, here, Hooks))
        {
            // Skipped: nothing spoken or offered. At the end of its event this ends the conversation, unless replies are on offer.
            if (run.Step < steps.Count - 1) { run.NextAt = now + 1; return true; }
            if (run.offers.Count > 0) { run.Waiting = true; return true; }
            Finish(run, aborted: false);
            return true;
        }
        int ms;
        if (step.Kind == DialogueStepKind.Line)
        {
            run.Speaking = who;
            ms = Rules.Say(run, step, who);
            step.Do?.Run(story, here with { D = ms }, Hooks);
        }
        else
        {
            var (stepMs, spokenMs) = Rules.Offer(run, step);
            run.offers.Add(new DialogueOffer(step, run.Event, run.Step, spokenMs));
            ms = stepMs;
        }

        if (run.Step < steps.Count - 1)
        {
            run.NextAt = now + ms;
            Reached(run, ms, who);
            return true;
        }
        if (step.IsReply)
        {
            // The event's last step offered a reply: wait for the player to pick one.
            run.Waiting = true;
            Reached(run, ms, who);
            return true;
        }
        // A line that is last in its event ends the conversation once it has been heard.
        run.Returning = true;
        run.Picked = true;
        run.NextAt = now + ms;
        Reached(run, ms, who);
        return true;
    }

    void Reached(DialogueRun run, int ms, EntityId who) =>
        story.Raise(new Trigger(StepReached, run.Place) { Subject = who, A = run.Id, B = run.Event, C = run.Step, D = ms });

    /// <summary>
    /// The player picks the reply on offer at <paramref name="index"/> in <paramref name="place"/> at <paramref name="now"/>. The rules'
    /// <see cref="IDialogueRules.Picked"/> runs, then the conversation continues to the reply's event (or will end with its code once the
    /// reply is heard), and <see cref="Chosen"/> is raised. Returns false unless it is waiting for a pick and the index is on offer.
    /// </summary>
    public bool Pick(PlaceId place, int index, long now)
    {
        if (In(place) is not { } run || !run.Waiting || run.Picked || index < 0 || index >= run.offers.Count) return false;
        var offer = run.offers[index];
        Rules.Picked(run, index);
        var player = Rules.Player(run);
        run.Speaking = player;
        if (offer.Step.Kind == DialogueStepKind.ReplyGoto)
        {
            run.Event = offer.Step.Target;
            run.Step = -1;
            run.offers.Clear();
            run.Returning = false;
        }
        else
        {
            run.ReturnCode = offer.Step.Code;
            run.Returning = true;
        }
        run.NextAt = now + offer.SpokenMs;
        run.Picked = true;
        // The event after the pick: a reply that continues reports the event it goes to.
        var chosen = new Trigger(Chosen, place) { Subject = player, A = run.Id, B = run.Event, C = index, D = offer.SpokenMs };
        offer.Step.Do?.Run(story, chosen, Hooks);
        story.Raise(chosen);
        return true;
    }

    /// <summary>Skips the line being spoken in <paramref name="place"/>: the rules' <see cref="IDialogueRules.Skipped"/> runs and the next step is due immediately. Returns false when no conversation is in progress there.</summary>
    public bool Skip(PlaceId place, long now)
    {
        if (In(place) is not { Running: true } run) return false;
        Rules.Skipped(run);
        run.NextAt = now + 1;
        return true;
    }

    /// <summary>Aborts the conversation in <paramref name="place"/>: it is closed and <see cref="Ended"/> is raised as aborted. Returns false when no conversation is in progress there.</summary>
    public bool Abort(PlaceId place)
    {
        if (In(place) is not { Running: true } run) return false;
        Finish(run, aborted: true);
        if (running.TryGetValue(place.Number, out var still) && ReferenceEquals(still, run)) running.Remove(place.Number);
        return true;
    }

    /// <summary>Stops the conversation in <paramref name="place"/> without telling the story. Returns false when no conversation is in progress there.</summary>
    public bool End(PlaceId place)
    {
        if (In(place) is not { } run) return false;
        Close(run, DialogueClose.Stopped);
        running.Remove(place.Number);
        return true;
    }

    /// <summary>
    /// Called when <paramref name="place"/> goes away under its conversation: the conversation is closed, <see cref="Ended"/> is raised as
    /// aborted, and the place's conversation is removed afterwards (whatever the story did meanwhile). Returns false when no
    /// conversation is in progress there.
    /// </summary>
    public bool Abandon(PlaceId place)
    {
        if (In(place) is not { } run) return false;
        if (run.Running)
        {
            Close(run, DialogueClose.Abandoned);
            story.Raise(new Trigger(Ended, place) { A = run.Id, B = 1, C = run.ReturnCode });
        }
        running.Remove(place.Number);
        return true;
    }

    void Finish(DialogueRun run, bool aborted)
    {
        Close(run, aborted ? DialogueClose.Aborted : DialogueClose.Finished);
        story.Raise(new Trigger(Ended, run.Place) { A = run.Id, B = aborted ? 1 : 0, C = run.ReturnCode });
    }

    void Close(DialogueRun run, DialogueClose how)
    {
        if (!run.Running) return;
        // Mark it over before the rules are told it closed, so anything they do sees it as over.
        run.Speaking = EntityId.None;
        run.Waiting = run.Picked = run.Returning = false;
        run.Running = false;
        run.NextAt = 0;
        Rules.Closed(run, how);
    }

    // ---- saved and digested --------------------------------------------------------------------------------------------

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(running.Count);
        foreach (var (place, r) in running)
        {
            hash.Add((int)place);
            hash.Add(r.Graph.Name.Length);
            hash.Add(r.Graph.Name);
            hash.Add(r.Id);
            hash.Add(r.Flags);
            hash.Add(r.Event);
            hash.Add(r.Step);
            hash.Add(r.NextAt);
            hash.Add(r.ReturnCode);
            hash.Add((r.Waiting ? 1 : 0) | (r.Picked ? 2 : 0) | (r.Returning ? 4 : 0) | (r.Running ? 8 : 0));
            hash.Add(r.Speaking.Index);
            hash.Add(r.Speaking.Generation);
            hash.Add(r.offers.Count);
            foreach (var o in r.offers) { hash.Add(o.Event); hash.Add(o.StepIndex); hash.Add(o.SpokenMs); }
            hash.Add(r.cast.Count);
            foreach (var (role, who) in r.cast) { hash.Add(role.Length); hash.Add(role); hash.Add(who.Index); hash.Add(who.Generation); }
        }
    }

    JsonNode IKeptState.Keep() => new JsonArray([.. running.Select(kv =>
    {
        var r = kv.Value;
        return (JsonNode)new JsonObject
        {
            ["place"] = kv.Key,
            ["conversation"] = r.Graph.Name,
            ["id"] = r.Id,
            ["flags"] = r.Flags,
            ["event"] = r.Event,
            ["step"] = r.Step,
            ["nextAt"] = r.NextAt,
            ["code"] = r.ReturnCode,
            ["waiting"] = r.Waiting,
            ["picked"] = r.Picked,
            ["returning"] = r.Returning,
            ["running"] = r.Running,
            ["speaking"] = new JsonArray(r.Speaking.Index, r.Speaking.Generation),
            ["offered"] = new JsonArray([.. r.offers.Select(o => (JsonNode)new JsonArray(o.Event, o.StepIndex, o.SpokenMs))]),
            ["cast"] = new JsonObject(r.cast.Select(c => KeyValuePair.Create(c.Key, (JsonNode?)new JsonArray(c.Value.Index, c.Value.Generation)))),
        };
    })]);

    void IKeptState.Restore(JsonNode kept)
    {
        running.Clear();
        foreach (var node in kept.AsArray())
        {
            var o = node!.AsObject();
            uint place = o["place"]!.GetValue<uint>();
            string name = o["conversation"]!.GetValue<string>();
            var graph = Graphs?.Invoke(name)
                ?? throw new InvalidDataException($"the save's conversation \"{name}\" is not one this game has");
            var r = new DialogueRun(new PlaceId(place), graph, o["id"]!.GetValue<int>(), o["flags"]!.GetValue<int>())
            {
                Event = o["event"]!.GetValue<int>(),
                Step = o["step"]!.GetValue<int>(),
                NextAt = o["nextAt"]!.GetValue<long>(),
                ReturnCode = o["code"]!.GetValue<int>(),
                Waiting = o["waiting"]!.GetValue<bool>(),
                Picked = o["picked"]!.GetValue<bool>(),
                Returning = o["returning"]!.GetValue<bool>(),
                Running = o["running"]!.GetValue<bool>(),
                Speaking = Entity(o["speaking"]!),
            };
            if (r.Event >= graph.Events.Count)
                throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"the save's conversation \"{name}\" is at event {r.Event}, which it does not have"));
            foreach (var e in o["offered"]!.AsArray())
            {
                var a = e!.AsArray();
                int ev = a[0]!.GetValue<int>(), st = a[1]!.GetValue<int>();
                if (ev < 0 || ev >= graph.Events.Count || st < 0 || st >= graph.Events[ev].Steps.Count || !graph.Events[ev].Steps[st].IsReply)
                    throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"the save's conversation \"{name}\" offers a reply at event {ev}, step {st}, which is none"));
                r.offers.Add(new DialogueOffer(graph.Events[ev].Steps[st], ev, st, a[2]!.GetValue<int>()));
            }
            foreach (var (role, who) in o["cast"]!.AsObject()) r.cast[role] = Entity(who!);
            running[place] = r;
        }

        static EntityId Entity(JsonNode n) => new(n[0]!.GetValue<int>(), n[1]!.GetValue<int>());
    }
}
