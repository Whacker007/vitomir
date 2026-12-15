// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's overlays in the world for the developer window (2.0, Q330's first set, the levels' ask; Vitomir's own): the walk map
// (1.1's path nodes, the ground the AI and the click-to-move walk on), the lights' reach, the things' bodies, and the scripts'
// regions and proximity triggers, drawn through IDebugDraw near the camera. Each is a row of the Overlays page and a word of --debug-view (every view a switch too, for stills).
using System.Numerics;
using System.Runtime.CompilerServices;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.World;
using Vitomir.Formats;
using Vitomir.Platform.Hosting;

namespace Vitomir.Classic;

/// <summary>The Classic game's overlays in the world (Vitomir's own).</summary>
[Flags]
enum ClassicDebugViews
{
    None = 0,
    /// <summary>The walk map: each piece of ground's outline at its height, and its walls (edges that lead nowhere).</summary>
    Navigation = 1,
    /// <summary>The level's lights: where each stands and how far it reaches.</summary>
    Lights = 2,
    /// <summary>The things' bodies: a sphere, a standing cylinder or the model's box, as each collides.</summary>
    Bodies = 4,
    /// <summary>
    /// The scripts' regions (the volumes whose <c>entered</c> and <c>exited</c> a script hears) by their hulls, and the proximity
    /// triggers by the reach their <c>touched</c> is heard within.
    /// </summary>
    Regions = 8,
    /// <summary>The walk map colored by whether the steered character can walk there over the ground's links.</summary>
    Reach = 16,
}

unsafe sealed partial class ClassicGame
{
    ClassicDebugViews debugViews;
    DebugDrawLayer debugLayer = null!;

    /// <summary>How far from the camera an overlay draws, in the level's units (about a street's length).</summary>
    const float DebugReach = 3000f;

    /// <summary>The overlays' words, for <c>--debug-view</c> and the log.</summary>
    static readonly (string Word, ClassicDebugViews View)[] DebugViewWords =
        [("navigation", ClassicDebugViews.Navigation), ("lights", ClassicDebugViews.Lights), ("bodies", ClassicDebugViews.Bodies),
         ("regions", ClassicDebugViews.Regions), ("reach", ClassicDebugViews.Reach)];

    static readonly Vector4 GroundColour = new(0.30f, 0.85f, 0.95f, 0.75f);
    static readonly Vector4 WallColour = new(1.00f, 0.55f, 0.20f, 0.95f);
    static readonly Vector4 BodyColour = new(0.55f, 1.00f, 0.45f, 0.85f);
    static readonly Vector4 RegionColour = new(0.75f, 0.50f, 1.00f, 0.85f);
    static readonly Vector4 RegionInColour = new(1.00f, 0.90f, 0.25f, 0.95f);
    static readonly Vector4 RegionOffColour = new(0.55f, 0.50f, 0.65f, 0.55f);
    static readonly Vector4 TriggerColour = new(1.00f, 0.40f, 0.70f, 0.85f);
    static readonly Vector4 ReachedColour = new(0.35f, 1.00f, 0.40f, 0.70f);
    static readonly Vector4 UnreachedColour = new(1.00f, 0.25f, 0.25f, 0.85f);

    /// <summary>
    /// The layer that draws the frame's lines (made with the panes) and the overlays asked for with <c>--debug-view</c>
    /// (<c>navigation</c>, <c>lights</c>, <c>bodies</c>, <c>regions</c>, <c>reach</c>, comma-separated; <c>labels</c> is the watch's, <c>--watch</c>).
    /// </summary>
    void MakeDebugLayer()
    {
        debugLayer = new DebugDrawLayer
        {
            List = Vitomir.Engine.PlatformDoor.Services?.Find<IDebugDraw>() as DebugDrawList,
            Views = DrawDebugViews,
        };
        if (Arg("--debug-view") is { } asked && !asked.StartsWith("--", StringComparison.Ordinal))
            foreach (var word in asked.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (word.Equals("labels", StringComparison.OrdinalIgnoreCase)) { watch.Enabled = true; continue; }
                var found = Array.FindIndex(DebugViewWords, w => w.Word.Equals(word, StringComparison.OrdinalIgnoreCase));
                if (found >= 0) debugViews |= DebugViewWords[found].View;
                else Console.WriteLine($"--debug-view: no view called {word} (navigation, lights, bodies, regions, reach, labels)");
            }
        if (debugViews != ClassicDebugViews.None && debugLayer.List is null)
            Console.WriteLine("--debug-view: the overlays are the developer window's: give --developer too");
    }

    /// <summary>The overlays switched on, added to the frame's lines near the camera.</summary>
    void DrawDebugViews(IDebugDraw draw, FreeCamera camera)
    {
        if (debugViews == ClassicDebugViews.None) return;
        var eye = camera.Position;
        if ((debugViews & ClassicDebugViews.Navigation) != 0 && location.Walk is { } walk) DrawWalkMap(draw, walk, eye);
        if ((debugViews & ClassicDebugViews.Lights) != 0) DrawLights(draw, eye);
        if ((debugViews & ClassicDebugViews.Bodies) != 0) DrawBodies(draw, eye);
        if ((debugViews & ClassicDebugViews.Regions) != 0) DrawRegions(draw, eye);
        if ((debugViews & ClassicDebugViews.Reach) != 0 && location.Walk is { } reachMap) DrawReach(draw, reachMap, eye);
    }

    WalkMap? reachMap;
    int reachFrom = -2;
    bool[] reached = [];

    /// <summary>
    /// Each piece of ground near the eye, green where the steered character can walk to it over the ground's links from the piece he
    /// stands on (a flood over <see cref="WalkNode.Neighbours"/>, ground only (<see cref="WalkMap.Reachable"/>), worked out again when he steps onto another piece),
    /// red where he cannot: an island of floor the AI and a click can never reach. With nobody steered on ground, nothing is drawn
    /// but a label saying so.
    /// </summary>
    void DrawReach(IDebugDraw draw, WalkMap walk, Vector3 eye)
    {
        var steered = location.Steered;
        int from = steered is null ? -1 : walk.Beneath(steered.Position, steered);
        if (!walk.IsGround(from))
        {
            if (steered is not null) draw.Label(steered.Position, "not on the walk map", UnreachedColour);
            return;
        }
        if (!ReferenceEquals(walk, reachMap) || from != reachFrom)
        {
            (reachMap, reachFrom) = (walk, from);
            reached = walk.Reachable(from);
        }
        const float lift = 3f;
        var near = new Vector2(eye.X, eye.Y);
        Span<Vector3> corners = stackalloc Vector3[64];
        for (int k = 0; k < walk.Nodes.Length; k++)
        {
            var node = walk.Nodes[k];
            var outline = node.Outline;
            if (outline.Length < 2 || Away(near, node.Min, node.Max) > DebugReach) continue;
            int n = Math.Min(outline.Length, corners.Length);
            for (int i = 0; i < n; i++) corners[i] = new Vector3(outline[i], node.Height(outline[i].X, outline[i].Y) + lift);
            draw.Outline(corners[..n], reached[k] ? ReachedColour : UnreachedColour);
        }
    }


    /// <summary>Each piece of ground near the eye: its outline lifted a little off its plane, its walls in their own color.</summary>
    static void DrawWalkMap(IDebugDraw draw, WalkMap walk, Vector3 eye)
    {
        const float lift = 2f;
        var near = new Vector2(eye.X, eye.Y);
        Span<Vector3> corners = stackalloc Vector3[64];
        foreach (var node in walk.Nodes)
        {
            var outline = node.Outline;
            if (outline.Length < 2 || Away(near, node.Min, node.Max) > DebugReach) continue;
            int n = Math.Min(outline.Length, corners.Length);
            for (int i = 0; i < n; i++) corners[i] = new Vector3(outline[i], node.Height(outline[i].X, outline[i].Y) + lift);
            draw.Outline(corners[..n], GroundColour);
            foreach (var (a, b) in node.Walls)
                draw.Line(new Vector3(a, node.Height(a.X, a.Y) + lift * 2), new Vector3(b, node.Height(b.X, b.Y) + lift * 2), WallColour);
        }
    }

    /// <summary>How far a point is from a box seen from above (0 inside it).</summary>
    static float Away(Vector2 p, Vector2 min, Vector2 max) => Vector2.Distance(p, Vector2.Clamp(p, min, max));

    /// <summary>Each light near the eye: a cross where it stands, in its color, and a sphere of its reach.</summary>
    void DrawLights(IDebugDraw draw, Vector3 eye)
    {
        var seen = new HashSet<(Vector3, float)>();
        foreach (var sector in location.Level.Sectors)
            foreach (var light in sector.Lights)
            {
                if (!seen.Add((light.Position, light.Range))) continue;   // a light is listed in every sector it reaches
                if (Vector3.Distance(light.Position, eye) > DebugReach + Math.Max(0f, light.Range)) continue;
                var colour = new Vector4(Math.Clamp(light.Color.X / 255f, 0.25f, 1f), Math.Clamp(light.Color.Y / 255f, 0.25f, 1f),
                                         Math.Clamp(light.Color.Z / 255f, 0.25f, 1f), 0.9f);
                draw.Cross(light.Position, 32f, colour);
                if (light.Range > 0f) draw.Sphere(light.Position, light.Range, colour with { W = 0.45f }, 32);
            }
    }

    /// <summary>Each thing near the eye that collides: its sphere, its standing cylinder or its model's box, as it collides.</summary>
    void DrawBodies(IDebugDraw draw, Vector3 eye)
    {
        foreach (var thing in location.Things)
        {
            if (!thing.InWorld || thing.Collide == CollideShape.None) continue;
            if (Vector3.Distance(thing.Position, eye) > DebugReach) continue;
            switch (thing.Collide)
            {
                case CollideShape.Sphere:
                    draw.Sphere(thing.Position, thing.Radius, BodyColour, 16);
                    break;
                case CollideShape.Cylinder:
                    draw.Cylinder(thing.Position, thing.Radius, thing.Height, Vector3.UnitZ, BodyColour);
                    break;
                default:
                    if (thing.BoxMax != thing.BoxMin) draw.Box(thing.BoxMin, thing.BoxMax, BodyColour, thing.World);
                    break;
            }
        }
    }

    /// <summary>
    /// Each region near the eye by its hull's outline, named, in yellow while the steered character is inside it (dimmed when it tracks
    /// nobody, <see cref="Regions.NoTracking"/>); each proximity trigger near the eye by the sphere, or the standing cylinder, of
    /// the reach within which a character's touch is heard (<see cref="WorldThing.ProxRadius"/>, as <see cref="Proximity"/> asks it).
    /// </summary>
    void DrawRegions(IDebugDraw draw, Vector3 eye)
    {
        var steered = location.Steered;
        foreach (var thing in location.Things)
        {
            if (thing.Removed) continue;
            if (thing.Type == ThingType.Region && thing.Scene.Model is { } model)
            {
                var world = thing.World;
                var centre = Vector3.Transform((model.BoundsMin + model.BoundsMax) * 0.5f, world);
                if (Vector3.Distance(centre, eye) > DebugReach + (model.BoundsMax - model.BoundsMin).Length()) continue;
                bool inside = steered is not null && Regions.Contains(thing, steered.Position);
                var colour = inside ? RegionInColour : (thing.RegionFlags & Regions.NoTracking) != 0 ? RegionOffColour : RegionColour;
                var edges = HullEdges(model);
                if (edges.Length > 0)
                    foreach (var (a, b) in edges) draw.Line(Vector3.Transform(a, world), Vector3.Transform(b, world), colour);
                else draw.Box(model.BoundsMin, model.BoundsMax, colour, world);
                draw.Label(centre, Named(thing) + (inside ? " (in)" : ""), colour);
            }
            else if ((thing.Flags & WorldThing.Flag.ProximityTrigger) != 0 && thing.InWorld && thing.ProxRadius > 0f)
            {
                if (Vector3.Distance(thing.Position, eye) > DebugReach + thing.ProxRadius) continue;
                if (thing.Collide == CollideShape.Cylinder) draw.Cylinder(thing.Position, thing.ProxRadius, thing.Height, Vector3.UnitZ, TriggerColour);
                else draw.Sphere(thing.Position, thing.ProxRadius, TriggerColour, 16);
                draw.Label(thing.Position, Named(thing), TriggerColour);
            }
        }
    }

    /// <summary>A region's or trigger's label: its name, and the script that hears it when it has one.</summary>
    static string Named(WorldThing thing) => thing.Script.Length > 0 ? Watch.Name(thing) + ": " + thing.Script : Watch.Name(thing);

    static readonly ConditionalWeakTable<NsdBrushModel, (Vector3, Vector3)[]> hullEdges = [];

    /// <summary>
    /// A brush model's outline in its own frame: the edges of its triangles where two faces that do not lie in one plane meet, or
    /// where only one face has the edge, so a box shows its twelve edges and not its faces' diagonals. Worked out once a model.
    /// </summary>
    internal static (Vector3, Vector3)[] HullEdges(NsdBrushModel model) => hullEdges.GetValue(model, static m =>
    {
        // Each edge: the first face's normal, how many faces have it, and whether two of them turn against each other.
        var info = new Dictionary<(int, int), (Vector3 Normal, int Faces, bool Crease)>();
        foreach (var g in m.Groups)
            for (int f = 0; f < g.NumFaces; f++)
            {
                int at = (g.FirstFace + f) * 3;
                if (at + 2 >= m.Indices.Length) break;
                int i0 = g.FirstVertex + m.Indices[at], i1 = g.FirstVertex + m.Indices[at + 1], i2 = g.FirstVertex + m.Indices[at + 2];
                if (i0 >= m.Vertices.Length || i1 >= m.Vertices.Length || i2 >= m.Vertices.Length) continue;
                var (p0, p1, p2) = (m.Vertices[i0].Position, m.Vertices[i1].Position, m.Vertices[i2].Position);
                var n = Vector3.Cross(p1 - p0, p2 - p0);
                if (n.LengthSquared() < 1e-12f) continue;
                n = Vector3.Normalize(n);
                Span<(int, int)> sides = [(i0, i1), (i1, i2), (i2, i0)];
                foreach (var (a, b) in sides)
                {
                    var key = a < b ? (a, b) : (b, a);
                    info[key] = info.TryGetValue(key, out var e) ? (e.Normal, e.Faces + 1, e.Crease || Vector3.Dot(e.Normal, n) < 0.999f) : (n, 1, false);
                }
            }
        var edges = new List<(Vector3, Vector3)>();
        foreach (var (key, e) in info)
            if (e.Faces == 1 || e.Crease) edges.Add((m.Vertices[key.Item1].Position, m.Vertices[key.Item2].Position));
        return [.. edges];
    });

    /// <summary>An overlay on or off (the Overlays page's rows).</summary>
    void SetDebugView(ClassicDebugViews view, bool on) => debugViews = on ? debugViews | view : debugViews & ~view;
}
