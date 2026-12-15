// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's things as the platform's entities (Vitomir's own): the first move of Classic's world onto the platform's.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using PlatformCore = Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// The platform's world for one Classic game (Vitomir's own). One per game, as the GUID counter is (<see cref="ThingGuids.Platform"/>):
/// a campaign's places share it, and a place loaded on its own has its own. It is built as any module's world is, with
/// Classic's time policy (<see cref="FrameTime"/>: one step for each step of the game's clock, by that step's own time), the
/// platform's lasting names (<see cref="PersistentIds"/>, in the space <see cref="SpaceName"/>), its places
/// (<see cref="PlaceScopes"/>) and its timers.
///
/// <b>Every thing an entity.</b> A thing gets its entity (<see cref="WorldThing.Entity"/>) the moment a place's GUID table
/// first holds it (the scene's things as the place is read, a thing made, brought back by a load, spawned, or carried in by a
/// journey) and loses it once no loaded place's table holds it any more (deleted, or its place let go). The table is the
/// right measure, not the world's list: 1.1 keeps a thing's GUID registered while it is carried, out of the world, and so
/// does Vitomir. A thing taken out of a table and put back before the game's next step (a drop, a renumbering) keeps its
/// entity; the ones gone are settled at each step (<see cref="Settle"/>).
///
/// <b>A thing's lasting name is its GUID</b> (the space <see cref="SpaceName"/>, the GUID's own number): 1.1's GUIDs already
/// name one thing for the whole game. Vitomir's places each keep their own table, and a party member or a carried item that
/// journeys is a new Classic thing in the new place under the same GUID, its old body left behind (out of the world, still in
/// the old place's table, until the party comes back and the place gives the number up): so a GUID may be held by more than
/// one thing at once (<see cref="Report.Shared"/>). <b>The traveler stays one entity</b> (<see cref="Cross"/>): the new body
/// takes the entity and the name the old one had, and the body left behind is given a new entity with no name. So across
/// journeys a character, and everything it carries, is the same entity of the world, as 1.1's one table has it one thing.
/// A name stays with the entity holding it while that entity is still one of its GUID's; when it is not, the newest thing
/// under the GUID takes it. A load's placeholders (<see cref="ThingGuids.IsPlaceholder"/>) are no names.
///
/// <b>Its time is the game's clock</b>: each step of a place's simulation hands its clock in (<see cref="Stepped"/>), and when
/// that has gone on past the world's, the world takes one step by the difference, so <see cref="World.Seconds"/> (the frame
/// policy's own seconds) is the clock exactly. Places stepped beside the party's on a network host, on the same clock, add
/// nothing.
///
/// <b>Its state, a kind at a time</b> (<see cref="Stores"/>). Where a thing is (<see cref="ThingPlacement"/>), its flags
/// (<see cref="ThingFlagWord"/>), how it moves (<see cref="ThingPhysics"/>), its body's size and shape
/// (<see cref="ThingShape"/>), its model and how it is drawn (<see cref="ThingLook"/>, its words in <see cref="Names"/>), where it
/// came from (<see cref="ThingOrigin"/>), its kind's words (<see cref="ThingKindWords"/>), its sound (<see cref="ThingSound"/>) and
/// what it rides and what rides it (<see cref="ThingRide"/>, by entity), its track (<see cref="ThingTrack"/>) and its model's
/// state (<see cref="ThingFx"/>, for a thing whose model has any) are its entity's components while it has one: the
/// thing's properties read and write the stores, and the thing keeps them itself only while it has no entity (handed over
/// as the entity is made, and taken back as it goes). The rest of a thing's state is still the thing's own, and moves into
/// the stores kind by kind; the numbers are the same wherever they are kept, so what the game does is as before.
/// </summary>
public sealed class PlatformWorld
{
    /// <summary>The lasting names' space for Classic's things: a thing's name is its GUID in it.</summary>
    public const string SpaceName = "classic";

    readonly Dictionary<WorldThing, int> registered = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<int, List<WorldThing>> holders = [];
    readonly Dictionary<EntityId, WorldThing> byEntity = [];
    readonly HashSet<int> renamed = [];
    readonly List<WorldThing> unregistered = [];
    int doomed;

    public PlatformWorld()
    {
        var builder = new WorldBuilder(0).UseTime(Time)
            .Component<ThingPlacement>().Component<ThingFlagWord>().Component<ThingPhysics>().Component<ThingShape>()
            .Component<ThingLook>().Component<ThingOrigin>().Component<ThingKindWords>().Component<ThingSound>()
            .Component<ThingRide>().Component<ThingTrack>().Component<ThingFx>().Component<ThingLists>().Component<ThingHold>()
            .Component<ThingEffect>();
        Ids = new PersistentIds(builder.Peek);
        Timers = new Timers(builder.Peek, Places);
        Story = new Story(Places);
        Scenes = new Scenes(Places, Story);
        Mover = new ClassicMover(this);
        Pathfinder = new ClassicPathfinder(this);
        Scenes.Mover = Mover;                               // the scenes' cast put and walked by 1.1's walkers
        Dialogue = new Dialogue(Story) { Rules = new Rpg.ClassicDialogueRules() };   // 1.1's conversations had through the platform's
        Inventories = Inventories.AddTo(builder, Places, Story, Names);                // 1.1's inventories said in the platform's
        builder.Service(Ids).Service(Places).Service(Timers).Service(Names).Service(Story).Service(Scenes).Service(Dialogue)
               .Service<IMover>(Mover).Service<IPathfinder>(Pathfinder);
        World = builder.Build();
        Space = Ids.Space(SpaceName);
        Stores = new ThingStores(World, Names) { ThingOf = ThingOf };
        Inventories.Shape(ClassicItems.Shape);
        Inventories.Rules = new ClassicItems.Rules(this);
        foreach (var kind in ClassicTriggers.Kinds) Story.On(kind, Hand);
        Rpg.Conversation.Hear(Dialogue, Story);
    }

    /// <summary>The platform's world itself.</summary>
    public PlatformCore.World World { get; }

    /// <summary>The stores of the things' state moved into the world so far (<see cref="ThingStores"/>).</summary>
    public ThingStores Stores { get; }

    /// <summary>The world's words: what the things' components hold by number (a model's file, a motion set).</summary>
    public NameTable Names { get; } = new();

    /// <summary>Where each thing with an entity is (<see cref="ThingPlacement"/>): its placement while it has one.</summary>
    public Store<ThingPlacement> Placements => Stores.Placements;

    /// <summary>The game's time policy: a step for each step of the game's clock.</summary>
    public FrameTime Time { get; } = new();

    /// <summary>The world's lasting names.</summary>
    public PersistentIds Ids { get; }

    /// <summary>The world's places: each place of the game its own (<see cref="PlaceOf"/>).</summary>
    public PlaceScopes Places { get; } = new();

    /// <summary>The world's timers: the scripts' timers on each place's own clock.</summary>
    public Timers Timers { get; }

    /// <summary>
    /// The world's story: the Classic game's triggers (<see cref="ClassicTriggers"/>), each handed by the game's own handler,
    /// registered first, to the scripts of its place.
    /// </summary>
    public Story Story { get; }

    /// <summary>
    /// The world's scenes: the Classic game's cutscenes said in its places' scenes (<see cref="Mirror"/>), and any other module's
    /// begun there.
    /// </summary>
    public Scenes Scenes { get; }

    /// <summary>
    /// The world's dialogue: the Classic game's conversations, one per place, had through the platform's runner with 1.1's rules
    /// (<see cref="Rpg.ClassicDialogueRules"/>; <see cref="Rpg.Conversations.Run"/>), its triggers told to the conversation's script.
    /// </summary>
    public Dialogue Dialogue { get; }

    /// <summary>
    /// The world's inventories: the Classic game's characters' items said in them (<see cref="ClassicItems"/>,
    /// <see cref="MirrorItems"/>), read by the others, changed by the game's own rules alone.
    /// </summary>
    public Inventories Inventories { get; }

    readonly System.Runtime.CompilerServices.ConditionalWeakTable<WorldThing, ClassicItems.Said> itemsSaid = new();

    /// <summary>
    /// The game's inventories said in the world's (<see cref="ClassicItems"/>): for every character of <paramref name="place"/>,
    /// each item it lists (with an entity) placed in its container in the list's order, at the area its slot mask names and the
    /// cell it says, its count its amount; an item it no longer lists that the model still has in its container taken out, loose.
    /// Only a character whose list, places, counts or entity changed since it was last said is said again. Called at the end of
    /// every step of the place.
    /// </summary>
    public void MirrorItems(Location place)
    {
        foreach (var thing in place.Things)
        {
            if (thing.Actor is not { } actor || !World.Alive(thing.Entity)) continue;
            var was = itemsSaid.GetOrCreateValue(thing);
            var list = actor.Inventory.Items;
            if (Same(was, thing.Entity, list)) continue;
            if (!World.Has<ContainerSpec>(thing.Entity)) Inventories.MakeContainer(thing.Entity, ClassicItems.ShapeName);
            var now = new List<(Rpg.Item, EntityId, int, (int, int), int)>(list.Count);
            long order = 0;
            foreach (var item in list)
            {
                if (item.Thing is not { } it || !World.Alive(it.Entity)) continue;
                int count = Math.Max(1, item.Amount);
                if (!Inventories.IsItem(it.Entity)) Inventories.MakeItem(it.Entity, ClassicItems.KindOf(item), count);
                else if (Inventories.CountOf(it.Entity) != count) Inventories.SetCount(it.Entity, count);
                int area = ClassicItems.AreaOf(item.Location);
                bool grid = ClassicItems.Shape.Areas[area].Kind == AreaKind.Grid;
                Inventories.Place(it.Entity, thing.Entity, area, grid ? item.Cell.X : 0, grid ? item.Cell.Y : 0, order++);
                now.Add((item, it.Entity, item.Location, item.Cell, item.Amount));
            }
            foreach (var (_, gone, _, _, _) in was.Items)
                if (!now.Exists(n => n.Item2 == gone) && World.Alive(gone) && Inventories.Where(gone) is { } at && at.Container == was.Container)
                    Inventories.Take(gone);
            was.Container = thing.Entity;
            was.Items.Clear();
            was.Items.AddRange(now);
        }
    }

    /// <summary>Returns whether what was said of a character is what it lists now, in the same order, at the same places.</summary>
    bool Same(ClassicItems.Said was, EntityId container, IReadOnlyList<Rpg.Item> list)
    {
        if (was.Container != container) return false;
        int i = 0;
        foreach (var item in list)
        {
            if (item.Thing is not { } it || !World.Alive(it.Entity)) continue;
            if (i >= was.Items.Count) return false;
            var w = was.Items[i++];
            if (!ReferenceEquals(w.Item, item) || w.Entity != it.Entity || w.Location != item.Location || w.Cell != item.Cell || w.Count != item.Amount)
                return false;
        }
        return i == was.Items.Count;
    }

    /// <summary>The game's movement as the shared services ask it (<see cref="ClassicMover"/>), the world's <c>IMover</c>.</summary>
    public ClassicMover Mover { get; }

    /// <summary>The game's way-finding as the shared services ask it (<see cref="ClassicPathfinder"/>), the world's <c>IPathfinder</c>.</summary>
    public ClassicPathfinder Pathfinder { get; }

    /// <summary>
    /// Returns whether a scene not the game's own holds <paramref name="thing"/>'s mind in <paramref name="place"/> (Vitomir's own): another
    /// module's scene holding the place's minds beyond what the game itself said there (<see cref="Mirror"/>), or directing the
    /// thing. The game's own holds are its own state's (the main flags word), which its minds read already; so with no other
    /// module's scene, never. Asked by the minds' gate (<see cref="Ai.Minds"/>), beside the script's off switch.
    /// </summary>
    public bool MindHeldByScene(Location place, WorldThing thing)
    {
        if (!Scenes.AnyRunning || !placeOf.TryGetValue(place, out var box)) return false;
        var id = box.Value;
        if (!Scenes.IsRunning(id)) return false;
        if (Scenes.Holding(id, SceneHolds.Minds) && (Mirrored(id) & SceneHolds.Minds) == 0) return true;
        return !thing.Entity.IsNone && Scenes.Directs(id, thing.Entity);
    }

    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Location, System.Runtime.CompilerServices.StrongBox<PlaceId>> placeOf = new();
    readonly Dictionary<PlaceId, WeakReference<Location>> locationOf = [];
    int placesMade;

    /// <summary>
    /// A place of the game as one of the world's places, its own from the first asking: named by its level and the order it
    /// was first asked for (a place built again, as a chapter's rebuild or a later visit after it was let go, is another).
    /// </summary>
    public PlaceId PlaceOf(Location place)
    {
        if (placeOf.TryGetValue(place, out var known)) return known.Value;
        var id = Places.Place($"{place.Name}#{++placesMade}");
        placeOf.Add(place, new(id));
        locationOf[id] = new(place);
        return id;
    }

    /// <summary>The place of the game that is <paramref name="id"/>, or none (never asked for, or let go since).</summary>
    public Location? LocationOf(PlaceId id) => locationOf.TryGetValue(id, out var weak) && weak.TryGetTarget(out var place) ? place : null;

    /// <summary>The number of <see cref="SpaceName"/>.</summary>
    public uint Space { get; }

    /// <summary>Things held by some place's GUID table now, each with its entity.</summary>
    public int Things => registered.Count;

    /// <summary>The thing an entity is, or null.</summary>
    public WorldThing? ThingOf(EntityId entity) => byEntity.GetValueOrDefault(entity);

    /// <summary>A GUID's lasting name.</summary>
    public PersistentId NameOf(int guid) => new(Space, unchecked((uint)guid));

    /// <summary>Returns whether a GUID is a name at all: a real number, not 0 and not a load's placeholder.</summary>
    public static bool Named(int guid) => guid > 0 && !ThingGuids.IsPlaceholder(guid);

    /// <summary>
    /// The two bodies of a crossing swap entities, so their rides swap too: each body's ride component goes with it, and every
    /// pointer at either entity (what a thing rides, whose list it is on, the next on a list, a list's first) is turned to the
    /// other, so each still names the body it named.
    /// </summary>
    void SwapRides(EntityId a, EntityId b)
    {
        var rides = Stores.Ride;
        (rides.Get(a), rides.Get(b)) = (rides.Get(b), rides.Get(a));
        static EntityId Turn(EntityId e, EntityId a, EntityId b) => e == a ? b : e == b ? a : e;
        foreach (ref var r in rides.Data)
        {
            r.Parent = Turn(r.Parent, a, b);
            r.First = Turn(r.First, a, b);
            r.ListedBy = Turn(r.ListedBy, a, b);
            r.Next = Turn(r.Next, a, b);
        }
    }

    /// <summary>
    /// A Classic trigger raised (<see cref="ClassicTriggers"/>): <paramref name="kind"/> about <paramref name="subject"/>, with
    /// <paramref name="other"/>, in <paramref name="place"/>, run through the world's story at once (its handlers, the game's first,
    /// in that place's scope). The game's own handler tells <paramref name="scripts"/> (the scripts that raised it) about the
    /// very things named, entity or none, and <paramref name="with"/> (what the scripts need that is no thing, as a blow's
    /// weapon), and its answer is this one's: whether a script heard a click or a death, whether one let an item be picked up
    /// or used. <paramref name="a"/> and <paramref name="b"/> are the trigger's first two numbers (an arrival's frame, a blow's
    /// damage, a damage's type). A trigger about the place itself (the weather changed) has no subject. Another module's
    /// handlers hear after; a trigger of these kinds that another module raises is told to the scripts of its place
    /// (<see cref="LocationOf"/>), about its subject and other by entity, with nothing else.
    /// </summary>
    public bool Raise(string kind, Location place, IScriptObjects scripts, WorldThing? subject, WorldThing? other,
                      double a = 0, object? with = null, double b = 0)
    {
        var frame = new Raising(new Trigger(kind, PlaceOf(place))
                                { Subject = subject?.Entity ?? EntityId.None, Other = other?.Entity ?? EntityId.None, A = a, B = b },
                                scripts, subject, other, with);
        raising.Push(frame);
        try { Story.Raise(frame.Trigger); }
        finally { raising.Pop(); }
        return frame.Answer;
    }

    sealed class Raising(Trigger trigger, IScriptObjects scripts, WorldThing? subject, WorldThing? other, object? with)
    {
        public Trigger Trigger { get; } = trigger;
        public IScriptObjects Scripts { get; } = scripts;
        public WorldThing? Subject { get; } = subject;
        public WorldThing? Other { get; } = other;
        public object? With { get; } = with;
        public bool Told { get; set; }
        public bool Answer { get; set; }
    }

    readonly Stack<Raising> raising = new();

    /// <summary>The Classic game's handler of its own triggers: the scripts told.</summary>
    void Hand(Trigger trigger)
    {
        if (raising.TryPeek(out var f) && !f.Told && f.Trigger == trigger)
        {
            f.Told = true;
            f.Answer = f.Scripts.Heard(trigger, f.Subject, f.Other, f.With);
            return;
        }
        if (LocationOf(trigger.Place) is not { ScriptObjects: { } scripts }) return;
        var subject = ThingOf(trigger.Subject);
        if (subject is null && !trigger.Subject.IsNone) return;                       // a thing no longer in the world
        scripts.Heard(trigger, subject, trigger.Other.IsNone ? null : ThingOf(trigger.Other), null);
    }

    readonly Dictionary<PlaceId, SceneHolds> mirrored = [];
    PlaceId? cameraIn;

    /// <summary>
    /// The Classic game's cutscene said in <paramref name="place"/>'s scene (<see cref="ClassicScenes"/>): the scene there is
    /// made to hold <paramref name="wanted"/> as far as the game holds it. With no scene running there and something wanted, the
    /// game begins its own (<see cref="ClassicScenes.Name"/>), and ends it once it wants nothing, with what it held then
    /// (<see cref="Scenes.Ended"/>'s number). In another module's scene there, the game holds what it wants that the scene does not
    /// and lets go of only what it took itself. <paramref name="hasCamera"/>: the game's camera is in this place (its simulation's),
    /// and the camera's holds (<see cref="ClassicScenes.CameraHolds"/>) leave whatever place they were said in before; a place
    /// stepped without it keeps the camera's holds as they are. Called the moment a script changes either (its natives) and at the
    /// end of every step.
    /// </summary>
    public void Mirror(Location place, SceneHolds wanted, bool hasCamera)
    {
        var id = PlaceOf(place);
        if (hasCamera)
        {
            if (cameraIn is { } was && was != id) HoldIn(was, Mirrored(was) & ~ClassicScenes.CameraHolds);
            cameraIn = id;
        }
        else
            wanted = (wanted & ~ClassicScenes.CameraHolds)
                     | (cameraIn == id ? Mirrored(id) & ClassicScenes.CameraHolds : SceneHolds.None);
        HoldIn(id, wanted);
    }

    /// <summary>A place of the game let go: the game's holds in its scene let go, its own scene there ended.</summary>
    public void LetGo(Location place)
    {
        if (!placeOf.TryGetValue(place, out var box)) return;
        HoldIn(box.Value, SceneHolds.None);
        if (cameraIn == box.Value) cameraIn = null;
    }

    /// <summary>Returns what the game holds in <paramref name="place"/>'s scene now (<see cref="Mirror"/>).</summary>
    public SceneHolds Mirrored(PlaceId place) =>
        Scenes.IsRunning(place) ? mirrored.GetValueOrDefault(place) : SceneHolds.None;

    void HoldIn(PlaceId id, SceneHolds wanted)
    {
        var mine = Mirrored(id);
        if (mine == wanted) { Keep(id, mine); return; }
        if (!Scenes.IsRunning(id))
        {
            Keep(id, wanted);                                       // before the trigger, for a handler that asks
            if (!Scenes.Begin(id, ClassicScenes.Name, wanted)) Keep(id, SceneHolds.None);
            return;
        }
        bool own = Scenes.Name(id) == ClassicScenes.Name;
        var add = wanted & ~Scenes.Holds(id);
        var drop = mine & ~wanted;
        if (own && ((mine | add) & ~drop) == SceneHolds.None)
        {
            // Ended holding what it held (Scenes.Ended's number), not after letting it go.
            Keep(id, SceneHolds.None);
            Scenes.End(id);
            return;
        }
        if (add != SceneHolds.None) Scenes.Hold(id, add);
        if (drop != SceneHolds.None) Scenes.Release(id, drop);
        Keep(id, (mine | add) & ~drop);
    }

    void Keep(PlaceId id, SceneHolds mine)
    {
        if (mine == SceneHolds.None) mirrored.Remove(id);
        else mirrored[id] = mine;
    }

    /// <summary>A place's GUID table took <paramref name="thing"/> under <paramref name="guid"/>: its entity, if it has none.</summary>
    internal void Joined(WorldThing thing, int guid)
    {
        int n = registered.GetValueOrDefault(thing);
        registered[thing] = n + 1;
        if (n == 0 && !World.Alive(thing.Entity))
        {
            thing.Entity = World.Create();
            byEntity[thing.Entity] = thing;
            thing.HandTo(Stores);
        }
        if (!holders.TryGetValue(guid, out var list)) holders[guid] = list = [];
        list.Add(thing);
        renamed.Add(guid);
    }

    /// <summary>A place's GUID table let <paramref name="thing"/> go from under <paramref name="guid"/>.</summary>
    internal void Left(WorldThing thing, int guid)
    {
        if (holders.TryGetValue(guid, out var list))
        {
            int at = list.LastIndexOf(thing);
            if (at >= 0) list.RemoveAt(at);
            if (list.Count == 0) holders.Remove(guid);
        }
        renamed.Add(guid);
        if (!registered.TryGetValue(thing, out int n)) return;
        if (n > 1) { registered[thing] = n - 1; return; }
        registered.Remove(thing);
        unregistered.Add(thing);
    }

    /// <summary>
    /// A journey's traveler stays one entity: <paramref name="now"/>, the body a journey made for
    /// <paramref name="was"/> in the place it arrives at (under the same GUID), takes <paramref name="was"/>'s entity and its
    /// lasting name, and <paramref name="was"/>, the body left behind, takes the entity just made for <paramref name="now"/>,
    /// with no name. Each keeps its own state (where it is, its flags, how it moves, its body, its model, the rest): the traveler's
    /// entity holds the new body's. Nothing is done unless both are things of this world, each with its entity, under one
    /// GUID. Returns whether it crossed.
    /// </summary>
    public bool Cross(WorldThing was, WorldThing now)
    {
        if (ReferenceEquals(was, now) || was.Guid != now.Guid) return false;
        if (!World.Alive(was.Entity) || !World.Alive(now.Entity)) return false;
        if (!ReferenceEquals(ThingOf(was.Entity), was) || !ReferenceEquals(ThingOf(now.Entity), now)) return false;
        var traveller = was.Entity;
        var made = now.Entity;
        was.TakeBack(rides: false);
        now.TakeBack(rides: false);
        (was.Entity, now.Entity) = (made, traveller);
        byEntity[traveller] = now;
        byEntity[made] = was;
        was.HandTo(Stores, rides: false);
        now.HandTo(Stores, rides: false);
        SwapRides(traveller, made);
        // The name is the traveler's: bound to it, and to nothing else.
        if (!Ids.Of(made).IsNone) Ids.Release(made);
        if (Named(now.Guid))
        {
            var name = NameOf(now.Guid);
            var had = Ids.Find(name);
            if (had != traveller)
            {
                if (!had.IsNone) Ids.Release(had);
                if (!Ids.Of(traveller).IsNone) Ids.Release(traveller);
                Ids.Bind(traveller, name);
            }
        }
        return true;
    }

    /// <summary>
    /// Brings the entities up to the tables: a thing no table holds any more loses its entity (destroyed at the world's next
    /// step) and its name; each GUID taken or let go since keeps its name where it is, when that entity is still one of the
    /// GUID's things, else names the newest thing under it.
    /// </summary>
    public void Settle()
    {
        // Every leaving thing's state is taken back before any entity goes, so a ride between two of them is still found.
        var once = new HashSet<WorldThing>(ReferenceEqualityComparer.Instance);
        var leaving = unregistered.Where(t => once.Add(t) && !registered.ContainsKey(t) && World.Alive(t.Entity)).ToList();
        foreach (var t in leaving) t.TakeBack();
        foreach (var t in leaving) Riders.LetOff(Stores, t.Entity);
        foreach (var t in leaving)
        {
            Ids.Release(t.Entity);
            byEntity.Remove(t.Entity);
            World.Destroy(t.Entity);
            doomed++;
            t.Entity = EntityId.None;
        }
        unregistered.Clear();
        if (renamed.Count == 0) return;
        // Each name let go of first, then given: a name may pass from one thing to another in the same settle.
        var given = new List<(EntityId Entity, PersistentId Name)>();
        foreach (int guid in renamed)
        {
            if (!Named(guid)) continue;
            var name = NameOf(guid);
            var had = Ids.Find(name);
            if (!holders.TryGetValue(guid, out var list)) list = null;
            if (!had.IsNone && list is not null && list.Exists(t => t.Entity == had)) continue;   // still one of its own
            var holder = list is not null ? list[^1].Entity : EntityId.None;
            if (had == holder) continue;
            if (!had.IsNone) Ids.Release(had);
            if (World.Alive(holder)) given.Add((holder, name));
        }
        renamed.Clear();
        foreach (var (entity, name) in given)
        {
            if (!Ids.Of(entity).IsNone) Ids.Release(entity);
            Ids.Bind(entity, name);
        }
    }

    /// <summary>
    /// A place's simulation stepped its clock to <paramref name="clock"/>: what it changed in the tables settled, and when the
    /// clock has gone on past the world's, the world steps by the difference (the things it let go are gone then).
    /// </summary>
    internal void Stepped(float clock)
    {
        // The game reads only the things' state here, which settling and stepping never change, so a fault in either
        // must never stop play: it is kept for the check to name.
        try
        {
            Settle();
            double was = World.Seconds;
            if (clock <= was) return;
            Time.Elapse(clock - was);
            while (Time.TakeTick())
            {
                World.Step();
                doomed = 0;
                Stores.RecordsLetGo = 0;
            }
        }
        catch (InvalidOperationException e) { Fault ??= e.Message; }
    }

    /// <summary>The first fault a step of the game met in this world, or null (<see cref="Check"/> names it).</summary>
    public string? Fault { get; private set; }

    /// <summary>What <see cref="Check"/> found.</summary>
    /// <param name="Things">The things the loaded places' tables hold.</param>
    /// <param name="Places">The loaded places looked at.</param>
    /// <param name="Shared">GUIDs held by more than one thing (a journey's bodies left behind).</param>
    /// <param name="Problems">Every way the world and the tables disagree; none when they agree.</param>
    public sealed record Report(int Things, int Places, int Shared, IReadOnlyList<string> Problems)
    {
        public bool Agrees => Problems.Count == 0;
    }

    /// <summary>
    /// Returns whether every thing of <paramref name="loaded"/> is exactly one entity and every entity a thing of theirs: each thing
    /// a table holds is held under its own GUID and has a live entity that is its own; nothing held by a place no longer loaded;
    /// as many live entities as things; each GUID's name held by one of the things under it; and, given the game's
    /// <paramref name="clock"/>, the world's time that clock.
    /// </summary>
    public Report Check(IEnumerable<Location> loaded, float? clock = null)
    {
        var problems = new List<string>();
        if (Fault is not null) problems.Add($"a step met a fault: {Fault}");
        try { Settle(); }
        catch (InvalidOperationException e) { problems.Add($"settling met a fault: {e.Message}"); }
        var places = loaded.Distinct().ToList();
        var held = new HashSet<WorldThing>(ReferenceEqualityComparer.Instance);
        foreach (var place in places)
        {
            if (!ReferenceEquals(place.Guids.Platform, this)) { problems.Add($"{place.Name} belongs to another game's world"); continue; }
            foreach (var (guid, thing) in place.GuidEntries)
            {
                held.Add(thing);
                if (thing.Guid != guid) problems.Add($"{place.Name}'s GUID table holds {Name(thing)} under {guid}");
            }
            foreach (var thing in place.Things)
                if (!held.Contains(thing)) problems.Add($"{Name(thing)} is in {place.Name}'s world and not its GUID table");
        }
        foreach (var thing in held)
        {
            if (!World.Alive(thing.Entity)) problems.Add($"{Name(thing)} has no entity");
            else if (!ReferenceEquals(byEntity.GetValueOrDefault(thing.Entity), thing)) problems.Add($"{Name(thing)}'s entity {thing.Entity} is not its own");
            else if (!thing.KeptInWorld || !Placements.Has(thing.Entity) || !Stores.Flags.Has(thing.Entity) || !Stores.Physics.Has(thing.Entity)
                     || !Stores.Shape.Has(thing.Entity) || !Stores.Look.Has(thing.Entity) || !Stores.Origin.Has(thing.Entity)
                     || !Stores.Words.Has(thing.Entity) || !Stores.Sound.Has(thing.Entity) || !Stores.Ride.Has(thing.Entity)
                     || !Stores.Track.Has(thing.Entity)
                     || (thing.Fx is { } fx ? !fx.IsBoundTo(Stores, thing.Entity) || !Stores.Fx.Has(thing.Entity) : Stores.Fx.Has(thing.Entity)))
                problems.Add($"{Name(thing)}'s state is not its entity's");
            if (thing.AttachedTo is { } on)
            {
                if (!registered.ContainsKey(on)) problems.Add($"{Name(thing)} rides {Name(on)}, which has no entity");
                else if (!on.Attachments.Any(a => ReferenceEquals(a.Child, thing))) problems.Add($"{Name(thing)} rides {Name(on)}, which does not list it");
            }
            foreach (var a in thing.Attachments)
            {
                if (!registered.ContainsKey(a.Child)) problems.Add($"{Name(a.Child)} rides {Name(thing)} and has no entity");
                else if (!ReferenceEquals(a.Child.AttachedTo, thing)) problems.Add($"{Name(a.Child)} is listed riding {Name(thing)} but rides another");
            }
            if (Stores.Ride.Has(thing.Entity))
            {
                ref var r = ref Stores.Ride.Get(thing.Entity);
                foreach (var (what, e) in new[] { ("rides", r.Parent), ("lists first", r.First), ("is listed by", r.ListedBy), ("has next", r.Next) })
                    if (!e.IsNone && ThingOf(e) is null) problems.Add($"{Name(thing)} {what} entity {e}, which is no thing's");
            }
        }
        foreach (var thing in registered.Keys)
            if (!held.Contains(thing)) problems.Add($"{Name(thing)} is still held by a place no longer loaded");
        int live = World.EntityCount - doomed - Stores.RecordsLetGo;
        if (live != registered.Count + Stores.Holds.Count + Stores.Effects.Count || byEntity.Count != registered.Count)
            problems.Add($"{live} entities live and {byEntity.Count} known for {registered.Count} things, {Stores.Holds.Count} holds and {Stores.Effects.Count} effects");
        int listed = 0, effects = 0;
        foreach (var thing in registered.Keys)
        {
            if (!World.Alive(thing.Entity) || !Stores.Lists.Has(thing.Entity)) continue;
            int n = 0;
            for (var e = Stores.Lists.Get(thing.Entity).FirstHold; !e.IsNone && n <= Stores.Holds.Count; n++)
            {
                if (!Stores.Holds.Has(e)) { problems.Add($"{Name(thing)} lists the hold {e}, which is none"); break; }
                if (Stores.Holds.Get(e).Owner != thing.Entity) problems.Add($"{Name(thing)} lists the hold {e}, which is another's");
                e = Stores.Holds.Get(e).Next;
            }
            listed += n;
            // Its effects: the chain in the world is its list, record for record and in its order.
            var all = thing.Effects.All;
            var at = Stores.Lists.Get(thing.Entity).FirstEffect;
            var last = EntityId.None;
            for (int i = 0; i < all.Count; i++)
            {
                if (at != all[i].Record) { problems.Add($"{Name(thing)}'s effect {i} ({all[i].Name}) is not the world's {i}th"); break; }
                if (Stores.Effects.Get(at).Owner != thing.Entity) problems.Add($"{Name(thing)}'s effect {i} ({all[i].Name}) is another's in the world");
                last = at;
                at = Stores.Effects.Get(at).Next;
            }
            if (!at.IsNone) problems.Add($"{Name(thing)} has more effects in the world than in its list");
            if (Stores.Lists.Get(thing.Entity).LastEffect != last) problems.Add($"{Name(thing)}'s last effect in the world is not its list's");
            effects += all.Count;
        }
        if (listed != Stores.Holds.Count) problems.Add($"{listed} holds listed by things and {Stores.Holds.Count} in the world");
        if (effects != Stores.Effects.Count) problems.Add($"{effects} effects on things and {Stores.Effects.Count} in the world");
        foreach (var (kind, count) in new[]
                 {
                     ("placements", Placements.Count), ("flags", Stores.Flags.Count), ("physics", Stores.Physics.Count),
                     ("shapes", Stores.Shape.Count), ("looks", Stores.Look.Count), ("origins", Stores.Origin.Count),
                     ("words", Stores.Words.Count), ("sounds", Stores.Sound.Count), ("rides", Stores.Ride.Count), ("tracks", Stores.Track.Count),
                     ("lists", Stores.Lists.Count),
                 })
            if (count - doomed != registered.Count) problems.Add($"{count - doomed} {kind} for {registered.Count} things");
        int withFx = registered.Keys.Count(t => t.Fx is not null);
        if (Stores.Fx.Count != withFx) problems.Add($"{Stores.Fx.Count} model states for {withFx} things with one");
        int shared = 0;
        foreach (var (guid, list) in holders)
        {
            if (list.Distinct(ReferenceEqualityComparer.Instance).Count() > 1) shared++;
            if (!Named(guid)) continue;
            var holder = Ids.Find(NameOf(guid));
            if (!list.Exists(t => t.Entity == holder))
                problems.Add($"GUID {guid}'s lasting name is held by {(ThingOf(holder) is { } other ? Name(other) : holder.ToString())}, none of its things");
        }
        if (clock is { } c && World.Seconds != c) problems.Add($"the world's time {World.Seconds:R} s is not the game's clock {c:R} s");
        return new(held.Count, places.Count, shared, problems);
    }

    static string Name(WorldThing t) => $"{t.Template} (GUID {t.Guid})";
}
