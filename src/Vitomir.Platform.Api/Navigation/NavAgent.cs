// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Navigation;

/// <summary>
/// The agent a level's navigation mesh was baked for, as recorded in each cell's <c>NAVM</c> chunk: its radius, height and climb
/// (meters), the steepest slope it can walk (degrees), and the voxel size and height. The cook bakes for <see cref="CookDefault"/>
/// unless told otherwise (<c>--nav-agent</c>). The platform's human has a 0.3 m radius, is 1.8 m tall, steps 0.35 m and walks slopes
/// up to 40°. How that compares with the Reimagined game's body is checked by that game's own tests.
/// </summary>
[Preview]
public readonly record struct NavAgent(float Radius, float Height, float Climb, float MaxSlope, float CellSize, float CellHeight)
{
    /// <summary>The cook's own default agent (its <c>NavSettings.Default</c>): 0.25 m radius, 1.7 m tall, climbing 0.4 m, on slopes up to 45°.</summary>
    public static readonly NavAgent CookDefault = new(0.25f, 1.7f, 0.4f, 45f, 0.15f, 0.05f);

    /// <summary>Returns the agent as a JSON object: <c>{"radius":0.25,"height":1.7,"climb":0.4,"slope":45,"cell":0.15,"cellHeight":0.05}</c>.</summary>
    public string Json() => F($"{{\"radius\":{Radius:0.###},\"height\":{Height:0.###},\"climb\":{Climb:0.###},\"slope\":{MaxSlope:0.###},\"cell\":{CellSize:0.###},\"cellHeight\":{CellHeight:0.###}}}");

    static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
