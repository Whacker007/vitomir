// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Vitomir.Platform.Render.Level;
using static SDL.SDL3;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>Far trees drawn as their pictures</b> (Vitomir's own; a request of the levels'; <see cref="ModernImpostorBake"/>): a mesh
/// whose <c>extras</c> carry <c>impostor</c> is a kind of tree, each node placing it one tree (its middle, its turn about the up
/// axis, its radius); a kind is baked into pictures from directions over the upper half of a sphere (its cover, colour, normal
/// and data), made a material of the scene's; and on the GPU, its square shows the tree where the tree is and nothing beside it.
/// </summary>
[Collection("headless")]
public unsafe class ModernImpostorTests(Headless h)
{
    const float M = Vitomir.Formats.L2.L2Manifest.EngineUnitsPerMetre;
    const int W = 256, H = 160;

    /// <summary>
    /// A green box 2 m on a side standing on the ground (glTF's x and z from −1 to 1, y up to 2), mesh <c>tree</c> with
    /// <paramref name="impostor"/> in its extras, placed by each of <paramref name="nodes"/>.
    /// </summary>
    static byte[] Trees(JsonNode? impostor, params JsonObject[] nodes) => Wood(impostor, null, nodes);

    /// <summary>The same, with <paramref name="instances"/> (glTF's x, z pairs) as accessor 3 for <c>EXT_mesh_gpu_instancing</c>'s translations.</summary>
    static byte[] Wood(JsonNode? impostor, Vector2[]? instances, params JsonObject[] nodes)
    {
        var pos = new List<float>(); var nrm = new List<float>(); var idx = new List<ushort>();
        void Face(Vector3 n, Vector3 a, Vector3 b)   // the face whose normal is n; a and b its half-edges
        {
            var c = new Vector3(0, 1, 0) + n;
            ushort first = (ushort)(pos.Count / 3);
            foreach (var (u, v) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var p = c + a * u + b * v;
                pos.AddRange([p.X, p.Y, p.Z]); nrm.AddRange([n.X, n.Y, n.Z]);
            }
            bool outward = Vector3.Dot(Vector3.Cross(a, b), n) > 0;
            idx.AddRange(outward ? [first, (ushort)(first + 1), (ushort)(first + 2), first, (ushort)(first + 2), (ushort)(first + 3)]
                                 : [first, (ushort)(first + 2), (ushort)(first + 1), first, (ushort)(first + 3), (ushort)(first + 2)]);
        }
        Face(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ); Face(-Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);
        Face(Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX); Face(-Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX);
        Face(Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY); Face(-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY);
        var bin = new MemoryStream();
        foreach (var f in pos.Concat(nrm)) bin.Write(BitConverter.GetBytes(f));
        foreach (var i in idx) bin.Write(BitConverter.GetBytes(i));
        int instancesAt = (int)bin.Length;
        foreach (var at in instances ?? []) foreach (var f in new[] { at.X, 0f, at.Y }) bin.Write(BitConverter.GetBytes(f));
        int count = pos.Count / 3;
        var mesh = new JsonObject
        {
            ["name"] = "tree",
            ["primitives"] = new JsonArray(new JsonObject { ["attributes"] = new JsonObject { ["POSITION"] = 0, ["NORMAL"] = 1 }, ["indices"] = 2, ["material"] = 0 }),
        };
        if (impostor is not null) mesh["extras"] = new JsonObject { ["impostor"] = impostor };
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length, ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bin.ToArray()) }),
            ["bufferViews"] = new JsonArray(
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = pos.Count * 4 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = pos.Count * 4, ["byteLength"] = nrm.Count * 4 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = (pos.Count + nrm.Count) * 4, ["byteLength"] = idx.Count * 2 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = instancesAt, ["byteLength"] = Math.Max(4, (instances?.Length ?? 0) * 12) }),
            ["accessors"] = new JsonArray(
                new JsonObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = count, ["type"] = "VEC3", ["min"] = new JsonArray(-1, 0, -1), ["max"] = new JsonArray(1, 2, 1) },
                new JsonObject { ["bufferView"] = 1, ["componentType"] = 5126, ["count"] = count, ["type"] = "VEC3" },
                new JsonObject { ["bufferView"] = 2, ["componentType"] = 5123, ["count"] = idx.Count, ["type"] = "SCALAR" },
                new JsonObject { ["bufferView"] = 3, ["componentType"] = 5126, ["count"] = instances?.Length ?? 0, ["type"] = "VEC3" }),
            ["materials"] = new JsonArray(new JsonObject
            {
                ["name"] = "leaves",
                ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(0.05, 0.6, 0.05, 1), ["metallicFactor"] = 0, ["roughnessFactor"] = 1 },
            }),
            ["meshes"] = new JsonArray(mesh),
            ["nodes"] = new JsonArray([.. nodes]),
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray([.. Enumerable.Range(0, nodes.Length).Select(i => (JsonNode)i)]) }), ["scene"] = 0,
        };
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    static JsonObject Node(float x = 0, float turn = 0, float scale = 1, float tallness = 1) => new()
    {
        ["mesh"] = 0, ["translation"] = new JsonArray(x, 0, 0),
        ["rotation"] = new JsonArray(0, MathF.Sin(turn / 2), 0, MathF.Cos(turn / 2)),
        ["scale"] = new JsonArray(scale, scale * tallness, scale),
    };

    static readonly float Root3 = MathF.Sqrt(3f);

    [Fact]
    public void A_mesh_marked_impostor_is_a_kind_of_tree_and_each_node_placing_it_a_tree()
    {
        var scene = GltfReader.Read(Trees(new JsonObject { ["from"] = 250, ["frames"] = 6 }, Node(), Node(10, MathF.PI / 2, 1.5f), Node(20, 0, 1, 2)), Path.GetTempPath());
        var kind = Assert.Single(scene.ImpostorKinds);
        Assert.Equal(("tree", 6, 250f, -1), (kind.Name, kind.Frames, kind.From, kind.Material));
        AssertNear(new Vector3(0, 0, M), kind.Centre);                                     // the box's middle, the engine's axes and units
        Assert.Equal(Root3 * M, kind.Radius, 2);
        Assert.Equal(3, scene.Impostors.Count);
        var (a, b) = (scene.Impostors[0], scene.Impostors[1]);
        AssertNear(new Vector3(0, 0, M), a.Centre);
        Assert.Equal((1f, 0f), (a.Cos, a.Sin));
        Assert.Equal(Root3 * M, a.Radius, 2);
        // Turned a quarter about glTF's up (its x to its −z: the engine's +y), half as big again, 10 m along.
        AssertNear(new Vector3(10 * M, 0, 1.5f * M), b.Centre);
        Assert.Equal(0f, b.Cos, 4); Assert.Equal(1f, b.Sin, 4);
        Assert.Equal(1.5f * Root3 * M, b.Radius, 1);
        // The third is stretched: said, and drawn at its largest scale.
        Assert.Single(scene.Warnings, w => w.StartsWith(ModernImpostorBake.Said) && w.Contains("stretches"));
        Assert.Equal(2 * Root3 * M, scene.Impostors[2].Radius, 1);
        // Each tree's own triangles are still the scene's, marked as the kind's.
        Assert.Equal(3, scene.Primitives.Count(p => p.Impostor == 0));
        // A wood placed by EXT_mesh_gpu_instancing: each instance a tree, taken in its node's frame (here 100 m along).
        var wood = GltfReader.Read(Wood(true, [new(0, 0), new(5, 0), new(0, -5)],
                                         new JsonObject { ["mesh"] = 0, ["translation"] = new JsonArray(100, 0, 0),
                                                          ["extensions"] = new JsonObject { ["EXT_mesh_gpu_instancing"] = new JsonObject { ["attributes"] = new JsonObject { ["TRANSLATION"] = 3 } } } }),
                                   Path.GetTempPath());
        Assert.Equal(3, wood.Impostors.Count);
        AssertNear(new Vector3(105 * M, 0, M), wood.Impostors[1].Centre);
        AssertNear(new Vector3(100 * M, 5 * M, M), wood.Impostors[2].Centre);                   // glTF's −z is the engine's +y
        Assert.Equal(3, wood.Primitives.Count(p => p.Impostor == 0));
        Assert.Empty(wood.Warnings);
        // Frames out of range are said and the default kept; a mesh not marked is no kind; "impostor": true takes the defaults.
        var odd = GltfReader.Read(Trees(new JsonObject { ["frames"] = 40 }, Node()), Path.GetTempPath());
        Assert.Equal(ModernImpostorBake.DefaultFrames, Assert.Single(odd.ImpostorKinds).Frames);
        Assert.Contains(odd.Warnings, w => w.Contains("frames 40"));
        Assert.Empty(GltfReader.Read(Trees(null, Node()), Path.GetTempPath()).ImpostorKinds);
        Assert.All(GltfReader.Read(Trees(null, Node()), Path.GetTempPath()).Primitives, p => Assert.Equal(-1, p.Impostor));
        Assert.Equal(ModernImpostorBake.DefaultFrames, Assert.Single(GltfReader.Read(Trees(JsonValue.Create(true), Node()), Path.GetTempPath()).ImpostorKinds).Frames);
    }

    static void AssertNear(Vector3 expected, Vector3 actual, float within = 0.01f) =>
        Assert.True(Vector3.Distance(expected, actual) < within, $"expected {expected}, was {actual}");

    [Fact]
    public void The_upper_half_of_the_sphere_folds_onto_a_square_and_back_and_each_frame_has_a_level_right()
    {
        var random = new Random(7);
        for (int n = 0; n < 200; n++)
        {
            var d = Vector3.Normalize(new Vector3(random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1, random.NextSingle()));
            var e = ModernImpostorBake.HemiOctEncode(d);
            Assert.InRange(MathF.Abs(e.X), 0, 1.0001f); Assert.InRange(MathF.Abs(e.Y), 0, 1.0001f);
            AssertNear(d, ModernImpostorBake.HemiOctDecode(e), 1e-4f);
        }
        // The frames' corners lie on the horizon; every frame's right is level and square to its direction and up.
        Assert.Equal(0f, ModernImpostorBake.FrameDirection(0, 0, 8).Z, 4);
        Assert.Equal(0f, ModernImpostorBake.FrameDirection(7, 7, 8).Z, 4);
        for (int i = 0; i < 8; i++)
            for (int j = 0; j < 8; j++)
            {
                var d = ModernImpostorBake.FrameDirection(i, j, 8);
                var (right, up) = ModernImpostorBake.Basis(d);
                Assert.Equal(0f, right.Z, 4);
                Assert.Equal(0f, Vector3.Dot(right, d), 4); Assert.Equal(0f, Vector3.Dot(up, d), 4); Assert.Equal(1f, up.Length(), 4);
                Assert.True(up.Z >= -1e-4f, $"frame {i},{j}: up {up}");
            }
        Assert.Equal(Vector3.UnitX, ModernImpostorBake.Basis(Vector3.UnitZ).Right);
    }

    [Fact]
    public void A_kind_is_baked_into_pictures_of_its_cover_colour_normal_and_data_and_made_a_material()
    {
        var scene = GltfReader.Read(Trees(new JsonObject { ["frames"] = 4 }, Node()), Path.GetTempPath());
        var kind = scene.ImpostorKinds[0];
        const int T = 16;
        var atlases = ModernImpostorBake.Bake(scene, kind, T, samples: 1);
        Assert.Equal(4 * T, atlases.Size);
        int At(int fi, int fj, int px, int py) => ((fj * T + py) * atlases.Size + fi * T + px) * 4;
        for (int fi = 0; fi < 4; fi++)
            for (int fj = 0; fj < 4; fj++)
            {
                int centre = At(fi, fj, T / 2, T / 2), corner = At(fi, fj, 0, 0);
                Assert.Equal(255, atlases.Colour[centre + 3]);                                   // the box covers each frame's middle
                Assert.True(atlases.Colour[centre + 1] > atlases.Colour[centre] + 60, $"frame {fi},{fj}: green");
                Assert.Equal(0, atlases.Colour[corner + 3]);                                     // and none of its corners,
                Assert.True(atlases.Colour[corner + 1] > atlases.Colour[corner] + 60, $"frame {fi},{fj}: its corner filled from the tree");
                Assert.Equal(255, atlases.Data[centre + 1]);                                     // roughness 1
                Assert.Equal(0, atlases.Data[centre + 2]);                                       // no metal
                Assert.InRange(atlases.Data[centre], 128, 255);                                  // the near face, toward the eye from the middle
            }
        // Looking almost straight down (a frame by the square's middle), the top's normal is mostly the view's own.
        int top = At(2, 2, T / 2, T / 2);
        Assert.True(atlases.Normal[top + 2] > 200, $"top normal {atlases.Normal[top]},{atlases.Normal[top + 1]},{atlases.Normal[top + 2]}");
        int before = scene.Materials.Count;
        int m = ModernImpostorBake.AddMaterial(scene, kind, atlases);
        Assert.Equal((before, before), (m, kind.Material));
        var material = scene.Materials[m];
        Assert.Equal(("tree_impostor", GltfAlphaMode.Mask, 0.5f, 4), (material.Name, material.AlphaMode, material.AlphaCutoff, material.ImpostorFrames));
        Assert.All(new[] { material.BaseColorTexture, material.NormalTexture, material.MetallicRoughnessTexture },
                   s => Assert.False(scene.Textures[s.Texture].RepeatU || scene.Textures[s.Texture].RepeatV));
        Assert.Equal(["tree_impostor_colour", "tree_impostor_normal", "tree_impostor_data"], scene.Images.TakeLast(3).Select(i => i.Name));
    }

    static readonly FreeCamera Eye = new() { Position = new Vector3(0, -12 * M, 1 * M), Yaw = 90, Pitch = 0 };

    [Fact]
    public void A_trees_picture_shows_it_where_it_is_and_nothing_beside_it()
    {
        var settings = new ModernSettings
        {
            SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
            Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false,
        };
        var vp = ModernRenderer.ViewProjection(Eye, (float)W / H);
        (int R, int G, int B) At(byte[] pixels, Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p * M, 1), vp);
            int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
            int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
            return (pixels[o], pixels[o + 1], pixels[o + 2]);
        }
        byte[] Render(GltfScene gltf)
        {
            using var scene = new ModernScene(h.Gpu!, gltf);
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            return renderer.RenderToImage(scene, Eye, W, H);
        }
        var mesh = Render(GltfReader.Read(Trees(true, Node()), Path.GetTempPath()));
        // The same tree as its picture: its triangles taken out, its square of four corners at its middle in their place.
        var gltf = GltfReader.Read(Trees(true, Node()), Path.GetTempPath());
        var kind = gltf.ImpostorKinds[0];
        ModernImpostorBake.AddMaterial(gltf, kind, ModernImpostorBake.Bake(gltf, kind, 64, samples: 2));
        gltf.Primitives.RemoveAll(p => p.Impostor >= 0);
        var tree = gltf.Impostors[0];
        var corners = new[] { new Vector2(-1, -1), new(1, -1), new(1, 1), new(-1, 1) }.Select(c => new ModernVertex
        {
            Position = tree.Centre, Normal = new Vector3(tree.Cos, tree.Sin, 0), Tangent = new Vector4(tree.Radius, 0, 0, 2), Uv0 = c, Color = 0xffffffffu,
        }).ToArray();
        gltf.Primitives.Add(new GltfPrimitive
        {
            Name = "tree_far", Vertices = corners, Indices = [0, 1, 2, 0, 2, 3], Material = kind.Material,
            Min = tree.Centre - new Vector3(tree.Radius), Max = tree.Centre + new Vector3(tree.Radius),
        });
        var picture = Render(gltf);
        foreach (var p in new[] { new Vector3(0, 0, 1), new Vector3(0.6f, 0, 0.5f), new Vector3(-0.6f, 0, 1.6f) })
        {
            var (fromMesh, fromPicture) = (At(mesh, p), At(picture, p));
            Assert.True(fromMesh.G > fromMesh.R + 40, $"the tree itself at {p}: {fromMesh}");
            Assert.True(fromPicture.G > fromPicture.R + 40, $"its picture at {p}: {fromPicture}");
            Assert.True(Math.Abs(fromPicture.G - fromMesh.G) < 60, $"at {p}: its picture {fromPicture}, itself {fromMesh}");
        }
        // Beside the box but within its square's radius, the picture covers nothing: the same sky as with no tree at all.
        foreach (var p in new[] { new Vector3(1.4f, 0, 1), new Vector3(0, 0, 2.5f) })
        {
            var (fromMesh, fromPicture) = (At(mesh, p), At(picture, p));
            Assert.False(fromPicture.G > fromPicture.R + 40, $"beside its picture at {p}: {fromPicture}");
            Assert.True(Math.Abs(fromPicture.G - fromMesh.G) < 12 && Math.Abs(fromPicture.B - fromMesh.B) < 12, $"at {p}: {fromPicture} and {fromMesh}");
        }
    }

    [Fact]
    public void A_cooked_levels_far_trees_are_their_pictures_and_near_ones_themselves()
    {
        var folder = Directory.CreateTempSubdirectory("vitomir-impostor-").FullName;
        try
        {
            var gltf = Path.Combine(folder, "trees.gltf");
            File.WriteAllBytes(gltf, Trees(new JsonObject { ["frames"] = 8 }, Node(), Node(40)));
            var package = Path.Combine(folder, "trees.l2");
            var args = new[] { "--cook-l2", gltf, package, "--cell-size", "10", "--block", "1", "--no-probes" };
            Assert.Equal(0, Vitomir.CookL2Command.Handle(ref args));
            var settings = new ModernSettings
            {
                SunElevation = 50, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
                Volumetric = false, SsrSteps = 0, Fxaa = false, Shadows = false,
            };
            // 30 m short of the tree at 40 m along, at its middle's height, looking at it.
            var eye = new FreeCamera { Position = new Vector3(40, -30, 1) * M, Yaw = 90, Pitch = 0 };
            var vp = ModernRenderer.ViewProjection(eye, (float)W / H);
            (int R, int G, int B) At(byte[] pixels, Vector3 p)
            {
                var c = Vector4.Transform(new Vector4(p * M, 1), vp);
                int x = (int)((c.X / c.W * 0.5f + 0.5f) * W), y = (int)((0.5f - c.Y / c.W * 0.5f) * H);
                int o = (Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)) * 4;
                return (pixels[o], pixels[o + 1], pixels[o + 2]);
            }
            (byte[] Pixels, bool Pictures) Frame(float nearMetres)
            {
                using var stream = new CellStreamScene(h.Gpu!, RenderLevel.Load(package), 1f,
                                                       new ModernStreamSettings { NearMetres = nearMetres, Lod1Metres = nearMetres, HysteresisMetres = 0 });
                using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
                stream.LoadNow(eye.Position, vp);
                var cmd = SDL_AcquireGPUCommandBuffer(h.Gpu!.Device);
                stream.Update(cmd, eye.Position, vp);
                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(cmd);
                SDL_WaitForGPUFences(h.Gpu!.Device, true, &fence, 1);
                SDL_ReleaseGPUFence(h.Gpu!.Device, fence);
                return (renderer.RenderToImage(stream.Scene, eye, W, H), stream.Scene.Draws.Any(d => stream.Scene.Material(d.Material).ImpostorFrames > 0));
            }
            var near = Frame(200);
            var far = Frame(5);
            Assert.False(near.Pictures);                                                      // within the near distance: its cells, the tree itself
            Assert.True(far.Pictures);                                                        // beyond it: the far versions, the tree's picture
            foreach (var p in new[] { new Vector3(40, 0, 1), new Vector3(40.6f, 0, 0.5f), new Vector3(39.4f, 0, 1.6f) })
            {
                var (itself, picture) = (At(near.Pixels, p), At(far.Pixels, p));
                Assert.True(itself.G > itself.R + 40, $"the tree itself at {p}: {itself}");
                Assert.True(picture.G > picture.R + 40, $"its picture at {p}: {picture}");
                Assert.True(Math.Abs(picture.G - itself.G) < 60, $"at {p}: its picture {picture}, itself {itself}");
            }
            foreach (var p in new[] { new Vector3(41.4f, 0, 1), new Vector3(40, 0, 2.5f) })
                Assert.False(At(far.Pixels, p).G > At(far.Pixels, p).R + 40, $"beside its picture at {p}: {At(far.Pixels, p)}");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
