// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Core;
using Vitomir.Platform.Space;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>A cart that is pulled and a lantern that swings, cooked</b> (Vitomir's own): a cart's node whose extras say <c>pull</c> is a
/// mover with no clips of its own, held or at rest, its way the level assets' front (+Z); the body and the wheel under it are carried
/// by it. Placed by the game, its parts' collision goes where it is placed, and a space without it doesn't meet them; the place is
/// in the digest and saved. A node with the level assets' pendulum swings: knocked, its picture swings and dies away within a few
/// seconds, never past its most, while its collision stays where it hangs and the world's digest doesn't change. A socket for the
/// hands under the body is where the cart is held, and the way the holder faces.
/// </summary>
public class CookedCartTests
{
    static string Gltf()
    {
        var bin = new List<byte>();
        void F(params float[] f) { foreach (var x in f) bin.AddRange(BitConverter.GetBytes(x)); }
        F(0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0);                                      // 0..48: a board one wide and two tall (glTF's +Y up)
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) bin.AddRange(BitConverter.GetBytes(i));   // 48..60
        F(-8, 0, 8, 16, 0, 8, 16, 0, -8, -8, 0, -8);                              // 60..108: the street, facing up
        var uri = "data:application/octet-stream;base64," + Convert.ToBase64String([.. bin]);
        return $$"""
            { "asset": { "version": "2.0" }, "scene": 0, "scenes": [ { "nodes": [0, 3, 4] } ],
              "buffers": [ { "byteLength": {{bin.Count}}, "uri": "{{uri}}" } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 12 },
                               { "buffer": 0, "byteOffset": 60, "byteLength": 48 } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                             { "bufferView": 1, "componentType": 5123, "count": 6, "type": "SCALAR" },
                             { "bufferView": 2, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-8, 0, -8], "max": [16, 0, 8] } ],
              "materials": [ { "name": "oak" }, { "name": "street" } ],
              "meshes": [ { "name": "board", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] },
                          { "name": "street", "primitives": [ { "attributes": { "POSITION": 2 }, "indices": 1, "material": 1 } ] } ],
              "nodes": [ { "name": "cart", "children": [1, 2], "extras": { "motion": "pull" } },
                         { "name": "cart_body", "mesh": 0, "translation": [0, 0.5, 0], "children": [5],
                           "extras": { "motion": "turn", "axis": [-1, 0, 0], "open_deg": 5, "states": ["down", "up"] } },
                         { "name": "cart_wheel", "mesh": 0, "translation": [1.5, 0.5, 0], "extras": { "motion": "turn", "axis": [1, 0, 0] } },
                         { "name": "street", "mesh": 1 },
                         { "name": "lantern", "mesh": 0, "translation": [6, 3, 0],
                           "extras": { "motion": "turn", "sway": { "kind": "pendulum", "length_m": 0.4, "period_s": 1.3 } } },
                         { "name": "socket_hold", "translation": [0.5, 0.4, 2.2], "extras": { "vitomir": { "socket": "hold" } } } ] }
            """;
    }

    static ulong Digest(LevelMovers m)
    {
        var h = new Fnv1a64();
        m.Digest(ref h);
        return h.Value;
    }

    [Fact]
    public void A_pulled_cart_carries_its_body_and_wheel_where_the_game_places_it_and_a_lantern_swings_in_the_picture_only()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-cookedcart-").FullName;
        try
        {
            var gltf = Path.Combine(folder, "cart.gltf");
            File.WriteAllText(gltf, Gltf());
            var package = Path.Combine(folder, "cart.l2");
            var args = new[] { "--cook-l2", gltf, package, "--cell-size", "48", "--block", "1" };
            Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
            // Written again after the probes' bake, the manifest still keeps the parts' numbers beside it.
            Assert.True(File.Exists(Path.Combine(package, L2ProbeGrid.FileName)));
            Assert.True(File.Exists(Path.Combine(package, L2MoverPartsChunk.File)));
            var written = L2Manifest.Read(File.ReadAllText(Path.Combine(package, L2Package.ManifestFile)));
            Assert.All(written.MoverParts!, p => Assert.True(p.Poses.Count == 0 && p.Collision.Length == 0));
            Assert.Equal(L2MoverPartsChunk.File, written.MoverData);
            var manifest = L2Package.Open(package).Manifest;
            var cart = manifest.Movers!.Single(m => m.Name == "cart");
            Assert.Equal("pull", cart.Motion);
            Assert.Equal(["rest", "held"], cart.States);
            Assert.Empty(cart.Clips);
            Assert.Equal(1f, MathF.Abs(cart.Axis[1]), 3);                                  // the front, glTF's +Z, along the level's Y
            var bodyOf = manifest.Movers!.Single(m => m.Name == "cart_body");
            Assert.Equal("cart", bodyOf.CarriedBy);
            // The hands' hold on the body, 2.2 ahead of it at 0.9 up (glTF's +Z the level's -Y here), the holder facing that way.
            Assert.NotNull(bodyOf.Hold);
            Assert.Equal(0.5f, bodyOf.Hold![0], 3);
            Assert.Equal(0.9f, bodyOf.Hold[2], 3);
            Assert.Equal(2.2f, MathF.Abs(bodyOf.Hold[1]), 3);
            Assert.Equal(MathF.Sign(cart.Axis[1]), MathF.Sign(bodyOf.HoldFacing![1]));
            Assert.Null(cart.Hold);
            Assert.Equal("cart", manifest.Movers!.Single(m => m.Name == "cart_wheel").CarriedBy);
            var lanternOf = manifest.Movers!.Single(m => m.Name == "lantern");
            Assert.Equal("swing", lanternOf.Motion);
            Assert.Equal(0.4f, lanternOf.Length);
            Assert.Equal(1.3f, lanternOf.Period);

            var level = LevelSpace.Open(package);
            var movers = new LevelMovers(level.Movers, level.MoverParts);
            movers.Start(night: false);
            var space = new MovingSpace(level, movers);
            int c = movers.IndexOf("cart"), body = movers.IndexOf("cart_body"), lantern = movers.IndexOf("lantern");
            float Across(ISpace s, float x) => s.Ray(new Vector3(x, MathF.Sign(cart.Axis[1]) * -3f, 1.2f), Vector3.UnitY * MathF.Sign(cart.Axis[1]), 6f)?.Distance ?? -1f;
            Assert.True(Across(space, 0.5f) > 0f);                                            // the body where the level places it
            ulong before = Digest(movers);

            // Pulled three meters along the level's X: its body and wheel go with it; the space without the cart meets neither.
            movers.Place(c, Matrix4x4.CreateTranslation(3, 0, 0));
            Assert.True(movers.IsPlaced(c));
            Assert.Equal(-1f, Across(space, 0.5f));
            Assert.True(Across(space, 3.5f) > 0f);
            Assert.True(Across(space, 5f) > 0f);                                             // the wheel, 1.5 on from the body
            var without = space.Without(c);
            Assert.Equal(-1f, Across(without, 3.5f));
            Assert.Equal(-1f, Across(without, 5f));
            Assert.NotEqual(before, Digest(movers));
            // Its body lifted on the cart: the cart's place under its own turn.
            movers.Set(body, "up", 0);
            Assert.Equal(3f, movers.PoseOf(level.Movers[body].Parts[0]).Translation.X, 1);

            // Kept and restored: placed where it was, its body up.
            var kept = movers.Keep();
            var again = new LevelMovers(level.Movers, level.MoverParts);
            again.Start(night: false);
            again.Restore(kept);
            Assert.True(again.IsPlaced(c));
            Assert.Equal(Digest(movers), Digest(again));
            Assert.Equal("up", again.StateName(body));

            // The lantern knocked toward +X: its picture swings that way, its collision stays where it hangs, and the digest is the same.
            int lanternPart = level.Movers[lantern].Parts[0];
            var box = space.PartBox(lanternPart);
            ulong still = Digest(movers);
            Assert.True(movers.Knock(lantern, new Vector3(1.5f, 0, 0)));
            Assert.False(movers.Knock(c, Vector3.UnitX));                                   // a cart doesn't swing
            movers.Step(0.1f, 3);
            Assert.True(movers.Swinging(lantern));
            Assert.True(movers.SwingTilt(lantern).X > 0f);
            Assert.Equal(box, space.PartBox(lanternPart));
            Assert.Equal(still, Digest(movers));
            float most = 0f;
            for (int t = 0; t < World.TicksPerSecond * 6 && movers.Swinging(lantern); t++)
            {
                movers.Step(World.TickSeconds, 4 + t);
                most = MathF.Max(most, movers.SwingTilt(lantern).Length());
            }
            Assert.False(movers.Swinging(lantern));                                          // died away within six seconds
            Assert.InRange(most, 0.05f, LevelMovers.MostSwingDegrees * MathF.PI / 180f + 1e-4f);
            Assert.True(movers.PoseOf(lanternPart).IsIdentity);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
