// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Starting and ending a conversation: who is in it, and what that does to them.
//
// The format is `Formats/Nco.cs`'s; this is the runtime around it. Only the
// two ends are built — the entry and the exit — because they are the parts that change the world
// rather than the screen, and the screen is held back.
//
// The engine's steps: one resolves the speakers, one begins,
// one ends, one makes the instance. The three script natives are
// `ExecuteConversation`, `BeginConversation` and `EndConversation`;
// the first is the interesting one and it is just *load, then begin*.
using Vitomir.Engine.World;
using Vitomir.Formats;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Rpg;

/// <summary>One line, with the two things the engine works out for it when a conversation starts.</summary>
/// <param name="Step">The step as the file had it.</param>
/// <param name="Who">The thing that says it, or null when the name resolves to nobody.</param>
public readonly record struct SpokenLine(NcoLine Step, WorldThing? Who)
{
    /// <summary>The cast name the file gave, whether or not anything answers to it.</summary>
    public string Speaker => Step.Speaker;
}

/// <summary>
/// A conversation as it is about to happen: the graph from the file, and everybody in it.
/// </summary>
public sealed partial class Conversation(NcoConversation talk)
{
    public NcoConversation Talk { get; } = talk;

    /// <summary>
    /// Everybody in it, in the engine's order: <b>the chronicle's speaker first</b> — the
    /// metafile's `SPEAKER`, Christof in all four chronicles — and then everybody with a line, walking
    /// every event and every step, each <b>distinct</b> name once. The speaker is in whether or not he
    /// has a line, which is why Christof puts his sword away and listens to Ecaterina's one-line
    /// answers (in 1.1 too, with Wilhem steered and doing the clicking). This is the
    /// list `Begin` and `End` act on; the engine asserts it is not empty (`numConvActors`).
    /// </summary>
    public List<WorldThing> Actors { get; } = [];

    /// <summary>Names that had a line but matched nothing in the world, in the order first seen.</summary>
    public List<string> Missing { get; } = [];

    /// <summary>
    /// The speaker whose line was last started. `End` gives this one its `listen` back.
    /// </summary>
    public WorldThing? LastSpeaker { get; set; }

    /// <summary>
    /// Returns how the subtitle reads: `&lt;speaker&gt; words`. The bare `%s`
    /// beside it is what a line with no speaker uses.
    /// </summary>
    public static string Subtitle(string speaker, string words) =>
        speaker.Length == 0 ? words : $"<{speaker}> {words}";

    /// <summary>
    /// How many voice lines the engine keeps playing at once: a <b>ring of eight</b> slots
    /// (an index and the slots, three dwords each). Starting a ninth
    /// stops the oldest rather than queueing it.
    /// </summary>
    public const int VoiceSlots = 8;

    /// <summary>
    /// The mode everybody in a conversation plays: <b>`listen`, 118</b>, on the *motion* channel at
    /// thirty frames a second (at the start and again at the end). Not the action channel — this is
    /// what the character *is*, not something it does over the top.
    /// </summary>
    public const int Listen = 118;

    /// <summary>What `End` falls back to when a motion set has no `listen`.</summary>
    public const int Stand = 33;

    /// <summary>
    /// Resolve every speaker to somebody in the world, and collect the distinct list.
    ///
    /// <b>A speaker name is a `CASTID`</b> — tag 81, the name the cast list keys on. That is
    /// measured, not assumed: of the 95 distinct speakers across the 310 shipped conversations,
    /// <b>90 are `CASTID` values</b> on a shipped template. The five that are not are
    /// <see cref="Player"/> (41 lines — the party leader, who is whoever you are rather than a cast
    /// member) and four that name nobody at all: `Nun`, `Ped`, `MDNos1` and `Prague2`, six lines
    /// between them.
    ///
    /// The engine also resolves the speaker's <b>display name</b> through the string table at the same
    /// time, which is what the subtitle shows — so the cast id is an internal key and
    /// the name on screen is a separate lookup, made through <see cref="Names"/>.
    /// </summary>
    public static Conversation Resolve(NcoConversation talk, IEnumerable<WorldThing> cast,
                                       WorldThing? player = null, string? speaker = null)
    {
        var made = new Conversation(talk);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // In single player the list opens with the chronicle's speaker, found by cast id like any
        // other name (the name the chronicle reader fills from the metafile's
        // SPEAKER line). Multiplayer opens it with "Player" — the steered character —
        // instead, and that is where the 41 shipped "Player" lines live.
        if (!string.IsNullOrEmpty(speaker) && seen.Add(speaker))
        {
            if (Find(speaker, cast, player) is { } first) made.Actors.Add(first);
            else made.Missing.Add(speaker);
        }
        foreach (var e in talk.Events)
            foreach (var step in e.Steps)
            {
                if (step.Kind != NcoStep.Line || step.Speaker.Length == 0) continue;
                if (!seen.Add(step.Speaker)) continue;
                // Once each: a "Player" line in a conversation that already has the speaker would
                // otherwise put him in twice — in the engine a single-player "Player" is a cast id
                // nobody has, and no single-player conversation has one.
                if (Find(step.Speaker, cast, player) is { } who) { if (!made.Actors.Contains(who)) made.Actors.Add(who); }
                else made.Missing.Add(step.Speaker);
            }
        return made;
    }

    /// <summary>The cast name the party leader answers to, which is not a `CASTID`.</summary>
    public const string Player = "Player";

    /// <summary>Whoever answers to a cast name, or null.</summary>
    public static WorldThing? Find(string speaker, IEnumerable<WorldThing> cast, WorldThing? player) =>
        string.Equals(speaker, Player, StringComparison.OrdinalIgnoreCase)
            ? player
            : cast.FirstOrDefault(t => t.Actor is { } a
                  && string.Equals(a.CastId, speaker, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Everybody stops and listens. For each of <see cref="Actors"/>:
    ///
    /// <list type="bullet">
    /// <item>whatever they were doing is canceled — unforced, so one busy, dead or held keeps it — and their walk order with it;</item>
    /// <item><b>`THING_AF2_CONVERSATION` goes on</b> — and that is the whole of why a conversation
    /// freezes a room. The AI's think gate tests exactly this bit, second after death,
    /// so a character in a conversation does not think at all: it does not wander, it
    /// does not notice you, it does not fight;</item>
    /// <item>and they play <see cref="Listen"/> on the motion channel.</item>
    /// </list>
    ///
    /// Returns how many were put into it.
    /// </summary>
    public int Begin(Anim.MotionSets? motions = null)
    {
        // CONV_XFLAG_STOPACTORS: the current world's stop bit, before the speakers.
        if ((Flags & ConversationFlag.StopActors) != 0 && Actors.Select(a => a.Place).FirstOrDefault(p => p is not null) is { } world)
            ConversationStop.Raise(world);
        foreach (var who in Actors)
        {
            if (who.Actor is not { } actor) continue;
            actor.Flags2 |= World.Actor.Flag2.Conversation;
            // Its order canceled **unforced**, a feed told to let its victim go
            // (One busy, dead or held keeps what it is doing — a swing runs out —
            // and nothing touches the busy time. (A comparison with 1.1; Vitomir cleared the action and
            // the busy time outright, and a feeding member's victim stayed held.)
            Actions.Cancel(who, release: true);
            who.Mind?.Walker.Stop();
            Play(who, Listen, motions);
            Weapons(who, actor, away: true);
            FallenListener.Up(who);                                     // A fallen member stands
        }
        return Actors.Count;
    }

    /// <summary>
    /// A player character puts its weapon and shield away to talk, and takes them out again
    /// afterwards (the player-type arm of each loop). Only a
    /// `THING_TYPE_PLAYER` speaker does it — everybody else keeps what they are holding — and the
    /// weapon is left alone on the way in when it is overridden or one that takes the hands off
    /// (`THING_AF2_WEAPONOVERRIDE | THING_AF2_WEAPONNOHANDS`); the way out is unconditional.
    ///
    /// And the talking hands go on in place of the fists, and come off again
    /// (<see cref="TalkingHands"/>), under the same two flags.
    /// </summary>
    void Weapons(WorldThing who, Actor actor, bool away)
    {
        if (who.Type != ThingType.Player) return;
        if (away)
        {
            if ((Flags & ConversationFlag.NoWeaponsAway) != 0) return;
            const uint keep = World.Actor.Flag2.WeaponOverride | World.Actor.Flag2.WeaponNoHands;
            if ((actor.Flags2 & keep) == 0) actor.WeaponHidden = true;
            actor.OffhandHidden = true;
            TalkingHands.On(who);
            return;
        }
        if ((Flags & ConversationFlag.NoRestoreWeapons) != 0) return;
        actor.WeaponHidden = false;
        actor.OffhandHidden = false;
        TalkingHands.Off(who);
    }

    /// <summary>
    /// And it is over. The bit comes off everybody — so the room starts thinking again —
    /// and the <b>last speaker</b> is given a `listen` of their own, falling back to
    /// <see cref="Stand"/> when their motion set has no `listen` at all. The engine does that one
    /// last, after the loop, and only for the one character.
    /// </summary>
    public int End(Anim.MotionSets? motions = null)
    {
        foreach (var who in Actors)
            if (who.Actor is { } actor)
            {
                actor.Flags2 &= ~World.Actor.Flag2.Conversation;
                Weapons(who, actor, away: false);
                FallenListener.Hide(who);                               // And is hidden after
            }
        if ((Flags & ConversationFlag.NoAnimation) == 0 &&
            LastSpeaker is { Actor: not null } last && !Play(last, Listen, motions))
            Play(last, Stand, motions);
        LastSpeaker = null;
        // And then every one of them gets the actor's own animation update (inside the
        // loop), which puts the locomotion back on the motion channel — so the last speaker's
        // `listen` above lasts no time at all. Both are the original's, in its order.
        foreach (var who in Actors) who.Mind?.Walker.Reanimate();
        return Actors.Count;
    }

    /// <summary>
    /// Returns whether anybody is in a conversation right now — which is the same question as "is the AI
    /// switched off for this character".
    /// </summary>
    public static bool Talking(WorldThing thing) =>
        thing.Actor is { } a && (a.Flags2 & World.Actor.Flag2.Conversation) != 0;

    /// <summary>Puts a mode on the motion channel at 30 fps, and says whether the set had it.</summary>
    static bool Play(WorldThing who, int mode, Anim.MotionSets? motions)
    {
        if (who.Animation is not { } animation || motions is null) return false;
        if (motions.Find(animation.Set, mode) is not { } found) return false;
        animation.Play(found.Mode, found.Animation, motions, onMotion: true,
                       rate: Anim.ThingAnimation.Rate);
        return true;
    }
}

/// <summary>
/// What a script asks for when it starts a conversation — `ExecuteConversation`'s fourth argument,
/// kept in the instance as it is made.
/// </summary>
[Flags]
public enum ConversationFlag
{
    None = 0,

    /// <summary>
    /// Tell the script what is happening. Without it the three callbacks are never fired —
    /// every dispatch is guarded by <c>flags &amp; 4</c>.
    /// </summary>
    Callbacks = 0x04,

    /// <summary>
    /// The player may abort it. <see cref="Conversation.Abort"/> does nothing unless
    /// this is set or it is forced.
    /// </summary>
    Abortable = 0x08,

    /// <summary>
    /// Lines may not be skipped. The polarity is the awkward way round: the skip skips the
    /// current line when this bit is <b>clear</b>, so setting it is what makes a conversation sit
    /// through every line.
    /// </summary>
    NoSkip = 0x10,

    /// <summary>
    /// Nobody plays a talking animation. With this set, `Begin`, `End` and every step skip the
    /// `listen`/`talk` work entirely and only keep <see cref="Conversation.LastSpeaker"/> cleared
    /// (`~flags &amp; 0x20`, tested in five places).
    /// </summary>
    NoAnimation = 0x20,

    /// <summary>
    /// Everybody in the place stops walking (`CONV_XFLAG_STOPACTORS`): the begin raises the
    /// world's stop bit, and every walker ticked before the thing tick clears it stops
    /// (<see cref="ConversationStop"/>). No shipped script passes it.
    /// </summary>
    StopActors = 0x100,

    /// <summary>
    /// The player characters keep their weapons out. Without it, a conversation starting puts
    /// every player-type speaker's weapon and shield away and gives them their talking hands;
    /// with it, nothing of that happens. Read
    /// Without it Christof was seen holding a sword he had just dropped.
    /// </summary>
    NoWeaponsAway = 0x200,

    /// <summary>
    /// And they are not given back at the end, which
    /// is how the convent's collapse leaves Christof empty-handed for the scene that follows. Note
    /// what the *unset* bit does: the end clears the hide outright, so an ordinary conversation
    /// hands a weapon back that a script had hidden with `EnableActorWeapon(false)`.
    /// </summary>
    NoRestoreWeapons = 0x400,

    /// <summary>
    /// What the shipped game passes, 296 times out of 301 — callbacks and nothing else.
    /// Measured across the bytecode of all 465 Codex classes; the
    /// exceptions are two conversations at <c>0x006</c>, two at <c>0x404</c>, and the generic
    /// `RpgConversation` thing script, whose flags come from level data.
    ///
    /// The consequence is that <see cref="Abortable"/>, <see cref="NoSkip"/> and
    /// <see cref="NoAnimation"/> are <b>never set by anything the game ships</b>: no conversation in
    /// the original can be abandoned, every line can be skipped, and everybody always acts it out.
    /// </summary>
    Shipped = Callbacks,
}

/// <summary>
/// A voice line as the engine finds one: the words from the string table, and how long the
/// recording is. The voice table looks the identifier up; the sound loader then
/// loads its `.mp3`, and answers null for the <b>43% of lines that were never recorded</b>.
/// </summary>
/// <param name="Words">The subtitle text. Empty for the eleven identifiers that resolve to nothing.</param>
/// <param name="LengthMs">The recording's length, or <b>0 when there is no recording</b>.</param>
/// <param name="Recording">The recording itself, when there is sound to play it on.</param>
public readonly record struct ConversationVoice(string Words, int LengthMs, Audio.Sound? Recording = null);

/// <summary>
/// One reply on offer. The engine keeps these in an array of <b>36-byte records at the instance's
/// the step's slot</b> and never checks the count against the eight slots there is room for.
/// </summary>
/// <param name="Kind"><see cref="NcoStep.AnswerGoto"/> or <see cref="NcoStep.AnswerReturn"/>.</param>
/// <param name="Target">The resolved event index for a goto, or the code for a return.</param>
/// <param name="Words">What is listed on screen — the bare text, with no speaker in front of it.</param>
/// <param name="Volume">Per cent, from the step's <see cref="NcoLine.Flags"/>.</param>
/// <param name="DurationMs">How long the conversation waits after it is picked.</param>
/// <param name="FromEvent">The event it was offered in, and the step within it.</param>
/// <param name="FromStep"><inheritdoc cref="FromEvent"/></param>
/// <param name="Voiced">Whether a recording was found for it. 81% of replies have one.</param>
/// <param name="Recording">The recording, loaded when the reply is offered and let go
/// when another is picked.</param>
public readonly record struct ConversationAnswer(
    NcoStep Kind, int Target, string Words, int Volume, int DurationMs, int FromEvent, int FromStep,
    bool Voiced, Audio.Sound? Recording = null);

/// <summary>
/// The middle of a conversation: how replies are offered, what is said and shown, and what reaches the script. The
/// original's tick, its step, the pick, the skip, the abort and the finish are the platform's dialogue's (its runner, with 1.1's
/// rules: <see cref="ClassicDialogueRules"/>); this object is the conversation as the game holds it, its state read from the
/// dialogue's run, and the presentation the rules call on.
///
/// It stops at the pane: <see cref="Subtitle"/> and <see cref="Offered"/> say what `vuiConversation`
/// would be drawing, and nothing draws it.
/// </summary>
public sealed partial class Conversation
{
    /// <summary>The instance's flags.</summary>
    public ConversationFlag Flags { get; set; }

    /// <summary>
    /// The number a script passed as `ExecuteConversation`'s <b>fifth</b> argument, which is
    /// echoed back as the first argument of all three callbacks and means nothing to the engine.
    /// </summary>
    public int Id { get; set; }

    /// <summary>Where the string table and the recordings come from. Null means neither exists.</summary>
    public Func<string, ConversationVoice?>? Voices { get; set; }

    /// <summary>The event being played, and the step within it (the dialogue's run). Both start at −1.</summary>
    public int EventIndex => run?.Event ?? -1;
    /// <inheritdoc cref="EventIndex"/>
    public int StepIndex => run?.Step ?? -1;

    /// <summary>
    /// When the next step is due, on the engine's millisecond clock. <b>Zero means the
    /// conversation is not running</b> — the tick's second test — and <see cref="Begin"/> sets it to
    /// *now*, so the first step happens on the very next frame (the start's last step).
    /// </summary>
    public int NextAt => run is { } r ? (int)r.NextAt : 0;

    /// <summary>
    /// The code an `ANSWERRETURN:` left behind, handed to `convended` when it finishes.
    /// <b>This is what an `ANSWERRETURN:`'s 1, 2 or 3 is returned to</b> — not `convreached`.
    /// </summary>
    public int ReturnCode { get => run?.ReturnCode ?? heardCode; private set => heardCode = value; }
    int heardCode;                                                         // a host's instance's, which runs nothing (HeardEnd)

    /// <summary>What the player may say, in the order the steps offered it.</summary>
    public IReadOnlyList<ConversationAnswer> Offered => run is { Offered.Count: > 0 } ? answers : [];
    readonly List<ConversationAnswer> answers = [];

    /// <summary>Waiting for the player to pick one, and whether they have.</summary>
    public bool Waiting => run?.Waiting ?? false;
    /// <inheritdoc cref="Waiting"/>
    public bool Picked => run?.Picked ?? false;

    /// <summary>The replies are on offer and none is picked yet: the pick is modal (1.1's <c>dialog=1</c>).</summary>
    public bool Offering => Running && Waiting && !Picked;

    /// <summary>Whether what ends the conversation is a return rather than a fall off the end.</summary>
    public bool Returning => run?.Returning ?? false;

    /// <summary>Whether this is still the conversation the world is having.</summary>
    public bool Running => run?.Running ?? false;

    /// <summary>
    /// The subtitle as it stands, formatted by <see cref="Subtitle(string, string)"/>, or null when
    /// nothing is up. This is what `vuiConversation` would be drawing.
    /// </summary>
    public string? Onscreen { get; private set; }

    /// <summary>Who is speaking right now, when the speaker resolved to somebody.</summary>
    public WorldThing? Speaking { get; private set; }

    /// <summary>`convreached(id, event, step, ms, who)` — fired for <b>every step as it is spoken</b>.</summary>
    public event Action<int, int, int, int, int>? Reached;

    /// <summary>
    /// A line has been put on screen, already formatted as <c>&lt;speaker&gt; words</c>. The engine
    /// *appends* to its subtitle box rather than replacing it, so the pane wants the
    /// event rather than <see cref="Onscreen"/>: the box is a running transcript, not one line.
    /// Nothing is raised for a line the subtitle setting suppressed.
    /// </summary>
    public event Action<string>? Spoke;

    /// <summary>`convchosen(id, event, answer, ms, who)` — fired when the player picks a reply.</summary>
    public event Action<int, int, int, int, int>? Chosen;

    /// <summary>
    /// `convended(id, aborted, code)` — fired once, by all three ways out: running off the end of an
    /// event, an `ANSWERRETURN:`, and <see cref="Abort"/>. Only the abort passes <c>true</c>.
    /// </summary>
    public event Action<int, bool, int>? Ended;

    /// <summary>The mode a speaker plays while it is their line: <b>`talk`, 117</b>.</summary>
    public const int TalkMode = 117;

    /// <summary>
    /// How long an unvoiced line lasts: <b>350&#160;ms a word plus 500</b>
    /// (`strtok` on <c>" \r\t\n"</c>, count the tokens, <c>count * 0x15e + 500</c>), and then the
    /// caller adds <b>another 500</b>. So a ten-word line with no recording is 5 seconds.
    /// </summary>
    public const int WordMs = 350;

    /// <inheritdoc cref="WordMs"/>
    public const int ReadPadMs = 500;

    /// <summary>What a step adds on top of the voice or the reading time.</summary>
    public const int StepPadMs = 500;

    /// <summary>How long a step that only adds a reply to the list takes: <b>50&#160;ms</b> (the step
    /// returns 0x32), so replies appear one at a time rather than all at once.</summary>
    public const int AnswerStepMs = 50;

    /// <summary>The volume a line plays at when its <see cref="NcoLine.Flags"/> ask for nothing.</summary>
    public const int DefaultVolume = 75;

    /// <summary>
    /// Room for <b>eight</b> replies (36 bytes each) and <b>32</b> speakers
    /// (36 bytes each — a GUID and a 32-byte name). Neither is checked. The
    /// shipped data never comes close: the most replies one event offers is <b>five</b>
    /// (`6_1_Unorna`, `ev_0`) and the most speakers one conversation has is <b>seven</b>
    /// (`13_1_Good`), plus the player.
    /// </summary>
    public const int MaxAnswers = 8;

    /// <inheritdoc cref="MaxAnswers"/>
    public const int MaxCast = 32;

    /// <summary>
    /// The volume bits, tested in the order the engine tests them (the step, and the same ladder
    /// again in the answer list): 1 → 50, 2 → 63, 4 → 87, 8 → 100, nothing → <see cref="DefaultVolume"/>.
    /// </summary>
    public static int Volume(int flags) =>
        (flags & 1) != 0 ? 50 : (flags & 2) != 0 ? 63 : (flags & 4) != 0 ? 87 : (flags & 8) != 0 ? 100
        : DefaultVolume;

    /// <summary>The reading time for text with no recording behind it.</summary>
    public static int ReadingTime(string words) =>
        words.Split(' ', '\r', '\t', '\n').Count(w => w.Length > 0) * WordMs + ReadPadMs;

    /// <summary>
    /// How long a spoken step takes. A <b>voiced</b> line waits the recording out plus
    /// <see cref="StepPadMs"/>; an <b>unvoiced</b> one waits <see cref="ReadingTime"/> plus the same;
    /// and the step's own <see cref="NcoLine.ExtraMs"/> is added to both.
    ///
    /// The "do not wait" bit is honored <b>only for a voiced line</b> — the engine re-reads the flags
    /// inside the branch that found a recording and nowhere else, so an unvoiced line
    /// carrying <c>0x10</c> waits anyway. Nothing ships a fourth token, so the quirk is unreachable;
    /// it is here because it is what the code does.
    /// </summary>
    public int StepDuration(NcoLine step, ConversationVoice? voice)
    {
        if (voice is { LengthMs: > 0 } sound)
            return (step.Flags & 0x10) != 0 ? step.ExtraMs
                 : sound.LengthMs + StepPadMs + step.ExtraMs;
        return ReadingTime(voice?.Words ?? "") + StepPadMs + step.ExtraMs;
    }
}

public sealed partial class Conversation
{
    Anim.MotionSets? motions;

    /// <summary>
    /// Start it on its own (a test, a harness's): had through a dialogue of its own, with 1.1's rules, its first step due at
    /// <paramref name="now"/>. The game has its conversations in its places' slots of its platform world instead
    /// (<see cref="Conversations.Run"/>).
    /// </summary>
    public void Start(int now, Anim.MotionSets? sets = null)
    {
        var places = new PlaceScopes();
        var story = new Story(places);
        var at = places.Place("conversation");
        var own = new Dialogue(story) { Rules = new ClassicDialogueRules() };
        Hear(own, story);
        motions = sets;
        Attach(own, at, own.Start(at, NcoDialogue.Graph(Talk), Id, (int)Flags, now, tag: this));
    }

    /// <summary>
    /// The dialogue's triggers heard by the conversations it has (<see cref="Heard"/>), on <paramref name="story"/>: the game's
    /// platform world's, or a conversation's own (<see cref="Start"/>).
    /// </summary>
    internal static void Hear(Dialogue dialogue, Story story)
    {
        foreach (var kind in new[] { Dialogue.StepReached, Dialogue.Chosen, Dialogue.Ended })
            story.On(kind, t => Heard(dialogue, t));
    }

    /// <summary>
    /// One frame of it: the dialogue's step of its place (<see cref="Dialogue.Step(PlaceId, long)"/>), 1.1's order. Returns whether
    /// anything happened — nothing does when it is not running, when <see cref="NextAt"/> has not come round, or while it is
    /// <see cref="Waiting"/> on the player.
    /// </summary>
    public bool Tick(int now) => run is not null && Mine && dialogue!.Step(place, now);

    /// <summary>The party leader, for the lines whose speaker is <see cref="Player"/>.</summary>
    public WorldThing? PlayerThing { get; set; }

    /// <summary>Who says the step being played, as the rules found them (<see cref="ClassicDialogueRules"/>): its callback's <c>who</c>.</summary>
    public WorldThing? StepWho { get; internal set; }

    /// <summary>The motion sets the speakers' motions come from.</summary>
    internal Anim.MotionSets? MotionSets { get => motions; set => motions = value; }

    /// <summary>The beginning's presentation (the platform's runner's): everybody in it put into it, the music lowered, nothing shown.</summary>
    internal void BeginPresentation()
    {
        Begin(motions);
        Audio?.Duck(true);
        answers.Clear();
        Onscreen = null;
        Speaking = null;
    }

    /// <summary>The replies listed forgotten (a new event's offers begin).</summary>
    internal void ClearReplies() => answers.Clear();

    /// <summary>A skip's presentation: whoever spoke back to listening, the voices stopped, the subtitle down.</summary>
    internal void SkipPresentation()
    {
        ReleaseLastSpeaker();
        Hush();
        Onscreen = null;
    }

    /// <summary>The end's presentation, however it ends (given up: whoever spoke back to listening first): everybody let go, quiet.</summary>
    internal void ClosePresentation(bool aborted)
    {
        if (aborted) ReleaseLastSpeaker();
        End(motions);
        Quiet();
        Onscreen = null;
        Speaking = null;
        Closed?.Invoke();
    }

    // ---- had through the platform's dialogue ---------------------------------------------------------------------------

    Dialogue? dialogue;
    PlaceId place;
    DialogueRun? run;
    ConversationAnswer lastPicked;

    /// <summary>
    /// Whether it is had through the platform's dialogue (<see cref="Conversations.Run"/>): its state is then the dialogue's run, and
    /// its tick, pick, skip, abort, stop and abandon the dialogue's.
    /// </summary>
    public bool OnPlatform => run is not null;

    /// <summary>Whether it is still the conversation its place is having (another started there is not).</summary>
    bool Mine => dialogue is not null && ReferenceEquals(dialogue.In(place), run);

    /// <summary>It is had as <paramref name="had"/>, in <paramref name="at"/> of <paramref name="by"/>.</summary>
    internal void Attach(Dialogue by, PlaceId at, DialogueRun had)
    {
        dialogue = by;
        place = at;
        run = had;
    }

    /// <summary>
    /// The dialogue's triggers, as the Classic game hears them (registered on its platform world's story): its script told what
    /// it asked to be told (<see cref="ConversationFlag.Callbacks"/>), and a player's machine's report made.
    /// </summary>
    internal static void Heard(Dialogue d, in Trigger t)
    {
        if (d.In(t.Place) is not { Tag: Conversation c } r) return;
        switch (t.Kind)
        {
            case Dialogue.StepReached:
                c.Notify((int)t.D, r.Current?.Kind == DialogueStepKind.Pause ? null : c.StepWho);
                break;
            case Dialogue.Chosen:
                if ((c.Flags & ConversationFlag.Callbacks) != 0) c.Chosen?.Invoke(c.Id, (int)t.B, (int)t.C, (int)t.D, Guid(c.PlayerThing));
                c.Report?.Reply(c, c.lastPicked.FromEvent, c.lastPicked.FromStep, (int)t.D, Guid(c.PlayerThing));
                break;
            case Dialogue.Ended:
                bool aborted = t.B != 0;
                if ((c.Flags & ConversationFlag.Callbacks) != 0) c.Ended?.Invoke(c.Id, aborted, (int)t.C);
                c.Report?.Over(c, aborted, (int)t.C);
                break;
        }
    }

    /// <summary>
    /// A reply put on offer (the step's presentation, the platform's runner's too: <see cref="ClassicDialogueRules"/>): recorded and
    /// listed, bare; the previous speaker drops back to listening. Returns the step's own length (<see cref="AnswerStepMs"/>) and
    /// how long the reply lasts once picked.
    /// </summary>
    internal (int StepMs, int SpokenMs) OfferReply(NcoLine step, int eventIndex, int stepIndex)
    {
        var voice = Voices?.Invoke(step.Id);
        int ms = StepDuration(step, voice);
        // Record the reply and list it, bare — a plain `%s`, not the
        // `<%s> %s` a line gets. The previous speaker drops back to listening.
        answers.Add(new ConversationAnswer(
            step.Kind,
            step.Kind == NcoStep.AnswerGoto ? Index(step.Event) : step.Code,
            voice?.Words ?? "", Volume(step.Flags), ms, eventIndex, stepIndex,
            voice is { LengthMs: > 0 }, voice?.Recording));
        ReleaseLastSpeaker();
        return (AnswerStepMs, ms);
    }

    /// <summary>
    /// A line said (the step's presentation, the platform's runner's too): the speaker, the recording, the subtitle and the talking
    /// motion. Returns how long it lasts.
    /// </summary>
    internal int SayLine(NcoLine step, WorldThing? who)
    {
        var voice = Voices?.Invoke(step.Id);
        int ms = StepDuration(step, voice);
        Speaking = who;
        // The recording: flat, centered, at the line's own volume, onto the next slot of
        // the ring of eight — which stops whatever the slot eight lines ago is still playing — and
        // on the speaker's mouth.
        if (voice?.Recording is { } recording) Say(recording, Volume(step.Flags), who);
        // The subtitle is skipped when subtitles are switched off — but **only for a line that has
        // a recording**. 43% of the game has none, and those are shown whatever the setting, or
        // two lines in five would be silent and invisible (the step's two branches, and the pick
        // again for a chosen reply).
        Onscreen = Subtitles || voice is not { LengthMs: > 0 }
            ? Subtitle(Display(step.Speaker, who), voice?.Words ?? "")
            : null;
        if (Onscreen is { } shown) Spoke?.Invoke(shown);

        if ((Flags & ConversationFlag.NoAnimation) == 0)
        {
            ReleaseLastSpeaker();
            if (who is not null) { Play(who, TalkMode, motions); LastSpeaker = who; }
        }
        else LastSpeaker = null;
        return ms;
    }

    /// <summary>The game's sound, which the voices go to. Null plays nothing.</summary>
    public Audio.GameAudio? Audio { get; set; }

    /// <summary>
    /// The ring of eight voices (three words a slot: in use, the recording, the channel),
    /// and where the next one goes.
    /// </summary>
    readonly (Audio.Sound? Sound, int Channel)[] ring = new (Audio.Sound?, int)[VoiceSlots];
    int ringAt;

    /// <summary>The voices still in the ring, for a test to look at.</summary>
    public IEnumerable<int> VoiceChannels => ring.Where(r => r.Sound is not null).Select(r => r.Channel);

    /// <summary>
    /// Plays a recording onto the ring: the slot is filled, the ring moves
    /// on, and if the slot it moves to is still in use, <b>that</b> voice is stopped and let go. The
    /// speaker's mouth is kept busy for the length of it.
    /// </summary>
    void Say(Audio.Sound recording, int volume, WorldThing? speaker)
    {
        if (Audio is not { } audio) return;
        int id = audio.Mixer.Play2D(recording, volume * 0.01f, 0.5f, 0);
        if (speaker is not null)
        {
            speaker.MouthBusyUntil = audio.Mixer.GameMs + recording.LengthMs;
            speaker.MouthChannel = id;
        }
        ring[ringAt] = (recording, id);
        ringAt = (ringAt + 1) % VoiceSlots;
        if (ring[ringAt].Sound is { } old)
        {
            audio.Mixer.Stop(ring[ringAt].Channel);
            audio.Bank.Release(old);
            ring[ringAt] = default;
        }
    }

    /// <summary>Every voice in the ring stopped and let go, and the ring back to its start.</summary>
    void Hush()
    {
        for (int i = 0; i < ring.Length; i++)
            if (ring[i].Sound is { } sound)
            {
                Audio?.Mixer.Stop(ring[i].Channel);
                Audio?.Bank.Release(sound);
                ring[i] = default;
            }
        ringAt = 0;
    }

    /// <summary>The end of it: the voices stop and the music comes back up.</summary>
    void Quiet()
    {
        Hush();
        Audio?.Duck(false);
    }

    /// <summary>The engine's own subtitle setting (bit 0 of its options), on by default.</summary>
    public bool Subtitles { get; set; } = true;

    /// <summary>
    /// The name in the brackets. The engine looks the line's cast id up in the string table
    /// (the cast id's string, looked up at the start) and uses <b>that</b>, not the id — so a character
    /// can be `Anezka` to the data and something else on screen, and a line whose speaker is
    /// `Player` reads `&lt;Player&gt;`, because `PLAYER` is a key in `game.nls` like any other. With
    /// no string table wired in (<see cref="Names"/>), the speaking character's cast id stands in.
    /// </summary>
    string Display(string castId, WorldThing? who) =>
        Names is { } names ? names(castId) : who?.Actor?.CastId ?? castId;

    /// <summary>
    /// The string table, keyed by cast id, for the names in the brackets. The engine's
    /// lookup answers the key itself when the table has no such key.
    /// </summary>
    public Func<string, string>? Names { get; set; }

    /// <summary>Put whoever spoke last back to `listen`, or `stand` when they have no `listen`.</summary>
    void ReleaseLastSpeaker()
    {
        if ((Flags & ConversationFlag.NoAnimation) != 0) { LastSpeaker = null; return; }
        if (LastSpeaker is { Actor: not null } last && !Play(last, Listen, motions))
            Play(last, Stand, motions);
        LastSpeaker = null;
    }

    /// <summary>The index of an event by name, or 0 — which is what an unresolved target becomes.</summary>
    int Index(string name)
    {
        for (int i = 0; i < Talk.Events.Count; i++)
            if (string.Equals(Talk.Events[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        return 0;
    }

    /// <summary>
    /// The player says one of the replies on offer. Refused unless the conversation is
    /// <see cref="Waiting"/>, nothing has been <see cref="Picked"/> yet, and the index is one that
    /// was offered.
    ///
    /// Picking speaks the reply — the subtitle goes up as <b>`&lt;the player&gt; words`</b>, which is
    /// the one place a reply gets a speaker in front of it — and then either moves to the goto's
    /// event or arms the return with its code.
    /// </summary>
    public bool Pick(int index, int now) => run is not null && Mine && dialogue!.Pick(place, index, now);

    /// <summary>
    /// A reply picked, said (its presentation, the platform's runner's too): every voice still going stopped, the ring started
    /// again, the reply said on the player's mouth and shown, and the replies not taken let go.
    /// </summary>
    internal void SayReply(int index)
    {
        var answer = lastPicked = answers[index];
        Hush();
        if (answer.Recording is { } said) Say(said, answer.Volume, PlayerThing);
        for (int i = 0; i < answers.Count; i++)
            if (i != index && answers[i].Recording is { } unsaid) Audio?.Bank.Release(unsaid);

        Speaking = PlayerThing;
        Onscreen = Subtitles || !answer.Voiced ? Subtitle(PlayerName, answer.Words) : null;
        if (Onscreen is { } chosen) Spoke?.Invoke(chosen);
    }

    /// <summary>The player talks as their reply is heard, whoever spoke before back to listening (the pick's presentation, after it).</summary>
    internal void ReplyMotions()
    {
        if ((Flags & ConversationFlag.NoAnimation) == 0)
        {
            ReleaseLastSpeaker();
            if (PlayerThing is not null) { Play(PlayerThing, TalkMode, motions); LastSpeaker = PlayerThing; }
        }
        else LastSpeaker = null;
    }

    /// <summary>
    /// The name the player's replies are shown under — cast entry 0's display name, which the
    /// engine fills at the same time as the rest of the cast. In a single
    /// player game it is whoever you are playing; in multiplayer it is literally `Player`.
    /// </summary>
    public string PlayerName { get; set; } = Player;

    /// <summary>
    /// Skip the line being spoken: stop the voices and make the next step due
    /// immediately. Refused when <see cref="ConversationFlag.NoSkip"/> is set, unless forced.
    /// </summary>
    public bool Skip(int now, bool force = false)
    {
        if (!Running) return false;
        if ((Flags & ConversationFlag.NoSkip) != 0 && !force) return false;
        return Mine && dialogue!.Skip(place, now);
    }

    /// <summary>
    /// Give up on it — the escape key, not anything a script does. Refused unless
    /// <see cref="ConversationFlag.Abortable"/> is set or it is forced, and it is the <b>only</b> way
    /// out that tells the script it was aborted.
    /// </summary>
    public bool Abort(bool force = false)
    {
        if (!Running) return false;
        if ((Flags & ConversationFlag.Abortable) == 0 && !force) return false;
        return Mine && dialogue!.Abort(place);
    }

    /// <summary>
    /// The teardown on its own, without the finish around it: everybody is let go and
    /// the panes close, and <b>the script is not told</b>. What <c>EndConversation</c> does, and what
    /// happens to a running conversation when a script starts another.
    /// </summary>
    public void Stop(Anim.MotionSets? sets = null)
    {
        if (!Running) return;
        if (sets is not null) motions = sets;
        if (Mine) dialogue!.End(place);
    }

    /// <summary>
    /// A change of place with a conversation running (from the place
    /// change and its kin, after every script has heard `endscene`): the teardown,
    /// and then — unlike <see cref="Stop"/> — a script that asked for callbacks is told
    /// <c>convended(id, aborted = true, code)</c>, and a network player's machine
    /// says so to the host (kind 2).
    /// </summary>
    public void Abandon(Anim.MotionSets? sets = null)
    {
        if (!Running) return;
        if (sets is not null) motions = sets;
        if (Mine) dialogue!.Abandon(place);
    }

    /// <summary>
    /// It has stopped, however it stopped — the one event that does not depend on the callback
    /// flag, because it is for the panes (`vuiConversation::Close`), not the script.
    /// </summary>
    public event Action? Closed;

    void Notify(int ms, WorldThing? who)
    {
        if ((Flags & ConversationFlag.Callbacks) != 0)
            Reached?.Invoke(Id, EventIndex, StepIndex, ms, Guid(who));
        ReportLine(ms, who);                                               // the line's client branch
    }

    static int Guid(WorldThing? thing) => thing?.Guid ?? 0;
}
