// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;

namespace Vitomir.Platform.Render;

/// <summary>
/// The program's graphics choices over a look's own (2.0's advanced graphics page; the program's settings):
/// each null is the look's own (the 1.1 look as 1.1 drew it; the modern look's quality preset). Presentation only: nothing reaches
/// the simulation, a recording or a save. A row a look cannot draw yet is kept and not drawn.
/// </summary>
public sealed record GraphicsChoice
{
    /// <summary>Anisotropic filtering of the world's mipmapped textures, 1 (none) to 16.</summary>
    public int? Anisotropy { get; init; }

    /// <summary>Ambient occlusion: <c>off</c>, <c>half</c> (at half the picture's resolution) or <c>full</c>.</summary>
    public string? AmbientOcclusion { get; init; }

    /// <summary>Anti-aliasing after the picture is drawn: <c>off</c>, <c>fxaa</c> or <c>temporal</c> (TAA, with FXAA after it).</summary>
    public string? AntiAliasing { get; init; }

    /// <summary>Bloom, 0 (none) to 100 %; 50 % is the modern look's own strength.</summary>
    public int? BloomPercent { get; init; }

    /// <summary>Sharpening of the picture as it is shown (contrast-adaptive), 0 (none) to 100 %.</summary>
    public int? SharpenPercent { get; init; }

    /// <summary>
    /// The world drawn at this share of the picture's size and filtered to it, 50 to 200 % (100: as drawn; above it, each pixel the
    /// mean of several: the dearest anti-aliasing). The interface stays at the picture's own size.
    /// </summary>
    public int? RenderScalePercent { get; init; }

    /// <summary>
    /// Multisample anti-aliasing of the world, 1 (none), 2, 4 or 8 samples a pixel (the 1.1 look's; the modern look, a deferred
    /// renderer, has its own anti-aliasing row instead). A device that draws fewer draws the most it can.
    /// </summary>
    public int? Multisample { get; init; }

    /// <summary>
    /// How far the Classic game draws its world, 100 % (1.1's own) to 400 %: the far clip and the distance fog moved out together (the
    /// game applies it, through <c>IGraphicsRows</c>; the modern look streams its own distance).
    /// </summary>
    public int? DrawDistancePercent { get; init; }

    /// <summary>The draw distance's bounds, in per cent.</summary>
    public const int MinDrawDistance = 100, MaxDrawDistance = 400;

    /// <summary>The render scale's bounds, in per cent.</summary>
    public const int MinRenderScale = 50, MaxRenderScale = 200;

    /// <summary>
    /// The render scale's Auto (Vitomir's own; <see cref="AutoRenderScale"/>): the world drawn at a smaller share of the picture while the
    /// GPU can't keep within the frame's budget (30 frames a second with the Low preset, 60 with the others), from 100 % down to 50 %. The
    /// Low preset's own render scale; a picture with no window, and the 1.1 look, draw it at 100 %.
    /// </summary>
    public const int AutoRenderScale = 0;

    /// <summary>The values a row takes (for the page and the switches).</summary>
    public static readonly string[] AmbientOcclusions = ["off", "half", "full"], AntiAliasings = ["off", "fxaa", "temporal"];

    /// <summary>
    /// The 1.1 look's own rows, each as a value (what a null row draws in the Classic game): no anisotropic filtering, ambient occlusion,
    /// anti-aliasing, multisampling, bloom or sharpening, the world at the picture's own size and 1.1's own draw distance. The Advanced
    /// Graphical Settings page marks these "(Default)".
    /// </summary>
    public static readonly GraphicsChoice OneOneLook = new()
    {
        Anisotropy = 1, AmbientOcclusion = "off", AntiAliasing = "off", Multisample = 1, BloomPercent = 0, SharpenPercent = 0,
        RenderScalePercent = 100, DrawDistancePercent = 100,
    };

    /// <summary>The modern look's own bloom, in per cent (its strength 0.02, half of <see cref="BloomAtFull"/>).</summary>
    public const int ModernBloom = 50;

    /// <summary>The modern look's bloom at 100 % (twice its own strength, 0.02).</summary>
    public const float BloomAtFull = 0.04f;

    /// <summary>The choices with each value in its range or dropped (null) when it names nothing.</summary>
    public GraphicsChoice Checked() => this with
    {
        Anisotropy = Anisotropy is { } a ? Math.Clamp(a, 1, 16) : null,
        AmbientOcclusion = Named(AmbientOcclusion, AmbientOcclusions),
        AntiAliasing = Named(AntiAliasing, AntiAliasings),
        BloomPercent = BloomPercent is { } b ? Math.Clamp(b, 0, 100) : null,
        SharpenPercent = SharpenPercent is { } sh ? Math.Clamp(sh, 0, 100) : null,
        RenderScalePercent = RenderScalePercent is { } rs ? rs == AutoRenderScale ? AutoRenderScale : Math.Clamp(rs, MinRenderScale, MaxRenderScale) : null,
        Multisample = Multisample is { } ms ? (ms >= 8 ? 8 : ms >= 4 ? 4 : ms >= 2 ? 2 : 1) : null,
        DrawDistancePercent = DrawDistancePercent is { } dd ? Math.Clamp(dd, MinDrawDistance, MaxDrawDistance) : null,
    };

    static string? Named(string? v, string[] names) =>
        v is null ? null : names.FirstOrDefault(n => string.Equals(n, v.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>One line for the log: the rows chosen, or "each look's own".</summary>
    public string Line()
    {
        var parts = new List<string>();
        if (Anisotropy is { } a) parts.Add(a <= 1 ? "anisotropic filtering off" : $"anisotropic filtering {a}x");
        if (AmbientOcclusion is { } ao) parts.Add($"ambient occlusion {ao}");
        if (AntiAliasing is { } aa) parts.Add($"anti-aliasing {aa}");
        if (BloomPercent is { } b) parts.Add(string.Create(CultureInfo.InvariantCulture, $"bloom {b} %"));
        if (SharpenPercent is { } sh) parts.Add(string.Create(CultureInfo.InvariantCulture, $"sharpening {sh} %"));
        if (RenderScalePercent is { } rs) parts.Add(rs == AutoRenderScale ? "render scale auto" : string.Create(CultureInfo.InvariantCulture, $"render scale {rs} %"));
        if (DrawDistancePercent is { } dd) parts.Add(string.Create(CultureInfo.InvariantCulture, $"draw distance {dd} %"));
        if (Multisample is { } ms) parts.Add(ms <= 1 ? "multisampling off" : string.Create(CultureInfo.InvariantCulture, $"multisampling {ms}x"));
        return parts.Count == 0 ? "each look's own" : string.Join(", ", parts);
    }
}
