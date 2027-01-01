// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render.Characters;
using Vitomir.Platform.Render.Modern;
using static SDL.SDL3;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>The people skinned by the GPU, on the GPU</b> (Vitomir's own; <c>VITOMIR_GPU_SKINNING</c>): a sheet of 1,681 vertices on three bones,
/// some wholly one bone's, some shared between two or three, a few on none, posed by turned and moved bones and placed turned in the
/// world, skinned by the compute pass into the extra vertex buffer: read back, every vertex is the CPU's to within the last bits (its
/// place to a tenth of a millimeter, its normal and tangent to a ten-thousandth, its texture coordinates and colour exact); two
/// such people in one frame each land in their own place; and a frame after one with the CPU's vertices sent keeps those.
/// </summary>
[Collection("headless")]
public unsafe class PeopleGpuSkinFrameTests(Headless h)
{
    const int Side = 41;

    static SkinnedModel Sheet()
    {
        var vertices = new List<SkinVertex>();
        var tangents = new List<Vector4>();
        var colours = new List<Vector4>();
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float u = x / (Side - 1f), v = y / (Side - 1f);
                // Bone 0 at the foot, bone 1 up the middle, bone 2 at the top; the rows between shared; every 97th vertex on no bone.
                var (bones, weights) = v < 0.3f ? (SkinVertex.PackBones(0), new Vector4(1, 0, 0, 0))
                    : v < 0.5f ? (SkinVertex.PackBones(0, 1), new Vector4(1 - (v - 0.3f) * 5, (v - 0.3f) * 5, 0, 0))
                    : v < 0.7f ? (SkinVertex.PackBones(1), new Vector4(1, 0, 0, 0))
                    : (SkinVertex.PackBones(0, 1, 2), new Vector4(0.1f, 0.9f - (v - 0.7f) * 3, (v - 0.7f) * 3, 0));
                if ((y * Side + x) % 97 == 0) weights = Vector4.Zero;
                vertices.Add(new SkinVertex
                {
                    Position = new Vector3(u - 0.5f, 0.05f * MathF.Sin(u * 6), v * 1.8f),
                    Normal = Vector3.Normalize(new Vector3(0.1f, -1, 0.2f * u)), Uv = new Vector2(u, 1 - v), Bones = bones, Weights = weights,
                });
                tangents.Add(new Vector4(Vector3.Normalize(new Vector3(1, 0.1f * v, 0)), (x & 1) == 0 ? 1 : -1));
                colours.Add(new Vector4(u, v, 0.5f, 1));
            }
        var indices = new List<uint>();
        for (int y = 0; y + 1 < Side; y++)
            for (int x = 0; x + 1 < Side; x++)
            {
                uint a = (uint)(y * Side + x), b = a + 1, c = a + Side, d = c + 1;
                indices.AddRange([a, b, d, a, d, c]);
            }
        var material = new PartMaterial("sheet", null, null, null, Vector4.One, 0.6f, 0f, 0f, DoubleSided: true, VertexColor: true);
        return new SkinnedModel
        {
            Name = "sheet", Vertices = [.. vertices], Indices = [.. indices],
            Parts = [new ModelPart(0, indices.Count, "", AlphaTest: false) { Material = material }],
            Tangents = [.. tangents], Colors = [.. colours],
            Skeleton = new Skeleton
            {
                Bones = [new BoneInfo("foot", -1, BoneTransform.Identity), new BoneInfo("middle", 0, BoneTransform.Identity), new BoneInfo("top", 1, BoneTransform.Identity)],
                InverseBind = [Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity],
            },
            BoundsMin = new Vector3(-0.5f, -0.1f, 0), BoundsMax = new Vector3(0.5f, 0.1f, 1.8f),
        };
    }

    static Matrix4x4[] Pose(float bend) =>
    [
        Matrix4x4.CreateRotationZ(0.2f * bend),
        Matrix4x4.CreateTranslation(0, 0, -0.7f) * Matrix4x4.CreateRotationX(0.6f * bend) * Matrix4x4.CreateTranslation(0, 0.05f, 0.7f),
        Matrix4x4.CreateTranslation(0, 0, -1.3f) * Matrix4x4.CreateRotationY(-0.8f * bend) * Matrix4x4.CreateTranslation(0.02f, 0, 1.31f),
    ];

    sealed class NoTextures : ICharacterTextures
    {
        public int Texture(string? name, bool srgb, float cutout = 0f) => -1;
    }

    /// <summary>The extra vertex buffer's first <paramref name="count"/> vertices, read back.</summary>
    ModernVertex[] ReadBack(ModernExtra extra, int count)
    {
        var dev = h.Gpu!.Device;
        uint bytes = (uint)(count * sizeof(ModernVertex));
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size = bytes };
        var transfer = SDL_CreateGPUTransferBuffer(dev, &info);
        var cmd = SDL_AcquireGPUCommandBuffer(dev);
        var copy = SDL_BeginGPUCopyPass(cmd);
        var from = new SDL_GPUBufferRegion { buffer = extra.Vertices, offset = 0, size = bytes };
        var to = new SDL_GPUTransferBufferLocation { transfer_buffer = transfer, offset = 0 };
        SDL_DownloadFromGPUBuffer(copy, &from, &to);
        SDL_EndGPUCopyPass(copy);
        Submit(cmd);
        var into = new ModernVertex[count];
        var map = (byte*)SDL_MapGPUTransferBuffer(dev, transfer, false);
        new ReadOnlySpan<byte>(map, (int)bytes).CopyTo(MemoryMarshal.AsBytes(into.AsSpan()));
        SDL_UnmapGPUTransferBuffer(dev, transfer);
        SDL_ReleaseGPUTransferBuffer(dev, transfer);
        return into;
    }

    void Submit(SDL_GPUCommandBuffer* cmd)
    {
        var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
        SDL_WaitForGPUFences(h.Gpu!.Device, true, &fence, 1);
        SDL_ReleaseGPUFence(h.Gpu!.Device, fence);
    }

    static void Same(ModernVertex cpu, ModernVertex gpu, int i)
    {
        float place = 1e-4f * ModernMath.UnitsPerMetre;   // a tenth of a millimeter, in the renderer's units
        Assert.True(Vector3.Distance(cpu.Position, gpu.Position) < place, $"vertex {i}: {cpu.Position} on the CPU, {gpu.Position} on the GPU");
        Assert.True(Vector3.Distance(cpu.Normal, gpu.Normal) < 1e-4f, $"vertex {i}: normal {cpu.Normal} against {gpu.Normal}");
        Assert.True(Vector4.Distance(cpu.Tangent, gpu.Tangent) < 1e-4f, $"vertex {i}: tangent {cpu.Tangent} against {gpu.Tangent}");
        Assert.Equal((cpu.Uv0, cpu.Uv1, cpu.Color), (gpu.Uv0, gpu.Uv1, gpu.Color));
    }

    [Fact]
    public void A_person_skinned_by_the_GPU_is_the_CPU_s_to_the_last_bits_each_in_its_place()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var model = Sheet();
        var mesh = PeopleMesh.For(model)!;
        Assert.Contains(mesh.Vertices, v => v.Kind == PeopleMesh.VertexKind.Blend);
        Assert.Contains(mesh.Vertices, v => v.Kind == PeopleMesh.VertexKind.Single);
        Assert.Contains(mesh.Vertices, v => v.Kind == PeopleMesh.VertexKind.Unweighted);
        var people = new[]
        {
            new DrawnCharacter { Model = model, World = Matrix4x4.CreateRotationZ(0.7f) * Matrix4x4.CreateTranslation(4, 2, 0.1f), Skin = Pose(1f), Entity = 1 },
            new DrawnCharacter { Model = model, World = Matrix4x4.CreateRotationZ(-1.9f) * Matrix4x4.CreateTranslation(-3, 6, 0), Skin = Pose(-0.5f), Entity = 2 },
        };
        using var pass = new CharacterPass(h.Gpu!) { GpuSkinning = true };
        var cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
        pass.Prepare(cmd, people);
        Submit(cmd);
        Assert.Equal((2, 2, 0), (pass.LastCost.Skinned, pass.LastCost.OnGpu, pass.LastCost.Sent ?? -1));
        int n = mesh.Vertices.Length;
        var read = ReadBack(pass.Extra, 2 * n);
        var placed = new Matrix4x4[256];
        for (int k = 0; k < 2; k++)
        {
            var cpu = new ModernVertex[n];
            CharacterBatch.SkinPerson(mesh, people[k].Skin, people[k].World, placed, cpu);
            for (int i = 0; i < n; i++) Same(cpu[i], read[k * n + i], k * n + i);
        }
        // The next frame the CPU's: what it sends is what is there, the GPU's pass not run over it.
        pass.GpuSkinning = false;
        cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
        pass.Prepare(cmd, people);
        Submit(cmd);
        Assert.Equal((0, 2 * n), (pass.LastCost.OnGpu, pass.LastCost.Sent ?? -1));
        var again = ReadBack(pass.Extra, 2 * n);
        var mine = new ModernVertex[n];
        CharacterBatch.SkinPerson(mesh, people[1].Skin, people[1].World, placed, mine);
        Assert.Equal(mine[17].Position, again[n + 17].Position);
    }

    /// <summary>A ground of 20 m about the origin, grey, as the extra geometry's frame test's.</summary>
    static GltfScene Ground()
    {
        float m = ModernMath.UnitsPerMetre;
        var s = new GltfScene();
        s.Materials.Add(new GltfMaterial { Name = "ground", BaseColorFactor = new Vector4(0.5f, 0.5f, 0.5f, 1), MetallicFactor = 0, RoughnessFactor = 0.9f });
        Vector3 lo = new(-10 * m, -10 * m, -0.2f * m), hi = new(10 * m, 10 * m, 0);
        var v = new[] { new Vector3(lo.X, lo.Y, 0), new(hi.X, lo.Y, 0), new(hi.X, hi.Y, 0), new(lo.X, hi.Y, 0) }
            .Select(p => new ModernVertex { Position = p, Normal = Vector3.UnitZ, Tangent = new Vector4(1, 0, 0, 1), Color = 0xffffffff }).ToArray();
        s.Primitives.Add(new GltfPrimitive { Vertices = v, Indices = [0, 1, 2, 0, 2, 3], Material = 0, Min = lo, Max = hi });
        s.Min = lo; s.Max = new Vector3(hi.X, hi.Y, 3 * m);
        return s;
    }

    [Fact]
    public void People_skinned_by_the_GPU_are_drawn_as_the_CPU_s_with_their_shadows_from_their_models_own_indices()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        const int W = 320, H = 180;
        var model = Sheet();
        var people = new[]
        {
            new DrawnCharacter { Model = model, World = Matrix4x4.CreateRotationZ(0.3f) * Matrix4x4.CreateTranslation(-1.2f, 0, 0), Skin = Pose(1f), Entity = 1 },
            new DrawnCharacter { Model = model, World = Matrix4x4.CreateRotationZ(-0.4f) * Matrix4x4.CreateTranslation(1.3f, 0.5f, 0), Skin = Pose(-0.7f), Entity = 2 },
        };
        var settings = new ModernSettings { SunAzimuth = 200, SunElevation = 45, HazeVisibilityMetres = 0, AmbientOcclusion = false, Taa = false };
        var camera = new Vitomir.Platform.Render.Modern.FreeCamera { Position = new Vector3(0, -5.5f, 1.6f) * ModernMath.UnitsPerMetre, Yaw = 90, Pitch = -8 };
        byte[] Picture(bool gpu, bool own = true)
        {
            using var pass = new CharacterPass(h.Gpu!) { GpuSkinning = gpu, OwnIndices = own };
            var cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
            pass.Prepare(cmd, people);
            Submit(cmd);
            Assert.Equal(gpu ? 2 : 0, pass.LastCost.OnGpu);
            using var scene = new ModernScene(h.Gpu!, Ground());
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat) { Extra = pass.Extra };
            return renderer.RenderToImage(scene, camera, W, H);
        }
        var cpu = Picture(gpu: false);
        var gpu = Picture(gpu: true);
        // The CPU's people drawn from the frame's indices, as before their models' own were kept on the GPU: the same to the byte.
        Assert.Equal(Picture(gpu: false, own: false), cpu);
        using var bare = new ModernScene(h.Gpu!, Ground());
        byte[] none;
        using (var r = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat)) none = r.RenderToImage(bare, camera, W, H);
        int drawn = 0, off = 0;
        for (int i = 0; i < cpu.Length; i += 4)
        {
            if (Math.Abs(cpu[i] - none[i]) + Math.Abs(cpu[i + 1] - none[i + 1]) + Math.Abs(cpu[i + 2] - none[i + 2]) > 30) drawn++;
            if (Math.Abs(cpu[i] - gpu[i]) > 12 || Math.Abs(cpu[i + 1] - gpu[i + 1]) > 12 || Math.Abs(cpu[i + 2] - gpu[i + 2]) > 12) off++;
        }
        Assert.True(drawn > W * H / 40, $"the people (and their shadows) are in the picture: {drawn} pixels");
        Assert.True(off <= W * H / 1000, $"{off} pixels apart between the CPU's skinning and the GPU's");
    }
}
