// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Ai;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The Classic game's movement as the platform's shared services ask it (Vitomir's own; <see cref="ClassicMover"/>,
/// <see cref="ClassicPathfinder"/>, <see cref="PlatformWorld.MindHeldByScene"/>): a scene of another module walks a character of the
/// game to its mark on 1.1's own routes and puts one at a point facing a way, and the game's minds keep still while another
/// module's scene holds them or directs their character, as they do for the game's own off switch.
/// </summary>
public class ClassicMoverTests
{
    /// <summary>A point on the walkable ground at least <paramref name="away"/> from the walker that it can walk to.</summary>
    static Vector3 Somewhere(Location where, Player walker, float away)
    {
        var walk = where.Walk!;
        for (int i = 0; i < walk.Nodes.Length; i++)
        {
            var node = walk.Nodes[i];
            if (node.Outline.Length == 0) continue;
            var mid = Vector2.Zero;
            foreach (var v in node.Outline) mid += v;
            mid /= node.Outline.Length;
            if (!node.Contains(mid)) mid = Vector2.Lerp(mid, node.Outline[0], 0.5f);
            var p = new Vector3(mid, node.Height(mid.X, mid.Y));
            if (Vector3.Distance(p, walker.Position) < away) continue;
            if (!walker.WalkTo(p, i)) continue;
            walker.Stop();
            return p;
        }
        throw new InvalidOperationException($"nowhere reachable {away} from {walker.Position}");
    }

    [Fact]
    public void A_scene_walks_a_character_of_the_game_to_its_mark_on_1_1_s_routes_and_a_put_stands_it_facing_a_way()
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_OTDY", things: true, sky: false, scene: "OTDY_4_1", player: "Christof");
        place.Awaken(new AiClasses(files));
        var world = place.Guids.Platform;
        var id = world.PlaceOf(place);
        var monk = place.Things.First(t => t.Type == ThingType.Actor && t.Actor is { Health: > 0f } && t.Mind is not null
                                           && !t.Entity.IsNone);
        var walker = place.WalkerFor(monk)!;
        var mark = Somewhere(place, walker, 400f);
        var sim = new Simulation(place);

        // The way there: 1.1's route search, ending at the mark.
        var corners = new List<Vector3>();
        Assert.True(world.Pathfinder.TryRoute(id, monk.Position, mark, corners));
        Assert.Equal(mark, corners[^1]);
        Assert.False(world.Pathfinder.TryRoute(id, monk.Position, mark + new Vector3(0f, 0f, -100_000f), corners));

        // A scene holding the place's minds walks him there: his mind still, his walk the scene's.
        Assert.True(world.Scenes.Begin(id, "test:procession", SceneHolds.Minds));
        Assert.True(world.Scenes.Walk(id, monk.Entity, mark, run: true));
        Assert.True(world.Scenes.Directs(id, monk.Entity));
        Assert.True(world.Mover.TryStand(monk.Entity, out var going) && going.Walking);
        for (int i = 0; i < 30 * 60 && world.Mover.TryStand(monk.Entity, out var stand) && stand.Walking; i++) sim.Step(1f / 30f);
        Assert.True(world.Mover.TryStand(monk.Entity, out var there));
        Assert.False(there.Walking);
        float off = Vector2.Distance(new(there.Position.X, there.Position.Y), new(mark.X, mark.Y));
        Assert.True(off <= Rules.GameRules.Current.Movement.ArrivedDistance + 1f, $"he stopped {off} from his mark");

        // A put: at a point, facing a way (+X, a heading of -90), any walk of his stopped.
        var back = Somewhere(place, walker, 200f);
        Assert.True(world.Scenes.Walk(id, monk.Entity, back, run: false));
        Assert.True(world.Scenes.Put(id, monk.Entity, mark, new Vector2(1f, 0f)));
        Assert.Equal(mark, monk.Position);
        Assert.Equal(-90f, monk.Orientation.Z, 3);
        Assert.True(world.Mover.TryStand(monk.Entity, out var put) && !put.Walking);
        Assert.True(Vector2.Distance(put.Facing, new Vector2(1f, 0f)) < 1e-4f);

        // No ground under a mark away from his own (over his own floor any height is that floor), a thing that is no character, a
        // dead one: refused, as SendActorToPos refuses them.
        Assert.False(world.Scenes.Walk(id, monk.Entity, back + new Vector3(0f, 0f, 100_000f), run: false));
        var prop = place.Things.First(t => t.Type == ThingType.Prop && !t.Entity.IsNone);
        Assert.False(world.Mover.Walk(prop.Entity, mark, run: false));
        Assert.False(world.Mover.Put(prop.Entity, mark, Vector2.UnitY));
        monk.Actor!.Health = 0f;
        Assert.False(world.Mover.Walk(monk.Entity, back, run: false));
        Assert.True(world.Scenes.End(id));
    }

    static float Moved(Simulation sim, WorldThing who)
    {
        var from = who.Position;
        for (int i = 0; i < 30 * 4; i++) sim.Step(1f / 30f);
        return Vector3.Distance(from, who.Position);
    }

    [Fact]
    public void The_game_s_minds_keep_still_in_another_module_s_scene_that_holds_them_or_directs_their_character()
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_OLDT", sky: false, scene: "OLDT_7_1", player: "Christof");
        place.Awaken(new AiClasses(files), 1, new EffectDefinitions(files), new DisciplineDefinitions(files));
        var christof = place.Player!.Thing;
        christof.Actor!.Flags |= Actor.Flag.Party;
        var foe = place.Place("cappadocian", christof.Position + new Vector3(300f, 0f, 0f), default, christof.Sector)!;
        place.Minds!.Adopt(foe);
        var sim = new Simulation(place);
        sim.Step(1f / 30f);
        Damage.Apply(foe, christof, HitKind.Projectile, DamageType.Lethal, 5f, new Ai.Rng(1), place.Minds.Now);
        Assert.Same(christof, foe.Mind!.Target);
        var world = place.Guids.Platform;
        var id = world.PlaceOf(place);
        Assert.False(foe.Entity.IsNone);

        // A scene holding the place's minds: he stands, though he has his attacker.
        Assert.True(world.Scenes.Begin(id, "test:hold", SceneHolds.Minds));
        Assert.True(Moved(sim, foe) < 1f, "he moved with the place's minds held");
        Assert.True(world.Scenes.End(id));

        // One holding only the input but directing him: he stands too.
        Assert.True(world.Scenes.Begin(id, "test:direct", SceneHolds.Input));
        Assert.True(world.Scenes.Direct(id, foe.Entity));
        Assert.True(Moved(sim, foe) < 1f, "he moved, directed");

        // Let go, the scene still running but directing no one: he thinks again, and comes for his attacker.
        Assert.True(world.Scenes.LetGo(id, foe.Entity));
        Assert.True(world.Scenes.IsRunning(id));
        Assert.True(Moved(sim, foe) > 50f, "he still stands there");
        Assert.True(world.Scenes.End(id));
    }
}
