// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Storyteller's hide list (Vitomir's own): which templates the object pane leaves off its list.
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Engine.Net;

/// <summary>
/// The templates kept off the Storyteller's object list. Three sources, read in this order: Vitomir's own lines (a module's
/// creatures' claws: <c>StorytellerHidden.txt</c>, built in; the base game's are listed as 1.1 lists them), each module's on, in load order
/// (its manifest's <c>storytellerHide</c>), and the player's file (<see cref="FileName"/> in the Classic game's own folder). Each line
/// names a template or a pattern of them (<see cref="NameList"/>), a leading <c>!</c> shows again what it names, and <b>the last line
/// that names a template decides</b> — so a player's line wins over a module's, and a module's over Vitomir's. The word
/// <c>@carried</c> names every item some character carries as its own weapon (template key 93) that 1.1's list leaves out by
/// its class: the claws, bites and fists, and the townsfolk's canes. Only the list is changed: what the scripts make, the
/// chronicle's quick list (the pane's short list) and what is in the world already are not, and nothing of it goes to the players.
/// </summary>
public sealed class StoryHides
{
    /// <summary>The player's own file, in the Classic game's folder.</summary>
    public const string FileName = "storyteller-hidden.txt";

    /// <summary>The word for a character's own weapon that 1.1's list leaves out.</summary>
    public const string Carried = "@carried";

    readonly List<(string Pattern, bool Show)> lines = [];

    /// <summary>The lines read and refused, for the log: where each came from and what was wrong.</summary>
    public List<string> Notes { get; } = [];

    /// <summary>How many lines it holds.</summary>
    public int Count => lines.Count;

    /// <summary>A list of these lines (a test's, or a part of <see cref="Load"/>).</summary>
    public StoryHides Add(IEnumerable<string> more)
    {
        foreach (var line in more)
            lines.Add(line.StartsWith('!') ? (line[1..], true) : (line, false));
        return this;
    }

    /// <summary>A file's text added (<see cref="NameList.Lines"/>), with its refused lines noted under <paramref name="source"/>.</summary>
    public StoryHides AddText(string text, string source) => Add(NameList.Lines(text, (n, why) => Notes.Add($"{source} line {n}: {why}")));

    /// <summary>
    /// Whether a template is kept off the list: the last line naming it decides, none leaves it on. <paramref name="carried"/> says
    /// whether it is a character's own weapon that 1.1's list leaves out (asked only when a line is <see cref="Carried"/>).
    /// </summary>
    public bool Hidden(string template, Func<bool> carried)
    {
        bool hidden = false;
        bool? isCarried = null;
        foreach (var (pattern, show) in lines)
        {
            bool match = pattern.StartsWith('@')
                ? pattern.Equals(Carried, StringComparison.OrdinalIgnoreCase) && (isCarried ??= carried())
                : NameList.Matches(pattern, template);
            if (match) hidden = !show;
        }
        return hidden;
    }

    /// <summary>Vitomir's own lines, built in.</summary>
    public static string BuiltIn()
    {
        using var stream = typeof(StoryHides).Assembly.GetManifestResourceStream("Net/StorytellerHidden.txt")
            ?? throw new InvalidOperationException("the built-in Storyteller hide list is missing from the build");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The whole list: Vitomir's lines, each module's (<paramref name="modules"/>, by id, in load order), and the player's file at
    /// <paramref name="userFile"/> when it is there. A player's file that is not there is written, with nothing in it but how to use
    /// it (<see cref="Starter"/>), so there is a file to open; a folder that cannot be written to is noted and nothing more.
    /// </summary>
    public static StoryHides Load(IEnumerable<(string Id, IReadOnlyList<string> Lines)> modules, string? userFile)
    {
        var list = new StoryHides();
        list.AddText(BuiltIn(), "Vitomir's own");
        foreach (var (id, more) in modules)
            if (more.Count > 0) list.Add(more);
        if (userFile is null) return list;
        try
        {
            if (File.Exists(userFile)) list.AddText(File.ReadAllText(userFile), userFile);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(userFile)!);
                File.WriteAllText(userFile, Starter);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { list.Notes.Add($"{userFile}: {e.Message}"); }
        return list;
    }

    /// <summary>What a new player's file says: how to use it, and nothing that changes the list.</summary>
    public const string Starter =
        "# The Storyteller's object list: the templates you keep off it, or bring back.\n" +
        "#\n" +
        "# One template a line, or a pattern of names: * stands for any run of characters, ? for one. A line that starts with !\n" +
        "# brings back what Vitomir or a module keeps off the list. The last line that names a template decides, and your lines\n" +
        "# come last. Case does not matter; # starts a comment. Vitomir reads this when the Storyteller's seat is taken.\n" +
        "#\n" +
        "# For example:\n" +
        "#   trainingDummy       keeps one template off the list\n" +
        "#   Zombie_*            keeps off every template whose name starts with Zombie_\n" +
        "#   !@carried           brings back a module's characters' own claws, bites and fists\n" +
        "#   !*                  undoes every line before it\n";
}
