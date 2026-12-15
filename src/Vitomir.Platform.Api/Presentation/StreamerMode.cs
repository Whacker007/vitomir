// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Streamer Mode as a game honors it. The masking stays with the platform and is offered through the services door; the
// setting belongs to each game and is kept in the game's user folder.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation;

/// <summary>
/// Streamer Mode (a platform service, provided at the services door): while it is on, anything that would show the player's private
/// text on a stream (an address, a typed password, a host's name, the profile folder) shows it hidden. The stored secrets and the
/// log masking belong to the platform; the setting belongs to the running game and is kept in its user folder. A game
/// registers what it is given to hide and shows its text through this service.
/// </summary>
[Preview]
public interface IStreamerMode
{
    /// <summary>Whether it is on.</summary>
    bool On { get; }

    /// <summary>Counts every change, so text that was stored already masked can be masked again.</summary>
    int Version { get; }

    /// <summary>Turns it on or off as the player's choice, and saves it unless <paramref name="keep"/> is false (a replay saves nothing).</summary>
    void Set(bool on, bool keep = true);

    /// <summary>
    /// Reads the setting for a program that hasn't read it yet (one that runs a game without the platform's program, such as
    /// vitomir-tools), from <paramref name="userData"/>'s file and <paramref name="args"/>' <c>--streamer</c>. Returns the line to show,
    /// or null when the program has already read it.
    /// </summary>
    string? Begin(string userData, IReadOnlyList<string> args, Action<string>? say = null);

    /// <summary>Adds text this run must not show while it is on (an address, a typed name); does nothing for null or empty.</summary>
    void Hide(string? secret);

    /// <summary>Returns <paramref name="text"/> as shown: every hidden text and the profile folder are masked while it is on.</summary>
    string Shown(string text);

    /// <summary>Returns <paramref name="text"/> as dots of the same length while it is on (for an address field), or else unchanged.</summary>
    string Dots(string text);

    /// <summary>
    /// Returns <paramref name="texts"/> as a file posted in public carries them, whether this is on or not (as in a log bundle a player
    /// sends): the player's Windows folder written as <c>%USERPROFILE%</c>, their user name as <c>%USERNAME%</c>, the computer's name as
    /// <c>%COMPUTERNAME%</c>, and every network address and every host name typed to join, found in any of the texts, hidden. The loopback
    /// address is kept. The default returns the texts unchanged; the platform's program does the work.
    /// </summary>
    IReadOnlyList<string> Redact(IReadOnlyList<string> texts) => texts;
}
