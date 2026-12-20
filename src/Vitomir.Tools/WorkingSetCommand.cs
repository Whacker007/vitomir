// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Part of vitomir-tools.
using Vitomir.LevelCook;

namespace Vitomir;

/// <summary>
/// Vitomir's own: the texture memory a cooked level asks of the renderer's streamer at a place
/// (<c>vitomir --l2-working-set &lt;package.l2&gt; [--every-cell]</c>), by <see cref="WorkingSet"/>'s estimate: the median
/// cell's, the largest's and what is always in, against the quality presets' budgets; <c>--every-cell</c> lists each cell's,
/// largest first. The cook prints the same line after it cooks the maps.
/// </summary>
public static class WorkingSetCommand
{
    /// <summary>Runs <c>--l2-working-set</c> when asked, answering the exit code; null when it was not.</summary>
    public static int? Handle(string[] args)
    {
        int at = Array.IndexOf(args, "--l2-working-set");
        if (at < 0) return null;
        if (at + 1 >= args.Length || !Directory.Exists(args[at + 1]))
        {
            Console.Error.WriteLine("usage: vitomir --l2-working-set <package.l2> [--every-cell]");
            return 2;
        }
        var result = WorkingSet.Of(args[at + 1]);
        Console.WriteLine(WorkingSet.Line(result).Replace("cook: ", $"{Path.GetFileName(args[at + 1].TrimEnd('/', '\\'))}: "));
        Console.WriteLine($"  the presets' budgets: Low 128 MB, Medium 256 MB, High 1,024 MB, Ultra 4,096 MB; " +
                          $"the largest cell fits {string.Join(", ", Budgets(result.Largest?.Bytes ?? result.Always))}");
        if (result.LargestMaps.Count > 0)
            Console.WriteLine($"  the largest cell's heaviest maps (halve these first): " +
                              string.Join(", ", result.LargestMaps.Select(m => $"{m.File} {m.Bytes / 1048576.0:0.0} MB")));
        if (args.Contains("--every-cell"))
            foreach (var (id, bytes) in result.Cells.OrderByDescending(c => c.Bytes))
                Console.WriteLine($"  {id}  {bytes / 1048576.0:0.0} MB");
        return 0;
    }

    static IEnumerable<string> Budgets(long bytes)
    {
        var fits = new[] { ("Low", 128L), ("Medium", 256L), ("High", 1024L), ("Ultra", 4096L) }.Where(b => bytes <= b.Item2 * 1048576).Select(b => b.Item1).ToList();
        return fits.Count == 0 ? ["no preset (each gives up detail to fit)"] : fits;
    }
}
