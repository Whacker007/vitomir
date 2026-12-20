// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Control;

/// <summary>An action as a game's Controls page lists it: its identifier (the bindings' key) and the words the page shows.</summary>
[Preview]
public sealed record ActionRow(string Action, string Label);

/// <summary>
/// The actions a game's Controls page lists. The platform keeps the page and the player's bindings; the
/// game says which actions the page lists and in what words: its main actions in order, a second group under its own heading (the
/// Reimagined game's quick slots), and the actions it doesn't list (a key a file gives one of those is kept). An action in the
/// bindings that is in neither group is listed after the main ones, named from its identifier (<see cref="Label"/>).
/// </summary>
[Preview]
public sealed record ControlsActions(IReadOnlyList<ActionRow> Main, string SecondHeading, IReadOnlyList<ActionRow> Second, IReadOnlyList<string> NotListed)
{
    /// <summary>No actions declared: every action the bindings have is listed, named from its identifier.</summary>
    public static readonly ControlsActions None = new([], "", [], []);

    /// <summary>Returns whether <paramref name="action"/> is in either group.</summary>
    public bool Lists(string action)
    {
        foreach (var r in Main) if (r.Action == action) return true;
        foreach (var r in Second) if (r.Action == action) return true;
        return false;
    }

    /// <summary>Returns the words the page shows for <paramref name="action"/>: the game's, or else its identifier split into capitalized words.</summary>
    public string Label(string action)
    {
        foreach (var r in Main) if (r.Action == action) return r.Label;
        foreach (var r in Second) if (r.Action == action) return r.Label;
        var sb = new StringBuilder();
        for (int i = 0; i < action.Length; i++)
        {
            char c = action[i];
            if (i == 0) sb.Append(char.ToUpperInvariant(c));
            else if (char.IsUpper(c)) sb.Append(' ').Append(c);
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
