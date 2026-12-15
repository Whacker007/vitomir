// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.LevelCook.Tests;

/// <summary>
/// The cook's tests, run on their own (Vitomir's own). They cook levels (Recast's navigation meshes, BC7 texture compression,
/// collision trees) and are heavy on the processor; in this collection, with parallelization off, they run one after
/// another rather than beside the other test projects' time-bound tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LevelCooksCollection
{
    /// <summary>The collection's name, for the test classes' <c>[Collection]</c>.</summary>
    public const string Name = "level cooks";
}
