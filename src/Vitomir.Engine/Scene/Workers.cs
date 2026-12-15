// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// How many threads the Classic game's picture work may use side by side (Vitomir's own): the poses, the things' light and the shadows'
// pictures. Presentation only: nothing here touches the game's step, so a recording replays the same with one thread or many.
namespace Vitomir.Engine.Scene;

/// <summary>
/// The helper threads for the picture's work (Vitomir's own): how many of the machine's threads the poses, the things' lighting and the
/// shadows' pictures may use at once. <see cref="MaxThreads"/> 0 is the machine's choice (every core); 1 is one after another.
/// Set once at the start (<c>--threads</c>); every vertex and every pixel the same whatever it is.
/// </summary>
public static class Workers
{
    static ParallelOptions options = new();

    /// <summary>The most threads at once: 0 for the machine's choice (the default), 1 for none beside the frame's own.</summary>
    public static int MaxThreads
    {
        get => options.MaxDegreeOfParallelism is var n && n > 0 ? n : 0;
        set => options = new ParallelOptions { MaxDegreeOfParallelism = value > 0 ? value : -1 };
    }

    /// <summary>The options the picture's parallel loops run with.</summary>
    public static ParallelOptions Options => options;

    /// <summary>Reads <c>--threads &lt;n&gt;</c>'s value (a whole number from 0); anything else leaves the machine's choice and is said.</summary>
    public static void Configure(string? asked, Action<string>? complain = null)
    {
        if (asked is null) return;
        if (int.TryParse(asked, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n)) MaxThreads = n;
        else complain?.Invoke($"--threads {asked} is not a whole number; the machine's choice");
    }
}
