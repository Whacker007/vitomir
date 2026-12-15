// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Switches whose value is never written (the network game's --password). Part of the platform's API, so every program and game
// masks its command line the same way.
namespace Vitomir.Platform.Modules;

/// <summary>
/// The switches whose value is never written anywhere: <c>--password</c>, the network game's password (a host's or a joining
/// player's). Wherever a program echoes its command line (the platform's log, a tape's <c>arg</c> lines, a scenario's record), it
/// echoes <see cref="Masked"/>, where the value is replaced by <see cref="Mask"/>. The run itself gets the real value.
/// </summary>
[Preview]
public static class SecretSwitches
{
    /// <summary>The switches whose value is secret.</summary>
    public static readonly IReadOnlyList<string> Names = ["--password"];

    /// <summary>What a secret value is written as.</summary>
    public const string Mask = "****";

    /// <summary>Returns whether <paramref name="arg"/> is a secret switch, alone or written with its value (<c>--password=…</c>).</summary>
    public static bool IsSecret(string arg) =>
        Names.Any(n => arg == n || arg.StartsWith(n + "=", StringComparison.Ordinal));

    /// <summary>
    /// Returns <paramref name="args"/> safe to write: the word after a secret switch (when there is one and it isn't itself a switch)
    /// and a value written with <c>=</c> become <see cref="Mask"/>; every other word is unchanged.
    /// </summary>
    public static string[] Masked(IEnumerable<string> args)
    {
        var all = args.ToArray();
        var shown = new string[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            string a = all[i];
            if (a.IndexOf('=') is var eq and > 0 && IsSecret(a)) shown[i] = a[..(eq + 1)] + Mask;
            else if (i > 0 && Names.Contains(all[i - 1]) && !a.StartsWith("--", StringComparison.Ordinal)) shown[i] = Mask;
            else shown[i] = a;
        }
        return shown;
    }

    /// <summary>Returns the command line as one line to write: the words of <see cref="Masked"/> joined by spaces.</summary>
    public static string Line(IEnumerable<string> args) => string.Join(' ', Masked(args));
}
