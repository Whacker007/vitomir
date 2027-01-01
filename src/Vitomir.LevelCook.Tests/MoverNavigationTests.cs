// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Space;

namespace Vitomir.LevelCook.Tests;

/// <summary>
/// <b>The paths and the doors</b> (Vitomir's own; a request of the levels', stage 5): a floor cut across by a wall with two doorways,
/// each with a door's leaf that turns a quarter, cooked with its navigation baked round the leaves standing open. A route from one
/// side to the other keeps off a shut leaf: through the near doorway while its door is open, round by the far one while the near is
/// shut, and none while both are; and the ways shut follow a door the moment the world moves it, nothing baked again.
/// </summary>
[Collection(LevelCooksCollection.Name)]
public class MoverNavigationTests
{
    const float M = L2Manifest.EngineUnitsPerMetre;

    /// <summary>A 20 × 10 m floor of 1 m squares (ground), a wall 0.4 m thick and 3 m tall along y 0 with doorways from x −0.6 to 0.6 and 7 to 8.2.</summary>
    static (List<Vector3> V, List<int> I, List<int> Mat) Scene()
    {
        var v = new List<Vector3>(); var idx = new List<int>(); var mat = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int m)
        {
            int at = v.Count;
            v.AddRange([a * M, b * M, c * M, d * M]);
            idx.AddRange([at, at + 1, at + 2, at, at + 2, at + 3]);
            mat.AddRange([m, m]);
        }
        void Box(float x0, float x1)
        {
            const float Y0 = -0.2f, Y1 = 0.2f, H = 3f;
            Quad(new(x0, Y0, 0), new(x1, Y0, 0), new(x1, Y0, H), new(x0, Y0, H), 1);
            Quad(new(x1, Y0, 0), new(x1, Y1, 0), new(x1, Y1, H), new(x1, Y0, H), 1);
            Quad(new(x1, Y1, 0), new(x0, Y1, 0), new(x0, Y1, H), new(x1, Y1, H), 1);
            Quad(new(x0, Y1, 0), new(x0, Y0, 0), new(x0, Y0, H), new(x0, Y1, H), 1);
            Quad(new(x0, Y0, H), new(x1, Y0, H), new(x1, Y1, H), new(x0, Y1, H), 1);
        }
        for (int x = -10; x < 10; x++)
            for (int y = -5; y < 5; y++)
                Quad(new(x, y, 0), new(x + 1, y, 0), new(x + 1, y + 1, 0), new(x, y + 1, 0), 0);
        Box(-10, -0.6f); Box(0.6f, 7f); Box(8.2f, 10f);
        return (v, idx, mat);
    }

    /// <summary>A leaf from its hinge at (<paramref name="hinge"/>, 0) 1.2 m along +X, 2.2 m tall, turning a quarter (to along +Y) in a second.</summary>
    static SpaceMoverPart Leaf(int mover, float hinge)
    {
        var poses = new List<float>();
        for (int i = 0; i <= 30; i++)
            L2MoverPart.Write(Matrix4x4.CreateTranslation(-hinge, 0, 0) * Matrix4x4.CreateRotationZ(i / 30f * MathF.PI / 2) * Matrix4x4.CreateTranslation(hinge, 0, 0), poses);
        float[] c = [hinge, 0, 0, hinge + 1.2f, 0, 0, hinge + 1.2f, 0, 2.2f, hinge, 0, 0, hinge + 1.2f, 0, 2.2f, hinge, 0, 2.2f];
        return new SpaceMoverPart(mover, $"leaf{mover}", [[.. poses]], c);
    }

    static SpaceMover Door(string name, int part) =>
        new(name, "turn", ["shut", "open"], "shut", "shut", "shut") { Clips = [new SpaceMoverClip("open", "shut", "open", 1f)], Parts = [part] };

    [Fact]
    public void A_route_keeps_off_a_shut_door_and_goes_round_by_another_or_finds_none()
    {
        var root = Path.Combine(Path.GetTempPath(), "vitomir-movernav-" + Guid.NewGuid().ToString("N"));
        try
        {
            var s = Scene();
            var movers = new LevelMovers([Door("near", 0), Door("far", 1)], [Leaf(0, -0.6f), Leaf(1, 7f)]);
            movers.Start(night: false);
            // Baked round the leaves where they stand open, as the cook bakes a level's parts.
            var open = new List<Vector3>();
            for (int p = 0; p < 2; p++)
            {
                var c = movers.Parts[p].Collision;
                for (int i = 0; i + 2 < c.Length; i += 3) open.Add(Vector3.Transform(new Vector3(c[i], c[i + 1], c[i + 2]), movers.PoseIn(p, "open")));
            }
            CellCook.Cook(new CellCookInput
            {
                Name = "doors", Vertices = [.. s.V], Indices = [.. s.I], TriangleMaterials = [.. s.Mat], Materials = ["ground", "wall"],
                Ground = m => m == "ground", Passable = _ => false, NavObstacles = open,
            }, L2Package.PathFor(root, "doors"));
            var level = LevelSpace.Open(L2Package.PathFor(root, "doors"));
            Assert.NotNull(level.Navigation);
            ISpace space = new MovingSpace(level, movers);
            Vector3 from = new(0, -3, 0), to = new(0, 3, 0);
            List<Vector3>? Route() => space.Navigation!.Route(from, to);
            // Both shut: no way across.
            Assert.Null(Route());
            // The far one open: round by it.
            movers.Set(1, "open", 0);
            var round = Route();
            Assert.NotNull(round);
            Assert.Contains(round, c => c.X > 6f);
            // The near one open too: straight through it.
            movers.Set(0, "open", 0);
            var straight = Route();
            Assert.NotNull(straight);
            Assert.All(straight, c => Assert.InRange(c.X, -1.5f, 1.5f));
            // The near one half shut again, its leaf across the way: round by the far one, the moment the world has moved it.
            movers.Work(0, "shut", 0);
            movers.Step(0.5f, 60);
            Assert.Contains(Route()!, c => c.X > 6f);
            // Without the parts the level's own navigation goes through either, as baked; open, a leaf shuts no way.
            Assert.NotNull(level.Navigation!.Route(from, to));
            movers.Set(0, "open", 0);
            Assert.False(((MovingSpace)space).Shut.Crosses(new Vector3(0, -1, 0), new Vector3(0, 1, 0)));
            movers.Set(0, "shut", 0);
            Assert.True(((MovingSpace)space).Shut.Crosses(new Vector3(0, -1, 0), new Vector3(0, 1, 0)));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
