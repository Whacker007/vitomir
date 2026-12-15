// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Core;

/// <summary>
/// An entity: a slot in the world plus the slot's generation, so an id kept after its entity is gone never reaches whatever is
/// created in that slot next. Everything about an entity lives in the world's component stores under this id.
/// </summary>
/// <param name="Index">Its slot in the world.</param>
/// <param name="Generation">The slot's generation when the entity was created; an older id for the same slot is a different entity.</param>
public readonly record struct EntityId(int Index, int Generation)
{
    /// <summary>No entity.</summary>
    public static EntityId None => new(-1, 0);

    /// <summary>Whether this is <see cref="None"/>.</summary>
    public bool IsNone => Index < 0;

    /// <summary>The id as one number, for traces and saves, with the generation in the high half.</summary>
    public ulong Packed => ((ulong)(uint)Generation << 32) | (uint)Index;

    /// <summary>Returns the id a <see cref="Packed"/> number stands for.</summary>
    public static EntityId FromPacked(ulong packed) => new((int)(uint)packed, (int)(uint)(packed >> 32));

    /// <summary>
    /// Returns the id as traces write it: <c>e</c>, its index, a dot and its generation (<c>e12.3</c>), or <c>none</c>.
    /// </summary>
    public override string ToString() => IsNone ? "none" : $"e{Index}.{Generation}";
}
