// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's conversations in the platform's dialogue: its `.nco` read into the model, and its rules (1.1's timing,
// speakers by cast list, its subtitles, voices and motions) as the dialogue's slot.
using Vitomir.Engine.World;
using Vitomir.Formats;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Rpg;

/// <summary>
/// 1.1's conversation read into the platform's model (<see cref="DialogueGraph"/>), step for step: a <c>LINE:</c> a line, an
/// <c>ANSWERGOTO:</c> a reply that goes on, an <c>ANSWERRETURN:</c> a reply that ends with its code, a <c>JUMP:</c> a jump, a
/// <c>DELAY:</c> a pause. Every index is the file's, so the step the dialogue is at is the file's step. A target that names no event
/// goes to event 0, as 1.1 resolves it (no shipped one does).
/// </summary>
public static class NcoDialogue
{
    /// <summary>The model of <paramref name="talk"/>, named <paramref name="name"/> (its file's and its own, for a person to read).</summary>
    public static DialogueGraph Graph(NcoConversation talk, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(talk);
        int Index(string target)
        {
            for (int i = 0; i < talk.Events.Count; i++)
                if (string.Equals(talk.Events[i].Name, target, StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }
        var events = talk.Events.Select(e => new DialogueEvent(e.Name, [.. e.Steps.Select(s => s.Kind switch
        {
            NcoStep.Line => new DialogueStep(DialogueStepKind.Line) { Text = s.Id, Speaker = s.Speaker, Flags = s.Flags, ExtraMs = s.ExtraMs },
            NcoStep.AnswerGoto => new DialogueStep(DialogueStepKind.ReplyGoto) { Text = s.Id, Flags = s.Flags, ExtraMs = s.ExtraMs, Target = Index(s.Event) },
            NcoStep.AnswerReturn => new DialogueStep(DialogueStepKind.ReplyEnd) { Text = s.Id, Flags = s.Flags, ExtraMs = s.ExtraMs, Code = s.Code },
            NcoStep.Jump => new DialogueStep(DialogueStepKind.Jump) { Target = Index(s.Event) },
            _ => new DialogueStep(DialogueStepKind.Pause) { PauseMs = s.Pause },
        })])).ToList();
        return new DialogueGraph(name ?? talk.Name, events);
    }
}

/// <summary>
/// The Classic game's dialogue rules (the dialogue's slot, <see cref="IDialogueRules"/>): a conversation's
/// <see cref="Conversation"/> (the run's <see cref="DialogueRun.Tag"/>) is its presentation, and these are 1.1's rules for it: a
/// speaker is whoever answers to the cast name in the conversation's cast (<see cref="Conversation.Find"/>), the replies the party
/// leader's; a line lasts its recording plus the step's pad, or 1.1's reading time (<see cref="Conversation.StepDuration"/>); offering
/// a reply takes 50 ms; and the subtitles, voices and motions are the conversation's own (<see cref="Conversation.SayLine"/>,
/// <see cref="Conversation.OfferReply"/>, <see cref="Conversation.SayReply"/>).
/// </summary>
public sealed class ClassicDialogueRules : IDialogueRules
{
    static Conversation Of(DialogueRun run) =>
        run.Tag as Conversation ?? throw new InvalidOperationException($"the conversation \"{run.Graph.Name}\" has no Classic presentation");

    /// <summary>The file's step the dialogue is at.</summary>
    static NcoLine Line(DialogueRun run, Conversation c) => c.Talk.Events[run.Event].Steps[run.Step];

    /// <inheritdoc/>
    public EntityId Speaker(DialogueRun run, DialogueStep line)
    {
        var c = Of(run);
        c.StepWho = Conversation.Find(line.Speaker, c.Actors, c.PlayerThing);
        return c.StepWho?.Entity ?? EntityId.None;
    }

    /// <inheritdoc/>
    public EntityId Player(DialogueRun run)
    {
        var c = Of(run);
        c.StepWho = c.PlayerThing;
        return c.PlayerThing?.Entity ?? EntityId.None;
    }

    /// <inheritdoc/>
    public void Began(DialogueRun run) => Of(run).BeginPresentation();

    /// <inheritdoc/>
    public int Say(DialogueRun run, DialogueStep line, EntityId speaker)
    {
        var c = Of(run);
        return c.SayLine(Line(run, c), c.StepWho);
    }

    /// <inheritdoc/>
    public (int StepMs, int SpokenMs) Offer(DialogueRun run, DialogueStep reply)
    {
        var c = Of(run);
        // A fresh event's first reply: what the last one offered is gone (the dialogue clears its offers as an event begins).
        if (run.Offered.Count == 0) c.ClearReplies();
        return c.OfferReply(Line(run, c), run.Event, run.Step);
    }

    /// <inheritdoc/>
    public void Picked(DialogueRun run, int index)
    {
        var c = Of(run);
        c.SayReply(index);
        c.ReplyMotions();
        // A reply that goes on: the replies listed are gone at once, as the event it goes to begins.
        if (run.Offered[index].Step.Kind == DialogueStepKind.ReplyGoto) c.ClearReplies();
    }

    /// <inheritdoc/>
    public void Skipped(DialogueRun run) => Of(run).SkipPresentation();

    /// <inheritdoc/>
    public void Closed(DialogueRun run, DialogueClose how) => Of(run).ClosePresentation(aborted: how == DialogueClose.Aborted);
}
