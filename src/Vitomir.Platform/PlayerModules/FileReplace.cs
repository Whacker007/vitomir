// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A file written whole next to its place and moved over it, waiting out Windows' brief holds.
namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// Replaces a file whole (Vitomir's own, since 1.0.1): the new contents are written next to it and moved over it, so a reader never sees
/// half a file. On Windows the move can be refused for a moment ("Access to the path is denied") while something else has the old file
/// open: a virus scanner or the search indexer looking at a file just written, or one of Vitomir's own readers. This was seen when the
/// modules list was reordered several times in a row (with the launcher's drag and arrows). The move is retried a few times, a little
/// later each time, before the refusal is let through.
/// </summary>
public static class FileReplace
{
    /// <summary>How many times the move is tried in all.</summary>
    public const int Tries = 6;

    /// <summary>The first wait, in milliseconds; each wait after it is twice the last (10, 20, 40, 80, 160: 310 in all).</summary>
    public const int FirstWaitMs = 10;

    /// <summary>Writes <paramref name="contents"/> to <paramref name="path"/> through a temporary file next to it.</summary>
    public static void WriteAllText(string path, string contents)
    {
        string temp = path + ".writing";
        File.WriteAllText(temp, contents);
        Move(temp, path);
    }

    /// <summary>Moves <paramref name="from"/> over <paramref name="to"/>, retrying while Windows holds it for a moment.</summary>
    public static void Move(string from, string to, Action<int>? wait = null)
    {
        wait ??= Thread.Sleep;
        int ms = FirstWaitMs;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(from, to, overwrite: true);
                return;
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException && attempt < Tries && File.Exists(from))
            {
                wait(ms);
                ms *= 2;
            }
        }
    }
}
