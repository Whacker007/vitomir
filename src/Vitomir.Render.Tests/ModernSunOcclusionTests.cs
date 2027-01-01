// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Render.Modern;
using FreeCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render.Tests;

/// <summary>
/// <b>What the sun can't reach is left out of its maps</b> (Vitomir's own; a request of the levels' about the furniture in rooms under
/// roofs; <see cref="CellClusters"/>, <see cref="SunOcclusion"/>): a cell's draw put in clusters of the things it was made of, each
/// cluster's run of indices its own and the draw the same triangles; the sun's occlusion picture drawn from the casters themselves,
/// a box hidden only where every texel of its outline holds something nearer the sun; and on the GPU, a room's things under a roof
/// left out of the cascades, the picture the same to the last bit.
/// </summary>
[Collection("headless")]
public class ModernSunOcclusionTests(Headless h)
{
    const float M = ModernMath.UnitsPerMetre;

    /// <summary>A mesh being built: its vertices (meters) and indices, one draw of material 0.</summary>
    sealed class Mesh
    {
        public readonly List<Vector3> V = [];
        public readonly List<uint> I = [];

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            uint o = (uint)V.Count;
            V.Add(a); V.Add(b); V.Add(c); V.Add(d);
            I.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]);
        }

        /// <summary>A closed box (its six faces sharing its eight corners: one thing).</summary>
        public void Box(Vector3 lo, Vector3 hi)
        {
            uint o = (uint)V.Count;
            for (int k = 0; k < 8; k++) V.Add(new Vector3((k & 1) == 0 ? lo.X : hi.X, (k & 2) == 0 ? lo.Y : hi.Y, (k & 4) == 0 ? lo.Z : hi.Z));
            uint[] faces = [0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5];
            for (int f = 0; f < 6; f++)
            {
                uint a = o + faces[4 * f], b = o + faces[4 * f + 1], c = o + faces[4 * f + 2], d = o + faces[4 * f + 3];
                I.AddRange([a, b, c, a, c, d]);
            }
        }

        public L2MeshLod Lod()
        {
            var vs = V.Select(p => new L2Vertex { Position = p, Normal = Vector3.UnitZ }).ToArray();
            var min = V.Aggregate(Vector3.Min); var max = V.Aggregate(Vector3.Max);
            return new L2MeshLod { Vertices = vs, Indices = [.. I], Draws = [new L2MeshDraw(0, 0, I.Count, min, max, 1f)] };
        }
    }

    /// <summary>A 24 m floor, a roof over its middle 8 m square 3 m up, nine 0.5 m boxes in a row across the floor (three under the roof).</summary>
    static Mesh Room()
    {
        var m = new Mesh();
        m.Quad(new(-12, -12, 0), new(12, -12, 0), new(12, 12, 0), new(-12, 12, 0));
        m.Box(new(-4, -4, 3), new(4, 4, 3.2f));   // the roof, a slab
        for (int i = 0; i < 9; i++) m.Box(new(-10 + 2.5f * i, -0.25f, 0), new(-9.5f + 2.5f * i, 0.25f, 0.5f));
        return m;
    }

    static IEnumerable<int> Triangles(L2MeshLod lod, int first, int count)
    {
        for (int k = first; k < first + count; k += 3)
        {
            var t = new[] { lod.Indices[k], lod.Indices[k + 1], lod.Indices[k + 2] };
            int r = Array.IndexOf(t, t.Min());   // a triangle by its corners, whatever corner it starts at
            yield return (int)(t[r] * 1_000_000 + t[(r + 1) % 3] * 1000 + t[(r + 2) % 3]);
        }
    }

    [Fact]
    public void A_draw_is_put_in_clusters_of_its_things_by_where_they_stand_its_triangles_the_same_and_its_runs_whole()
    {
        var lod = Room().Lod();
        var before = Triangles(lod, 0, lod.Indices.Length).OrderBy(x => x).ToList();
        var clusters = CellClusters.Build(lod, M, fewest: 0);
        var cl = Assert.Single(clusters);
        Assert.NotNull(cl);
        Assert.Equal(before, Triangles(lod, 0, lod.Indices.Length).OrderBy(x => x).ToList());   // the same triangles, in another order
        // The floor and the roof are wider than a cluster (each its own); the nine boxes gather by the 4 m grid of the draw's box.
        Assert.True(cl!.Clusters >= 5, $"{cl.Clusters} clusters");
        Assert.Equal(lod.Indices.Length, cl.Count.Sum());
        for (int c = 0; c < cl.Clusters; c++)
            for (int k = cl.Offset[c]; k < cl.Offset[c] + cl.Count[c]; k++)
            {
                var p = lod.Vertices[lod.Indices[k]].Position * M;
                Assert.True(p.X >= cl.Min[c].X - 1e-3f && p.X <= cl.Max[c].X + 1e-3f && p.Z >= cl.Min[c].Z - 1e-3f && p.Z <= cl.Max[c].Z + 1e-3f, $"cluster {c}");
            }
        // Nothing hidden and nothing out of view: one run, the whole draw.
        var planes = ModernMath.FrustumPlanes(Matrix4x4.CreateOrthographicOffCenter(-1e4f, 1e4f, -1e4f, 1e4f, -1e4f, 1e4f));
        var runs = cl.Runs(null, planes, new Vector3(-1e3f), new Vector3(1e3f), [], out int kept);
        Assert.Equal(lod.Indices.Length, kept);
        Assert.Equal([(0, lod.Indices.Length)], runs);
        // Every other cluster hidden: the runs are the rest, none joined across a hidden one.
        var hidden = Enumerable.Range(0, cl.Clusters).Select(c => (byte)(c % 2)).ToArray();
        runs = cl.Runs(hidden, planes, new Vector3(-1e3f), new Vector3(1e3f), [], out kept);
        Assert.Equal(Enumerable.Range(0, cl.Clusters).Where(c => c % 2 == 0).Sum(c => cl.Count[c]), kept);
        Assert.Equal(Enumerable.Range(0, cl.Clusters).Count(c => c % 2 == 0), runs.Count);
        // A draw with too few triangles, or one a cluster wide, is drawn whole.
        var small = Room().Lod();
        Assert.Null(CellClusters.Build(small, M, fewest: 10_000)[0]);
        var one = new Mesh(); one.Box(new(0, 0, 0), new(1, 1, 1));
        Assert.Null(CellClusters.Build(one.Lod(), M, fewest: 0)[0]);
    }

    static SunOcclusion.Source SourceOf(L2MeshLod lod) =>
        new([.. lod.Vertices.Select(v => v.Position * M)], lod.Indices, [(0, lod.Indices.Length)]);

    [Fact]
    public void A_box_is_hidden_only_where_every_texel_of_its_outline_holds_something_nearer_the_sun()
    {
        var lod = Room().Lod();
        var map = SunOcclusion.Make([SourceOf(lod)], new Vector3(0, 0, 1), Vector3.Zero, 16 * M, 0.2f * M);
        float tol = 0.05f * M;
        Assert.True(SunOcclusion.Hidden(map, new Vector3(-1, -1, 0) * M, new Vector3(1, 1, 1) * M, tol));        // under the roof
        Assert.False(SunOcclusion.Hidden(map, new Vector3(5, -1, 0) * M, new Vector3(6, 1, 1) * M, tol));        // beside it, open to the sun
        Assert.False(SunOcclusion.Hidden(map, new Vector3(3.5f, -1, 0) * M, new Vector3(4.5f, 1, 1) * M, tol)); // half under its edge
        Assert.False(SunOcclusion.Hidden(map, new Vector3(-1, -1, 3.3f) * M, new Vector3(1, 1, 4) * M, tol));   // over it
        Assert.True(SunOcclusion.Hidden(map, new Vector3(-1, -1, 3.0f) * M, new Vector3(1, 1, 3.1f) * M, tol));  // inside the slab, under its top
        Assert.False(SunOcclusion.Hidden(map, new Vector3(-1, -1, 3.1f) * M, new Vector3(1, 1, 3.3f) * M, tol)); // through its top
        Assert.False(SunOcclusion.Hidden(map, new Vector3(-20, -1, 0) * M, new Vector3(-19, 1, 1) * M, tol));   // off the picture
        // A slanting sun: the roof's shadow moves off along the ground, and what it hides with it.
        var slant = Vector3.Normalize(new Vector3(1, 0, 1));
        var map2 = SunOcclusion.Make([SourceOf(lod)], slant, Vector3.Zero, 16 * M, 0.2f * M);
        Assert.True(SunOcclusion.Hidden(map2, new Vector3(-6, -1, 0) * M, new Vector3(-4.5f, 1, 0.5f) * M, tol)); // past the roof's west edge
        Assert.False(SunOcclusion.Hidden(map2, new Vector3(3, -1, 0) * M, new Vector3(4, 1, 0.5f) * M, tol));      // under its east edge, lit
    }

    [Fact]
    public void Marks_are_in_use_once_made_and_out_of_use_the_moment_the_occluders_change()
    {
        var lod = Room().Lod();
        var cl = CellClusters.Build(lod, M, fewest: 0)[0]!;
        var occ = new SunOcclusion();
        Assert.Equal(-1, occ.Version);
        occ.Start([SourceOf(lod)], [cl], new Vector3(0, 0, 1), Vector3.Zero, 16 * M, 0.2f * M, 0.05f * M, wait: true);
        Assert.True(occ.Version >= 0);
        Assert.Equal(occ.Version, cl.SunMarks!.Version);
        Assert.Contains(cl.SunMarks.Hidden, b => b == 1);   // the three boxes under the roof
        Assert.Equal(new Vector3(0, 0, 1), occ.ToSun);
        Assert.Contains("1 marks made", occ.Report());
        occ.Invalidate();
        Assert.Equal(-1, occ.Version);
        occ.Start([SourceOf(lod)], [cl], new Vector3(0, 0, 1), Vector3.Zero, 16 * M, 0.2f * M, 0.05f * M, wait: true);
        Assert.Equal(occ.Version, cl.SunMarks!.Version);
        Assert.Equal(2, occ.Builds);
    }

    [Fact]
    public void On_the_GPU_a_rooms_things_under_its_roof_are_left_out_of_the_cascades_and_the_picture_is_the_same()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var lod = Room().Lod();
        var cl = CellClusters.Build(lod, M, fewest: 0)[0]!;
        var room = new GltfScene();
        room.Materials.Add(new GltfMaterial { Name = "stuff", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1 });
        var verts = lod.Vertices.Select(v => new ModernVertex { Position = v.Position * M, Normal = Vector3.UnitZ, Tangent = new Vector4(1, 0, 0, 1), Color = 0xffffffff }).ToArray();
        var min = lod.Draws[0].Min * M; var max = lod.Draws[0].Max * M;
        room.Primitives.Add(new GltfPrimitive { Vertices = verts, Indices = [.. lod.Indices], Material = 0, Min = min, Max = max });
        room.Min = min; room.Max = max;
        var settings = new ModernSettings
        {
            SunElevation = 55, SunAzimuth = 30, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
            Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = true, LightShadows = 0,
        };
        var eye = new FreeCamera { Position = new Vector3(0, -14, 9) * M, Yaw = 90, Pitch = -32 };
        (byte[] Pixels, long Triangles) Look(bool occluded)
        {
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            var d = scene.Draws[0];
            scene.Draws = [d with { Clusters = cl }];
            if (occluded)
            {
                var occ = new SunOcclusion();
                occ.Start([SourceOf(lod)], [cl], Vector3.Normalize(settings.ToSun), Vector3.Zero, 16 * M, 0.2f * M, 0.05f * M, wait: true);
                scene.SunOcclusion = occ;
            }
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat);
            var pixels = renderer.RenderToImage(scene, eye, 320, 240);
            return (pixels, renderer.LastCasters.Max(c => c.Triangles));
        }
        var plain = Look(false);
        var occluded = Look(true);
        Assert.Equal(plain.Pixels, occluded.Pixels);
        Assert.True(occluded.Triangles < plain.Triangles, $"the casters {occluded.Triangles} against {plain.Triangles}");
    }

    /// <summary>
    /// The camera's clustered draws by their clusters in view (Vitomir's own; <c>VITOMIR_CAMERA_CLUSTERS</c>): looking along the room's
    /// row of boxes from one end, the picture is the same to the byte with the camera's clusters on and off, and fewer of the draw's
    /// triangles are drawn with them on.
    /// </summary>
    [Fact]
    public void The_camera_draws_a_clustered_draw_by_its_clusters_in_view_and_the_picture_is_the_same()
    {
        Assert.SkipWhen(h.Skip is not null, h.Skip ?? "");
        var lod = Room().Lod();
        var cl = CellClusters.Build(lod, M, fewest: 0)[0]!;
        var room = new GltfScene();
        room.Materials.Add(new GltfMaterial { Name = "stuff", BaseColorFactor = new Vector4(0.6f, 0.6f, 0.6f, 1), MetallicFactor = 0, RoughnessFactor = 1 });
        var verts = lod.Vertices.Select(v => new ModernVertex { Position = v.Position * M, Normal = Vector3.UnitZ, Tangent = new Vector4(1, 0, 0, 1), Color = 0xffffffff }).ToArray();
        var min = lod.Draws[0].Min * M; var max = lod.Draws[0].Max * M;
        room.Primitives.Add(new GltfPrimitive { Vertices = verts, Indices = [.. lod.Indices], Material = 0, Min = min, Max = max });
        room.Min = min; room.Max = max;
        var settings = new ModernSettings
        {
            SunElevation = 55, SunAzimuth = 30, HazeVisibilityMetres = 0, Bloom = false, LensFlare = false, AmbientOcclusion = false, SkyOcclusion = false,
            Volumetric = false, SsrSteps = 0, Fxaa = false, Taa = false, MacroVariation = false, Shadows = true, LightShadows = 0,
        };
        // From past the row's far end, low, looking back along it a little aside: the near boxes in view, the floor's far side and the roof's left out.
        var eye = new FreeCamera { Position = new Vector3(13, 6, 1.2f) * M, Yaw = 200, Pitch = -12 };
        (byte[] Pixels, (long Drawn, long Of) Clusters) Look(bool clusters)
        {
            using var scene = new ModernScene(h.Gpu!, room);
            scene.Lights.Clear();
            var d = scene.Draws[0];
            scene.Draws = [d with { Clusters = cl }];
            using var renderer = new ModernRenderer(h.Gpu!, settings, h.Gpu!.ColorFormat) { CameraClusters = clusters };
            var pixels = renderer.RenderToImage(scene, eye, 320, 240);
            return (pixels, renderer.LastCameraClusters);
        }
        var whole = Look(false);
        var byClusters = Look(true);
        Assert.Equal((0L, 0L), whole.Clusters);
        Assert.Equal(whole.Pixels, byClusters.Pixels);
        Assert.Equal(lod.Indices.Length / 3, byClusters.Clusters.Of);
        Assert.True(byClusters.Clusters.Drawn < byClusters.Clusters.Of, $"the camera drew {byClusters.Clusters.Drawn} of {byClusters.Clusters.Of} triangles");
        Assert.True(byClusters.Clusters.Drawn > 0);
    }
}
