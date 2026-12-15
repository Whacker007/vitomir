// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Scene;
using Vitomir.Engine.World;
using Vitomir.Formats;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The GPU poses (Vitomir's own, 2.0; <see cref="ScenePoses.Gpu"/>): what a frame hands the GPU — each model's bones and its
/// lights — poses and lights every vertex where and as the CPU's frame does, worked through here as the skin shader works
/// (<c>Shaders/Compute/ClassicSkin.hlsl</c>); and the reach measured from the bones is never short of the vertices'.
/// </summary>
public class GpuPoseTests
{
    [Fact]
    public void The_bones_and_lights_handed_to_the_GPU_pose_and_light_every_vertex_as_the_CPU_does()
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_MON1", sky: false, scene: "MON1_8_2", player: "Christof");
        var mesh = place.Mesh!;
        foreach (var a in mesh.Animated) a.Animation.Advance(0.4f);
        var poses = new ScenePoses(mesh) { Things = place.Drawn, Place = place, Gpu = false };
        poses.Pose();
        var cpu = new Dictionary<SceneVertex[], SceneVertex[]>(ReferenceEqualityComparer.Instance);
        foreach (var a in mesh.Animated)
            foreach (var v in new[] { a.Vertices }.Concat(a.Carried.Where(p => p.Shown).Select(p => p.Vertices))) cpu[v] = (SceneVertex[])v.Clone();
        poses.Gpu = true;
        poses.Pose();

        int vertices = 0, lit = 0, skinned = 0;
        float worst = 0f;
        foreach (var a in mesh.Animated)
        {
            if (a.Animation.Skinned) skinned++;
            Check(a.Vertices, a.Animation.Model, a.Animation.Model.Bones.Length, a.Palette, a.World, !a.Animation.Skinned);
            foreach (var part in a.Carried.Where(p => p.Shown))
                Check(part.Vertices, part.Model, a.Animation.CarriedBones(part.Model), part.Palette, a.World, !a.Animation.Skinned);

            void Check(SceneVertex[] key, NodModel model, int riding, Matrix4x4[] palette, Matrix4x4 world, bool restNormals)
            {
                var was = cpu[key];
                var lights = poses.Relighting.ForGpu(key);
                var slice = mesh.LitAt(FirstOf(a, key));
                for (int i = 0; i < model.Vertices.Length; i++)
                {
                    var v = model.Vertices[i];
                    // The shader's position: the vertex by its bone, blended towards the parent's (a carried model's vertex past
                    // its carrier's skeleton by the identity, as its bone's palette entry has it).
                    var p = Vector3.Transform(v.Position, palette[v.Bone]);
                    if (v.Bone < riding && v.Weight < 1f && model.Bones[v.Bone].Parent is >= 0 and var parent)
                    {
                        var q = Vector3.Transform(v.Position, palette[parent]);
                        p = (p - q) * v.Weight + q;
                    }
                    worst = MathF.Max(worst, Vector3.Distance(p, was[i].Position));
                    vertices++;
                    if (lights is null || slice is null || i >= slice.Normals.Length) continue;
                    var n = Vector3.TransformNormal(v.Normal, restNormals ? world : palette[v.Bone]);
                    if (n.Length() > 0f) n = Vector3.Normalize(n);
                    uint colour = slice.Baked is { } baked && i < baked.Length
                        ? lights.Count == 0 ? SceneVertex.FromBgra(baked[i])
                                            : ModelLight.Pack(ModelLight.Vertex(lights.Lights.AsSpan(0, lights.Count), p, n, ModelLight.Baked(baked[i])), lights.Base)
                        : ModelLight.Pack(ModelLight.Vertex(lights.Lights.AsSpan(0, lights.Count), p, n, Vector3.Zero), lights.Base);
                    for (int c = 0; c < 4; c++)
                        Assert.InRange(Math.Abs((int)((colour >> (8 * c)) & 0xff) - (int)((was[i].Color >> (8 * c)) & 0xff)), 0, 1);
                    lit++;
                }
            }
        }
        Assert.True(skinned > 0 && lit > 1000, $"{skinned} posed by an animation, {lit} vertices lit");
        Assert.True(worst < 0.01f, $"a vertex {worst} from where the CPU posed it ({vertices} checked)");
    }

    static uint FirstOf(AnimatedThing a, SceneVertex[] key) =>
        ReferenceEquals(key, a.Vertices) ? a.FirstVertex : a.Carried.First(p => ReferenceEquals(p.Vertices, key)).FirstVertex;

    [Fact]
    public void The_reach_from_the_bones_is_never_short_of_the_posed_vertices()
    {
        using var files = Install.Open();
        var place = Location.Load(files, "P1_MON1", sky: false, scene: "MON1_8_2", player: "Christof");
        var mesh = place.Mesh!;
        foreach (var a in mesh.Animated) a.Animation.Advance(0.4f);
        var poses = new ScenePoses(mesh) { Things = place.Drawn, Place = place, Reached = (_, _, _) => true, Gpu = false };
        poses.Pose();
        var cpu = mesh.Animated.ToDictionary(a => a, a => a.Reach);
        poses.Gpu = true;
        poses.Pose();
        foreach (var a in mesh.Animated.Where(a => !float.IsInfinity(cpu[a])))
            Assert.True(a.Reach >= cpu[a] - 0.01f && a.Reach <= cpu[a] * 2f + 64f, $"reach {a.Reach} from the bones, {cpu[a]} from the vertices");
    }
}
