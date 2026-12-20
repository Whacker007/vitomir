// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The platform's API: <c>Vitomir.Platform.Api</c> holds what a module codes against and
/// references nothing of Vitomir's; every game module references it, and the modules that still reach past it (into the platform's
/// implementation or the old engine) are listed here exactly, each until it moves. The list may only shrink.
/// </summary>
public sealed partial class PlatformBoundaryTests
{
    /// <summary>
    /// The game modules that reference more than the API, and what: each its own game's libraries alone, which reach only the API
    /// and the formats themselves: Classic 1.1's game, its scripts and its frame controller
    /// (<see cref="The_Classic_game_s_libraries_reach_only_the_API_and_the_formats"/>). A module not named here references the API
    /// alone, as the tactical test module does. (The reimagined campaign's module and library are their own repository's since 2.0.)
    /// </summary>
    static readonly Dictionary<string, string[]> BeyondTheApi = new(StringComparer.Ordinal)
    {
        ["Vitomir.Modules.Classic"] = ["Vitomir.Classic", "Vitomir.Engine", "Vitomir.Scripting"],
    };

    [Fact]
    public void The_API_references_nothing_of_ours_and_no_package_that_ships()
    {
        var graph = Closure("Vitomir.Platform.Api");
        Assert.True(File.Exists(Path.Combine(SourceRoot("Vitomir.Platform.Api"), "Vitomir.Platform.Api.csproj")), "no project file for Vitomir.Platform.Api");
        Assert.Empty(graph.Projects);
        Assert.Equal(["Microsoft.CodeAnalysis.PublicApiAnalyzers"], graph.Packages.Order(StringComparer.Ordinal));   // build time only
        var refs = typeof(World).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToList();
        Assert.All(refs, r => Assert.True(r.StartsWith("System", StringComparison.Ordinal) || r is "netstandard" or "mscorlib", $"the API references {r}"));
        Assert.Equal("Vitomir.Platform.Api", typeof(IModule).Assembly.GetName().Name);
        Assert.Same(typeof(World).Assembly, typeof(WorldBuilder).Assembly);
    }

    [Fact]
    public void Every_game_module_references_the_API_and_the_ones_that_reach_past_it_are_listed_exactly()
    {
        var modules = SolutionProjects().Where(p => p.StartsWith("Vitomir.Modules.", StringComparison.Ordinal) && !p.EndsWith(".Tests", StringComparison.Ordinal)).ToList();
        Assert.Contains("Vitomir.Modules.Classic", modules);
        Assert.Contains("Vitomir.Modules.Tactical", modules);   // the API alone: no exemption
        Assert.False(BeyondTheApi.ContainsKey("Vitomir.Modules.Tactical"));
        foreach (var module in modules)
        {
            var file = Path.Combine(SourceRoot(module), module + ".csproj");
            var direct = System.Xml.Linq.XDocument.Load(file).Descendants("ProjectReference")
                .Where(r => !string.Equals((string?)r.Attribute("ReferenceOutputAssembly"), "false", StringComparison.OrdinalIgnoreCase))
                .Select(r => Path.GetFileNameWithoutExtension(((string?)r.Attribute("Include") ?? "").Replace('\\', '/'))).ToList();   // a Windows path, read anywhere
            Assert.True(direct.Contains("Vitomir.Platform.Api"), $"{module} does not reference the platform's API");
            var beyond = direct.Where(p => p != "Vitomir.Platform.Api").Order(StringComparer.Ordinal).ToArray();
            var allowed = BeyondTheApi.TryGetValue(module, out var a) ? a : [];
            Assert.True(allowed.SequenceEqual(beyond),
                $"{module} references {(beyond.Length == 0 ? "the API alone" : string.Join(", ", beyond))} beyond the API, where the list says "
                + $"{(allowed.Length == 0 ? "none" : string.Join(", ", allowed))}: a module's exemptions only shrink, and the list is changed with them");
        }
    }

    /// <summary>
    /// The reimagined campaign is not the platform's (2.0): its library, its module, their tests and its game file are its own
    /// repository's (<c>Vitomir-reimagined</c>, built beside this one against it), and no project here is, reaches or names one of
    /// them; the program's assemblies reference none.
    /// </summary>
    [Fact]
    public void Nothing_of_the_reimagined_game_is_in_the_platform_s_repository()
    {
        Assert.DoesNotContain(SolutionProjects(), p => p.Contains("Reimagined", StringComparison.Ordinal));
        foreach (var project in SolutionProjects().Where(p => File.Exists(Path.Combine(SourceRoot(p), p + ".csproj"))))
        {
            var includes = System.Xml.Linq.XDocument.Load(Path.Combine(SourceRoot(project), project + ".csproj")).Descendants("ProjectReference")
                .Select(r => (string?)r.Attribute("Include") ?? "");
            Assert.DoesNotContain(includes, i => i.Contains("Reimagined", StringComparison.Ordinal));
        }
        Assert.False(Directory.Exists(SourceRoot("Vitomir.Reimagined")), "the reimagined campaign's library is in the platform's tree");
        Assert.False(File.Exists(Path.Combine(SourceRoot("Vitomir.Platform.Host"), "Games", "reimagined.json")), "the reimagined campaign's file is the program's");
        Assert.DoesNotContain(typeof(World).Assembly.GetReferencedAssemblies(), a => (a.Name ?? "").Contains("Reimagined", StringComparison.Ordinal));
        Assert.DoesNotContain(typeof(Vitomir.Platform.Modules.ModuleLoader).Assembly.GetReferencedAssemblies(), a => (a.Name ?? "").Contains("Reimagined", StringComparison.Ordinal));
    }

    /// <summary>
    /// The Classic game's libraries reach only the API and the formats: the engine, the scripts, the frame
    /// controller and the module ask what they ask of the platform's own (the network, the films, streamer mode, the setup, the
    /// player's modules, the release, the window, the screens, the 1.1 look) at the services door (the engine's <c>PlatformDoor</c>,
    /// the controller's <c>DoorHost</c>); nothing of the platform's implementation is in their reach, by project or by assembly.
    /// Nor is the level cook's library since the engine's cell world went: a cooked level is the platform's.
    /// </summary>
    [Fact]
    public void The_Classic_game_s_libraries_reach_only_the_API_and_the_formats()
    {
        string[] game = ["Vitomir.Classic", "Vitomir.Classic.Sdk", "Vitomir.Engine", "Vitomir.Formats", "Vitomir.Platform.Api", "Vitomir.Scripting"];
        Assert.Equal(["Vitomir.Formats", "Vitomir.Platform.Api"], Closure("Vitomir.Engine").Projects.Order(StringComparer.Ordinal));
        Assert.Equal(["Vitomir.Formats"], Closure("Vitomir.LevelCook").Projects.Order(StringComparer.Ordinal));
        Assert.Equal(["Vitomir.Engine", "Vitomir.Formats", "Vitomir.Platform.Api"], Closure("Vitomir.Scripting").Projects.Order(StringComparer.Ordinal));
        Assert.Equal(game.Where(p => p != "Vitomir.Classic"), Closure("Vitomir.Classic").Projects.Order(StringComparer.Ordinal));
        Assert.Equal(game, Closure("Vitomir.Modules.Classic").Projects.Order(StringComparer.Ordinal));
        foreach (var (project, assembly) in new[] { ("Vitomir.Engine", "Vitomir.Engine"), ("Vitomir.Scripting", "Vitomir.Scripting"),
                                                     ("Vitomir.Classic", "Vitomir.Classic"), ("Vitomir.Modules.Classic", "Vitomir.Modules.Classic") })
        {
            var built = BuiltReferences(project, assembly).Where(r => r.StartsWith("Vitomir.", StringComparison.Ordinal)).ToList();
            Assert.All(built, r => Assert.True(game.Contains(r), $"{project}'s assembly references {r}"));
        }
    }

    [Fact]
    public void The_API_version_is_2_16_and_a_module_built_for_2_0_still_runs_and_one_for_1_x_no_longer()
    {
        Assert.Equal(new ModuleVersion(2, 16, 0), PlatformApi.Version);
        Assert.Null(PlatformApi.Refuses(new ModuleVersion(2, 0, 0)));
        Assert.Null(PlatformApi.Refuses(new ModuleVersion(2, 12, 0)));
        Assert.NotNull(PlatformApi.Refuses(new ModuleVersion(1, 26, 0)));      // another major: the modules' own loops are gone
        Assert.Null(PlatformApi.Refuses(new ModuleVersion(2, 15, 0)));
        Assert.NotNull(PlatformApi.Refuses(new ModuleVersion(2, 17, 0)));
        Assert.NotNull(PlatformApi.Refuses(new ModuleVersion(3, 0, 0)));
    }

    [Fact]
    public void The_door_gives_a_service_by_type_and_names_one_it_does_not_have()
    {
        var set = new ServiceSet().Add(new List<int> { 3 });
        Assert.Equal([3], set.Get<List<int>>());
        Assert.Null(set.Find<string>());
        var e = Assert.Throws<InvalidOperationException>(() => set.Get<StringWriter>());
        Assert.Contains("StringWriter", e.Message);
        Assert.Throws<InvalidOperationException>(() => set.Add(new List<int>()));
        Assert.Empty(ServiceSet.Empty.Offered);
        Assert.Same(ServiceSet.Empty.GetType(), new ModuleConfigContext { Assets = null! }.Services.GetType());
        Assert.Empty(((ServiceSet)new WorldBuilder(1).Services).Offered);
    }
}
