// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
//
// The SDK's download for the Releases page (2.0; 1.2.0 the Classic SDK alone): the platform's SDK and the Classic game's, each
// with its packages, its guide and its samples, laid out as a modder unpacks them, and zipped.
//
//   dotnet run tools/sdk/sdk.cs -- [--out <folder>] [--check]
//
// Run from the repository's top folder. The download is laid out in <folder> (out/sdk by default) as
//
//   Vitomir-SDK-<release version>/
//     README.md               which part is for what (tools/sdk/README.md)
//     LICENSE                 the Vitomir Licence
//     Platform/               a module of the platform's own, written against the platform's API alone (Q305)
//       README.md             its guide (tools/sdk/platform/GUIDE.md)
//       reference/            the API's reference, a page a namespace (tools/reference)
//       packages/             Vitomir.Platform.Api.<API version>.nupkg (the API, its comments, the module folder's build step and
//                             the guard, Q310) and Vitomir.Platform.Templates.<API version>.nupkg
//       samples/Tactical/     the tactical test module's sources (src/Vitomir.Modules.Tactical) on the package (tools/sdk/platform/tactical)
//     Classic/                a player module for the Classic game: the Classic SDK as 1.2.0 shipped it
//       README.md             its guide (tools/sdk/GUIDE.md)
//       packages/             Vitomir.Classic.Sdk.<its version>.nupkg and Vitomir.Templates.<its version>.nupkg
//       samples/<name>/       each sample module's source (samples/), whose nuget.config names ../../packages
//
// and zipped beside it as Vitomir-SDK-<release version>.zip. With --check, the download is then used as a modder would use it:
// each sample built from it, and a module made from each template and built, each with a NuGet cache of its own (so a package of
// the same version from an earlier build is never the one used), and each module folder the build lays out checked (its
// module.json, its assembly in bin\, its data, and never the SDK's or the API's own assembly); and the platform's guard tried: a
// module made from the platform's template that references a game's assembly (a stand-in named as the Classic game's engine)
// fails to build until its manifest names that game among its dependencies. Exit code 0: made (and checked); 1: a check failed;
// 2: a usage error or a step that failed.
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
    const string ApiProject = "src/Vitomir.Platform.Api/Vitomir.Platform.Api.csproj";
    const string PlatformTemplatesProject = "tools/sdk/platform-templates/Vitomir.Platform.Templates.csproj";
    const string Tactical = "src/Vitomir.Modules.Tactical";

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

        string release = Property(Path.Combine(root, "src", "Directory.Build.props"), "Version");
        string classic = Property(Path.Combine(root, SdkProject), "Version");
        string api = Property(Path.Combine(root, ApiProject), "PackageVersion");
        string name = $"Vitomir-SDK-{release}";
        string folder = Path.Combine(outRoot, name);
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Directory.CreateDirectory(folder);
            File.Copy(Path.Combine(root, "tools", "sdk", "README.md"), Path.Combine(folder, "README.md"));
            File.Copy(Path.Combine(root, "LICENSE"), Path.Combine(folder, "LICENSE"));

            string platform = Path.Combine(folder, "Platform");
            Dotnet(root, null, "pack", ApiProject, "-c", "Release", "-o", Path.Combine(platform, "packages"));
            Dotnet(root, null, "pack", PlatformTemplatesProject, "-c", "Release", "-o", Path.Combine(platform, "packages"));
            File.Copy(Path.Combine(root, "tools", "sdk", "platform", "GUIDE.md"), Path.Combine(platform, "README.md"));
            Dotnet(root, null, "run", "tools/reference/reference.cs", "--", "--api",
                   Path.Combine(root, "src", "Vitomir.Platform.Api", "bin", "Release", "net10.0", "Vitomir.Platform.Api.dll"),
                   "--out", Path.Combine(platform, "reference"));
            File.Delete(Path.Combine(platform, "reference", "missing.txt"));   // ours, not the modders'
            string tactical = Path.Combine(platform, "samples", "Tactical");
            CopyTree(Path.Combine(root, Tactical), tactical, skip: "Vitomir.Modules.Tactical.csproj");
            CopyTree(Path.Combine(root, "tools", "sdk", "platform", "tactical"), tactical);

            string classicFolder = Path.Combine(folder, "Classic");
            Dotnet(root, null, "pack", SdkProject, "-c", "Release", "-o", Path.Combine(classicFolder, "packages"));
            Dotnet(root, null, "pack", TemplatesProject, "-c", "Release", "-o", Path.Combine(classicFolder, "packages"));
            foreach (var sample in Directory.EnumerateDirectories(Path.Combine(root, "samples")))
                CopyTree(sample, Path.Combine(classicFolder, "samples", Path.GetFileName(sample)));
            File.Copy(Path.Combine(root, "tools", "sdk", "GUIDE.md"), Path.Combine(classicFolder, "README.md"));

            string zip = Path.Combine(outRoot, name + ".zip");
            File.Delete(zip);
            ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.Optimal, includeBaseDirectory: false);
            Console.WriteLine($"sdk: {name} (the platform's API {api}, the Classic SDK {classic}): {folder}");
            Console.WriteLine($"sdk: the download: {zip} ({new FileInfo(zip).Length / 1024} KB)");
            if (check) return Check(folder, api, classic) ? 0 : 1;
            return 0;
        }
        catch (StepFailed e)
        {
            Console.Error.WriteLine($"sdk: {e.Message}");
            return 2;
        }
    }

    static string Property(string project, string name) =>
        XDocument.Load(project).Descendants(name).FirstOrDefault()?.Value ?? throw new StepFailed($"{project} has no {name}");

    /// <summary>Uses the download as a modder would: builds each sample, makes a module from each template and builds it, and tries the guard.</summary>
    static bool Check(string folder, string api, string classic)
    {
        string scratch = Directory.CreateTempSubdirectory("vitomir-sdk-check-").FullName;
        bool ok = true;
        try
        {
            var env = new Dictionary<string, string> { ["NUGET_PACKAGES"] = Path.Combine(scratch, "nuget"), ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" };
            string hive = Path.Combine(scratch, "hive");

            // The platform's part: the tactical module, a module from the platform's template, and the guard.
            string platformPackages = Path.Combine(folder, "Platform", "packages");
            foreach (var sample in Directory.EnumerateDirectories(Path.Combine(folder, "Platform", "samples")))
            {
                Dotnet(sample, env, "build", "-c", "Release");
                string dll = Directory.EnumerateFiles(sample, "*.csproj").Select(f => Path.GetFileNameWithoutExtension(f)).Single();
                ok &= Module(Path.Combine(sample, "bin", "Release", "net10.0", "module"), dll, "Vitomir.Platform.Api.dll");
            }
            if (!Directory.EnumerateFiles(Path.Combine(folder, "Platform", "reference"), "*.md").Any(f => Path.GetFileName(f) == "index.md"))
            {
                Console.Error.WriteLine("sdk: check: the platform's reference has no index.md");
                ok = false;
            }
            Dotnet(scratch, env, "new", "install", Path.Combine(platformPackages, $"Vitomir.Platform.Templates.{api}.nupkg"), "--debug:custom-hive", hive);
            string made = Path.Combine(scratch, "CheckPlatformModule");
            Dotnet(scratch, env, "new", "vitomir-platform-module", "-n", "CheckPlatformModule", "-o", made, "--id", "check-platform", "--debug:custom-hive", hive);
            NugetConfig(made, platformPackages);
            Dotnet(made, env, "build", "-c", "Release");
            ok &= Module(Path.Combine(made, "bin", "Release", "net10.0", "module"), "CheckPlatformModule", "Vitomir.Platform.Api.dll");
            ok &= TookId(made, "check-platform");
            ok &= Guard(scratch, made, env);

            // The Classic game's part, as 1.2.0 shipped it.
            foreach (var sample in Directory.EnumerateDirectories(Path.Combine(folder, "Classic", "samples")))
            {
                // A sample with no code (a content module: the broadsword's) is its module as it stands.
                if (!Directory.EnumerateFiles(sample, "*.csproj").Any()) { ok &= Module(sample, null, "Vitomir.Classic.Sdk.dll"); continue; }
                Dotnet(sample, env, "build", "-c", "Release");
                ok &= Module(Path.Combine(sample, "bin", "Release", "net10.0", "module"), Path.GetFileName(sample), "Vitomir.Classic.Sdk.dll");
            }
            string classicMade = Path.Combine(scratch, "CheckModule");
            Dotnet(scratch, env, "new", "install", Path.Combine(folder, "Classic", "packages", $"Vitomir.Templates.{classic}.nupkg"), "--debug:custom-hive", hive);
            Dotnet(scratch, env, "new", "vitomir-module", "-n", "CheckModule", "-o", classicMade, "--id", "check-module", "--debug:custom-hive", hive);
            NugetConfig(classicMade, Path.Combine(folder, "Classic", "packages"));
            Dotnet(classicMade, env, "build", "-c", "Release");
            ok &= Module(Path.Combine(classicMade, "bin", "Release", "net10.0", "module"), "CheckModule", "Vitomir.Classic.Sdk.dll");
            ok &= TookId(classicMade, "check-module");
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
        Console.WriteLine(ok ? "sdk: check: every sample and both templates built into a module folder, and the guard held" : "sdk: check: FAILED");
        return ok;
    }

    static void NugetConfig(string project, string packages) =>
        File.WriteAllText(Path.Combine(project, "nuget.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <clear />
                <add key="vitomir-sdk" value="{packages}" />
              </packageSources>
            </configuration>
            """);

    static bool TookId(string project, string id)
    {
        if (File.ReadAllText(Path.Combine(project, "module.json")).Contains($"\"{id}\"", StringComparison.Ordinal)) return true;
        Console.Error.WriteLine($"sdk: check: the template did not take the module's id ({Path.GetFileName(project)})");
        return false;
    }

    /// <summary>
    /// Tries the platform's guard: the module made from the template, given a reference to an assembly named as the Classic game's
    /// engine (a stand-in, built here), must fail to build, saying so, until its manifest names "classic" among its dependencies [Q310].
    /// </summary>
    static bool Guard(string scratch, string made, IReadOnlyDictionary<string, string> env)
    {
        string standIn = Path.Combine(scratch, "Vitomir.Engine");
        Directory.CreateDirectory(standIn);
        File.WriteAllText(Path.Combine(standIn, "Vitomir.Engine.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(standIn, "StandIn.cs"), "namespace Vitomir.Engine; public static class StandIn { public const int Value = 1; }\n");
        string project = Path.Combine(made, "CheckPlatformModule.csproj");
        string text = File.ReadAllText(project);
        File.WriteAllText(project, text.Replace("</Project>", $"""
              <ItemGroup><ProjectReference Include="{Path.Combine(standIn, "Vitomir.Engine.csproj")}" /></ItemGroup>
            </Project>
            """, StringComparison.Ordinal));
        var (code, output) = TryDotnet(made, env, "build", "-c", "Release");
        bool refused = code != 0 && output.Contains("references Vitomir.Engine, the classic game's own", StringComparison.Ordinal);
        string manifest = Path.Combine(made, "module.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"dependencies\": {}", "\"dependencies\": { \"classic\": \"1.0.0\" }", StringComparison.Ordinal));
        var (code2, output2) = TryDotnet(made, env, "build", "-c", "Release");
        Console.WriteLine($"sdk: check: the guard: {(refused ? "a module using the Classic game's engine without depending on it was refused" : "NOT refused")}; "
                          + (code2 == 0 ? "with classic among its dependencies it built" : "with classic among its dependencies it still failed"));
        if (!refused) Console.Error.WriteLine(output);
        if (code2 != 0) Console.Error.WriteLine(output2);
        return refused && code2 == 0;
    }

    /// <summary>Checks a module folder laid out as the program takes it: its manifest, its data, and for one with code (<paramref name="assembly"/>) that assembly and not <paramref name="never"/>.</summary>
    static bool Module(string module, string? assembly, string never)
    {
        var problems = new List<string>();
        if (!File.Exists(Path.Combine(module, "module.json"))) problems.Add("no module.json");
        if (assembly is not null && !File.Exists(Path.Combine(module, "bin", assembly + ".dll"))) problems.Add($"no bin/{assembly}.dll");
        if (File.Exists(Path.Combine(module, "bin", never))) problems.Add($"{never} is in bin/");
        int data = new[] { "Data", "Interface", "Language" }.Sum(d => Directory.Exists(Path.Combine(module, d))
            ? Directory.EnumerateFiles(Path.Combine(module, d), "*", SearchOption.AllDirectories).Count() : 0);
        if (assembly is null && data == 0) problems.Add("no data");
        Console.WriteLine($"sdk: check: {assembly ?? Path.GetFileName(module)}: {module}: {(problems.Count == 0 ? "laid out" : string.Join("; ", problems))} ({data} data files)");
        return problems.Count == 0;
    }

    static void CopyTree(string from, string to, string? skip = null)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(from, file);
            if (rel == skip) continue;
            string first = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
            if (first is "bin" or "obj") continue;
            string target = Path.Combine(to, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    sealed class StepFailed(string message) : Exception(message);

    static (int Code, string Output) TryDotnet(string folder, IReadOnlyDictionary<string, string>? env, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) start.ArgumentList.Add(a);
        if (env is not null) foreach (var (k, v) in env) start.Environment[k] = v;
        using var p = Process.Start(start) ?? throw new StepFailed("dotnet could not be started");
        var output = p.StandardOutput.ReadToEndAsync();
        var errors = p.StandardError.ReadToEndAsync();
        p.WaitForExit();
        return (p.ExitCode, output.Result + errors.Result);
    }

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
