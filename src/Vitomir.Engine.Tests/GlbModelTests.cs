// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Scene;
using Vitomir.Engine.Vfs;
using Vitomir.Formats;
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// A module's glTF item in the 1.1 look (Vitomir's own, 2.0; <see cref="GlbModels"/>), on the SDK's broadsword sample
/// (<c>samples/Broadsword</c>): 1.1's held broadswords are its thing model turned, moved and (on one body) scaled, and the fit
/// finds each exactly; the sample's sword lies on the floor centered and is held on each body's hand bone, where 1.1's was,
/// and not by a body 1.1 gave no broadsword.
/// </summary>
public class GlbModelTests
{
    static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Vitomir.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("the source tree");
    }

    static GameFiles WithSample()
    {
        string install = GameFiles.Locate() ?? "";
        Assert.SkipWhen(install.Length == 0, "game install not found (set VTMR_GAME_DIR to the folder holding Resource.nob)");
        string data = Path.Combine(Root(), "samples", "Broadsword", "Data");
        return new GameFiles(install, modules: [new PlayerModuleLayer("broadsword", "1.0.0", new string('b', 64), PackKinds.World, data, [])]);
    }

    static NodModel? OneOne(GameFiles files, string name) =>
        files.TryRead("3d/models/" + (name.Contains('.') ? name : name + ".nod"), out var data) ? NodModel.Read(data, name) : null;

    [Fact]
    public void Each_of_1_1_s_held_broadswords_is_its_thing_model_turned_moved_and_scaled()
    {
        using var files = WithSample();
        var lying = OneOne(files, "swordBroad.nod")!;
        foreach (var (skeleton, size) in new[] { (0, 1f), (1, 1f), (3, 0.7228f), (4, 1f) })
        {
            var held = OneOne(files, $"broadSword_{skeleton}")!;
            var (scale, turn, move) = GlbModels.Fit(lying, held);
            Assert.Equal(size, scale, 3);
            Assert.Equal(1f, turn.GetDeterminant(), 4);
            foreach (var v in lying.Vertices)
            {
                var p = Vector3.Transform(v.Position, turn) * scale + move;
                Assert.True(held.Vertices.Min(h => Vector3.Distance(h.Position, p)) < 0.01f, $"skeleton {skeleton}: {v.Position} lands off the held copy");
            }
        }
    }

    [Fact]
    public void The_sample_s_sword_lies_on_the_floor_and_is_held_on_each_body_s_hand_where_1_1_s_was()
    {
        using var files = WithSample();
        var mesh = new SceneMesh();
        var lying = mesh.Model("vbsword_plain.glb", files)!;
        // 0.9232 m at 72 units a meter, drawn a third larger as 1.1's are: 1.1's own broadsword's length within a unit.
        Assert.Equal(88.4f, lying.BoundsMax.Y - lying.BoundsMin.Y, 0.5f);
        Assert.Equal(0f, lying.BoundsMin.Z, 3);                                           // on the floor
        Assert.Equal(0f, lying.BoundsMin.X + lying.BoundsMax.X, 3);                      // centred across
        Assert.Equal(["vbsword_plain"], lying.Materials);
        Assert.True(files.TryRead("3d/materials/vbsword_plain.tga", out _));
        Assert.True(files.TryRead("ui/Icons/vbswordPlainIcon.tga", out var icon) && TgaImage.Read(icon, "icon") is { Width: 64, Height: 128, HasAlpha: true });

        foreach (int skeleton in new[] { 0, 1, 3, 4 })
        {
            var copy = OneOne(files, $"broadSword_{skeleton}")!;
            var held = mesh.Model($"vbsword_plain_{skeleton}", files);
            Assert.NotNull(held);
            Assert.Equal(copy.Bones.Length, held!.Bones.Length);
            Assert.All(held.Vertices, v => Assert.True(v.Bone == copy.Vertices[0].Bone && v.Weight == 1f));
            // The two swords share a middle and a length's direction: the new one's grip where the old one's was.
            var (a, b) = (Axis(held), Axis(copy));
            Assert.True(MathF.Abs(Vector3.Dot(a.Along, b.Along)) > 0.99f, $"skeleton {skeleton}: held along {a.Along}, 1.1's {b.Along}");
            Assert.True(Vector3.Distance(a.Hilt, b.Hilt) < 6f, $"skeleton {skeleton}: the hilt at {a.Hilt}, 1.1's at {b.Hilt}");
        }
        Assert.Null(mesh.Model("vbsword_plain_2", files));                                // no broadsword in 1.1 for that body: none
        Assert.Null(mesh.Model("nothing_here_0", files));
    }

    /// <summary>A model's length's direction and the end of its length nearest the hand bone's middle (the hilt).</summary>
    static (Vector3 Along, Vector3 Hilt) Axis(NodModel m)
    {
        var points = m.Vertices.Select(v => v.Position).ToArray();
        var middle = points.Aggregate(Vector3.Zero, (s, p) => s + p) / points.Length;
        var far = points.MaxBy(p => Vector3.DistanceSquared(p, middle));
        var other = points.MaxBy(p => Vector3.DistanceSquared(p, far));
        var along = Vector3.Normalize(far - other);
        // The hilt end: the end whose neighborhood is wider across (the cross and the pommel), measured a tenth in.
        float span = Vector3.Distance(far, other);
        float Width(Vector3 end) => points.Where(p => Vector3.Distance(p, end) < span * 0.25f).Select(p => Vector3.Distance(p - Vector3.Dot(p - end, along) * along, end)).DefaultIfEmpty().Max();
        return (along, Width(far) > Width(other) ? far : other);
    }
}
