// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Space;

/// <summary>Turns a level format's box into the space's (<see cref="TurnedBox"/>).</summary>
public static class SpaceBoxes
{
    /// <summary>Returns a manifest's volume, or null when it isn't sound (<see cref="L2AreaBox.Sound"/>).</summary>
    public static TurnedBox? From(L2AreaBox? box) =>
        box is { Sound: true }
            ? new TurnedBox(new Vector3(box.Origin[0], box.Origin[1], box.Origin[2]), box.RotZ, new Vector3(box.Size[0], box.Size[1], box.Size[2]))
            : null;
}

/// <summary>
/// A level's exits (Vitomir's own), read from its package's manifest (<see cref="L2Manifest.Exits"/>) with the level's space
/// (<see cref="LevelSpace.Exits"/>), in the manifest's order, and read-only while the world steps. At present the player's body is stopped
/// at a walk-in volume's edge and told which exit it reached (<see cref="Bodies.ExitThresholdSystem"/>); taking an exit (loading the next
/// level, with the party standing at the entrance it arrives by, as the movement design describes) comes later, and will look the exit up
/// here by its number.
/// </summary>
public sealed class LevelExits
{
    /// <summary>A level without exits.</summary>
    public static LevelExits None { get; } = new([]);

    readonly LevelExit[] all;

    public LevelExits(IEnumerable<LevelExit> exits)
    {
        all = [.. exits];
        WalkIn = all.Count(e => e.Volume is not null);
    }

    /// <summary>Every exit, in the manifest's order (an array, so a system walks it without allocating).</summary>
    public ReadOnlySpan<LevelExit> All => all;

    /// <summary>The exits as a list (the API's <see cref="ISpace.Exits"/>).</summary>
    public IReadOnlyList<LevelExit> List => all;

    public int Count => all.Length;

    /// <summary>The exits a body walks into (those with a <see cref="LevelExit.Volume"/>).</summary>
    public int WalkIn { get; }

    /// <summary>The exit at <paramref name="index"/> in <see cref="All"/>.</summary>
    public LevelExit this[int index] => all[index];

    /// <summary>Returns the exit with a given number, or null when the level has none with it.</summary>
    public LevelExit? Number(int number) => all.FirstOrDefault(e => e.Number == number);

    /// <summary>Returns a manifest's exits: number, to, toLevel, closed, door, <c>at</c> and <c>volume</c>, as written (a volume that isn't sound is left out).</summary>
    public static LevelExits From(IEnumerable<L2Exit> exits) =>
        new(exits.Select(e => new LevelExit(e.Number, e.To ?? "", e.ToLevel ?? "", e.Closed, e.Door,
                                            e.At is { Length: >= 3 } at ? new Vector3(at[0], at[1], at[2]) : null,
                                            SpaceBoxes.From(e.Volume))));
}
