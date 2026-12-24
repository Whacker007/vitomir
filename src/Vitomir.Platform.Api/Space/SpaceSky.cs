// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Space;

/// <summary>
/// <b>The open sky about a level, as a game reads it</b> (Vitomir's own; a request of the levels'): the level's baked light probes
/// (a regular grid over its open air, meters) brought down to three numbers a probe, for a game's rules rather than its picture.
/// <list type="bullet">
/// <item><see cref="OpenAt"/>: how much of the sky above a point sees, 0 (under a roof) to 1 (in the open), weighted as a surface
/// facing up takes the sky's light (a cosine), so a street between tall houses reads between the two.</item>
/// <item><see cref="SideAt"/>: how much sky a point sees sideways, as the brightest of eight upright surfaces facing round it takes
/// it, 0 (walled in) to 1 (in the open): the daylight a body standing in a passage or a tower takes from an open end, a door or
/// a slit.</item>
/// <item><see cref="BounceAt"/>: the sun's light coming back off the surfaces round a point after one bounce, for a sun of
/// irradiance 1 from <see cref="ToSun"/> (the direction it was baked for), averaged over every direction.</item>
/// </list>
/// Between probes both are taken trilinearly; a point outside the grid takes its nearest edge's. Plain sums of floats over a fixed
/// grid, so every machine reads the same. The picture lights by the probes in its own way, by its sky and sun for the hour; this
/// is only their shape.
/// </summary>
public sealed class SpaceSky
{
    readonly float[] open, bounce, side;

    /// <summary>
    /// A grid of <paramref name="nx"/> × <paramref name="ny"/> × <paramref name="nz"/> probes, the first at <paramref name="origin"/>,
    /// <paramref name="spacing"/> meters apart, probe (x, y, z) number (z · ny + y) · nx + x; <paramref name="open"/> and
    /// <paramref name="bounce"/> one value a probe, and <paramref name="side"/> too (left out: the sky seen sideways taken as the
    /// sky seen above).
    /// </summary>
    public SpaceSky(Vector3 origin, float spacing, int nx, int ny, int nz, float[] open, float[] bounce, Vector3 toSun, float[]? side = null)
    {
        if (nx < 1 || ny < 1 || nz < 1 || !(spacing > 0f)) throw new ArgumentOutOfRangeException(nameof(spacing), "a sky needs at least one probe and a spacing");
        int count = checked(nx * ny * nz);
        side ??= open;
        if (open.Length != count || bounce.Length != count || side.Length != count) throw new ArgumentException($"a sky of {count} probes needs {count} values of each");
        (Origin, Spacing, Nx, Ny, Nz, this.open, this.bounce, this.side) = (origin, spacing, nx, ny, nz, open, bounce, side);
        ToSun = toSun.LengthSquared() > 1e-12f ? Vector3.Normalize(toSun) : Vector3.UnitZ;
    }

    /// <summary>The first probe's place, meters.</summary>
    public Vector3 Origin { get; }
    /// <summary>The distance between neighbouring probes, meters.</summary>
    public float Spacing { get; }
    /// <summary>The grid's probes along x, y and z.</summary>
    public int Nx { get; }
    /// <inheritdoc cref="Nx"/>
    public int Ny { get; }
    /// <inheritdoc cref="Nx"/>
    public int Nz { get; }
    /// <summary>The direction towards the sun the bounce was baked for (a unit, Z up): the level's own sun.</summary>
    public Vector3 ToSun { get; }

    /// <summary>How much of the sky above <paramref name="point"/> (meters) it sees, 0 to 1 (<see cref="SpaceSky"/>).</summary>
    public float OpenAt(Vector3 point) => Sample(open, point);

    /// <summary>How much sky <paramref name="point"/> (meters) sees sideways, 0 to 1 (<see cref="SpaceSky"/>).</summary>
    public float SideAt(Vector3 point) => Sample(side, point);

    /// <summary>The sun's light back off the surfaces round <paramref name="point"/> (meters) after one bounce, per unit of the sun's (<see cref="SpaceSky"/>).</summary>
    public float BounceAt(Vector3 point) => Sample(bounce, point);

    float Sample(float[] values, Vector3 point)
    {
        var c = (point - Origin) / Spacing;
        c = Vector3.Clamp(c, Vector3.Zero, new Vector3(Nx - 1, Ny - 1, Nz - 1));
        int x0 = Math.Min((int)c.X, Math.Max(0, Nx - 2)), y0 = Math.Min((int)c.Y, Math.Max(0, Ny - 2)), z0 = Math.Min((int)c.Z, Math.Max(0, Nz - 2));
        var f = c - new Vector3(x0, y0, z0);
        float sum = 0f;
        for (int corner = 0; corner < 8; corner++)
        {
            int dx = corner & 1, dy = (corner >> 1) & 1, dz = corner >> 2;
            int x = Math.Min(x0 + dx, Nx - 1), y = Math.Min(y0 + dy, Ny - 1), z = Math.Min(z0 + dz, Nz - 1);
            float w = (dx == 1 ? f.X : 1f - f.X) * (dy == 1 ? f.Y : 1f - f.Y) * (dz == 1 ? f.Z : 1f - f.Z);
            sum += values[(z * Ny + y) * Nx + x] * w;
        }
        return sum;
    }

    /// <summary>
    /// A probe's <see cref="OpenAt"/> from its nine coefficients of where it sees open sky (1) or something (0), in the order
    /// Y00; Y1−1, Y10, Y11; then band 2 (the cook's): the sky's share as a surface facing up takes it, the visibility convolved
    /// with the cosine (π, 2π/3, π/4 a band) and read straight up, over π; held to 0 to 1.
    /// </summary>
    public static float OpenOf(ReadOnlySpan<float> visibility)
    {
        if (visibility.Length < 9) throw new ArgumentException("nine coefficients", nameof(visibility));
        // Read straight up only Y00, Y10 and Y20 are not zero: 0.282095; 0.488603; 0.315392 · (3 − 1).
        float e = MathF.PI * 0.282095f * visibility[0] + 2f * MathF.PI / 3f * 0.488603f * visibility[2]
                + MathF.PI / 4f * 0.630784f * visibility[6];
        return Math.Clamp(e / MathF.PI, 0f, 1f);
    }

    /// <summary>
    /// A probe's <see cref="SideAt"/> from the same nine coefficients: the visibility convolved with the cosine and read facing
    /// each of eight directions round the horizon (every 45°), the brightest of them, over the half that an upright surface in
    /// the open takes (π / 2); held to 0 to 1. In the open, 1; in a room, 0; in a passage, more towards its open ends.
    /// </summary>
    public static float SideOf(ReadOnlySpan<float> visibility)
    {
        if (visibility.Length < 9) throw new ArgumentException("nine coefficients", nameof(visibility));
        // Facing (x, y, 0): Y10, Y2-1 and Y21 are zero there; Y20 is 0.315392 · (0 − 1).
        float a0 = MathF.PI * 0.282095f * visibility[0], a1 = 2f * MathF.PI / 3f * 0.488603f, a2 = MathF.PI / 4f;
        float flat = a0 - a2 * 0.315392f * visibility[6];
        float best = 0f;
        for (int k = 0; k < 8; k++)
        {
            float x = Turn[k].X, y = Turn[k].Y;
            float e = flat + a1 * (visibility[1] * y + visibility[3] * x)
                    + a2 * (1.092548f * x * y * visibility[4] + 0.546274f * (x * x - y * y) * visibility[8]);
            best = MathF.Max(best, e);
        }
        return Math.Clamp(best / (MathF.PI / 2f), 0f, 1f);
    }

    static readonly Vector2[] Turn =
    [
        new(1f, 0f), new(0.70710677f, 0.70710677f), new(0f, 1f), new(-0.70710677f, 0.70710677f),
        new(-1f, 0f), new(-0.70710677f, -0.70710677f), new(0f, -1f), new(0.70710677f, -0.70710677f),
    ];

    /// <summary>
    /// A probe's <see cref="BounceAt"/> from its first RGB coefficient of the sun's one bounce (Y00's): the radiance averaged
    /// over every direction, as luminance (Rec. 709's weights).
    /// </summary>
    public static float BounceOf(float r, float g, float b) => MathF.Max(0f, 0.282095f * (0.2126f * r + 0.7152f * g + 0.0722f * b));
}
