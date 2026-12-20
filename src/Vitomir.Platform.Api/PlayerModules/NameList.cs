// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The lines of Vitomir's name lists: a player's text file and a module's manifest field give the same lines (the Storyteller's
// hide list is the first). One place reads them, so the two never disagree.
using System.Text.RegularExpressions;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// One line of a name list: a name, or a pattern of names (<c>*</c> any run of characters, <c>?</c> one), or one of the list's own words
/// (<c>@</c> and a word, such as the hide list's <c>@carried</c>), each with an optional leading <c>!</c> that undoes it. Names are matched
/// without regard to case. In a file, <c>#</c> starts a comment and a blank line is nothing; a module's manifest gives the lines alone.
/// </summary>
[Preview]
public static class NameList
{
    /// <summary>The longest line, a name or a pattern with its <c>!</c>.</summary>
    public const int MaxLength = 64;

    static readonly Regex Shape = new(@"^!?(@[a-z]+|[A-Za-z0-9_.\-*?]+)$", RegexOptions.CultureInvariant);

    /// <summary>Returns what is wrong with a line (as a module's manifest gives it, with no comment), or null when it is one.</summary>
    public static string? Problem(string? line)
    {
        if (line is not { Length: > 0 }) return "an empty line";
        if (line.Length > MaxLength) return $"'{line}' is longer than {MaxLength} characters";
        if (!Shape.IsMatch(line))
            return $"'{line}' is not a name or a pattern: letters, digits, '_', '-' and '.', '*' for any run of them and '?' for one, "
                 + "or '@' and a word; a leading '!' undoes it";
        return null;
    }

    /// <summary>
    /// The lines of a file's text: each line's comment (from <c>#</c>) and the spaces around it taken off, blank lines dropped. A line
    /// that is not one (<see cref="Problem"/>) is given to <paramref name="refused"/>, with its number, and left out.
    /// </summary>
    public static IReadOnlyList<string> Lines(string text, Action<int, string>? refused = null)
    {
        var lines = new List<string>();
        int number = 0;
        foreach (var raw in text.Split('\n'))
        {
            number++;
            int hash = raw.IndexOf('#');
            string line = (hash >= 0 ? raw[..hash] : raw).Trim();
            if (line.Length == 0) continue;
            if (Problem(line) is { } p) { refused?.Invoke(number, p); continue; }
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>Whether a pattern (a line without its <c>!</c>, not a word) matches a name, without regard to case.</summary>
    public static bool Matches(string pattern, string name)
    {
        if (pattern.IndexOfAny(['*', '?']) < 0) return pattern.Equals(name, StringComparison.OrdinalIgnoreCase);
        string expression = "^" + Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
        return Regex.IsMatch(name, expression, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
