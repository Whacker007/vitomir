// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render.Characters;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// <b>The people skinned by the GPU, the CPU's half</b> (Vitomir's own; <see cref="CharacterBatch.GpuSkinning"/>; no GPU here): a person's
/// vertices' place is kept and not written, its bones' placed matrices and its place go to the palette, its draws are those the CPU's
/// skinning makes, their box from its bones holds every vertex the CPU would have skinned; 1.1's characters and the viewer's own body stay
/// the CPU's, their runs the only ones sent and kept, the GPU's people after them; the shader's layout of a vertex is the skinning's;
/// a person's prepared mesh the CPU no longer reads lets its processor's copy go and reads it again the same when wanted.
/// </summary>
public sealed class PeopleGpuSkinningTests
{
    /// <summary>
    /// A strip of two quads up a bent arm: its foot wholly on bone 0, its middle shared half and half, its top wholly on bone 1, which
    /// the skin turns a quarter about X and lifts.
    /// </summary>
    static (SkinnedModel Model, Matrix4x4[] Skin) Arm()
    {
        var vertices = new List<SkinVertex>();
        for (int row = 0; row < 3; row++)
            for (int side = 0; side < 2; side++)
            {
                var w = row switch { 0 => new Vector4(1, 0, 0, 0), 1 => new Vector4(0.5f, 0.5f, 0, 0), _ => new Vector4(0, 1, 0, 0) };
                vertices.Add(new SkinVertex
                {
                    Position = new Vector3(side * 0.2f, 0, row * 0.4f), Normal = -Vector3.UnitY, Uv = new Vector2(side, row / 2f),
                    Bones = row == 2 ? SkinVertex.PackBones(1) : SkinVertex.PackBones(0, 1), Weights = row == 2 ? new Vector4(1, 0, 0, 0) : w,
                });
            }
        uint[] indices = [0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4];
        var material = TestPeople.Plain("skin");
        var model = new SkinnedModel
        {
            Name = "arm", Vertices = [.. vertices], Indices = indices,
            Parts = [new ModelPart(0, 12, "", AlphaTest: false) { Material = material }],
            Tangents = [.. vertices.Select(_ => new Vector4(1, 0, 0, 1))], Colors = [.. vertices.Select(_ => Vector4.One)],
            Skeleton = new Skeleton
            {
                Bones = [new BoneInfo("upper", -1, BoneTransform.Identity), new BoneInfo("fore", 0, BoneTransform.Identity)],
                InverseBind = [Matrix4x4.Identity, Matrix4x4.Identity],
            },
            BoundsMin = new Vector3(0, 0, 0), BoundsMax = new Vector3(0.2f, 0, 0.8f),
        };
        var bent = Matrix4x4.CreateTranslation(0, 0, -0.4f) * Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0.1f, 0.5f);
        return (model, [Matrix4x4.Identity, bent]);
    }

    sealed class NoTextures : ICharacterTextures
    {
        public int Texture(string? name, bool srgb, float cutout = 0f) => -1;
    }

    static DrawnCharacter At(SkinnedModel model, Matrix4x4[] skin, Vector3 feet, ulong entity = 1) =>
        new() { Model = model, World = Matrix4x4.CreateRotationZ(0.3f) * Matrix4x4.CreateTranslation(feet), Skin = skin, Entity = entity };

    [Fact]
    public void A_person_the_GPU_skins_keeps_its_vertices_place_its_bones_in_the_palette_and_the_CPU_s_draws_boxed_by_its_bones()
    {
        var (arm, skin) = Arm();
        var people = new[] { At(arm, skin, new Vector3(3, 0, 0)), At(arm, skin, new Vector3(5, 1, 0), entity: 2) };
        var cpuDraws = new List<ModernExtra.Draw>();
        using var cpu = new CharacterBatch(new NoTextures(), cpuDraws) { Parallel = false };
        cpu.Build(people);
        var gpuDraws = new List<ModernExtra.Draw>();
        using var gpu = new CharacterBatch(new NoTextures(), gpuDraws) { Parallel = false, GpuSkinning = true };
        gpu.Build(people);
        // The same vertices' places and the same draws but for their boxes, each reading its model's own indices from its person's first
        // vertex (the same triangles as the CPU's); nothing for the CPU to send, vertices or indices.
        Assert.Equal(cpu.Extent, gpu.Extent);
        Assert.Equal(0, gpu.Vertices.Length);   // nothing kept on the CPU for them
        Assert.Equal(cpuDraws.Count, gpuDraws.Count);
        Assert.Empty(gpu.CpuRanges);
        Assert.Equal(0, gpu.Indices.Length);
        var own = PeopleMesh.For(arm)!;
        for (int k = 0; k < gpuDraws.Count; k++)
        {
            var (c, g) = (cpuDraws[k], gpuDraws[k]);
            Assert.Same(gpu.GpuPeople[k].Mesh, g.IndexSource);
            Assert.Equal(gpu.GpuPeople[k].First, g.BaseVertex);
            Assert.Equal(cpu.Indices.Slice((int)c.FirstIndex, (int)c.IndexCount).ToArray(),
                         own.Indices.AsSpan((int)g.FirstIndex, (int)g.IndexCount).ToArray().Select(i => i + (uint)g.BaseVertex).ToArray());
            Assert.Equal((c.Texture, c.DoubleSided, c.Roughness, c.Passes), (g.Texture, g.DoubleSided, g.Roughness, g.Passes));
        }
        Assert.Equal(2, gpu.GpuPeople.Count);
        Assert.Equal((0, 6, 2), (gpu.GpuPeople[0].First, gpu.GpuPeople[0].Count, gpu.GpuPeople[0].Bones));
        Assert.Equal((6, 6, 3), (gpu.GpuPeople[1].First, gpu.GpuPeople[1].Count, gpu.GpuPeople[1].PaletteFirst));
        Assert.Equal(6, gpu.Palette.Length);   // two bones and a place a person
        // The palette is the CPU's placed matrices: a vertex of the top row skinned by the second person's second bone lands where the CPU put it.
        var mesh = PeopleMesh.For(arm)!;
        var placed = new Matrix4x4[256];
        CharacterBatch.Place(mesh, skin, people[1].World, placed);
        Assert.Equal(placed[1], gpu.Palette[3 + 1]);
        // Each box holds every vertex the CPU skinned for that person, and is not much wider.
        for (int k = 0; k < 2; k++)
        {
            var box = gpuDraws[k];
            Vector3 lo = new(float.MaxValue), hi = new(float.MinValue);
            foreach (var v in cpu.Vertices.Slice(k * 6, 6))
            {
                Assert.InRange(v.Position.X, box.Min.X, box.Max.X); Assert.InRange(v.Position.Y, box.Min.Y, box.Max.Y); Assert.InRange(v.Position.Z, box.Min.Z, box.Max.Z);
                lo = Vector3.Min(lo, v.Position); hi = Vector3.Max(hi, v.Position);
            }
            Assert.True((box.Max - box.Min).Length() < (hi - lo).Length() + 0.5f * ModernMath.UnitsPerMetre);
        }
    }

    [Fact]
    public void One_one_s_characters_and_the_viewer_s_own_body_stay_the_CPU_s_and_only_their_runs_are_sent()
    {
        var (arm, skin) = Arm();
        var board = TestPeople.Board(new TestPeople.Quad(TestPeople.Plain("a")));   // a person too, drawn by the GPU
        var oneOne = new SkinnedModel
        {
            Name = "1.1", Vertices = [.. arm.Vertices], Indices = arm.Indices, Parts = [new ModelPart(0, 12, "t", AlphaTest: false)], Skeleton = arm.Skeleton,
            BoundsMin = arm.BoundsMin, BoundsMax = arm.BoundsMax,
        };
        var viewer = new DrawnCharacter { Model = arm, World = Matrix4x4.Identity, Skin = skin, ShadowSkin = skin, Entity = 9 };
        var people = new[] { At(arm, skin, new Vector3(3, 0, 0)), At(oneOne, skin, new Vector3(4, 0, 0), entity: 3), viewer,
                             new DrawnCharacter { Model = board, World = Matrix4x4.CreateTranslation(6, 0, 0), Skin = [Matrix4x4.Identity], Entity = 4 } };
        var draws = new List<ModernExtra.Draw>();
        using var batch = new CharacterBatch(new NoTextures(), draws) { Parallel = false, GpuSkinning = true };
        batch.Build(people);
        Assert.Equal(2, batch.GpuPeople.Count);                                 // the arm in third person and the board
        // 1.1's arm (6) and the viewer's body (6 whole, and none again: its skins are the same) in one run, the only vertices kept on
        // the CPU; the GPU's people after them in the frame's buffer, in their order.
        Assert.Equal([(0, 12)], batch.CpuRanges);
        Assert.Equal(12, batch.Vertices.Length);
        Assert.Equal((12, 6), (batch.GpuPeople[0].First, batch.GpuPeople[0].Count));
        Assert.Equal(18, batch.GpuPeople[1].First);
        Assert.Equal(batch.Extent, batch.GpuPeople[1].First + batch.GpuPeople[1].Count);
    }

    [Fact]
    public void A_mesh_the_CPU_no_longer_reads_lets_its_copy_go_while_the_GPU_skins_and_reads_it_again_the_same()
    {
        var (arm, skin) = Arm();
        // The viewer's own body in first person is a model of its own (the same arrays): the CPU skins it every frame.
        var own = new SkinnedModel
        {
            Name = "viewer", Vertices = arm.Vertices, Indices = arm.Indices, Parts = arm.Parts, Skeleton = arm.Skeleton,
            Tangents = arm.Tangents, Colors = arm.Colors, BoundsMin = arm.BoundsMin, BoundsMax = arm.BoundsMax,
        };
        var viewer = new DrawnCharacter { Model = own, World = Matrix4x4.Identity, Skin = skin, ShadowSkin = skin, Entity = 9 };
        var people = new[] { At(arm, skin, new Vector3(3, 0, 0)), viewer, At(arm, skin, new Vector3(5, 1, 0), entity: 2) };
        var draws = new List<ModernExtra.Draw>();
        using var batch = new CharacterBatch(new NoTextures(), draws) { Parallel = false, GpuSkinning = true };
        batch.Build(people);
        var mesh = batch.GpuPeople[0].Mesh;
        var first = draws.ToArray();
        var gpu = batch.GpuPeople.ToArray();
        int frames = CharacterBatch.KeepCpuFrames + 120;
        for (int f = 1; f < frames; f++) batch.Build(people);
        // The arm's copy let go of (its two people share it), the viewer's kept; the frame the same: its draws, its people, its counts.
        Assert.False(mesh.Held);
        Assert.Equal((2, 1, 0), (batch.Copies.Meshes, batch.Copies.LetGo, batch.Copies.ReadAgain));
        Assert.Equal(6L * 80 + 12 * 4, batch.Copies.HeldBytes);   // the viewer's alone
        Assert.Equal(first, draws.ToArray());
        Assert.Equal(gpu, batch.GpuPeople.ToArray());
        Assert.Equal((6, 18, 6), (batch.Vertices.Length, batch.Extent, mesh.VertexCount));
        // Read again, it is what it was, and it is held again until the CPU has gone without it as long once more.
        var fresh = PeopleMesh.For(arm)!;
        Assert.Equal(fresh.Vertices, mesh.Vertices);
        Assert.Equal(fresh.Indices, mesh.Indices);
        Assert.True(mesh.Held);
        Assert.Equal(1, mesh.ReadAgainCount);
        // Turned off, the GPU's skinning lets nothing go: the CPU reads every mesh it draws.
        batch.GpuSkinning = false;
        for (int f = 0; f < frames; f++) batch.Build(people);
        Assert.True(mesh.Held);
        Assert.Equal(0, batch.Copies.LetGo);
        // A mesh never made from a model (a test's own) is never let go of.
        var bare = new PeopleMesh { Vertices = fresh.Vertices, Indices = fresh.Indices, Parts = fresh.Parts, Bones = fresh.Bones };
        Assert.False(bare.LetGo());
        Assert.True(bare.Held);
    }

    [Fact]
    public void The_shaders_layout_of_a_vertex_is_the_skinnings_own()
    {
        var (arm, _) = Arm();
        var mesh = PeopleMesh.For(arm)!;
        var laid = PeopleGpuSkinning.Layout(mesh);
        Assert.Equal(80, System.Runtime.CompilerServices.Unsafe.SizeOf<PeopleGpuSkinning.GpuVertex>());
        Assert.Equal(mesh.Vertices.Length, laid.Length);
        for (int i = 0; i < laid.Length; i++)
        {
            var v = mesh.Vertices[i];
            var g = laid[i];
            Assert.Equal(v.Position, new Vector3(g.PositionKind.X, g.PositionKind.Y, g.PositionKind.Z));
            uint kind = BitConverter.SingleToUInt32Bits(g.PositionKind.W);
            Assert.Equal(v.Kind switch { PeopleMesh.VertexKind.Blend => 0u, PeopleMesh.VertexKind.Single => 1u, _ => 2u }, kind);
            Assert.Equal(v.Color, BitConverter.SingleToUInt32Bits(g.NormalColour.W));
            Assert.Equal((v.Row0 / 4, v.Row1 / 4), ((int)(g.Bones01 & 0xffff), (int)(g.Bones01 >> 16)));
            Assert.Equal((v.Weights, v.Uv, v.Tangent), (g.Weights, g.Uv, g.Tangent));
        }
    }
}
