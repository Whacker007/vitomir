// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Space;

/// <summary>
/// <b>A level's ladders</b> (Vitomir's own; 1.1 has none): the manifest's <c>traversal.ladders</c>, in its order. The motor finds them
/// through the collision space it is given (<see cref="CollisionWorld.Ladders"/>), and the reach highlight shows them. A ladder that isn't
/// sound is passed over and reported once (<see cref="Problems"/>). It is read-only while the world runs.
/// </summary>
public sealed class LevelLadders
{
    /// <summary>
    /// Returns a ladder from the format's (<see cref="L2Ladder"/>), with its facing turned into <see cref="Out"/> once; null when it isn't sound
    /// (<see cref="L2Ladder.Fault"/>).
    /// </summary>
    public static Ladder? LadderOf(L2Ladder l, int index)
    {
        if (l.Fault(index) is not null) return null;
        var (s, c) = DetMath.SinCos(DetMath.WrapAngle(l.Facing * DetMath.DegToRad));
        return new Ladder(index, string.IsNullOrEmpty(l.Name) ? $"ladder {index}" : l.Name,
                          new Vector3(l.Foot[0], l.Foot[1], l.Foot[2]), new Vector3(l.Top[0], l.Top[1], l.Top[2]), l.Width, new Vector3(c, s, 0f));
    }

    readonly Ladder[] ladders;

    /// <summary>A level with no ladders.</summary>
    public static LevelLadders None { get; } = new([], []);

    LevelLadders(Ladder[] ladders, IReadOnlyList<string> problems)
    {
        this.ladders = ladders;
        Problems = problems;
    }

    /// <summary>How many there are.</summary>
    public int Count => ladders.Length;

    /// <summary>The ladder at <paramref name="index"/> (0 to <see cref="Count"/> − 1).</summary>
    public ref readonly Ladder this[int index] => ref ladders[index];

    /// <summary>The ladders, in the manifest's order.</summary>
    public IReadOnlyList<Ladder> All => ladders;

    /// <summary>What was wrong with the manifest's ladders, one line each.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>How far in front of or behind a ladder's face a ledge counts as on the ladder (m; <see cref="Ladder.FaceReach"/>).</summary>
    public const float FaceReach = Ladder.FaceReach;

    /// <summary>How far beyond a ladder's sides a ledge still counts as on it (m; <see cref="Ladder.SideReach"/>).</summary>
    public const float SideReach = Ladder.SideReach;

    /// <summary>The top floor's own edge, and the rails above the top (m; <see cref="Ladder.TopEdge"/>, <see cref="Ladder.AboveTop"/>).</summary>
    public const float TopEdge = Ladder.TopEdge, AboveTop = Ladder.AboveTop;

    /// <summary>
    /// Returns whether <paramref name="point"/> (a ledge) lies on one of the ladders (Vitomir's own): within its width (plus
    /// <see cref="SideReach"/>), within <see cref="FaceReach"/> of its climbing face, and from a little under its foot to its top (and on above
    /// the top by <see cref="AboveTop"/>, for rails that continue up), but not within <see cref="TopEdge"/> of the top's height, the top floor's
    /// own edge. The traversal probe takes no such ledge (<see cref="CollisionWorld.NoClimb"/>): a ladder is climbed by using it, and pressing
    /// the key at one never hangs from a rung, whether or not the level marks its mesh.
    /// </summary>
    public bool OnFace(Vector3 point)
    {
        for (int i = 0; i < ladders.Length; i++)
            if (ladders[i].OnFace(point)) return true;
        return false;
    }

    /// <summary>Returns the ladders of a manifest (none when it has no <c>traversal</c>).</summary>
    public static LevelLadders From(L2Manifest manifest)
    {
        if (manifest.Traversal?.Ladders is not { Count: > 0 } list) return None;
        var found = new List<Ladder>();
        var problems = new List<string>();
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Fault(i) is { } fault) { problems.Add(fault + "; passed over"); continue; }
            found.Add(LadderOf(list[i], found.Count)!.Value with { Name = string.IsNullOrEmpty(list[i].Name) ? $"ladder {i}" : list[i].Name! });
        }
        return new LevelLadders([.. found], problems);
    }

    /// <summary>Returns ladders made in code (for tests and tools), numbered in the given order.</summary>
    public static LevelLadders Of(IEnumerable<L2Ladder> ladders)
    {
        var found = new List<Ladder>();
        foreach (var l in ladders)
            if (LadderOf(l, found.Count) is { } ladder) found.Add(ladder);
        return new LevelLadders([.. found], []);
    }
}
