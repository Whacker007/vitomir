// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Vitomir.Platform.Modules;

/// <summary>
/// Whose code a code module uses (Vitomir's own; since 2.0). The assemblies in a module's folder are its own, the assemblies next to
/// the program are the program's, and an assembly that a module's code references which is neither, but is another module's own, is
/// that module's code. The checker refuses a module that uses another's code without depending on it, so that a module written against
/// the platform can't take on a game's code (the Classic game's engine, for example) by accident: it is told at its first load, by
/// name, rather than failing on a player's machine where that game isn't loaded. This is read from the assemblies' metadata, without
/// running them. [Q310]
/// </summary>
public static class ModuleCode
{
    /// <summary>Returns whether an assembly is one of the platform's own: never a module's, even if a folder holds a copy.</summary>
    static bool PlatformOwn(string name) =>
        name is "Vitomir.Platform" or "Vitomir.Platform.Api" or "Vitomir.Platform.Render" or "Vitomir.Platform.Interface" or "Vitomir.Formats";

    /// <summary>The assemblies next to the program (their names), which every module may use.</summary>
    public static IReadOnlySet<string> Program { get; } = Names(AppContext.BaseDirectory, recurse: false);

    /// <summary>Returns the assemblies a folder holds, by name (with <paramref name="recurse"/>, its subfolders too).</summary>
    static HashSet<string> Names(string folder, bool recurse) =>
        Directory.Exists(folder)
            ? new(Directory.EnumerateFiles(folder, "*.dll", recurse ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                           .Select(Path.GetFileNameWithoutExtension).OfType<string>(), StringComparer.OrdinalIgnoreCase)
            : new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns a module's own assemblies (its folder's, apart from the platform's copies) and the names they reference.</summary>
    public static (IReadOnlySet<string> Own, IReadOnlySet<string> Uses) Read(ModuleManifest module)
    {
        var own = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var uses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(module.Folder)) return (own, uses);
        foreach (var dll in Directory.EnumerateFiles(module.Folder, "*.dll", SearchOption.AllDirectories))
        {
            var name = Path.GetFileNameWithoutExtension(dll);
            if (PlatformOwn(name)) continue;
            own.Add(name);
            if (!module.HasCode) continue;
            try
            {
                using var stream = File.OpenRead(dll);
                using var pe = new PEReader(stream);
                if (!pe.HasMetadata) continue;                      // a native library
                var md = pe.GetMetadataReader();
                foreach (var h in md.AssemblyReferences) uses.Add(md.GetString(md.GetAssemblyReference(h).Name));
            }
            catch (BadImageFormatException) { }
        }
        return (own, uses);
    }

    /// <summary>
    /// Returns every use of another module's code: a code module of <paramref name="found"/> that references an assembly which is neither
    /// its own nor the program's (<paramref name="program"/>, by default <see cref="Program"/>) but another code module's own, with that
    /// module and the assembly's name, in the modules' order and the names' ordinal order.
    /// </summary>
    public static IEnumerable<(ModuleManifest User, ModuleManifest Owner, string Assembly)> Borrowed(IReadOnlyList<ModuleManifest> found,
                                                                                                    IReadOnlySet<string>? program = null)
    {
        program ??= Program;
        var read = found.Where(m => m.HasCode).Select(m => (Module: m, Code: Read(m))).ToList();
        foreach (var (user, code) in read)
            foreach (var name in code.Uses.Where(n => !code.Own.Contains(n) && !program.Contains(n) && !PlatformOwn(n)).Order(StringComparer.Ordinal))
                foreach (var (owner, theirs) in read)
                    if (!ReferenceEquals(owner, user) && theirs.Own.Contains(name))
                    {
                        yield return (user, owner, name);
                        break;
                    }
    }
}
