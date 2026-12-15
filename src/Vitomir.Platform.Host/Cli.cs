// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;

namespace Vitomir.Platform.Host;

/// <summary>The program's command line: <c>--name value</c> options and <c>--flag</c> switches.</summary>
public sealed class Cli(string[] args)
{
    public string[] Args { get; } = args;

    public bool Flag(string name) => Array.IndexOf(Args, name) >= 0;

    public string? Arg(string name)
    {
        int i = Array.IndexOf(Args, name);
        return i >= 0 && i + 1 < Args.Length && !Args[i + 1].StartsWith("--", StringComparison.Ordinal) ? Args[i + 1] : null;
    }

    public int Int(string name, int fallback) =>
        Arg(name) is { } s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

    public float Float(string name, float fallback) =>
        Arg(name) is { } s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

    /// <summary>Returns a size given as <c>WxH</c>.</summary>
    public (int W, int H)? Size(string name)
    {
        if (Arg(name) is not { } s) return null;
        var parts = s.Split('x', 'X');
        return parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w > 0 && h > 0 ? (w, h) : null;
    }
}

/// <summary>A program switch given a value it doesn't accept: reported, and the run ends with exit code 1.</summary>
public sealed class CommandLineException(string message) : Exception(message);
