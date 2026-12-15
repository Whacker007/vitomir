// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json;
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Space;

/// <summary>
/// <b>Where a level says nothing may be climbed</b> (Vitomir's own: the geometry decides what can be climbed, plus a cheap flag a level sets
/// on an object or an area, such as a cart's top, a quest's edge, or a roof that must not be reached, instead of invisible blockers). This
/// is the area half: each of the manifest's areas whose <c>climb</c> key says <c>"none"</c> (the manifest keeps an area's keys it doesn't
/// know, <see cref="L2Area.Unknown"/>). A ledge inside one of their boxes is never taken (<see cref="Bodies.TraversalProbe"/>); walking,
/// stepping and standing there work as anywhere. The object half is the collision's <see cref="L2Surface.NoClimb"/>. A value that isn't
/// <c>"none"</c> is a problem reported once (<see cref="Problems"/>), and the area counts as unmarked. It is read-only while the world runs;
/// the boxes' rotations are worked out once with <see cref="Core.DetMath"/> (<see cref="TurnedBox"/>), so that the answer is the same on
/// every machine.
/// </summary>
public sealed class LevelClimb
{
    /// <summary>The key an area uses to say it, and its one word.</summary>
    public const string Key = "climb", NoneWord = "none";

    /// <summary>The word that marks an area's faces as walls with holds, and the key for the level's own holds in it.</summary>
    public const string HoldsWord = "holds", HoldsKey = "holds";

    readonly NoClimbArea[] areas;
    readonly HoldsArea[] holds;

    /// <summary>A level with no area marked: ledges are taken wherever the geometry offers them.</summary>
    public static LevelClimb None { get; } = new([], []);

    LevelClimb(NoClimbArea[] areas, IReadOnlyList<string> problems, HoldsArea[]? holds = null)
    {
        this.areas = areas;
        this.holds = holds ?? [];
        Problems = problems;
    }

    /// <summary>The areas whose faces are walls with holds, in the manifest's order.</summary>
    public IReadOnlyList<HoldsArea> HoldsAreas => holds;

    /// <summary>Returns the first area of walls with holds whose box contains <paramref name="point"/>, or null.</summary>
    public HoldsArea? HoldsAt(Vector3 point)
    {
        for (int i = 0; i < holds.Length; i++)
            if (holds[i].Box.Contains(point)) return holds[i];
        return null;
    }

    /// <summary>
    /// Finds the level's own hold nearest <paramref name="point"/>, within <paramref name="reach"/> (m), in an area containing the point that
    /// gives its holds; returns false for none (an area of the lattice gives none: <see cref="HoldsArea.Holds"/> is empty).
    /// </summary>
    public bool HoldNear(Vector3 point, float reach, out Vector3 hold)
    {
        hold = default;
        float best = reach * reach;
        bool found = false;
        for (int i = 0; i < holds.Length; i++)
        {
            if (holds[i].Holds.Length == 0 || !holds[i].Box.Contains(point)) continue;
            foreach (var h in holds[i].Holds)
            {
                float d = Vector3.DistanceSquared(h, point);
                if (d <= best) { best = d; hold = h; found = true; }
            }
        }
        return found;
    }

    /// <summary>The areas that must not be climbed in, in the manifest's order.</summary>
    public IReadOnlyList<NoClimbArea> Areas => areas;

    /// <summary>What was wrong with the marks (a value other than <c>none</c>, a box that isn't sound), one line each.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Returns whether <paramref name="point"/> (in meters, in the level's frame) is inside an area that must not be climbed in.</summary>
    public bool NoClimbAt(Vector3 point)
    {
        for (int i = 0; i < areas.Length; i++)
            if (areas[i].Box.Contains(point)) return true;
        return false;
    }

    /// <summary>Returns the marked areas of a manifest.</summary>
    public static LevelClimb From(L2Manifest manifest)
    {
        var problems = new List<string>();
        var found = new List<NoClimbArea>();
        var walls = new List<HoldsArea>();
        foreach (var a in manifest.Areas ?? [])
        {
            if (a.Unknown is null || !a.Unknown.TryGetValue(Key, out var v)) continue;
            string? word = v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            if (word == HoldsWord)
            {
                // Walls with holds, and the level's own holds when it gives them (each [x, y, z]; one that can't be read is a problem, and passed over).
                if (SpaceBoxes.From(a.Box) is not { } hb) { problems.Add($"area {a.Name}: its box is not sound; its climb mark is passed over"); continue; }
                var points = new List<Vector3>();
                if (a.Unknown.TryGetValue(HoldsKey, out var list))
                {
                    if (list.ValueKind != JsonValueKind.Array) problems.Add($"area {a.Name}: holds is not a list; the lattice is taken");
                    else
                        foreach (var h in list.EnumerateArray())
                        {
                            if (h.ValueKind == JsonValueKind.Array && h.GetArrayLength() == 3 && h[0].ValueKind == JsonValueKind.Number && h[1].ValueKind == JsonValueKind.Number
                                && h[2].ValueKind == JsonValueKind.Number)
                                points.Add(new Vector3((float)h[0].GetDouble(), (float)h[1].GetDouble(), (float)h[2].GetDouble()));
                            else problems.Add($"area {a.Name}: a hold {h.GetRawText()} is not [x, y, z]; passed over");
                        }
                }
                walls.Add(new HoldsArea(a.Name, hb, [.. points]));
                continue;
            }
            if (word != NoneWord)
            {
                problems.Add($"area {a.Name}: climb is {v.GetRawText()}, not \"{NoneWord}\" or \"{HoldsWord}\"; the area is taken as unmarked (climbed as its geometry allows)");
                continue;
            }
            if (SpaceBoxes.From(a.Box) is not { } box) { problems.Add($"area {a.Name}: its box is not sound; its climb mark is passed over"); continue; }
            found.Add(new NoClimbArea(a.Name, box));
        }
        return found.Count == 0 && problems.Count == 0 && walls.Count == 0 ? None : new LevelClimb([.. found], problems, [.. walls]);
    }

    /// <summary>Returns areas made in code (for tests and tools).</summary>
    public static LevelClimb Of(IEnumerable<NoClimbArea> areas) => new([.. areas], []);

    /// <summary>Returns areas made in code, with walls with holds (for tests and tools).</summary>
    public static LevelClimb Of(IEnumerable<NoClimbArea> areas, IEnumerable<HoldsArea> holds) => new([.. areas], [], [.. holds]);
}
