// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Microsoft.Extensions.Logging;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.Vfs;
using Vitomir.Formats;
using Vitomir.Formats.L2;

namespace Vitomir.Engine.Levels.L2;

/// <summary>
/// Where a level is read from (Vitomir's own). Without an L2 folder — the default —
/// every level is its `.nil`, read exactly as before. Given a folder of <c>.l2</c> packages
/// (<c>vitomir --l2 &lt;folder&gt;</c>, or the <see cref="Variable"/> environment variable, which a
/// test can hand a child process), a level that has a package there is read from its legacy chunks
/// instead, into the very same <see cref="NilLevel"/>; any other level is still its `.nil`. What is
/// built from the model after that — the mesh, the sectors, the path graph — does not know which it was.
/// </summary>
public static class L2Levels
{
    /// <summary>The environment variable naming the L2 folder when no <c>--l2</c> was given.</summary>
    public const string Variable = "VITOMIR_L2";

    static string? given;

    /// <summary>
    /// The folder of <c>.l2</c> packages levels are looked for in, or null for none (the faithful
    /// default). <c>--l2</c> sets it; unset, it is <see cref="Variable"/>'s value.
    /// </summary>
    public static string? Folder
    {
        get => given ?? (Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } v ? v : null);
        set => given = string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>The package a level is read from — one in <see cref="Folder"/> — or null for its <c>.nil</c>.</summary>
    public static string? PackageOf(string name) => Folder is { } root ? Find(root, name) : null;

    /// <summary>
    /// The level called <paramref name="name"/>: from its package when it has one (<see cref="PackageOf"/>),
    /// else from <c>levels/NAME.nil</c> as always.
    /// </summary>
    public static NilLevel Read(GameFiles files, string name)
    {
        if (PackageOf(name) is { } package)
        {
            var level = Load(package, name);
            Diag.For(typeof(L2Levels).FullName!).LogInformation("{Level}: read from the L2 package {Package}", name, package);
            Console.WriteLine($"l2: {name} read from {package}");
            return level;
        }
        if (!files.TryRead($"levels/{name}.nil", out var nil))
            throw new FileNotFoundException($"levels/{name}.nil: the level {name} is neither in the install nor a package this run was given");
        return NilLevel.Read(nil, name + ".nil");
    }

    /// <summary>The package folder for <paramref name="name"/> under <paramref name="root"/>, matched without regard to case, or null.</summary>
    public static string? Find(string root, string name)
    {
        var exact = L2Package.PathFor(root, name);
        if (Directory.Exists(exact)) return exact;
        if (!Directory.Exists(root)) return null;
        return Directory.EnumerateDirectories(root, "*" + L2Package.Extension)
            .FirstOrDefault(d => string.Equals(Path.GetFileName(d), name + L2Package.Extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// A converted level's model, from its legacy cell. A cooked level of cells is the platform's to play (2.0: Classic plays
    /// only 1.1's levels, converted or not), so a package of cells is refused here with the reason.
    /// </summary>
    public static NilLevel Load(string packageFolder, string name)
    {
        var package = L2Package.Open(packageFolder);
        if (package.Manifest.Cells.Any(c => c.Region == "cell"))   // the cook's region (the level cook's CellCook.Region)
            throw new NodFormatException($"{packageFolder}: a cooked level of cells, which the classic game does not play (the platform's level space reads it)");
        var legacy = package.Manifest.Cells.Where(c => c.Region == "legacy").ToArray();
        if (legacy.Length != 1)
            throw new NodFormatException($"{packageFolder}: {legacy.Length} legacy cells; a converted 1.1 level has exactly one");
        return L2Legacy.Decode(package.ReadCell(legacy[0]), $"{name}{L2Package.Extension}/{legacy[0].File}");
    }
}
