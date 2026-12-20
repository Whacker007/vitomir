// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Assets;

/// <summary>
/// The player's 1.1 install as a game reads it: its files by 1.1's own paths, through its archives and its folder as 1.1 mounts
/// them. None of it is ever shipped. The platform's install reader implements this (the program passes it to the game); the
/// Reimagined game reads its 1.1 people, their motions, materials and creatures through it.
/// </summary>
[Preview]
public interface IOneOneFiles
{
    /// <summary>The install's folder.</summary>
    string Root { get; }

    /// <summary>The folders 1.1 searches for a material's file, in its order.</summary>
    IReadOnlyList<string> MaterialSearchPath { get; }

    /// <summary>Returns whether a file is in the install.</summary>
    bool Exists(string path);

    /// <summary>Returns a file's bytes when it is in the install.</summary>
    bool TryRead(string path, out byte[] data);

    /// <summary>Returns a file's bytes; throws, naming the file, when it is not in the install.</summary>
    byte[] Read(string path);

    /// <summary>Returns the files in a folder of the install.</summary>
    IReadOnlyList<string> List(string folder);

    /// <summary>Finds a material's file by name on the search path, the way 1.1 does; null when not found.</summary>
    string? FindMaterialFile(string name);

    /// <summary>Finds a file anywhere in the install by name alone; null when not found.</summary>
    string? FindByFileName(string fileName);
}
