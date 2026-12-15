// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Streamer mode as the game's interface honors it (Vitomir's own): the platform's, through the services door (PlatformDoor.Streamer).
namespace Vitomir.Engine.Ui;

/// <summary>
/// Streamer mode, as the interface asks it (the platform's <see cref="Vitomir.Platform.Presentation.IStreamerMode"/>, given at
/// the services door): off, and every text as it is, when no door offers it.
/// </summary>
public static class Streamer
{
    /// <summary>Whether it is on.</summary>
    public static bool On => PlatformDoor.Streamer?.On ?? false;

    /// <summary>Counts every change of it.</summary>
    public static int Version => PlatformDoor.Streamer?.Version ?? 0;

    /// <summary>The player's choice: kept, unless <paramref name="keep"/> is false (a replay keeps nothing).</summary>
    public static void Set(bool on, bool keep = true) => PlatformDoor.Streamer?.Set(on, keep);

    /// <summary>The setting read for a program that has not read it (vitomir-tools): the line to say, or null.</summary>
    public static string? Begin(string userData, IReadOnlyList<string> args, Action<string>? say = null) =>
        PlatformDoor.Streamer?.Begin(userData, args, say);

    /// <summary>A text this run must not show while it is on.</summary>
    public static void Hide(string? secret) => PlatformDoor.Streamer?.Hide(secret);

    /// <summary>A text as shown: hidden what is to be hidden while it is on.</summary>
    public static string Shown(string text) => PlatformDoor.Streamer?.Shown(text) ?? text;

    /// <summary>An address field's text: dots while it is on.</summary>
    public static string Dots(string text) => PlatformDoor.Streamer?.Dots(text) ?? text;
}
