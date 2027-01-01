// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Render;

/// <summary>
/// The modern look's switches a developer measures against each other (Vitomir's own; <see cref="PlatformRenderer.Switches"/>, the
/// program's switch test): ways of drawing the same picture whose cost depends on the machine, each off or on until measured on a
/// real one.
/// </summary>
/// <param name="GpuSkinning">The people skinned by the GPU (<see cref="PlatformRenderer.GpuSkinning"/>; <c>VITOMIR_GPU_SKINNING</c>).</param>
/// <param name="CameraClusters">The camera's clustered draws drawn by their clusters in view (<see cref="Modern.ModernRenderer.CameraClusters"/>;
/// <c>VITOMIR_CAMERA_CLUSTERS</c>).</param>
/// <param name="FarCascadeEvery">How often the sun's cascades past the second are drawn (<see cref="Modern.ModernSettings.FarCascadeEvery"/>;
/// <c>VITOMIR_FAR_CASCADES_EVERY</c>; 1: every cascade every frame).</param>
/// <param name="PeopleOwnIndices">The people seen in the third person drawn from their models' own indices on the GPU, not the frame's
/// (<c>VITOMIR_PEOPLE_INDICES</c>).</param>
public readonly record struct RenderSwitches(bool GpuSkinning, bool CameraClusters, int FarCascadeEvery, bool PeopleOwnIndices)
{
    /// <summary>The switches as a run starts: each one's default, or its environment variable's.</summary>
    public static RenderSwitches FromEnvironment() =>
        new(Characters.CharacterPass.GpuSkinningFromEnvironment(),
            Modern.ModernRenderer.CameraClustersFromEnvironment(), Modern.ModernSettings.FarCascadeEveryFromEnvironment(),
            Environment.GetEnvironmentVariable("VITOMIR_PEOPLE_INDICES") != "0");

    /// <summary>The switches as a line, for the log and the switch test's report.</summary>
    public string Line() =>
        $"people skinned by the {(GpuSkinning ? "GPU" : "CPU")}, camera's clusters {(CameraClusters ? "on" : "off")}, far sun cascades "
        + (FarCascadeEvery <= 1 ? "every frame" : $"one frame in {FarCascadeEvery}") + $", people's indices {(PeopleOwnIndices ? "their own" : "the frame's")}";
}

/// <summary>A change to some of <see cref="RenderSwitches"/> (each null: left as it is), as a step of the switch test makes.</summary>
public readonly record struct RenderSwitchChange(bool? GpuSkinning = null, bool? CameraClusters = null, int? FarCascadeEvery = null, bool? PeopleOwnIndices = null)
{
    /// <summary>Returns <paramref name="s"/> with this change made.</summary>
    public RenderSwitches Over(RenderSwitches s) =>
        new(GpuSkinning ?? s.GpuSkinning, CameraClusters ?? s.CameraClusters, FarCascadeEvery ?? s.FarCascadeEvery, PeopleOwnIndices ?? s.PeopleOwnIndices);
}
