// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// **A player module's script, held to what a script may do** (1.2.0, scripts in modules). 1.1 ran its scripts in a Java machine
// with a security manager; Vitomir rewrites each class as it loads, so it can hold a module's scripts to more than that, by name:
// what a class reaches beyond the scripts' own world is checked before it ever runs (Check), and the files it opens are its
// module's own (Redirect, through the host's VitomirFiles). Only player modules' classes are held so: 1.1's own, and the loose
// files of the player's own Codex folder, run as 1.1 ran them.
using System.Buffers.Binary;

namespace Vitomir.Scripting;

public static class ScriptSandbox
{
    /// <summary>The rules' version: part of the overlay's cache key, so a change to them makes every module's classes again.</summary>
    public const int Version = 1;

    /// <summary>The packages a script may use (internal names): 1.1's own Java and what its mods reached for, less <see cref="Denied"/>.</summary>
    static readonly string[] AllowedPackages = ["java/lang/", "java/util/", "java/io/", "java/text/", "java/math/"];

    /// <summary>Classes and packages of those that a script may not touch, each with what it is.</summary>
    static readonly (string Prefix, string What)[] Denied =
    [
        ("java/lang/Thread", "threads"), ("java/lang/ThreadGroup", "threads"), ("java/lang/Runtime", "starting programs"),
        ("java/lang/Process", "starting programs"), ("java/lang/ProcessBuilder", "starting programs"),
        ("java/lang/ClassLoader", "loading code"), ("java/lang/SecurityManager", "the security manager"), ("java/lang/Compiler", "loading code"),
        ("java/lang/reflect/", "reflection"), ("java/lang/instrument/", "changing loaded code"), ("java/lang/management/", "the machine's management"),
        ("java/lang/module/", "loading code"), ("java/util/prefs/", "the system's settings (the registry)"), ("java/util/logging/", "log files of its own"),
        ("java/util/concurrent/", "threads"), ("java/util/Timer", "threads"), ("java/util/ServiceLoader", "loading code"),
        ("java/util/jar/", "opening archives (a jar)"), ("java/io/FileDescriptor", "the program's own files"),
        ("java/io/ObjectInputStream", "reading serialized objects"), ("java/io/Console", "the console"),
    ];

    /// <summary>The <c>java/lang/invoke</c> classes a lambda's compiled form names (its bootstrap); nothing else of the package.</summary>
    static readonly HashSet<string> LambdaClasses =
        ["java/lang/invoke/LambdaMetafactory", "java/lang/invoke/MethodHandles$Lookup", "java/lang/invoke/MethodHandle",
         "java/lang/invoke/MethodType", "java/lang/invoke/CallSite"];

    /// <summary>Members of allowed classes a script may not call, each with what it is.</summary>
    static readonly Dictionary<string, string> DeniedMembers = new(StringComparer.Ordinal)
    {
        ["java/lang/System.exit"] = "ending the program", ["java/lang/System.load"] = "loading native code",
        ["java/lang/System.loadLibrary"] = "loading native code", ["java/lang/System.setSecurityManager"] = "the security manager",
        ["java/lang/System.setProperty"] = "the program's settings", ["java/lang/System.setProperties"] = "the program's settings",
        ["java/lang/System.clearProperty"] = "the program's settings", ["java/lang/System.getenv"] = "the machine's environment",
        ["java/lang/System.setIn"] = "the program's streams", ["java/lang/System.setOut"] = "the program's streams",
        ["java/lang/System.setErr"] = "the program's streams", ["java/lang/System.inheritedChannel"] = "the program's streams",
        ["java/lang/System.console"] = "the console",
        ["java/lang/Class.getMethod"] = "reflection", ["java/lang/Class.getMethods"] = "reflection",
        ["java/lang/Class.getDeclaredMethod"] = "reflection", ["java/lang/Class.getDeclaredMethods"] = "reflection",
        ["java/lang/Class.getConstructor"] = "reflection", ["java/lang/Class.getConstructors"] = "reflection",
        ["java/lang/Class.getDeclaredConstructor"] = "reflection", ["java/lang/Class.getDeclaredConstructors"] = "reflection",
        ["java/lang/Class.getField"] = "reflection", ["java/lang/Class.getFields"] = "reflection",
        ["java/lang/Class.getDeclaredField"] = "reflection", ["java/lang/Class.getDeclaredFields"] = "reflection",
        ["java/lang/Class.getClassLoader"] = "loading code", ["java/lang/Class.getResource"] = "the program's own files",
        ["java/lang/Class.getResourceAsStream"] = "the program's own files", ["java/lang/Class.getProtectionDomain"] = "the security manager",
        ["java/io/File.createTempFile"] = "files outside its folders", ["java/io/File.listRoots"] = "files outside its folders",
        ["java/io/File.toPath"] = "files outside its folders",
    };

    /// <summary>
    /// **The constructors that name a file**, each made one of the host's (<c>VitomirFile</c> and the rest, which hand the path to
    /// <c>VitomirFiles</c>): the owner and its descriptors. A constructor of one of these classes that is not listed is refused (it is
    /// none the redirection knows), as is a class of a script that extends one.
    /// </summary>
    static readonly Dictionary<string, (string Ours, string[] Descriptors)> Redirected = new(StringComparer.Ordinal)
    {
        ["java/io/File"] = ("VitomirFile", ["(Ljava/lang/String;)V", "(Ljava/lang/String;Ljava/lang/String;)V", "(Ljava/io/File;Ljava/lang/String;)V"]),
        ["java/io/FileReader"] = ("VitomirFileReader", ["(Ljava/lang/String;)V", "(Ljava/io/File;)V"]),
        ["java/io/FileWriter"] = ("VitomirFileWriter", ["(Ljava/lang/String;)V", "(Ljava/lang/String;Z)V", "(Ljava/io/File;)V"]),
        ["java/io/FileInputStream"] = ("VitomirFileInputStream", ["(Ljava/lang/String;)V", "(Ljava/io/File;)V"]),
        ["java/io/FileOutputStream"] = ("VitomirFileOutputStream", ["(Ljava/lang/String;)V", "(Ljava/lang/String;Z)V", "(Ljava/io/File;)V"]),
        ["java/io/RandomAccessFile"] = ("VitomirRandomAccessFile", ["(Ljava/lang/String;Ljava/lang/String;)V", "(Ljava/io/File;Ljava/lang/String;)V"]),
        ["java/util/zip/ZipFile"] = ("VitomirZipFile", ["(Ljava/lang/String;)V"]),
        // Their constructors that open a file by its name or its File (not those over a stream or a writer) are none the
        // redirection knows.
        ["java/io/PrintWriter"] = ("", []), ["java/io/PrintStream"] = ("", []),
    };

    /// <summary>The host's classes a module's script is given (by <see cref="Redirect"/>) and may not name itself.</summary>
    static bool Ours(string name) => name.StartsWith("Vitomir", StringComparison.Ordinal) || name is "ScriptHost" or "EngineBridge";

    /// <summary>A Class entry's element class (an array's), or null for an array of a primitive.</summary>
    static string? Element(string name)
    {
        string n = name.TrimStart('[');
        if (n.Length == name.Length) return name;
        return n.StartsWith('L') && n.EndsWith(';') ? n[1..^1] : null;
    }

    /// <summary>Why a class a script names may not be used, or null.</summary>
    static string? ClassProblem(string name)
    {
        if (Element(name) is not { } c) return null;
        if (!c.Contains('/')) return Ours(c) ? "Vitomir's own classes" : null;     // a script's (1.1's have no package)
        if (LambdaClasses.Contains(c)) return null;
        if (c.StartsWith("java/lang/invoke/", StringComparison.Ordinal)) return "reflection";
        foreach (var (prefix, what) in Denied)
            if (c.StartsWith(prefix, StringComparison.Ordinal) && (prefix.EndsWith('/') || c.Length == prefix.Length || c[prefix.Length] == '$')) return what;
        if (AllowedPackages.Any(p => c.StartsWith(p, StringComparison.Ordinal))) return null;
        int slash = c.LastIndexOf('/');
        return c.StartsWith("java/net/", StringComparison.Ordinal) ? "the network"
             : c.StartsWith("java/nio/", StringComparison.Ordinal) ? "files outside its folders"
             : $"a package no script may use ({c[..slash].Replace('/', '.')})";
    }

    /// <summary>
    /// **What a player module's script class reaches that a script may not**, each a line naming the class, what it names and what
    /// that is (the network, threads, reflection, starting programs, files outside its folders, …); empty when it may run. Read from
    /// its constant pool: every class it names, every member it calls or reads, and the class it extends.
    /// </summary>
    /// <param name="c">The class.</param>
    /// <param name="bridged">A <c>Codex*</c> class of the scripts' interface as the bridge makes it (its natives forward to the engine through
    /// <c>EngineBridge</c>, which is then allowed).</param>
    public static List<string> Check(ClassFile c, bool bridged = false)
    {
        var problems = new List<string>();
        string self = c.Name.Replace('/', '.');
        if (Redirected.ContainsKey(c.SuperName))
            problems.Add($"{self} extends {c.SuperName.Replace('/', '.')} (a file class a script may only make)");
        for (int i = 1; i < c.PoolCount; i++)
        {
            switch (c.Tag(i))
            {
                case 7:
                    if (!(bridged && c.ClassName(i) == "EngineBridge") && ClassProblem(c.ClassName(i)) is { } why) problems.Add($"{self} uses {Element(c.ClassName(i))!.Replace('/', '.')} ({why})");
                    break;
                case 9 or 10 or 11:
                    var (owner, name, desc) = c.MemberRef(i);
                    if (DeniedMembers.TryGetValue(owner + "." + name, out var what)) problems.Add($"{self} calls {owner.Replace('/', '.')}.{name} ({what})");
                    else if (owner.StartsWith("java/lang/invoke/", StringComparison.Ordinal) && owner != "java/lang/invoke/LambdaMetafactory")
                        problems.Add($"{self} calls {owner.Replace('/', '.')}.{name} (reflection)");
                    else if (name == "<init>" && Redirected.TryGetValue(owner, out var r) && !r.Descriptors.Contains(desc)
                             && (r.Ours.Length > 0 || desc.StartsWith("(Ljava/lang/String;", StringComparison.Ordinal) || desc.StartsWith("(Ljava/io/File;", StringComparison.Ordinal)))
                        problems.Add($"{self} makes a {owner.Replace('/', '.')} as Vitomir's file redirection does not know ({desc})");
                    break;
            }
        }
        return [.. problems.Distinct()];
    }

    /// <summary>
    /// **A checked class's files made its module's**: each <c>new</c> of a class in <see cref="Redirected"/> becomes a <c>new</c> of the
    /// host's own subclass, and each call of that class's constructor the subclass's constructor of the same descriptor (which hands
    /// the path to <c>VitomirFiles</c> before the real one opens it). Only two-byte operands change, so the code keeps its length, its
    /// branches and its stack maps (the object made is of a subclass, assignable wherever the original was). Returns how many
    /// instructions were changed (none: the class as it was).
    /// </summary>
    public static int Redirect(ClassFile c)
    {
        int changed = 0;
        var newOf = new Dictionary<int, ushort>();      // a Class entry of a redirected class → the host's
        var initOf = new Dictionary<int, ushort>();     // a Methodref of its constructor → the host's
        for (int i = 1; i < c.PoolCount; i++)
        {
            if (c.Tag(i) == 7 && Redirected.TryGetValue(c.ClassName(i), out var r) && r.Ours.Length > 0)
                newOf[i] = c.AddClass(r.Ours);
            else if (c.Tag(i) == 10)
            {
                var (owner, name, desc) = c.MemberRef(i);
                if (name == "<init>" && Redirected.TryGetValue(owner, out var ri) && ri.Descriptors.Contains(desc))
                    initOf[i] = c.AddMethodref(ri.Ours, "<init>", desc);
            }
        }
        if (newOf.Count == 0 && initOf.Count == 0) return 0;
        foreach (var m in c.Methods)
        {
            int at = m.Attributes.FindIndex(a => c.Utf8(a.Name) == "Code");
            if (at < 0) continue;
            var code = m.Attributes[at].Data;            // max_stack, max_locals, code_length, then the code
            int length = (int)BinaryPrimitives.ReadUInt32BigEndian(code.AsSpan(4));
            var ops = code.AsSpan(8, length).ToArray();  // the instructions' lengths, read once (only operands change below)
            for (int pc = 0; pc < length;)
            {
                int op = code[8 + pc];
                if (op is 0xbb or 0xb7)
                {
                    int index = BinaryPrimitives.ReadUInt16BigEndian(code.AsSpan(8 + pc + 1));
                    if ((op == 0xbb ? newOf : initOf).TryGetValue(index, out var to))
                    {
                        BinaryPrimitives.WriteUInt16BigEndian(code.AsSpan(8 + pc + 1), to);
                        changed++;
                    }
                }
                pc += UnassignedLocals.Length(ops, pc);
            }
        }
        return changed;
    }
}
