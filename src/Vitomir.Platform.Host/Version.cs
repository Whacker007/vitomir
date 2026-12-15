// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Host;

/// <summary>The platform program's version line: "Vitomir Platform" and the build's release version (<see cref="Vitomir.Platform.ReleaseVersion"/>).</summary>
public static class PlatformVersion
{
    /// <summary>The line, as shown in the log's first line, the window's title, a recording's header and a network join.</summary>
    public static readonly string Text = Vitomir.Platform.ReleaseVersion.Line("Vitomir Platform");

    /// <summary>
    /// How the program names itself as the maker in a file it writes (the user folder's mark, an import's record, a module's record, a bug
    /// report): the release version alone (<see cref="Vitomir.Platform.ReleaseVersion.Record"/>).
    /// </summary>
    public static readonly string Record = Vitomir.Platform.ReleaseVersion.Record("Vitomir Platform");
}
