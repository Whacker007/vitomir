// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The player's two frame settings, stored with the window's keys (1.1 has neither).
using System.Globalization;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Windowing;

/// <summary>
/// VSync and the frame limit, two of the window's keys (in the platform's <c>Games\&lt;id&gt;\window.json</c>, or the
/// <c>[window]</c> section of a <c>vitomir.ini</c>), set on the launcher's Play page or by hand. <c>vsync</c> is <c>on</c> (the
/// default: each picture waits for the screen's refresh) or <c>off</c>. <c>framelimit</c> is the most frames a second the game
/// draws, 0 or missing for no limit, and at most <see cref="MaxLimit"/>. Both are read when a game starts.
/// </summary>
[Preview]
public static class FrameKeys
{
    /// <summary>The VSync key.</summary>
    public const string VSync = "vsync";

    /// <summary>The frame limit key.</summary>
    public const string FrameLimit = "framelimit";

    /// <summary>The highest limit: a frame is never shorter than a millisecond (the engine's clock counts in milliseconds).</summary>
    public const int MaxLimit = 1000;

    /// <summary>The limits the launcher offers as choices (0 is no limit: the screen's own rate with VSync).</summary>
    public static readonly int[] Offered = [0, 30, 60, 120, 144];

    /// <summary>Returns whether VSync is on: anything but <c>off</c>, <c>0</c>, <c>false</c> or <c>no</c> is on, and so is a missing key.</summary>
    public static bool VSyncOn(WindowKeys keys) =>
        keys[VSync] is not { } said || said.Trim().ToLowerInvariant() is not ("off" or "0" or "false" or "no");

    /// <summary>Returns the frame limit in frames a second: 0 for none (missing, not a whole number, or 0 or less), otherwise at most <see cref="MaxLimit"/>.</summary>
    public static int Limit(WindowKeys keys) => Parse(keys[FrameLimit]);

    /// <summary>Returns a limit as written: 0 for none, otherwise 1 to <see cref="MaxLimit"/>.</summary>
    public static int Parse(string? said) =>
        said is { } s && int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0 ? Math.Min(n, MaxLimit) : 0;

    /// <summary>Returns the shortest a frame can be under <paramref name="limit"/>, in nanoseconds; 0 for no limit.</summary>
    public static ulong FrameNs(int limit) => limit > 0 ? (ulong)Math.Round(1e9 / limit) : 0;

    /// <summary>Returns the value written for VSync.</summary>
    public static string Word(bool on) => on ? "on" : "off";
}
