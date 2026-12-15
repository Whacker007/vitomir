// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The build's version line as a game shows it. The release version stays with the platform and is offered through the services
// door.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Hosting;

/// <summary>The release: this build's version line, as the program reads it from the build (a platform service, given through the services door).</summary>
[Preview]
public interface IRelease
{
    /// <summary>Returns the version line for <paramref name="program"/>: its name and the release number, followed by the tag of a development build.</summary>
    string Line(string program);

    /// <summary>Returns a version line as a player sees it: <paramref name="line"/>, followed by the build's notice when it has one.</summary>
    string Shown(string line);
}
