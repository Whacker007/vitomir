// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **A player module's code, end to end** (1.2.0, the module SDK): the tests' mod (<c>Vitomir.Classic.Sdk.TestMod</c>, built as a
/// modder builds one) imported as a modder ships it — a <c>module.json</c> with its <c>code</c> and <c>provides</c>, its assembly in
/// <c>bin\</c> — and loaded by the game beside a recorded run (<c>VITOMIR_EXTRA_MODULE</c>, which leaves the game's identity as it
/// was). Its handlers listen to every event and change nothing, so **the replay must match the recording frame for frame**: the
/// hooks into the game do nothing to the base game. And it must have heard the run: started, its levels, its ticks, ended.
/// </summary>
public class ModsReplayTests
{
    /// <summary>The test mod's assembly, built beside this test project (<c>src/Vitomir.Classic.Sdk.TestMod/bin/&lt;config&gt;/&lt;tfm&gt;/</c>).</summary>
    internal static string TestModAssembly()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var src = dir.Parent!.Parent!.Parent!.Parent!.FullName;
        string dll = Path.Combine(src, "Vitomir.Classic.Sdk.TestMod", "bin", dir.Parent!.Name, dir.Name, "Vitomir.Classic.Sdk.TestMod.dll");
        Assert.True(File.Exists(dll), $"the test mod is not built: {dll}");
        return dll;
    }

    /// <summary>The test mod laid out as a modder ships it, in a folder of its own under <paramref name="under"/>.</summary>
    internal static string Pack(string under, string? extraFields = null)
    {
        string pack = Directory.CreateDirectory(Path.Combine(under, "testmod-pack")).FullName;
        Directory.CreateDirectory(Path.Combine(pack, "bin"));
        File.Copy(TestModAssembly(), Path.Combine(pack, "bin", "Vitomir.Classic.Sdk.TestMod.dll"));
        File.WriteAllText(Path.Combine(pack, PlayerModuleManifest.FileName), """
            {
              "id": "testmod",
              "name": "The tests' mod",
              "version": "1.0.0",
              "game": "classic",
              "code": { "assembly": "bin/Vitomir.Classic.Sdk.TestMod.dll", "type": "Vitomir.Classic.Sdk.TestMod.Mod", "sdk": "1.0.0" },
              "provides": { "actions": { "test-ping": { "words": "answers pong", "rules": false } } }EXTRA
            }
            """.Replace("EXTRA", extraFields is null ? "" : ",\n  " + extraFields, StringComparison.Ordinal));
        return pack;
    }

    [Theory]
    [InlineData("mon1-opening.tape")]
    [InlineData("smithy-shop-travel.tape")]   // a journey: a second level loaded
    public void A_replay_with_a_modules_code_listening_matches_the_recording_and_the_code_heard_the_run(string name)
    {
        var (app, game) = ReplayBaselineTests.Needs();
        string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-mods-{Guid.NewGuid():N}")).FullName;
        try
        {
            var report = PlayerModuleImport.Run(Pack(work), Path.Combine(work, "store"), new ModuleImportOptions { AllowCode = true }, TestContext.Current.CancellationToken);
            Assert.True(report.Module is not null, report.Refusal);
            Assert.Contains(report.Notes, n => n.Contains("it carries code", StringComparison.Ordinal));
            Assert.True(File.Exists(Path.Combine(report.Module!.Folder, "bin", "Vitomir.Classic.Sdk.TestMod.dll")));
            Assert.Single(report.Module.Record.Code);

            string tape = Path.Combine(work, name);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Replays", name), tape);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Replays", name + ".digest"), tape + ".digest");
            Assert.SkipWhen(ReplayBaselineTests.RecordedOn(tape + ".digest") != System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier,
                "the tape's digest was recorded on another platform (the base replays' own test covers it there)");
            var (code, output) = ReplayBaselineTests.RunWith(new() { ["VITOMIR_EXTRA_MODULE"] = report.Module.Folder }, app, game, "--replay-check", tape);
            Assert.True(code == 0 && output.Contains("replay-check: the same"), ReplayBaselineTests.Checked(output) + "\n" + Mods(output));
            Assert.Contains("mods: testmod 1.0.0: loaded", output);
            Assert.Contains("mod testmod: loaded on the module SDK 1.0.0", output);
            Assert.Contains("mod testmod: run started in ", output);
            var ended = output.Split('\n').Single(l => l.Contains("mod testmod: run ended:", StringComparison.Ordinal));
            Assert.Contains("runs 1", ended);
            Assert.DoesNotContain("ticks 0", ended);
            if (name.StartsWith("smithy", StringComparison.Ordinal)) Assert.Contains("levels 2", ended);   // the smithy, then Old Town
        }
        finally { try { Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// The way a player has it: the module added with the setup (<c>module-add</c>), on in the game's list, a game started, and its
    /// console command run (<c>--console-run</c>): the module's code loaded, told of the run and its level, its command answered
    /// with the words after its name, and told the run ended.
    /// </summary>
    [Fact]
    public void An_added_module_of_code_runs_in_the_game_and_answers_its_console_command()
    {
        var (app, game) = ReplayBaselineTests.Needs();
        string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-mods-{Guid.NewGuid():N}")).FullName;
        try
        {
            string user = Path.Combine(work, "user");
            var env = new Dictionary<string, string> { ["VITOMIR_USERDATA"] = user };
            // Not without being asked: code runs with the player's rights.
            var (refused, refusedOutput) = ReplayBaselineTests.RunProgram(env, app, ["--game", "classic", "--developer", "--setup", "module-add", Pack(work)]);
            Assert.True(refused != 0, refusedOutput);
            Assert.Contains("add it with --allow-code if you trust where it came from", refusedOutput);
            Assert.False(Directory.Exists(Path.Combine(user, "PlayerModules", "testmod")));
            var (added, addOutput) = ReplayBaselineTests.RunProgram(env, app, ["--game", "classic", "--developer", "--setup", "module-add", Path.Combine(work, "testmod-pack"), "--allow-code"]);
            Assert.True(added == 0, addOutput);
            Assert.Contains("it carries code", addOutput);
            var (code, output) = ReplayBaselineTests.RunWith(env, app, game, "--level", "P1_MON1", "--scene", "MON1_8_2", "--player", "--size", "320x240",
                                                              "--frames", "30", "--frame-ms", "33", "--console-run", "test-ping hello there");
            Assert.True(code == 0, Mods(output));
            Assert.Contains("mods: testmod 1.0.0: loaded", output);
            Assert.Contains("mod testmod: level P1_MON1, steered Christof", output);
            Assert.Matches(@"console: pong \(\d+ things, hello there\)", output);
            Assert.Contains("mod testmod: run ended: runs 1, levels 1, ticks", output);
        }
        finally { try { Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// **A module's own saves folder and its block in a save** (the SDK's save data): a module whose <c>module.json</c> says
    /// <c>"saves": "TestMod_Saves"</c> keeps the game's saves there, beside the player's <c>Saves</c> (which is not touched); a save holds
    /// its block (<c>modules/testmod.jsonc</c>), and the load gives it back to the module's code before its run starts.
    /// </summary>
    [Fact]
    public void A_module_keeps_its_saves_in_its_own_folder_and_its_block_comes_back_on_a_load()
    {
        var (app, game) = ReplayBaselineTests.Needs();
        string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"vitomir-mods-{Guid.NewGuid():N}")).FullName;
        try
        {
            string user = Path.Combine(work, "user");
            var env = new Dictionary<string, string> { ["VITOMIR_USERDATA"] = user };
            var (added, addOutput) = ReplayBaselineTests.RunProgram(env, app,
                ["--game", "classic", "--developer", "--setup", "module-add", Pack(work, "\"saves\": \"TestMod_Saves\""), "--allow-code"]);
            Assert.True(added == 0, addOutput);
            var (saved, saveOutput) = ReplayBaselineTests.RunWith(env, app, game, "--level", "P1_MON1", "--scene", "MON1_8_2", "--player", "--size", "320x240",
                                                                   "--frames", "20", "--frame-ms", "33", "--save", "modtest");
            Assert.True(saved == 0, Mods(saveOutput));
            Assert.Contains("player module: testmod keeps its saves in ", saveOutput);
            string gameFolder = Path.Combine(user, "Modules", "classic");                  // the game's own folder in the user data
            string file = Path.Combine(gameFolder, "TestMod_Saves", "modtest.vsave");
            Assert.True(File.Exists(file), saveOutput);
            Assert.False(File.Exists(Path.Combine(gameFolder, "Saves", "modtest.vsave")));
            var block = Vitomir.Engine.Save.SaveArchive.Read(file).Modules["testmod"];
            Assert.Equal((2, "1.0.0", "runs=1;levels=1"), (block.Version, block.Module, block.Data));

            var (loadedCode, loadOutput) = ReplayBaselineTests.RunWith(env, app, game, "--load", "modtest", "--size", "320x240", "--frames", "10", "--frame-ms", "33");
            Assert.True(loadedCode == 0, Mods(loadOutput));
            Assert.Contains("mods: testmod: its block in the save given back (version 2, 15 characters, written by 1.0.0)", loadOutput);
            Assert.Contains("mod testmod: block given back: version 2: runs=1;levels=1", loadOutput);
            Assert.True(loadOutput.IndexOf("block given back: version 2", StringComparison.Ordinal) < loadOutput.IndexOf("mod testmod: run started in ", StringComparison.Ordinal),
                        "the block is given back before the run starts");
        }
        finally { try { Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    static string Mods(string output) => string.Join('\n', output.Split('\n').Where(l => l.Contains("mod", StringComparison.Ordinal)));
}
