// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A module's own libraries, found in its bin\.
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace Vitomir.Platform.Modules;

/// <summary>
/// The libraries a module ships in its <c>bin\</c> (Vitomir's own). The loader loads a module's assembly from its folder into the
/// default load context (<see cref="ModuleLoader"/>); what that assembly needs and the program doesn't have (the Classic module's
/// engine, scripting, IKVM's runtime, the converted ecj, NLayer, DotRecast, BCnEncoder) is found here, in the folder of each module
/// loaded so far, in load order. The program's own assemblies are always found first (the runtime asks this resolver only for a name
/// it couldn't find itself), so a module can never replace the platform's <c>Vitomir.Platform</c>, and the <see cref="IModule"/> type
/// stays one. Native libraries (IKVM's <c>libikvm</c>) are found the same way for an assembly that lives in a module's <c>bin\</c>.
/// <para>One version of a library serves the process: the first module's <c>bin\</c> that has it wins, and the log says where each was
/// found. Two modules shipping different versions of one library would each need a load context (see the loader's remarks).</para>
/// <para><b>A module's libraries are loaded as its folder is added</b>, on the thread that adds it, before any of the game's workers
/// run (<see cref="Preload"/>). Found only when first asked for, a library could be asked for on two threads at once: the game's
/// start on the main thread wanting <c>IKVM.Java</c> while a worker ran that library's own module initializer, which asks for
/// <c>IKVM.Runtime</c>. The runtime's load of a library by path holds the load context's lock while it waits for the library's
/// initializer, and the worker's load waited for that lock: neither went on, and the program hung at its start (seen once in a
/// test's replay). Loaded up front, the runtime finds each by its name and nobody loads by path again.</para>
/// </summary>
public static class ModuleDependencies
{
    static readonly Lock gate = new();
    static readonly List<(string Module, string Folder)> folders = [];
    static Action<string> say = _ => { };
    static bool hooked;

    /// <summary>The <c>bin\</c> folders searched, in the order added.</summary>
    public static IReadOnlyList<string> Folders
    {
        get { lock (gate) return [.. folders.Select(f => f.Folder)]; }
    }

    /// <summary>
    /// Adds module <paramref name="moduleId"/>'s <c>bin\</c> to the folders searched (once), hooks into the runtime's resolution, and
    /// loads the folder's libraries now (<see cref="Preload"/>).
    /// </summary>
    public static void Add(string moduleId, string binFolder, Action<string>? log = null)
    {
        var full = Path.GetFullPath(binFolder);
        bool added, hook;
        lock (gate)
        {
            if (log is not null) say = log;
            added = !folders.Any(f => string.Equals(f.Folder, full, StringComparison.Ordinal));
            if (added) folders.Add((moduleId, full));
            hook = !hooked;
            hooked = true;
        }
        if (hook)
        {
            AssemblyLoadContext.Default.Resolving += Resolve;
            AssemblyLoadContext.Default.ResolvingUnmanagedDll += ResolveNative;
        }
        if (added) Preload(full);
    }

    /// <summary>
    /// Loads every library in <paramref name="binFolder"/> that the process hasn't loaded and the program doesn't have among its own,
    /// in name order, without running any of their code (a library's initializers run when it is first used). A native library, or
    /// one that won't load, is left to be found as it is asked for, as before. The log names what was loaded.
    /// </summary>
    static void Preload(string binFolder)
    {
        if (!Directory.Exists(binFolder)) return;
        var loaded = new HashSet<string>(AssemblyLoadContext.Default.Assemblies.Select(a => a.GetName().Name ?? ""), StringComparer.OrdinalIgnoreCase);
        var own = new HashSet<string>(((AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string) ?? "")
                                      .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(Path.GetFileNameWithoutExtension)
                                      .OfType<string>(), StringComparer.OrdinalIgnoreCase);
        var took = new List<string>();
        foreach (var path in Directory.EnumerateFiles(binFolder, "*.dll").Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (loaded.Contains(name) || own.Contains(name)) continue;
            try
            {
                var a = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
                loaded.Add(a.GetName().Name ?? name);
                took.Add(name);
            }
            catch (Exception e) when (e is BadImageFormatException or FileLoadException) { }   // native, or not this program's to load
        }
        if (took.Count == 0) return;
        try { say($"modules: loaded from {binFolder}: {string.Join(", ", took)}"); }
        catch (ObjectDisposedException) { say = _ => { }; }
    }

    /// <summary>Returns the file in a module's <c>bin\</c> that holds the assembly <paramref name="name"/>, or null.</summary>
    public static string? Find(AssemblyName name)
    {
        if (name.Name is not { Length: > 0 } simple) return null;
        lock (gate)
            foreach (var (_, folder) in folders)
            {
                var path = Path.Combine(folder, simple + ".dll");
                if (File.Exists(path)) return path;
            }
        return null;
    }

    static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        if (Find(name) is not { } path) return null;
        var found = context.LoadFromAssemblyPath(path);
        // The log belongs to the load that added the folder, which may be gone by the time a library is first asked for (in a test); a
        // closed log never stops the load.
        try { say($"modules: {name.Name} from {path}"); }
        catch (ObjectDisposedException) { say = _ => { }; }
        return found;
    }

    /// <summary>Resolves a native library asked for by an assembly in a module's <c>bin\</c>: looks next to it, by the platform's names for it.</summary>
    static nint ResolveNative(Assembly asking, string library)
    {
        string? from = asking.IsDynamic ? null : Path.GetDirectoryName(asking.Location);
        if (from is null) return 0;
        bool ours;
        lock (gate) ours = folders.Any(f => string.Equals(f.Folder, Path.GetFullPath(from), StringComparison.Ordinal));
        if (!ours) return 0;
        foreach (var file in NativeNames(library))
        {
            var path = Path.Combine(from, file);
            if (File.Exists(path) && NativeLibrary.TryLoad(path, out var handle)) return handle;
        }
        return 0;
    }

    /// <summary>Returns the file names a native library <paramref name="library"/> may have on this system (as given, then with the system's prefix and suffix).</summary>
    public static IEnumerable<string> NativeNames(string library)
    {
        yield return library;
        string suffix = OperatingSystem.IsWindows() ? ".dll" : OperatingSystem.IsMacOS() ? ".dylib" : ".so";
        bool hasSuffix = library.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
        if (!hasSuffix) yield return library + suffix;
        if (!OperatingSystem.IsWindows() && !Path.GetFileName(library).StartsWith("lib", StringComparison.Ordinal))
            yield return "lib" + library + (hasSuffix ? "" : suffix);
    }
}
