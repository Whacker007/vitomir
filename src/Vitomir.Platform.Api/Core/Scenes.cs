// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>What a scene holds while it runs (<see cref="Scenes"/>): any combination, or none.</summary>
[Flags]
public enum SceneHolds
{
    /// <summary>Nothing: play continues under the scene.</summary>
    None = 0,

    /// <summary>The player's input: the controls produce nothing, so the player's body stands as if every key were released.</summary>
    Input = 1,

    /// <summary>The camera: the view is the scene's shot (<see cref="Scenes.SetShot"/>) once it has one, not the player's camera.</summary>
    Camera = 2,

    /// <summary>
    /// The place's minds: none chooses anything new while held (the fighting AI drops its blows and blocks, a wanderer stands
    /// still); whatever a body is already doing (a blow under way) finishes.
    /// </summary>
    Minds = 4,
}

/// <summary>
/// A scene's camera shot: where the eye is, what it looks at (both in the world's units) and its vertical field of view in degrees.
/// </summary>
/// <param name="Eye">Where the eye is, in the world's units.</param>
/// <param name="LookAt">What it looks at, in the world's units.</param>
/// <param name="FieldOfView">Its vertical field of view, in degrees.</param>
public readonly record struct SceneShot(Vector3 Eye, Vector3 LookAt, float FieldOfView);

/// <summary>
/// The platform's scenes. A scene is a stretch of play that the story runs. A module begins one in a place (<see cref="Begin"/>),
/// naming it in its own namespace (<c>tactical:ambush</c>), and says what it holds (<see cref="SceneHolds"/>: the player's input,
/// the camera, the place's minds), which it can change while it runs (<see cref="Hold"/>, <see cref="Release"/>). It can give the
/// camera a shot (<see cref="SetShot"/>) and name the actors it directs, its cast (<see cref="Direct"/>): their minds and the
/// player's controls leave them alone whatever it holds, and the world's mover (<see cref="Mover"/>) moves them for it
/// (<see cref="Put"/>, <see cref="Walk"/>). It ends when its owner ends it (<see cref="End"/>). Only one scene runs at a time per
/// place: a second <see cref="Begin"/> there is refused while one is running.
/// <para>Beginning and ending raise the story's <see cref="Began"/> and <see cref="Ended"/> in the scene's place (the scene's name
/// as their word, what it held as their first number), after the scene has begun and after it has ended, so a handler sees the
/// scene's current state and can begin the next one. Scenes are saved with the world and are part of its digest.</para>
/// <para>Where a world registers this service (<c>WorldBuilder.Service(new Scenes(scopes, story))</c>), the platform's own systems
/// respect the holds: the input given to the world (<c>MovementServices.Step</c>), the player's controls, the camera, the fighting
/// AI and the wanderers. A world without it is unchanged. A module whose own systems keep their own camera, minds or input (the
/// Classic game) runs them by its own rules and reports what its place's scene holds, so the others know; it also respects the
/// others' holds and casts in its own minds, which read them the way the platform's AI does.</para>
/// </summary>
public sealed class Scenes(PlaceScopes places, Story story) : IDigestedService, IKeptState
{
    /// <summary>The kind raised when a scene begins (its name as the trigger's word, its holds as the first number).</summary>
    public const string Began = "platform:scene.began";

    /// <summary>The kind raised when a scene ends (its name as the trigger's word, what it held at the end as the first number).</summary>
    public const string Ended = "platform:scene.ended";

    sealed class Running(string name, SceneHolds holds)
    {
        public string Name = name;
        public SceneHolds Holds = holds;
        public bool HasShot;
        public SceneShot Shot;
        public readonly List<EntityId> Cast = [];
    }

    readonly SortedDictionary<uint, Running> running = [];

    /// <summary>The places where a scene is running now, in order.</summary>
    public IReadOnlyList<PlaceId> Places => [.. running.Keys.Select(n => new PlaceId(n))];

    /// <summary>Returns whether a scene is running in <paramref name="place"/>.</summary>
    public bool IsRunning(PlaceId place) => running.ContainsKey(place.Number);

    /// <summary>Whether a scene is running anywhere (a quick check before asking about a place).</summary>
    public bool AnyRunning => running.Count > 0;

    /// <summary>Returns the name of the scene running in <paramref name="place"/>, or null.</summary>
    public string? Name(PlaceId place) => running.TryGetValue(place.Number, out var r) ? r.Name : null;

    /// <summary>Returns what the scene running in <paramref name="place"/> holds (nothing when no scene is running).</summary>
    public SceneHolds Holds(PlaceId place) => running.TryGetValue(place.Number, out var r) ? r.Holds : SceneHolds.None;

    /// <summary>Returns whether a scene in <paramref name="place"/> holds every one of <paramref name="what"/>.</summary>
    public bool Holding(PlaceId place, SceneHolds what) => what != SceneHolds.None && (Holds(place) & what) == what;

    /// <summary>Returns whether a scene in the current place holds every one of <paramref name="what"/>.</summary>
    public bool HoldingHere(SceneHolds what) => Holding(places.Current, what);

    /// <summary>
    /// Begins a scene named <paramref name="name"/> in <paramref name="place"/>, holding <paramref name="holds"/>, and raises
    /// <see cref="Began"/>. Returns false (and raises nothing) while a scene is already running there.
    /// </summary>
    public bool Begin(PlaceId place, string name, SceneHolds holds)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (running.ContainsKey(place.Number)) return false;
        running[place.Number] = new Running(name, holds);
        story.Raise(new Trigger(Began, place) { Word = name, A = (int)holds });
        return true;
    }

    /// <summary>Ends the scene running in <paramref name="place"/> and raises <see cref="Ended"/>. Returns false when none is running there.</summary>
    public bool End(PlaceId place)
    {
        if (!running.Remove(place.Number, out var r)) return false;
        foreach (var actor in r.Cast) Mover?.Free(actor);       // its cast back to their own minds
        story.Raise(new Trigger(Ended, place) { Word = r.Name, A = (int)r.Holds });
        return true;
    }

    /// <summary>Makes the scene in <paramref name="place"/> hold <paramref name="more"/> as well. Returns false when none is running there.</summary>
    public bool Hold(PlaceId place, SceneHolds more)
    {
        if (!running.TryGetValue(place.Number, out var r)) return false;
        r.Holds |= more;
        return true;
    }

    /// <summary>Makes the scene in <paramref name="place"/> release <paramref name="less"/> and keep running. Returns false when none is running there.</summary>
    public bool Release(PlaceId place, SceneHolds less)
    {
        if (!running.TryGetValue(place.Number, out var r)) return false;
        r.Holds &= ~less;
        return true;
    }

    /// <summary>Sets the camera shot for the scene in <paramref name="place"/> (shown while it holds the camera). Returns false when none is running there.</summary>
    public bool SetShot(PlaceId place, in SceneShot shot)
    {
        if (!running.TryGetValue(place.Number, out var r)) return false;
        r.Shot = shot;
        r.HasShot = true;
        return true;
    }

    /// <summary>Gets the shot to draw in <paramref name="place"/>: the scene's, when it holds the camera and has set one.</summary>
    public bool TryShot(PlaceId place, out SceneShot shot)
    {
        if (running.TryGetValue(place.Number, out var r) && r.HasShot && (r.Holds & SceneHolds.Camera) != 0)
        {
            shot = r.Shot;
            return true;
        }
        shot = default;
        return false;
    }

    /// <summary>Gets the shot to draw in the current place (<see cref="TryShot"/>).</summary>
    public bool TryShotHere(out SceneShot shot) => TryShot(places.Current, out shot);

    /// <summary>
    /// Makes the scene in <paramref name="place"/> direct <paramref name="actor"/>: its mind and the player's controls leave it alone
    /// until the scene ends or releases it. Returns false when no scene is running there, and true (changing nothing) when the scene
    /// already directs it.
    /// </summary>
    public bool Direct(PlaceId place, EntityId actor)
    {
        if (!running.TryGetValue(place.Number, out var r)) return false;
        if (!r.Cast.Contains(actor)) r.Cast.Add(actor);
        return true;
    }

    /// <summary>Makes the scene in <paramref name="place"/> release <paramref name="actor"/>. Returns false when it wasn't directing it.</summary>
    public bool LetGo(PlaceId place, EntityId actor)
    {
        if (!running.TryGetValue(place.Number, out var r) || !r.Cast.Remove(actor)) return false;
        Mover?.Free(actor);
        return true;
    }

    /// <summary>
    /// The world's mover (<see cref="IMover"/>, the module's or the platform's), set when the world is built. The scene uses it to
    /// place and walk its cast (<see cref="Put"/>, <see cref="Walk"/>) and to free them when it releases them or ends. Null in a world
    /// without one: the scene can direct actors but not move them.
    /// </summary>
    public IMover? Mover { get; set; }

    /// <summary>
    /// Makes the scene in <paramref name="place"/> direct <paramref name="actor"/> (<see cref="Direct"/>) and puts it at
    /// <paramref name="at"/> facing <paramref name="facing"/> through the world's mover. Returns false when no scene is running there,
    /// the world has no mover, or the mover can't place it (it is directed either way).
    /// </summary>
    public bool Put(PlaceId place, EntityId actor, Vector3 at, Vector2 facing) =>
        Direct(place, actor) && Mover is { } m && m.Put(actor, at, facing);

    /// <summary>
    /// Makes the scene in <paramref name="place"/> direct <paramref name="actor"/> and walk it to <paramref name="mark"/> (running,
    /// with <paramref name="run"/>) through the world's mover, which reports when it has arrived (<see cref="IMover.TryStand"/>).
    /// Returns false when no scene is running there, the world has no mover, or the actor can't walk there.
    /// </summary>
    public bool Walk(PlaceId place, EntityId actor, Vector3 mark, bool run) =>
        Direct(place, actor) && Mover is { } m && m.Walk(actor, mark, run);

    /// <summary>Returns the actors the scene in <paramref name="place"/> directs, in the order it took them (empty when no scene is running).</summary>
    public IReadOnlyList<EntityId> Cast(PlaceId place) =>
        running.TryGetValue(place.Number, out var r) ? r.Cast : [];

    /// <summary>Returns whether the scene in <paramref name="place"/> directs <paramref name="actor"/>.</summary>
    public bool Directs(PlaceId place, EntityId actor) =>
        running.TryGetValue(place.Number, out var r) && r.Cast.Count > 0 && r.Cast.Contains(actor);

    /// <summary>Returns whether the scene in the current place directs <paramref name="actor"/>.</summary>
    public bool DirectsHere(EntityId actor) => Directs(places.Current, actor);

    /// <summary>
    /// Returns whether the mind of <paramref name="actor"/> should choose nothing now, because the scene in the current place holds the minds
    /// or directs it. False in a world without scenes.
    /// </summary>
    public static bool MindHeld(World world, EntityId actor) =>
        world.TryService<Scenes>(out var s) && s.running.Count > 0 && (s.HoldingHere(SceneHolds.Minds) || s.DirectsHere(actor));

    /// <summary>Returns whether the player's input is held in the current place. False in a world without scenes.</summary>
    public static bool InputHeld(World world) =>
        world.TryService<Scenes>(out var s) && s.running.Count > 0 && s.HoldingHere(SceneHolds.Input);

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(running.Count);
        foreach (var (place, r) in running)
        {
            hash.Add(place);
            hash.Add(r.Name.Length);
            hash.Add(r.Name);
            hash.Add((int)r.Holds);
            hash.Add(r.HasShot ? 1 : 0);
            if (r.HasShot)
            {
                hash.Add(BitConverter.SingleToInt32Bits(r.Shot.Eye.X)); hash.Add(BitConverter.SingleToInt32Bits(r.Shot.Eye.Y));
                hash.Add(BitConverter.SingleToInt32Bits(r.Shot.Eye.Z)); hash.Add(BitConverter.SingleToInt32Bits(r.Shot.LookAt.X));
                hash.Add(BitConverter.SingleToInt32Bits(r.Shot.LookAt.Y)); hash.Add(BitConverter.SingleToInt32Bits(r.Shot.LookAt.Z));
                hash.Add(BitConverter.SingleToInt32Bits(r.Shot.FieldOfView));
            }
            hash.Add(r.Cast.Count);
            foreach (var e in r.Cast) { hash.Add(e.Index); hash.Add(e.Generation); }
        }
    }

    JsonNode IKeptState.Keep() => new JsonArray([.. running.Select(kv =>
    {
        var r = kv.Value;
        var o = new JsonObject
        {
            ["place"] = kv.Key,
            ["name"] = r.Name,
            ["holds"] = (int)r.Holds,
            ["cast"] = new JsonArray([.. r.Cast.Select(e => (JsonNode)new JsonArray(e.Index, e.Generation))]),
        };
        if (r.HasShot)
            o["shot"] = new JsonArray(r.Shot.Eye.X, r.Shot.Eye.Y, r.Shot.Eye.Z, r.Shot.LookAt.X, r.Shot.LookAt.Y, r.Shot.LookAt.Z, r.Shot.FieldOfView);
        return (JsonNode)o;
    })]);

    void IKeptState.Restore(JsonNode kept)
    {
        running.Clear();
        foreach (var node in kept.AsArray())
        {
            var o = node!.AsObject();
            uint place = o["place"]!.GetValue<uint>();
            string name = o["name"]!.GetValue<string>();
            if (places.NameOf(new PlaceId(place)) is null)
                throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"the save's scene \"{name}\" runs in a place it does not have ({place:x8})"));
            var r = new Running(name, (SceneHolds)o["holds"]!.GetValue<int>());
            foreach (var c in o["cast"]!.AsArray())
            {
                var a = c!.AsArray();
                r.Cast.Add(new EntityId(a[0]!.GetValue<int>(), a[1]!.GetValue<int>()));
            }
            if (o["shot"] is JsonArray s)
            {
                float F(int i) => s[i]!.GetValue<float>();
                r.Shot = new SceneShot(new Vector3(F(0), F(1), F(2)), new Vector3(F(3), F(4), F(5)), F(6));
                r.HasShot = true;
            }
            running[place] = r;
        }
    }
}
