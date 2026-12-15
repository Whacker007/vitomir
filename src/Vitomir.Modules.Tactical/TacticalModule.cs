// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Audio;
using Vitomir.Platform.Core;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;
using Vitomir.Platform.Text;

namespace Vitomir.Modules.Tactical;

/// <summary>
/// The tactical test module: tokens on a grid, played in rounds (<see cref="Board"/>). It is written against the platform's API
/// alone, and it is the platform's test of a game whose time is not the default. It registers:
/// <list type="bullet">
/// <item>its time in rounds (<see cref="RoundsTime"/>), its tokens' lasting names (<see cref="PersistentIds"/>), its place
/// (<see cref="PlaceScopes"/>) and that place's timers (<see cref="Timers"/>), and its board as a system in the world's resolve
/// phase;</item>
/// <item>its text, from the platform's strings (<see cref="IStrings"/>, read from its <c>Language</c> folder), and a chime on each
/// sighting through the platform's sound (<see cref="IAudio"/>, a tone it generates itself);</item>
/// <item>its board screen (<c>Interface/screens/board.json</c>), opened through the platform's screens (<see cref="IScreens"/>) and
/// kept up to date, with its button's action handled;</item>
/// <item>its story as data: its rules (<c>Data/story/rules.json</c>, the platform's <see cref="StoryRules"/>) count the sightings,
/// record the round of the first one and of the skirmish, and call the module's hooks (<see cref="Hooks"/>: whether a token is
/// resting, rest a token, begin the parley);</item>
/// <item>its one conversation, in the platform's own file format (<c>Data/dialogue/parley.json</c>, <see cref="DialogueFile"/>),
/// played through the platform's <see cref="Dialogue"/> on the world's clock: the skirmish starts it between the two tokens of
/// its sighting, and its replies record the answer in the story's state;</item>
/// <item>a pack for every token, one grid of the platform's <see cref="Inventories"/>, holding the kit its side gives it under
/// the module's own rules (<see cref="PackRules"/>: the space and weight of each kind, and how much a pack holds). The board's
/// screen shows the first token's pack as a grid or as a list, switchable while playing, and dragging on the grid moves an
/// item;</item>
/// <item>its player's requests as the platform's <see cref="Core.Orders"/> (<see cref="GiveOrder"/>, <see cref="RestOrder"/>,
/// <see cref="MoveOrder"/>), applied at the start of the next tick by the module's rules, so a game can be replayed from its
/// orders, and a screen, a test and a network game's players all send the same orders.</item>
/// </list>
/// It reads no other data and draws nothing; its tests run it headless.
/// </summary>
public sealed class TacticalModule : IModule
{
    /// <summary>The module's version, matching its <c>module.json</c>.</summary>
    public const string Version = "0.1.0";

    /// <summary>The board's size, in cells.</summary>
    public const int BoardCells = 16;

    /// <summary>A round: half a second of the world's ticks.</summary>
    public const int RoundTicks = World.TicksPerSecond / 2;

    /// <summary>How far a token sees, in cells.</summary>
    public const int SightCells = 3;

    public ModuleInfo Info { get; } = new("tactical", Version, Version);

    public ModuleStamp Stamp { get; private set; } = new("tactical", "default", Version, false, "");

    /// <summary>The game's clock, created when the module registers.</summary>
    public RoundsTime? Time { get; private set; }

    /// <summary>The board, created when the module registers.</summary>
    public Board? Board { get; private set; }

    /// <summary>The game's text, from the services door (null when the program doesn't offer it; each text is then shown as its id).</summary>
    public IStrings? Strings { get; private set; }

    /// <summary>
    /// Reads its story's rules. It refuses to start, naming the file and the rule, when they are wrong or missing; it reads none
    /// when it is given no files, as in some of its tests. The board's size and rounds are the module's own; its text comes from the
    /// platform's strings.
    /// </summary>
    public void Configure(ModuleConfigContext context)
    {
        Stamp = new("tactical", context.Profile ?? "default", Version, false, "");
        Strings = context.Services.Find<IStrings>();
        Audio = context.Services.Find<IAudio>();
        Screens = context.Services.Find<IScreens>();
        assets = context.Assets;
        Rules = null;
        Parley = null;
        if (assets is not null)
        {
            var id = assets.Own(RulesFile);
            if (!assets.Exists(id)) throw new ModuleRefusedException("tactical", [$"its story rules ({id}) are missing"]);
            try { Rules = StoryRules.Parse(assets.ReadText(id), "tactical", id.ToString()); }
            catch (InvalidDataException e) { throw new ModuleRefusedException("tactical", [e.Message]); }
            var talk = assets.Own(ParleyFile);
            if (!assets.Exists(talk)) throw new ModuleRefusedException("tactical", [$"its parley ({talk}) is missing"]);
            try { Parley = DialogueFile.Parse(assets.ReadText(talk), "tactical", talk.ToString()); }
            catch (InvalidDataException e) { throw new ModuleRefusedException("tactical", [e.Message]); }
        }
    }

    /// <summary>Its one conversation, under its <c>Data</c> folder.</summary>
    public const string ParleyFile = "dialogue/parley";

    /// <summary>Its parley as read (null when it was given no files).</summary>
    public DialogueGraph? Parley { get; private set; }

    /// <summary>The game's conversations (the platform's), created with the world.</summary>
    public Dialogue? Dialogue { get; private set; }

    /// <summary>The parley's roles: the first token of the skirmish's sighting, and the second.</summary>
    public const string First = "first", Second = "second";

    /// <summary>The story state the parley's replies set: defied, yielded, bribed.</summary>
    public const string Defiant = "tactical:defiant", Yielded = "tactical:yielded", Bribes = "tactical:bribes";

    /// <summary>The world's clock in milliseconds, which the conversations run on.</summary>
    public static long Ms(World world) => world.Tick * 1000L / World.TicksPerSecond;

    /// <summary>Its story's rules, under its <c>Data</c> folder.</summary>
    public const string RulesFile = "story/rules";

    /// <summary>Its story's rules as read (null when it was given no files).</summary>
    public StoryRules? Rules { get; private set; }

    /// <summary>Its story's named hooks (<c>tactical:resting</c>, <c>tactical:rest</c>), created with the world.</summary>
    public StoryHooks? Hooks { get; private set; }

    /// <summary>The kind its rules raise when the skirmish begins.</summary>
    public const string Skirmish = "tactical:skirmish";

    /// <summary>Returns the token a hook's <c>who</c> names: the trigger's subject (the default) or its other token.</summary>
    static EntityId Who(Trigger t, StoryArgs args) => args.Word("who", "subject") == "other" ? t.Other : t.Subject;

    IModuleAssets? assets;

    /// <summary>The platform's screens, from the services door (null when the program doesn't offer them; there is then no board screen).</summary>
    public IScreens? Screens { get; private set; }

    /// <summary>The board's screen while it is open (null without the platform's screens).</summary>
    public IScreen? BoardScreen { get; private set; }

    /// <summary>The actions received from the board's screen, in order (its Rest button: recorded, with no change to the game).</summary>
    public IReadOnlyList<ScreenAction> Asked => asked;
    readonly List<ScreenAction> asked = [];

    long shownRound = -1;
    int shownSightings = -1;

    /// <summary>Keeps the board's screen up to date, once a tick after everything else (presentation only, like the sound).</summary>
    void Show(World world)
    {
        if (Board is not { } board || BoardScreen is not { IsOpen: true } screen) return;
        if (packChanged) ShowPack(screen.Data);
        if (board.Rounds == shownRound && board.Sightings.Count == shownSightings) return;
        shownRound = board.Rounds;
        shownSightings = board.Sightings.Count;
        screen.Data.Set("round", board.Rounds.ToString(System.Globalization.CultureInfo.InvariantCulture))
                   .Set("sighting", board.Sightings.Count > 0 ? Describe(board.Sightings[^1]) : Text("tactical.no_sighting", Empty));
    }

    static readonly Dictionary<string, string> Empty = [];

    /// <summary>The game's sound, from the services door (null when the program doesn't offer it; nothing is then played).</summary>
    public IAudio? Audio { get; private set; }

    /// <summary>The chime a new sighting plays: a quarter of a second of 660 Hz, fading out, generated here (the module ships no sound file).</summary>
    public static AudioClip Chime { get; } = MakeChime();

    static AudioClip MakeChime()
    {
        const int rate = 22_050, frames = rate / 4;
        var s = new short[frames];
        for (int i = 0; i < frames; i++)
            s[i] = (short)(Math.Sin(2 * Math.PI * 660 * i / rate) * (1 - i / (double)frames) * short.MaxValue * 0.4);
        return new AudioClip("tactical.chime", rate, 1, s);
    }

    int heard;

    /// <summary>Plays the board's sound, once a tick after everything else (presentation only: none of the game's state depends on it).</summary>
    void Sounds(World world)
    {
        if (Board is not { } board) return;
        for (; heard < board.Sightings.Count; heard++)
            Audio?.Play(new PlayRequest(Chime) { Bus = AudioBus.Interface });
    }

    // ---- the packs ----------------------------------------------------------------------------------------------------

    /// <summary>The game's inventories (the platform's), created with the world.</summary>
    public Inventories? Inventories { get; private set; }

    /// <summary>A token's pack: one grid of six by four cells.</summary>
    public static readonly ContainerShape PackShape = new("tactical:pack", new ContainerArea("pack", AreaKind.Grid, 6, 4));

    /// <summary>The space and weight of each kind of item: the module's own table.</summary>
    public static readonly IReadOnlyDictionary<string, (Footprint Footprint, int Weight)> Kinds = new Dictionary<string, (Footprint, int)>(StringComparer.Ordinal)
    {
        ["tactical:sword"] = (new Footprint(1, 3), 3),
        ["tactical:shield"] = (new Footprint(2, 2), 4),
        ["tactical:rope"] = (new Footprint(2, 1), 1),
        ["tactical:bread"] = (Footprint.One, 1),
        ["tactical:stone"] = (Footprint.One, 4),
    };

    /// <summary>How much a pack holds, by weight.</summary>
    public const int PackLimit = 10;

    /// <summary>Returns what a side's tokens carry from the start: the first side a sword, a rope and bread; the second a shield and bread.</summary>
    public static IReadOnlyList<string> KitOf(int side) =>
        side == 0 ? ["tactical:sword", "tactical:rope", "tactical:bread"] : ["tactical:shield", "tactical:bread"];

    /// <summary>
    /// The tactical module's pack rules: an item takes the space and weight its kind gives (<see cref="Kinds"/>; an unknown kind
    /// takes one cell and weighs nothing), and a pack holds no more than <see cref="PackLimit"/> by weight; a new item goes to the
    /// end of the order.
    /// </summary>
    public sealed class PackRules : ContainerRules
    {
        static (Footprint Footprint, int Weight) Of(Inventories inventories, EntityId item) =>
            inventories.KindOf(item) is { } kind && Kinds.TryGetValue(kind, out var k) ? k : (Vitomir.Platform.Core.Footprint.One, 0);

        /// <inheritdoc/>
        public override Footprint Footprint(Inventories inventories, EntityId item) => Of(inventories, item).Footprint;

        /// <inheritdoc/>
        public override bool Fits(Inventories inventories, EntityId item, EntityId container, int area, int x, int y)
        {
            int load = 0;
            foreach (var held in inventories.Contents(container))
                if (held != item) load += Of(inventories, held).Weight * inventories.CountOf(held);
            return load + Of(inventories, item).Weight * inventories.CountOf(item) <= PackLimit;
        }

        /// <summary>Returns a pack's current load, by weight.</summary>
        public static int Load(Inventories inventories, EntityId container) =>
            inventories.Contents(container).Sum(i => Of(inventories, i).Weight * inventories.CountOf(i));
    }

    /// <summary>Gives <paramref name="token"/> a pack and fills it with its side's kit, each item wherever the rules find room for it.</summary>
    void Kit(EntityId token, int side)
    {
        if (Inventories is not { } inventories || Board is null) return;
        var world = gameWorld!;
        inventories.MakeContainer(token, PackShape.Name);
        foreach (var kind in KitOf(side))
        {
            var item = world.Create();
            inventories.MakeItem(item, kind);
            if (inventories.Put(item, token) != ItemRefusal.None) world.Destroy(item);
        }
    }

    /// <summary>The pack the board's screen shows: the first token's (the first one put on the board), or none.</summary>
    public EntityId ShownPack => Board is { } b && b.Tokens.Count > 0 ? b.Entity(b.Tokens[0]) : EntityId.None;

    /// <summary>Whether the board's screen shows the pack as a list (else as a grid): the player's choice, presentation only.</summary>
    public bool AsList { get; private set; }

    bool packChanged = true;
    World? gameWorld;

    /// <summary>
    /// Moves the shown pack's item at <paramref name="index"/> (its place in the order) so its corner is at (<paramref name="x"/>,
    /// <paramref name="y"/>): the screen's drag, if the platform's checks and the pack's rules allow it. Returns why it was refused,
    /// or none.
    /// </summary>
    public ItemRefusal MoveItem(int index, int x, int y)
    {
        if (Inventories is not { } inventories || ShownPack is var pack && pack.IsNone) return ItemRefusal.NotAContainer;
        var contents = inventories.Contents(pack);
        if (index < 0 || index >= contents.Count) return ItemRefusal.NotAnItem;
        return inventories.Put(contents[index], pack, 0, x, y);
    }

    /// <summary>Writes the shown pack into the screen's data: its items in order (name, cell, footprint), its load, and which view is shown.</summary>
    void ShowPack(IScreenData data)
    {
        packChanged = false;
        if (Inventories is not { } inventories || ShownPack is var pack && pack.IsNone) return;
        data.Clear("pack");
        foreach (var item in inventories.Contents(pack))
        {
            var at = inventories.Where(item)!.Value;
            var f = inventories.Rules.Footprint(inventories, item);
            string kind = inventories.KindOf(item) ?? "";
            data.Add("pack").Set("name", Text(kind.Replace(':', '.'), Empty)).Set("x", at.X).Set("y", at.Y)
                .Set("across", f.Across).Set("down", f.Down)
                .Set("cell", Text("tactical.cell", new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["x"] = (at.X + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["y"] = (at.Y + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                }));
        }
        data.Set("asList", AsList).Set("asGrid", !AsList)
            .Set("load", Text("tactical.load", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["load"] = PackRules.Load(inventories, pack).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["limit"] = PackLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));
    }

    /// <summary>Returns a sighting in the game's words.</summary>
    public string Describe(Sighting sighting) =>
        Text("tactical.sighting", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["round"] = sighting.Round.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["first"] = Name(sighting.First),
            ["second"] = Name(sighting.Second),
        });

    /// <summary>Returns a token's name in the game's words.</summary>
    public string Name(PersistentId token) =>
        Text("tactical.token", new Dictionary<string, string>(StringComparer.Ordinal) { ["number"] = token.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) });

    string Text(string id, IReadOnlyDictionary<string, string> values) =>
        Strings is { } s ? s.Format(id, values) : StringFormat.Fill(id, values);

    /// <summary>The story's model of this game (its triggers and state), created with the world.</summary>
    public Story? Story { get; private set; }

    /// <summary>The game's orders (the platform's), created with the world: its players' requests, applied on the next tick.</summary>
    public Orders? Orders { get; private set; }

    /// <summary>
    /// The game's orders: queue steps for a token (<see cref="GiveWords"/>), rest a token (<see cref="RestWords"/>), or move an item
    /// in a token's pack (<see cref="MoveWords"/>). Seat 0 (a single-player game, or the host) can order every token; any other seat
    /// only the tokens of the side with its number. An order that can't be read, names no token on the board, or isn't the seat's
    /// to give is refused with the reason; a move the pack refuses is refused with the pack's reason.
    /// </summary>
    public const string GiveOrder = "tactical:give", RestOrder = "tactical:rest", MoveOrder = "tactical:move";

    /// <summary>A step's letter in an order's words: wait, north, east, south, west.</summary>
    const string StepLetters = ".NESW";

    /// <summary>The words of a <see cref="GiveOrder"/>: the token's lasting name (packed) and its steps' letters.</summary>
    public static string GiveWords(PersistentId token, params Step[] steps) =>
        token.Packed.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + new string([.. steps.Select(x => StepLetters[(int)x])]);

    /// <summary>The words of a <see cref="RestOrder"/>: the token and the rounds of its rest.</summary>
    public static string RestWords(PersistentId token, int rounds) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{token.Packed} {rounds}");

    /// <summary>The words of a <see cref="MoveOrder"/>: the token whose pack it is, the item's place in the order, and the corner's cell.</summary>
    public static string MoveWords(PersistentId token, int index, int x, int y) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{token.Packed} {index} {x} {y}");

    /// <summary>Gets the token an order's first word names; returns why the seat can't order it, or null when it can.</summary>
    static string? Ordered(Board board, int seat, string word, out PersistentId token)
    {
        token = PersistentId.None;
        if (!ulong.TryParse(word, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out ulong packed))
            return "the order names no token";
        token = PersistentId.FromPacked(packed);
        if (!board.Tokens.Contains(token)) return $"no token {token} on the board";
        if (seat != 0 && board.Of(token).Side != seat) return $"the token {token} is not seat {seat}'s to order";
        return null;
    }

    static int Number(string word) =>
        int.TryParse(word, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : int.MinValue;

    string? Give(World w, Order order)
    {
        if (Board is not { } board || order.Words.Split(' ') is not [var who, var letters]) return "the order does not read";
        if (Ordered(board, order.Seat, who, out var token) is { } why) return why;
        var steps = new Step[letters.Length];
        for (int i = 0; i < letters.Length; i++)
        {
            int at = StepLetters.IndexOf(letters[i], StringComparison.Ordinal);
            if (at < 0) return $"no step \"{letters[i]}\"";
            steps[i] = (Step)at;
        }
        board.Give(token, steps);
        return null;
    }

    string? Rest(World w, Order order)
    {
        if (Board is not { } board || order.Words.Split(' ') is not [var who, var count]) return "the order does not read";
        if (Ordered(board, order.Seat, who, out var token) is { } why) return why;
        int rounds = Number(count);
        if (rounds < 1) return "a rest of no rounds";
        board.Rest(token, rounds);
        return null;
    }

    string? Move(World w, Order order)
    {
        if (Board is not { } board || Inventories is not { } inventories || order.Words.Split(' ') is not [var who, var i, var x, var y])
            return "the order does not read";
        if (Ordered(board, order.Seat, who, out var token) is { } why) return why;
        var pack = board.Entity(token);
        var contents = inventories.Contents(pack);
        int index = Number(i);
        if (index < 0 || index >= contents.Count) return ItemRefusal.NotAnItem.ToString();
        var refused = inventories.Put(contents[index], pack, 0, Number(x), Number(y));
        return refused == ItemRefusal.None ? null : refused.ToString();
    }

    /// <summary>
    /// The story state its rules keep: the number of sightings, the round of the first one, the number of tokens caught resting,
    /// whether the skirmish has begun (at the third sighting), and its round.
    /// </summary>
    public const string Sightings = "tactical:sightings", FirstSighting = "tactical:first_sighting_round", Surprises = "tactical:surprises",
        SkirmishBegun = "tactical:skirmish", SkirmishRound = "tactical:skirmish_round";

    public void Register(WorldBuilder world)
    {
        var w = world.Peek;
        var ids = new PersistentIds(w);
        var places = new PlaceScopes();
        var timers = new Timers(w, places);
        var story = Story = new Story(places);
        Time = new RoundsTime(RoundTicks);
        Board = new Board(w, ids, places, timers, BoardCells, BoardCells, RoundTicks, SightCells, story);
        // The story's rules (its data) on the board's triggers, with the module's hooks; what they keep is the story's state, saved
        // with the world.
        var board = Board;
        var dialogue = Dialogue = new Dialogue(story);
        gameWorld = w;
        var names = new NameTable();
        world.Service(names);
        var inventories = Inventories = Inventories.AddTo(world, places, story, names);
        var orders = Orders = Orders.AddTo(world);
        orders.On(GiveOrder, Give);
        orders.On(RestOrder, Rest);
        orders.On(MoveOrder, Move);
        inventories.Rules = new PackRules();
        inventories.Shape(PackShape);
        Board.TokenPut += (token, entity) => Kit(entity, w.Get<Token>(entity).Side);
        story.On(Inventories.Placed, _ => packChanged = true);
        story.On(Inventories.Taken, _ => packChanged = true);
        var parley = Parley;
        Hooks = new StoryHooks()
            .Condition("tactical:resting", (t, args) => board.Resting(Who(t, args)))
            .Effect("tactical:rest", (t, args) =>
            {
                var token = board.NameOf(Who(t, args));
                if (!token.IsNone) board.Rest(token, Math.Max(1, (int)args.Number("rounds", 1)));
            })
            .Effect("tactical:parley", (t, args) =>
            {
                if (parley is not null)
                    dialogue.Start(t.Place, parley, id: (int)t.A, flags: 0, Ms(w),
                                   new Dictionary<string, EntityId>(StringComparer.Ordinal) { [First] = t.Subject, [Second] = t.Other });
            });
        dialogue.Hooks = Hooks;
        dialogue.Graphs = name => parley is not null && name == parley.Name ? parley : null;
        Rules?.Attach(story, Hooks);
        world.Component<Token>()
            .Service(ids)
            .Service(places)
            .Service(timers)
            .Service(story)
            .Service(dialogue)
            .Service(Board)
            .UseTime(Time)
            .System(Phase.Resolve, 0, "tactical.board", Board.Tick)
            .System(Phase.Resolve, 1, "tactical.dialogue", stepped => dialogue.Step(Ms(stepped)))
            .System(Phase.Post, 0, "tactical.sounds", Sounds)
            .System(Phase.Post, 1, "tactical.screen", Show);
        // The board's own part of a save; the tokens, their names and the rests' timers are the world's (the platform's section).
        Board.Loaded += () => heard = Board.Sightings.Count;   // what was heard before the save is not heard again
        world.Services.Find<ISaves>()?.Register(Board);
        // The board's screen, when the program offers screens: opened now, shown from the first tick, with its actions handled.
        if (Screens is { } screens && assets is not null)
        {
            var screen = BoardScreen = screens.Open(assets.Own("screens/board"));
            screens.Acted += a =>
            {
                if (a.Screen != screen.Id) return;
                asked.Add(a);
                if (a.Name == "view") { AsList = !AsList; packChanged = true; }
                else if (a.Name == "move" && a.Argument.Split(' ') is [var i, var x, var y] && int.TryParse(i, out int index)
                         && int.TryParse(x, out int cx) && int.TryParse(y, out int cy) && Board.Tokens.Count > 0)
                    orders.Ask(MoveOrder, MoveWords(Board.Tokens[0], index, cx, cy));     // the shown pack's: applied on the next tick
            };
            Board.Loaded += () => { shownRound = -1; packChanged = true; };      // a loaded board is shown afresh
        }
    }
}
