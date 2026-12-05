// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using System.Text;
using Vitomir.Engine.Vfs;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// **A player module's scripts** (1.2.0): its Codex folder's classes go over the shipped ones (a later module's over an earlier
/// one's), the files they name are their module's own (read from its Files folder or what it wrote, written to its data folder,
/// nothing outside), and a module whose script reaches beyond what a script may (the network, threads, starting programs, ending
/// the program) is refused whole, by name, before anything of it runs. The fixtures are written at run time: nothing of the game's.
/// </summary>
public sealed class ModuleScriptTests(OverlayCache cache) : IClassFixture<OverlayCache>, IDisposable
{
    readonly string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "vitomir-module-scripts-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        try { Directory.Delete(work, true); } catch (IOException) { }
    }

    static string? Install(out string why)
    {
        why = "";
        var dir = GameFiles.Locate();
        if (dir is null) { why = "no game install (set VTMR_GAME_DIR to the folder holding Resource.nob)"; return null; }
        if (!File.Exists(Path.Combine(dir, "Codex.nob"))) { why = "the install has no Codex.nob"; return null; }
        return dir;
    }

    /// <summary>A module folder with a Codex folder holding <paramref name="sources"/> (class name → Java), and its data folder beside it.</summary>
    ModuleScripts Module(string id, params (string Class, string Java)[] sources)
    {
        string folder = Path.Combine(work, id);
        Directory.CreateDirectory(Path.Combine(folder, "Codex"));
        foreach (var (cls, java) in sources) File.WriteAllText(Path.Combine(folder, "Codex", cls + ".java"), java, Encoding.Latin1);
        return new ModuleScripts(id, Path.Combine(folder, "Codex"), Path.Combine(folder, "Files"), Path.Combine(work, "data", id));
    }

    CodexCompiler Over(string install, params ModuleScripts[] modules)
    {
        string emptyCodex = Directory.CreateDirectory(Path.Combine(work, "codex")).FullName;
        var compiler = CodexCompiler.FromClasses(Path.Combine(install, "Codex.nob"), emptyCodex, Path.Combine(install, "classes.zip"), cache.Root);
        compiler.Modules = modules;
        return compiler;
    }

    static object? Run(ScriptRuntime rt, string cls) => rt.ClassOf(cls)!.getMethod("run", []).invoke(null, []);

    const string Probe = """
        public class ModProbe {
            public static String run() throws Exception {
                java.io.BufferedReader r = new java.io.BufferedReader(new java.io.FileReader("AoR\\Config\\config.txt"));
                String line = r.readLine();
                r.close();
                java.io.File log = new java.io.File("AoR\\systemlog_config.txt");
                java.io.BufferedWriter w = new java.io.BufferedWriter(new java.io.FileWriter(log));
                w.write("ran");
                w.close();
                java.util.zip.ZipFile z = new java.util.zip.ZipFile("AoR\\AoR.nob");
                int entries = z.size();
                z.close();
                String outside;
                try { new java.io.FileReader("C:\\Games\\VTMR\\Vampire.exe"); outside = "opened"; }
                catch (SecurityException e) { outside = e.getMessage(); }
                String climb;
                try { new java.io.File("AoR/../../secret.txt"); climb = "opened"; }
                catch (SecurityException e) { climb = "refused"; }
                String again = new java.io.BufferedReader(new java.io.FileReader(new java.io.File("AoR\\systemlog_config.txt"))).readLine();
                return line + "|" + entries + "|" + outside + "|" + climb + "|" + again;
            }
        }
        """;

    [Fact]
    public void A_module_s_script_reads_its_own_files_writes_to_its_data_folder_and_nothing_else()
    {
        var install = Install(out var why);
        Assert.SkipWhen(install is null, why);
        var module = Module("aor", ("ModProbe", Probe));
        Directory.CreateDirectory(Path.Combine(module.Files, "AoR", "Config"));
        File.WriteAllText(Path.Combine(module.Files, "AoR", "Config", "config.txt"), "difficulty=3\n");
        using (var zip = ZipFile.Open(Path.Combine(module.Files, "AoR", "AoR.nob"), ZipArchiveMode.Create))
        {
            zip.CreateEntry("one.txt");
            zip.CreateEntry("two.txt");
        }

        var compiler = Over(install!, module);
        var build = compiler.Build();
        Assert.Contains(new OverlayClass("ModProbe", "aor: ModProbe.java"), build.Overlay!);
        var rt = ScriptRuntime.Start(compiler, new CodexHost());
        Assert.Equal("difficulty=3|2|Vitomir: a module's script may open files only in its own folders, not C:\\Games\\VTMR\\Vampire.exe|refused|ran",
                     (string)Run(rt, "ModProbe")!);
        Assert.Equal("ran", File.ReadAllText(Path.Combine(module.Data, "AoR", "systemlog_config.txt")));
        Assert.False(File.Exists(Path.Combine(module.Files, "AoR", "systemlog_config.txt")));     // what it shipped is never written
    }

    [Fact]
    public void A_later_module_s_class_goes_over_an_earlier_one_s()
    {
        var install = Install(out var why);
        Assert.SkipWhen(install is null, why);
        const string Said = "public class ModOrder {{ public static String run() {{ return \"{0}\"; }} }}";
        var first = Module("first", ("ModOrder", string.Format(Said, "first")));
        var second = Module("second", ("ModOrder", string.Format(Said, "second")));
        var compiler = Over(install!, first, second);
        var build = compiler.Build();
        Assert.Contains(new OverlayClass("ModOrder", "second: ModOrder.java"), build.Overlay!);
        Assert.Contains(build.Notes, n => n.Contains("first: ModOrder.java: second: ModOrder.java comes first", StringComparison.Ordinal));
        Assert.Equal("second", (string)Run(ScriptRuntime.Start(compiler, new CodexHost()), "ModOrder")!);
    }

    /// <summary>
    /// A pack that ships a class and the source it was made from: the class runs, as 1.1 runs it, and the source is passed over — it
    /// may not even compile (a pack shipped one calling a native by a misspelt name, which would have stopped every script).
    /// </summary>
    [Fact]
    public void A_module_s_class_runs_over_its_own_source_beside_it()
    {
        var install = Install(out var why);
        Assert.SkipWhen(install is null, why);
        var made = Module("made", ("ModPair", "public class ModPair { public static String run() { return \"class\"; } }"));
        Assert.Contains(new OverlayClass("ModPair", "made: ModPair.java"), Over(install!, made).Build().Overlay!);
        string compiled = Directory.EnumerateFiles(cache.Root, "ModPair.class", SearchOption.AllDirectories).First();

        var pack = Module("pack", ("ModPair", "public class ModPair { public static String run() { return NoSuchMethod(); } }"));
        File.Copy(compiled, Path.Combine(work, "pack", "Codex", "ModPair.class"));
        var compiler = Over(install!, pack);
        var build = compiler.Build();
        Assert.Contains(new OverlayClass("ModPair", "pack: ModPair.class"), build.Overlay!);
        Assert.Contains(build.Notes, n => n.Contains("pack: ModPair.java: its compiled class runs", StringComparison.Ordinal));
        Assert.Equal("class", (string)Run(ScriptRuntime.Start(compiler, new CodexHost()), "ModPair")!);
    }

    [Fact]
    public void A_module_whose_script_reaches_beyond_a_script_s_world_is_refused_by_name()
    {
        var install = Install(out var why);
        Assert.SkipWhen(install is null, why);
        var bad = Module("bad", ("ModBad", """
            public class ModBad {
                public static void run() throws Exception {
                    new java.net.Socket("example.com", 80);
                    new Thread().start();
                    Runtime.getRuntime().exec("calc");
                    System.exit(1);
                    Class.forName("ModBad").getMethod("run", new Class[0]);
                    new java.io.PrintWriter("AoR\\out.txt");
                }
            }
            """));
        var e = Assert.Throws<ScriptsRefusedException>(() => Over(install!, bad).Build());
        Assert.StartsWith("a player module's scripts reach beyond what a script may, so they are not run: bad: ", e.Message);
        foreach (var said in new[]
        {
            "ModBad uses java.net.Socket (the network)", "ModBad uses java.lang.Thread (threads)", "ModBad uses java.lang.Runtime (starting programs)",
            "ModBad calls java.lang.System.exit (ending the program)", "ModBad calls java.lang.Class.getMethod (reflection)",
            "ModBad makes a java.io.PrintWriter as Vitomir's file redirection does not know ((Ljava/lang/String;)V)",
        })
            Assert.Contains(said, e.Message);
    }

    [Fact]
    public void A_module_script_may_not_name_Vitomir_s_own_classes()
    {
        var install = Install(out var why);
        Assert.SkipWhen(install is null, why);
        var sly = Module("sly", ("ModSly", "public class ModSly { public static void run() { VitomirFiles.configure(new String[0], new String[0]); } }"));
        var e = Assert.Throws<ScriptsRefusedException>(() => Over(install!, sly).Build());
        Assert.Contains("sly: ModSly uses VitomirFiles (Vitomir's own classes)", e.Message);
    }
}
