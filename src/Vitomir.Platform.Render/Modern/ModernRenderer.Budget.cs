// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from the earlier build's modern renderer (its ModernRenderer.Budget.cs), reworked for the platform; the only copy since 2.0 (the tools draw with it too).
// Vitomir's own: the frame about to be drawn, counted for SDL's Direct3D 12 sampler heap
// (D3D12SamplerBudget has the rule and its source). Each loop here is the loop of the pass it counts, in
// the pass's own order, with the draws left out: change a pass's order or its culling and change it here.
using System.Numerics;

namespace Vitomir.Platform.Render.Modern;

internal sealed unsafe partial class ModernRenderer
{
    /// <summary>
    /// The sampler descriptors the last frame's passes were counted to write (<see cref="D3D12SamplerBudget"/>;
    /// an upper bound, the full-screen passes left to its margin). Counted on Direct3D 12, and on any
    /// driver when <see cref="CountSamplers"/>; zero when not counted.
    /// </summary>
    public int LastSamplerDescriptors { get; private set; }

    /// <summary>Count every frame's sampler descriptors whatever the driver (the tests', and a tool's that reports them).</summary>
    public bool CountSamplers { get; set; }

    /// <summary>
    /// Returns whether the frame fits Direct3D 12's one heap of sampler descriptors. A frame that does not is not
    /// drawn, and the run is stopped with the reason, once (<see cref="D3D12SamplerBudget.Stop"/>). Always
    /// true on any other driver.
    /// </summary>
    bool SamplersFit(ModernScene scene, FreeCamera camera, List<ModernScene.Draw> seen, Vector4[] planes, Matrix4x4[] cascades, int sunCascades)
    {
        bool limited = D3D12SamplerBudget.Limited(gpu.Driver) || HarnessLimit is not null;
        if (!limited && !CountSamplers) return true;
        LastSamplerDescriptors = SamplerBound(scene, camera, seen, planes, cascades, sunCascades).Used;
        if (HarnessLimit is { } held)
        {
            if (LastSamplerDescriptors <= held) return true;
            D3D12SamplerBudget.Stop(D3D12SamplerBudget.Refusal(LastSamplerDescriptors) + $" [VITOMIR_SAMPLER_LIMIT={held} on {gpu.Driver}: a harness run]");
            return false;
        }
        if (D3D12SamplerBudget.Fits(gpu.Driver, LastSamplerDescriptors)) return true;
        D3D12SamplerBudget.Stop(D3D12SamplerBudget.Refusal(LastSamplerDescriptors));
        return false;
    }

    /// <summary>
    /// A harness aid (Vitomir's own): <c>VITOMIR_SAMPLER_LIMIT=&lt;n&gt;</c> in the environment holds every driver to
    /// <c>n</c> counted descriptors, so the stop — the world not drawn, the line, the exit code — can be
    /// tried on a machine without Direct3D 12 (a software Vulkan device). Null when not set.
    /// </summary>
    static readonly int? HarnessLimit =
        int.TryParse(Environment.GetEnvironmentVariable("VITOMIR_SAMPLER_LIMIT"), out int n) && n > 0 ? n : null;

    /// <summary>
    /// The frame's draws counted pass by pass, as <see cref="Render"/> is about to issue them: the sun's
    /// cascades, the point lights' cubes when they are due, the height map, the prepass and the surfaces,
    /// each with the cell level's characters (<see cref="Extra"/>).
    /// </summary>
    D3D12SamplerBudget SamplerBound(ModernScene scene, FreeCamera camera, List<ModernScene.Draw> seen, Vector4[] planes,
                                    Matrix4x4[] cascades, int sunCascades)
    {
        var budget = new D3D12SamplerBudget();
        bool TwoSided(ModernScene.Draw d) => scene.Material(d.Material).DoubleSided;
        // The characters' draws that <paramref name="within"/> sees, the pipeline bound again when the sidedness changes (and in the
        // sun's shadows when a part's cutting out does: a solid part's pipeline has no samplers, ExtraShadows).
        void Extras(Vector4[] within, int samplers, bool shadow = false)
        {
            if (!HasExtra) return;
            int bound = -1;
            foreach (var d in Extra!.Draws)
            {
                if (!(shadow ? d.InShadows : d.InView) || !ModernMath.BoxVisible(within, d.Min, d.Max)) continue;   // the passes a draw is in
                bool solid = shadow && d.AlphaCutoff < 0;
                int kind = (solid ? 2 : 0) + (d.DoubleSided ? 1 : 0);
                if (bound != kind) { budget.Pipeline(solid ? 0 : samplers); bound = kind; }
                budget.Draw(-1L - d.Texture);
            }
        }

        // ShadowPass: each cascade's solid casters, by sidedness, with a pipeline of no samplers; then its cut-out ones.
        if (sunCascades > 0)
        {
            if (scene.Vertices != null)
            {
                for (int c = 0; c < sunCascades; c++)
                {
                    int firstSide = order.Within(scene.Casters ?? scene.Draws, scene.Source, ModernMath.FrustumPlanes(cascades[c]));
                    for (int cut = 0; cut < 2 && firstSide >= 0; cut++)
                        for (int side = 0; side < 2; side++)
                        {
                            bool bound = false;
                            foreach (var d in order.Cascade[side])
                            {
                                if ((scene.Material(d.Material).AlphaMode == GltfAlphaMode.Mask) != (cut == 1)) continue;
                                if (!bound) { budget.Pipeline(cut == 1 ? Gpu.FragmentSamplers : 0); bound = true; }
                                budget.Draw(d.Material);
                            }
                        }
                }
            }
            for (int c = 0; c < sunCascades; c++) Extras(ModernMath.FrustumPlanes(cascades[c]), Gpu.FragmentSamplers, shadow: true);
        }

        // PointShadowPass, when the lights that cast have changed: one pipeline, every face of every cube.
        if (shadowed.Count > 0 && !PointShadowsAsDrawn(scene) && scene.Vertices != null)
        {
            budget.Pipeline(Gpu.FragmentSamplers);
            for (int face = 0; face < shadowed.Count * 6 && face < pointShadowMatrices.Length; face++)
            {
                var within = ModernMath.FrustumPlanes(pointShadowMatrices[face]);
                int k = face / 6;
                for (int i = pointCasterStart[k]; i < pointCasterStart[k + 1]; i++)
                {
                    var d = pointCasters[i];
                    if (ModernMath.BoxVisible(within, d.Min, d.Max)) budget.Draw(d.Material);
                }
            }
        }

        // HeightPass (ambient occlusion's sky occlusion): the casters under the square about the camera.
        if (Settings.AmbientOcclusion && depthSampled && Settings.SkyOcclusion && scene.Vertices != null)
        {
            var within = ModernMath.FrustumPlanes(HeightView(scene, camera, out _, out _, out _, out _, out _));
            budget.Pipeline(Gpu.FragmentSamplers);
            foreach (var d in order.Cast(scene.Casters ?? scene.Draws, scene.Source))
                if (ModernMath.BoxVisible(within, d.Min, d.Max)) budget.Draw(d.Material);
        }

        // Prepass and MainPass: what the camera sees, by sidedness and then by material.
        var opaque = order.Opaque;       // the frame's own, as the passes will issue them (ModernDrawOrder)
        if (scene.Vertices != null)
            foreach (var group in opaque)
            {
                if (group.Count == 0) continue;
                budget.Pipeline(2);   // ModernPrepass
                foreach (var d in group) budget.Draw(d.Material);
            }
        Extras(planes, 2);
        if (scene.Vertices != null)
            foreach (var group in opaque)
            {
                if (group.Count == 0) continue;
                budget.Pipeline(SurfaceSamplers);
                foreach (var d in group) budget.Draw(d.Material);
            }
        Extras(planes, SurfaceSamplers);
        // (The sky and the other full-screen passes are D3D12SamplerBudget.Margin's.)
        if (scene.Vertices != null)
        {
            bool? bound = null;
            foreach (var d in order.Blended)
            {
                if (scene.Material(d.Material).Transmission > 0f)
                {
                    // Glass's two draws (ModernTransmission.hlsli), each binding a pipeline of its own.
                    budget.Pipeline(GlassFilterSamplers); budget.Draw(d.Material);
                    budget.Pipeline(SurfaceSamplers); budget.Draw(d.Material);
                    bound = null;
                    continue;
                }
                bool two = TwoSided(d);
                if (bound != two) { budget.Pipeline(SurfaceSamplers); bound = two; }
                budget.Draw(d.Material);
            }
        }
        return budget;
    }
}
