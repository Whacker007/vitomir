// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The parts of the platform's setup a game can use. The setup and the import stay with the platform and are offered through the
// services door.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Setup;

/// <summary>An FFmpeg install that was found: the decoder, the inspector next to it (a convenience), and the first line of its banner.</summary>
[Preview]
public sealed record FFmpegFound(string FFmpeg, string? FFprobe, string Version);

/// <summary>One file in a part of the data manifest this program carries: its path as written in the manifest, and its SHA-256 (lowercase hex).</summary>
[Preview]
public sealed record CarriedFile(string Path, string Sha256);

/// <summary>The base game's data as the platform's setup imports it: the folder it is stored in, and the manifest parts a game can ask for.</summary>
[Preview]
public static class ImportedGame
{
    /// <summary>The name of the imported base game's folder (inside the user data's imported data).</summary>
    public const string FolderName = "vtmr-1.1";

    /// <summary>The manifest part that lists the SDK's own script sources.</summary>
    public const string ScriptsPart = "scripts";
}

/// <summary>
/// The platform's setup as seen by a game (a platform service, provided at the services door): the install the imported base game
/// came from, and the files of the data manifest this program carries. The import, the checks and building the manifest stay with
/// the platform.
/// </summary>
[Preview]
public interface IGameSetup
{
    /// <summary>Returns the 1.1 install that the base game's data at <paramref name="folder"/> was imported from, while it is still there; null for any other folder.</summary>
    string? OriginalOf(string folder);

    /// <summary>Returns the files in <paramref name="part"/> of the data manifest this program carries (<see cref="ImportedGame.ScriptsPart"/> is the SDK's own sources).</summary>
    IReadOnlyList<CarriedFile> Carried(string part);
}
