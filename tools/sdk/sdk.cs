// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
//
// The module SDK's download for the Releases page (1.2.0): the SDK's package, the template package, the sample modules and the
// guide, laid out as a modder unpacks them, and zipped.
//
//   dotnet run tools/sdk/sdk.cs -- [--out <folder>] [--check]
//
// Run from the repository's top folder. The download is laid out in <folder> (out/sdk by default) as
//
//   Vitomir-Classic-SDK-<version>/
//     README.md               the guide (tools/sdk/GUIDE.md)
//     LICENSE                 the Vitomir Licence
//     packages/               Vitomir.Classic.Sdk.<version>.nupkg and Vitomir.Templates.<version>.nupkg
//     samples/<name>/         each sample module's source (samples/), whose nuget.config names ../../packages
//
// and zipped beside it as Vitomir-Classic-SDK-<version>.zip. With --check, the download is then used as a modder would use it: each
// sample built from it, and a module made from the template and built, each with a NuGet cache of its own (so a package of the
// same version from an earlier build is never the one used), and each module folder the build lays out checked (its
// module.json, its assembly in bin\, its data, and never the SDK's own assembly). Exit code 0: made (and checked); 1: a check
// failed; 2: a usage error or a step that failed.
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property InvariantGlobalization=true
#:property PublishAot=false

using System.Diagnostics;
using System.IO.Compression;
using System.Xml.Linq;

return SdkDownload.Run(args);

static class SdkDownload
{
    const string SdkProject = "src/Vitomir.Classic.Sdk/Vitomir.Classic.Sdk.csproj";
    const string TemplatesProject = "tools/sdk/templates/Vitomir.Templates.csproj";

    public static int Run(string[] args)
    {
        string root = Directory.GetCurrentDirectory();
        if (!File.Exists(Path.Combine(root, "src", "Vitomir.slnx")))
        {
            Console.Error.WriteLine("sdk: run it from the repository's top folder (where src/Vitomir.slnx is)");
            return 2;
        }
        string outRoot = Path.Combine(root, "out", "sdk");
        bool check = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--out" when i + 1 < args.Length: outRoot = Path.GetFullPath(args[++i]); break;
                case "--check": check = true; break;
                default:
                    Console.Error.WriteLine($"sdk: '{args[i]}' is not one of --out <folder>, --check");
                    return 2;
            }
        }

        string version = XDocument.Load(Path.Combine(root, SdkProject)).Descendants("Version").First().Value;
        string name = $"Vitomir-Classic-SDK-{version}";
        string folder = Path.Combine(outRoot, name);
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Directory.CreateDirectory(folder);
            string packages = Path.Combine(folder, "packages");
            Dotnet(root, null, "pack", SdkProject, "-c", "Release", "-o", packages);
            Dotnet(root, null, "pack", TemplatesProject, "-c", "Release", "-o", packages);
            foreach (var sample in Directory.EnumerateDirectories(Path.Combine(root, "samples")))
                CopyTree(sample, Path.Combine(folder, "samples", Path.GetFileName(sample)));
            File.Copy(Path.Combine(root, "tools", "sdk", "GUIDE.md"), Path.Combine(folder, "README.md"));
            File.Copy(Path.Combine(root, "LICENSE"), Path.Combine(folder, "LICENSE"));
            string zip = Path.Combine(outRoot, name + ".zip");
            File.Delete(zip);
            ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.Optimal, includeBaseDirectory: false);
            Console.WriteLine($"sdk: {name}: {folder}");
            Console.WriteLine($"sdk: the download: {zip} ({new FileInfo(zip).Length / 1024} KB)");
            if (check) return Check(folder, version) ? 0 : 1;
            return 0;
        }
        catch (StepFailed e)
        {
            Console.Error.WriteLine($"sdk: {e.Message}");
            return 2;
        }
    }

    /// <summary>The download used as a modder would: each sample built, and a module made from the template and built.</summary>
    static bool Check(string folder, string version)
    {
        string scratch = Directory.CreateTempSubdirectory("vitomir-sdk-check-").FullName;
        bool ok = true;
        try
        {
            var env = new Dictionary<string, string> { ["NUGET_PACKAGES"] = Path.Combine(scratch, "nuget"), ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" };
            foreach (var sample in Directory.EnumerateDirectories(Path.Combine(folder, "samples")))
            {
                Dotnet(sample, env, "build", "-c", "Release");
                ok &= Module(Path.Combine(sample, "bin", "Release", "net10.0", "module"), Path.GetFileName(sample));
            }

            string hive = Path.Combine(scratch, "hive");
            string made = Path.Combine(scratch, "CheckModule");
            Dotnet(scratch, env, "new", "install", Path.Combine(folder, "packages", $"Vitomir.Templates.{version}.nupkg"), "--debug:custom-hive", hive);
            Dotnet(scratch, env, "new", "vitomir-module", "-n", "CheckModule", "-o", made, "--id", "check-module", "--debug:custom-hive", hive);
            File.WriteAllText(Path.Combine(made, "nuget.config"), $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="vitomir-sdk" value="{Path.Combine(folder, "packages")}" />
                  </packageSources>
                </configuration>
                """);
            Dotnet(made, env, "build", "-c", "Release");
            ok &= Module(Path.Combine(made, "bin", "Release", "net10.0", "module"), "CheckModule");
            string manifest = File.ReadAllText(Path.Combine(made, "module.json"));
            if (!manifest.Contains("\"check-module\"", StringComparison.Ordinal)) { Console.Error.WriteLine("sdk: check: the template did not take the module's id"); ok = false; }
        }
        catch (StepFailed e)
        {
            Console.Error.WriteLine($"sdk: check: {e.Message}");
            ok = false;
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        Console.WriteLine(ok ? "sdk: check: every sample and the template built into a module folder" : "sdk: check: FAILED");
        return ok;
    }

    /// <summary>A module folder as the SDK's build step lays it out: its manifest, its assembly in bin\, and never the SDK's own.</summary>
    static bool Module(string module, string assembly)
    {
        var problems = new List<string>();
        if (!File.Exists(Path.Combine(module, "module.json"))) problems.Add("no module.json");
        if (!File.Exists(Path.Combine(module, "bin", assembly + ".dll"))) problems.Add($"no bin/{assembly}.dll");
        if (File.Exists(Path.Combine(module, "bin", "Vitomir.Classic.Sdk.dll"))) problems.Add("the SDK's own assembly is in bin/");
        int data = Directory.Exists(Path.Combine(module, "Data")) ? Directory.EnumerateFiles(Path.Combine(module, "Data"), "*", SearchOption.AllDirectories).Count() : 0;
        Console.WriteLine($"sdk: check: {assembly}: {module}: {(problems.Count == 0 ? "laid out" : string.Join("; ", problems))} ({data} data files)");
        return problems.Count == 0;
    }

    static void CopyTree(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(from, file);
            string first = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
            if (first is "bin" or "obj") continue;
            string target = Path.Combine(to, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    sealed class StepFailed(string message) : Exception(message);

    static void Dotnet(string folder, IReadOnlyDictionary<string, string>? env, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) start.ArgumentList.Add(a);
        if (env is not null) foreach (var (k, v) in env) start.Environment[k] = v;
        using var p = Process.Start(start) ?? throw new StepFailed("dotnet could not be started");
        var output = p.StandardOutput.ReadToEndAsync();
        var errors = p.StandardError.ReadToEndAsync();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new StepFailed($"dotnet {string.Join(' ', args)} (in {folder}) failed ({p.ExitCode}):\n{output.Result}{errors.Result}");
        Console.WriteLine($"sdk: dotnet {args[0]} {(args.Length > 1 ? Path.GetFileName(args[1]) : "")}: done");
    }
}
