using System.Diagnostics;
using System.Reflection;
using Vitomir.Classic.Mods;
using Vitomir.Classic.Sdk;
using Vitomir.Engine.Ui;
using Vitomir.Formats;
using Xunit;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The module SDK as a modder has it (1.2.0): its version, the rules a status bar button is held to, a button put on the bar, and
/// the SDK's download for the Releases page (tools/sdk) made and used: its sample module built outside the solution against the
/// package alone, added as a player adds one, and its two buttons clicked in the game.
/// </summary>
public sealed class ModuleSdkTests
{
    [Fact]
    public void The_SDK_s_assembly_carries_its_own_version()
    {
        var name = typeof(IClassicMod).Assembly.GetName();
        Assert.Equal(new Version(SdkVersion.Current + ".0"), name.Version);
    }

    static readonly Func<string, bool> Known = a => a is "open-vault" or "open-advancement" or "my-heal";

    static StatusBarButton Button(string name = "myButton", int x = 2, int y = 10, int w = 22, int h = 28, string picture = "my.tga",
                                  string action = "open-vault") =>
        new(name, action, StatusBarLayout.SinglePlayer, x, y, w, h, picture);

    [Fact]
    public void A_button_inside_the_rules_has_no_problem()
    {
        Assert.Null(ModHost.ButtonProblem(Button(), Known));
        Assert.Null(ModHost.ButtonProblem(Button(x: 618, y: 111) with { Pressed = "my_down.tga", Hint = "Opens the vault" }, Known));
        Assert.Null(ModHost.ButtonProblem(Button(action: "my-heal"), Known));
    }

    [Theory]
    [InlineData("ab", 2, 10, 22, 28, "my.tga", "open-vault", "must be 3 to 40 letters, digits and '_'")]
    [InlineData("9lives", 2, 10, 22, 28, "my.tga", "open-vault", "starting with a letter")]
    [InlineData("my-button", 2, 10, 22, 28, "my.tga", "open-vault", "must be 3 to 40 letters, digits and '_'")]
    [InlineData("myButton", 2, 10, 0, 28, "my.tga", "open-vault", "must be 1 to 128 each way")]
    [InlineData("myButton", 2, 10, 22, 129, "my.tga", "open-vault", "must be 1 to 128 each way")]
    [InlineData("myButton", -1, 10, 22, 28, "my.tga", "open-vault", "is not inside the bar")]
    [InlineData("myButton", 620, 10, 22, 28, "my.tga", "open-vault", "is not inside the bar")]
    [InlineData("myButton", 2, 112, 22, 28, "my.tga", "open-vault", "is not inside the bar")]
    [InlineData("myButton", 2, 10, 22, 28, "ui/my.tga", "open-vault", "must be a file's name without a folder")]
    [InlineData("myButton", 2, 10, 22, 28, "..\\my.tga", "open-vault", "must be a file's name without a folder")]
    [InlineData("myButton", 2, 10, 22, 28, "my.tga", "open-stash", "is neither one of Vitomir's interface actions nor one a module of this game provides")]
    public void A_button_outside_the_rules_is_named_with_the_rule(string name, int x, int y, int w, int h, string picture, string action, string said)
    {
        string? problem = ModHost.ButtonProblem(Button(name, x, y, w, h, picture, action), Known);
        Assert.NotNull(problem);
        Assert.Contains(said, problem);
    }

    [Fact]
    public void A_hint_is_one_line_and_a_pressed_picture_is_a_name_too()
    {
        Assert.Contains("one line of up to 120", ModHost.ButtonProblem(Button() with { Hint = "two\nlines" }, Known));
        Assert.Contains("one line of up to 120", ModHost.ButtonProblem(Button() with { Hint = new string('x', 121) }, Known));
        Assert.Contains("its pressed picture", ModHost.ButtonProblem(Button() with { Pressed = "a/b.tga" }, Known));
    }

    [Fact]
    public void A_button_is_put_on_the_bar_after_its_own_controls_and_never_over_one_of_them()
    {
        using var files = Install.Open();
        var place = World.Location.Load(files, "P1_MON1", sky: false, scene: "MON1_8_2", player: "Christof");
        var bar = new StatusBar(new UiAssets(files).Pane(StatusBar.PaneName), place);
        NuiElement Element(string name) => new("button", new Dictionary<string, string>
        {
            ["name"] = name, ["pos"] = "2,10", ["size"] = "22,28", ["bitmap"] = "my.tga", ["depressed"] = "myDown.tga", ["hintstring"] = "Vault",
        }, 0);
        Assert.True(bar.Add(Element("myVault")));
        Assert.False(bar.Add(Element("sbMapButton")));
        Assert.False(bar.Add(Element("MYVAULT")));
        var added = bar["myVault"]!;
        Assert.Same(added, bar.Controls[^1]);
        Assert.Same(added, bar.At(12, 20));
        Assert.Same(bar["sbMapButton"], bar.At(120, 20));
        Assert.Equal("my.tga", added.Art);
        added.Pressed = true;
        Assert.Equal("myDown.tga", added.Art);
    }

    /// <summary>The repository's top folder (where src/Vitomir.slnx is), above the tests' own folder; null when they run elsewhere.</summary>
    /// <summary>
    /// The site's Modding page links straight to the SDK's zip in the latest release, which the Release workflow attaches by the
    /// release's own version (2.0; the Classic SDK's own until then): when that version changes, the link changes with it, or the
    /// page's download is a dead link.
    /// </summary>
    [Fact]
    public void The_Modding_page_s_download_names_the_release_s_version()
    {
        string? repository = Repository();
        Assert.SkipWhen(repository is null, "the repository's site/pages is not above the tests' folder");
        string page = File.ReadAllText(Path.Combine(repository!, "site", "pages", "modding.md"));
        Assert.Contains($"/releases/latest/download/Vitomir-SDK-{Vitomir.Platform.ReleaseVersion.Number}.zip)", page);
        string workflow = File.ReadAllText(Path.Combine(repository!, ".github", "workflows", "release.yml"));
        Assert.Contains(@"out\sdk\*.zip", workflow);
    }

    /// <summary>
    /// The platform SDK's versions are the API's (2.0): the API's package, the platform's template package, the template's own
    /// reference and manifest, and the tactical sample's reference all say <see cref="PlatformApi.Version"/>, so a module made from
    /// the download is built for the platform that ships with it and the loader never refuses it as newer.
    /// </summary>
    [Fact]
    public void The_platform_SDK_s_package_template_and_sample_name_the_API_s_version()
    {
        string? repository = Repository();
        Assert.SkipWhen(repository is null, "the repository's tools/sdk is not above the tests' folder");
        string api = Vitomir.Platform.Modules.PlatformApi.Version.ToString();
        string Read(params string[] path) => File.ReadAllText(Path.Combine([repository!, .. path]));
        Assert.Contains($"<PackageVersion>{api}</PackageVersion>", Read("src", "Vitomir.Platform.Api", "Vitomir.Platform.Api.csproj"));
        Assert.Contains($"<Version>{api}</Version>", Read("tools", "sdk", "platform-templates", "Vitomir.Platform.Templates.csproj"));
        string template = Path.Combine("tools", "sdk", "platform-templates", "content", "vitomir-platform-module");
        Assert.Contains($"""<PackageReference Include="Vitomir.Platform.Api" Version="{api}" />""", Read(template, "MyModule.csproj"));
        Assert.Contains($"\"platform\": \"{api}\"", Read(template, "module.json"));
        Assert.Contains($"""<PackageReference Include="Vitomir.Platform.Api" Version="{api}" />""",
                        Read("tools", "sdk", "platform", "tactical", "Vitomir.Modules.Tactical.csproj"));
        Assert.Contains($"\"platform\": \"{api}\"", Read("src", "Vitomir.Modules.Tactical", "module.json"));
    }

    static string? Repository()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "Vitomir.slnx")) && File.Exists(Path.Combine(dir.FullName, "tools", "sdk", "sdk.cs")))
                return dir.FullName;
        return null;
    }

    /// <summary>
    /// Pilot 1: the SDK's download made (tools/sdk, with its check: each sample built against its package alone, a module made
    /// from each template and built, and the platform's guard tried), the Classic sample's module folder added as a player adds one
    /// (code only when allowed) and its two buttons clicked on the bar: the vault, and the advancement screen; and the platform's
    /// sample, as the download builds it, passed by the program's module checker.
    /// </summary>
    [Fact]
    public async Task The_SDK_download_is_made_and_its_sample_s_buttons_open_the_vault_and_the_advancement_screen()
    {
        var (app, game) = ReplayBaselineTests.Needs();
        string? repository = Repository();
        Assert.SkipWhen(repository is null, "the repository's tools/sdk is not above the tests' folder");
        string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-sdk-{Guid.NewGuid():N}")).FullName;
        try
        {
            var make = new ProcessStartInfo("dotnet") { WorkingDirectory = repository, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "run", "tools/sdk/sdk.cs", "--", "--out", Path.Combine(work, "sdk"), "--check" }) make.ArgumentList.Add(a);
            using (var p = Process.Start(make)!)
            {
                var output = p.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
                var errors = p.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
                await p.WaitForExitAsync(TestContext.Current.CancellationToken);
                Assert.True(p.ExitCode == 0, await output + await errors);
                Assert.Contains("sdk: check: every sample and both templates built into a module folder, and the guard held", await output);
            }
            string name = $"Vitomir-SDK-{Vitomir.Platform.ReleaseVersion.Number}";
            Assert.True(File.Exists(Path.Combine(work, "sdk", name + ".zip")));
            string module = Path.Combine(work, "sdk", name, "Classic", "samples", "StatusBarButtons", "bin", "Release", "net10.0", "module");

            string user = Path.Combine(work, "user");
            var env = new Dictionary<string, string> { ["VITOMIR_USERDATA"] = user };
            var (added, addOutput) = ReplayBaselineTests.RunProgram(env, app, ["--game", "classic", "--developer", "--setup", "module-add", module, "--allow-code"]);
            Assert.True(added == 0, addOutput);
            foreach (var (pixel, said) in new[] { ("13,460", "sbxVault: open-vault: the vault open"), ("13,428", "sbxAdvance: open-advancement: the advancement screen open") })
            {
                var (code, output) = ReplayBaselineTests.RunWith(env, app, game, "--level", "P1_MON1", "--player", "--no-scripts", "--hud", "--size", "640x480",
                                                                 "--click", pixel, "--mute");
                Assert.True(code == 0, output);
                Assert.Contains("mods: statusbar-buttons 1.0.0: loaded (bin/StatusBarButtons.dll, built for the module SDK 1.0.0); 0 actions, 0 commands, 4 status bar buttons", output);
                Assert.Contains("interface: statusbar-buttons's button sbxVault added to the bar at 2, 10 (22 x 28, sbxVault.tga)", output);
                Assert.Contains($"is on the status bar", output);
                Assert.Contains(said, output);
            }

            // The platform's sample as the download built it, passed by the module checker as a modder runs it.
            string tactical = Path.Combine(work, "sdk", name, "Platform", "samples", "Tactical", "bin", "Release", "net10.0");
            var (checkedCode, checkedOutput) = ReplayBaselineTests.RunProgram(env, app, ["--check-modules", "--modules", tactical]);
            Assert.True(checkedCode == 0, checkedOutput);
            Assert.Contains("tactical 0.1.0: Tactical test module (rules, bin/Vitomir.Modules.Tactical.dll, platform API", checkedOutput);
            Assert.Contains("check-modules: all well", checkedOutput);
        }
        finally { try { Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}

/// <summary>
/// A player module's scripts in the game (1.2.0): a pack with a <c>module.json</c> and a <c>Codex</c> folder is added as any pack
/// is (scripts are not code that runs with the player's rights, so nothing is asked), and the game's scripts take its class over the
/// shipped ones; a module whose script reaches the network is refused when the game starts, by name, and the game does not start.
/// </summary>
public sealed class ModuleScriptsGameTests
{
    static string Pack(string under, string id, string cls, string java)
    {
        string dir = Directory.CreateDirectory(Path.Combine(under, id + "-pack")).FullName;
        File.WriteAllText(Path.Combine(dir, "module.json"),
            $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "game": "classic" }""");
        Directory.CreateDirectory(Path.Combine(dir, "Codex", "SP"));
        File.WriteAllText(Path.Combine(dir, "Codex", "SP", cls + ".java"), java);
        Directory.CreateDirectory(Path.Combine(dir, "Files", "Echo"));
        File.WriteAllText(Path.Combine(dir, "Files", "Echo", "said.txt"), "hello");
        return dir;
    }

    [Fact]
    public void A_module_s_script_runs_over_the_shipped_ones_and_one_that_reaches_the_network_stops_the_start()
    {
        var (app, game) = ReplayBaselineTests.Needs();
        string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-module-scripts-{Guid.NewGuid():N}")).FullName;
        try
        {
            var env = new Dictionary<string, string> { ["VITOMIR_USERDATA"] = Path.Combine(work, "user") };
            string[] run = ["--level", "P1_MON1", "--player", "--no-hud", "--size", "320x240", "--frames", "3", "--frame-ms", "33", "--mute"];

            var (added, addOutput) = ReplayBaselineTests.RunProgram(env, app, ["--game", "classic", "--developer", "--setup", "module-add",
                Pack(work, "echo", "ModEcho", "public class ModEcho { public static String said() { return \"echo\"; } }")]);
            Assert.True(added == 0, addOutput);
            Assert.Contains("it carries scripts (1 in its Codex folder), which run in Vitomir's script sandbox", addOutput);
            var (code, output) = ReplayBaselineTests.RunWith(env, app, game, run);
            Assert.True(code == 0, output);
            Assert.Contains("overlay: 1 class from the player modules' scripts over the shipped ones: ModEcho (echo: SP/ModEcho.java)", output);

            (added, addOutput) = ReplayBaselineTests.RunProgram(env, app, ["--game", "classic", "--developer", "--setup", "module-add",
                Pack(work, "netty", "ModNet", "public class ModNet { public static void run() throws Exception { new java.net.Socket(\"example.com\", 80); } }")]);
            Assert.True(added == 0, addOutput);
            (code, output) = ReplayBaselineTests.RunWith(env, app, game, run);
            Assert.Equal(2, code);
            Assert.Contains("scripts: a player module's scripts reach beyond what a script may, so they are not run: netty: ModNet uses java.net.Socket (the network)", output);
        }
        finally { try { Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
