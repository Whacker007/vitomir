// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using System.Text;
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// A player module's code (1.2.0, the module SDK), as the manifest, the checks and the import see it (the game's side is
/// <c>ModsReplayTests</c>, end to end): <c>code</c> and <c>provides</c> read strictly; a binding to an action a module provides
/// accepted, and one nobody provides refused; the import taking <c>bin\</c>'s assemblies, refusing Harmony and an assembly the
/// manifest names but the pack has not; the code's files in the content hash; a code module a rules module; code taken only when
/// asked for. And a module's own saves folder and chronicle: bounded names, one folder a module, one of each a game.
/// </summary>
public sealed class PlayerModuleCodeTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("vitomir-module-code-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    const string Code = "\"code\": { \"assembly\": \"bin/MyMod.dll\", \"type\": \"MyMod.Mod\", \"sdk\": \"1.0.0\" }";
    const string Provides = "\"provides\": { \"actions\": { \"open-stash\": { \"words\": \"opens the stash\", \"rules\": true } } }";

    static PlayerModuleManifest? Read(string body, List<string> problems) =>
        PlayerModuleManifest.Parse("{ \"id\": \"my-mod\", \"name\": \"My mod\", \"version\": \"1.0.0\", \"game\": \"classic\"" + body + " }", "module.json", problems);

    [Fact]
    public void Code_and_the_actions_it_provides_are_read_and_written_back()
    {
        var problems = new List<string>();
        var m = Read($", {Code}, {Provides}, \"actions\": {{ \"sbStash\": \"open-stash\" }}", problems);
        Assert.Empty(problems);
        Assert.Equal(new ModuleCode("bin/MyMod.dll", "MyMod.Mod", new(1, 0, 0)), m!.Code);
        var stash = Assert.Single(m.Provides).Value;
        Assert.Equal(("open-stash", "opens the stash", true, "my-mod"), (stash.Name, stash.Words, stash.Rules, stash.Provider));
        var again = PlayerModuleManifest.Parse(m.ToJson(), "module.json", problems);
        Assert.Empty(problems);
        Assert.Equal(m.Code, again!.Code);
        Assert.Equal("opens the stash", again.Provides["open-stash"].Words);
    }

    [Theory]
    [InlineData("\"code\": { \"assembly\": \"MyMod.dll\", \"type\": \"MyMod.Mod\", \"sdk\": \"1.0.0\" }", "must be a .dll in the module's bin/ folder")]
    [InlineData("\"code\": { \"assembly\": \"bin/../x.dll\", \"type\": \"MyMod.Mod\", \"sdk\": \"1.0.0\" }", "no '..'")]
    [InlineData("\"code\": { \"assembly\": \"bin/MyMod.dll\", \"type\": \"My Mod\", \"sdk\": \"1.0.0\" }", "is not a type's full name")]
    [InlineData("\"code\": { \"assembly\": \"bin/MyMod.dll\", \"type\": \"MyMod.Mod\" }", "'sdk' is missing")]
    [InlineData("\"code\": { \"assembly\": \"bin/MyMod.dll\", \"type\": \"MyMod.Mod\", \"sdk\": \"one\" }", "the SDK version it was built for")]
    [InlineData("\"provides\": { \"actions\": { \"open-stash\": { \"words\": \"x\" } } }", "actions are provided by a module's code")]
    [InlineData(Code + ", \"provides\": { \"actions\": { \"open-vault\": { \"words\": \"x\" } } }", "is one of Vitomir's own actions")]
    [InlineData(Code + ", \"provides\": { \"actions\": { \"Open Stash\": { \"words\": \"x\" } } }", "lower-case letters")]
    [InlineData(Code + ", \"provides\": { \"actions\": { \"open-stash\": { \"rules\": true } } }", "needs its \"words\"")]
    public void A_wrong_code_or_provides_is_named(string body, string said)
    {
        var problems = new List<string>();
        Assert.Null(Read(", " + body, problems));
        Assert.Contains(problems, p => p.Contains(said, StringComparison.Ordinal));
    }

    [Fact]
    public void A_binding_to_a_provided_action_takes_effect_and_makes_rules_as_declared()
    {
        var provided = new Dictionary<string, InterfaceAction>(StringComparer.OrdinalIgnoreCase)
        {
            ["open-stash"] = new("open-stash", "opens the stash", Rules: true) { Provider = "my-mod" },
        };
        var binds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["sbStash"] = "open-stash" };
        Assert.Empty(InterfaceActions.Effective(binds));                              // nobody provides it: no binding
        Assert.Equal("open-stash", InterfaceActions.Effective(binds, provided)["sbStash"].Name);
        Assert.True(InterfaceActions.ChangeRules(binds, provided));
        Assert.Same(InterfaceActions.Find("open-vault"), InterfaceActions.Find("open-vault", provided));   // Vitomir's own first
    }

    string Pack(string name, string manifest, params (string Path, byte[] Data)[] files)
    {
        string dir = Path.Combine(root, "packs", name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "module.json"), manifest);
        foreach (var (path, data) in files)
        {
            string to = Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.WriteAllBytes(to, data);
        }
        return dir;
    }

    static string Manifest(string id) => $"{{ \"id\": \"{id}\", \"name\": \"{id}\", \"version\": \"1.0.0\", \"game\": \"classic\", {Code}, {Provides} }}";

    ModuleImportReport Import(string pack, bool allowCode = true) =>
        PlayerModuleImport.Run(pack, Path.Combine(root, "store"), new ModuleImportOptions { AllowCode = allowCode }, TestContext.Current.CancellationToken);

    [Fact]
    public void The_import_takes_the_code_files_and_hashes_them_and_leaves_programs_out()
    {
        byte[] dll = Encoding.ASCII.GetBytes("MZ not really an assembly");
        var report = Import(Pack("my-mod", Manifest("my-mod"),
            ("bin/MyMod.dll", dll), ("bin/MyMod.pdb", [1, 2]), ("bin/Helper.dll", [3]), ("bin/tool.exe", [4]), ("Data/ui/sb.tga", [5]), ("readme.txt", [6])));
        Assert.True(report.Module is not null, report.Refusal);
        var m = report.Module!;
        Assert.Equal(["bin/Helper.dll", "bin/MyMod.dll", "bin/MyMod.pdb"], m.Record.Code.Select(c => c.Path));
        Assert.True(File.Exists(Path.Combine(m.Folder, "bin", "MyMod.dll")));
        Assert.False(File.Exists(Path.Combine(m.Folder, "bin", "tool.exe")));
        Assert.Contains(report.LeftOut, l => l.Path.EndsWith("tool.exe", StringComparison.Ordinal) && l.Class == "program");
        Assert.Contains(report.Notes, n => n.Contains("it carries code (bin/MyMod.dll, built for the module SDK 1.0.0)", StringComparison.Ordinal));
        Assert.True(m.Rules);                                                   // code can change anything
        Assert.True(m.Layer.Rules);
        Assert.Equal(m.Manifest.Code, m.Layer.Code);
        Assert.Equal(m.Folder, m.Layer.ModuleFolder);
        // The code is part of what the module is: other code, another content hash.
        Assert.NotEqual(PlayerModule.ContentHashOf(m.Record.Files, m.Record.Archives), m.Record.ContentHash);
        Assert.Equal(PlayerModule.ContentHashOf(m.Record.Files, m.Record.Archives, m.Record.Code), m.Record.ContentHash);
    }

    [Fact]
    public void A_module_bringing_harmony_or_missing_its_assembly_is_refused()
    {
        var harmony = Import(Pack("patcher", Manifest("patcher"), ("bin/MyMod.dll", [1]), ("bin/0Harmony.dll", [2])));
        Assert.Null(harmony.Module);
        Assert.Contains("its own copy of Harmony", harmony.Refusal);
        var missing = Import(Pack("hollow", Manifest("hollow"), ("bin/Other.dll", [1])));
        Assert.Null(missing.Module);
        Assert.Contains("names the assembly bin/MyMod.dll, which it does not have", missing.Refusal);
    }

    [Fact]
    public void A_module_of_code_alone_is_taken()
    {
        var report = Import(Pack("code-only", Manifest("code-only"), ("bin/MyMod.dll", [1])));
        Assert.True(report.Module is not null, report.Refusal);
        Assert.Single(report.Module!.Record.Code);
        Assert.True(Directory.Exists(report.Module.DataFolder));           // the game layers its Data folder, empty or not
    }

    [Fact]
    public void Code_is_taken_only_when_asked_for_and_nothing_is_written_before()
    {
        string pack = Pack("asked", Manifest("asked"), ("bin/MyMod.dll", [1]));
        var refused = Import(pack, allowCode: false);
        Assert.Null(refused.Module);
        Assert.Equal(ModuleRefusal.CarriesCode, refused.Reason);
        Assert.Equal("it carries code (bin/MyMod.dll, built for the module SDK 1.0.0), which runs with your rights on this PC: "
                     + "add it with --allow-code if you trust where it came from", refused.Refusal);
        Assert.Equal("asked", refused.Asking!.Id);
        Assert.False(Directory.Exists(Path.Combine(root, "store", "asked")));
        Assert.NotNull(Import(pack).Module);
    }

    [Fact]
    public void A_saves_folder_and_a_chronicle_are_read_and_written_back()
    {
        var problems = new List<string>();
        var m = Read(", \"saves\": \"AoR_Saves\", \"chronicle\": \"aor_sp\"", problems);
        Assert.Empty(problems);
        Assert.Equal(("AoR_Saves", "aor_sp", "chronicles/aor_sp.nsc"), (m!.Saves, m.Chronicle, m.ChroniclePath));
        var again = PlayerModuleManifest.Parse(m.ToJson(), "module.json", problems);
        Assert.Empty(problems);
        Assert.Equal(("AoR_Saves", "aor_sp"), (again!.Saves, again.Chronicle));
        Assert.Null(Read("", problems)!.Saves);
    }

    [Fact]
    public void The_storyteller_hide_list_is_read_checked_and_written_back()
    {
        // A module's own lines for the Storyteller's object list (since 2.0.1): names, patterns and a leading "!".
        var problems = new List<string>();
        var m = Read(", \"storytellerHide\": [ \"Claw_*\", \"!Claw_dragon\", \"testDummy\", \"@carried\" ]", problems);
        Assert.Empty(problems);
        Assert.Equal(["Claw_*", "!Claw_dragon", "testDummy", "@carried"], m!.StorytellerHide);
        var again = PlayerModuleManifest.Parse(m.ToJson(), "module.json", problems);
        Assert.Empty(problems);
        Assert.Equal(m.StorytellerHide, again!.StorytellerHide);
        Assert.Empty(Read("", problems)!.StorytellerHide);
        Assert.DoesNotContain("storytellerHide", Read("", problems)!.ToJson());

        // A line that is no name, a space in one, and a number: each named, the module refused.
        problems.Clear();
        Assert.Null(Read(", \"storytellerHide\": [ \"two words\", \"\", 7 ]", problems));
        Assert.Contains(problems, p => p.Contains("'two words' is not a name or a pattern"));
        Assert.Contains(problems, p => p.Contains("an empty line"));
        Assert.Contains(problems, p => p.Contains("holds templates' names and patterns"));
    }

    [Theory]
    [InlineData("\"saves\": \"\"", "'saves' is empty")]
    [InlineData("\"saves\": \"A123456789012345678901234567890123\"", "longer than 32 characters")]
    [InlineData("\"saves\": \"9lives\"", "starting with a letter")]
    [InlineData("\"saves\": \"my saves\"", "letters, digits, '_' and '-' only")]
    [InlineData("\"saves\": \"..\\\\x\"", "letters, digits, '_' and '-' only")]
    [InlineData("\"saves\": \"com1\"", "one of Windows' reserved names")]
    [InlineData("\"saves\": \"NUL\"", "one of Windows' reserved names")]
    [InlineData("\"saves\": \"saves\"", "the base game's own saves folder")]
    [InlineData("\"saves\": \"SAVEGAMES\"", "the base game's own saves folder")]
    [InlineData("\"saves\": 3", "'saves' must be a string")]
    [InlineData("\"chronicle\": \"chronicles/aor_sp.nsc\"", "is not a chronicle's name")]
    public void A_wrong_saves_folder_or_chronicle_is_named(string body, string said)
    {
        var problems = new List<string>();
        Assert.Null(Read(", " + body, problems));
        Assert.Contains(problems, p => p.Contains(said, StringComparison.Ordinal));
    }

    static string DataManifest(string id, string extra) => $"{{ \"id\": \"{id}\", \"name\": \"{id}\", \"version\": \"1.0.0\", \"game\": \"classic\"{extra} }}";

    [Fact]
    public void No_two_modules_keep_their_saves_in_one_folder_nor_two_on_choose_one_each()
    {
        var first = Import(Pack("first", DataManifest("first", ", \"saves\": \"Mod_Saves\", \"chronicle\": \"first_sp\""), ("Data/ui/a.tga", [1])));
        Assert.True(first.Module is not null, first.Refusal);
        var same = Import(Pack("second", DataManifest("second", ", \"saves\": \"mod_saves\""), ("Data/ui/b.tga", [2])));
        Assert.Null(same.Module);
        Assert.Equal("its saves folder mod_saves is the module first's already: each module keeps its saves in a folder of its own", same.Refusal);
        // The same module again (an update) keeps its own folder.
        Assert.NotNull(Import(Pack("first", DataManifest("first", ", \"saves\": \"Mod_Saves\""), ("Data/ui/a.tga", [1]))).Module);

        var other = Import(Pack("third", DataManifest("third", ", \"saves\": \"Other_Saves\", \"chronicle\": \"third_sp\""), ("Data/ui/c.tga", [3])));
        Assert.True(other.Module is not null, other.Refusal);
        var problems = PlayerModuleChecks.Run(null, [PlayerModule.Open(Path.Combine(root, "store", "first"), [])!, other.Module!], TestContext.Current.CancellationToken);
        var saves = Assert.Single(problems, p => p.Kind == "saves");
        Assert.Equal((ProblemLevel.Error, "third"), (saves.Level, saves.Module));
        Assert.Contains("first (saves in Mod_Saves) and third (saves in Other_Saves) each keep their saves in a folder of their own; a game keeps one", saves.Text);
        // The update above left out its chronicle: only third chooses one now, so that is no problem (and with no base game at hand, its file is not looked for).
        Assert.DoesNotContain(problems, p => p.Kind == "chronicle");
    }

    [Fact]
    public void A_module_s_scripts_and_their_files_are_taken_without_asking_and_make_it_a_rules_module()
    {
        byte[] java = Encoding.ASCII.GetBytes("public class ModEcho { }");
        var report = Import(Pack("scripted", DataManifest("scripted", ""),
            ("Codex/SP/ModEcho.java", java), ("Codex/ModLoose.class", [0xCA, 0xFE]), ("Codex/deep/er/ModDeep.java", [1]), ("Codex/notes.txt", [2]),
            ("Codex/bad name.java", [3]), ("Files/AoR/Config/config.txt", [4]), ("Files/AoR/AoR.nob", [5]), ("Files/tool.exe", [6]), ("Files/Lib.class", [7])),
            allowCode: false);
        Assert.True(report.Module is not null, report.Refusal);
        var m = report.Module!;
        Assert.True(m.Scripts);
        Assert.True(m.Rules);
        Assert.True(m.Layer.Scripts);
        Assert.Equal(["Codex/ModLoose.class", "Codex/SP/ModEcho.java", "Files/AoR/AoR.nob", "Files/AoR/Config/config.txt"],
                     m.Record.Code.Select(c => c.Path).Order(StringComparer.Ordinal));
        Assert.True(File.Exists(Path.Combine(m.Folder, "Codex", "SP", "ModEcho.java")));
        Assert.True(File.Exists(Path.Combine(m.Folder, "Files", "AoR", "Config", "config.txt")));
        Assert.Equal(["Codex/bad name.java", "Codex/deep/er/ModDeep.java", "Codex/notes.txt", "Files/Lib.class", "Files/tool.exe"],
                     m.Record.LeftOut.Select(l => l.Path[(l.Path.IndexOf("scripted/", StringComparison.Ordinal) is var at and >= 0 ? at + "scripted/".Length : 0)..])
                                     .Order(StringComparer.Ordinal));
        Assert.Contains(report.Notes, n => n.StartsWith("it carries scripts (2 in its Codex folder), which run in Vitomir's script sandbox", StringComparison.Ordinal));

        // A script changed changes the module's hash; a module without its scripts any more loses its Codex folder.
        string before = m.Record.ContentHash;
        Directory.Delete(Path.Combine(root, "packs", "scripted"), recursive: true);
        var changed = Import(Pack("scripted", DataManifest("scripted", ""), ("Codex/SP/ModEcho.java", Encoding.ASCII.GetBytes("public class ModEcho { int x; }")),
                                  ("Data/ui/a.tga", [1])), allowCode: false).Module!;
        Assert.NotEqual(before, changed.Record.ContentHash);
        Directory.Delete(Path.Combine(root, "packs", "scripted"), recursive: true);
        var plain = Import(Pack("scripted", DataManifest("scripted", ""), ("Data/ui/a.tga", [1])), allowCode: false).Module!;
        Assert.False(plain.Scripts);
        Assert.False(Directory.Exists(Path.Combine(plain.Folder, "Codex")));
        Assert.False(Directory.Exists(Path.Combine(plain.Folder, "Files")));
    }

    /// <summary>A bare pack (no module.json): its files, a <c>.nob</c> given as its entries.</summary>
    string Bare(string name, params (string Path, object Data)[] files)
    {
        string dir = Path.Combine(root, "packs", name);
        foreach (var (path, data) in files)
        {
            string to = Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (data is byte[] bytes) { File.WriteAllBytes(to, bytes); continue; }
            using var zip = ZipFile.Open(to, ZipArchiveMode.Create);
            foreach (var (entry, content) in ((string, byte[])[])data)
            {
                using var w = zip.CreateEntry(entry, CompressionLevel.NoCompression).Open();
                w.Write(content);
            }
        }
        return dir;
    }

    [Fact]
    public void A_1_1_pack_s_Codex_folder_and_Codex_nob_are_its_scripts()
    {
        // A Codex folder laid out as 1.1's, beside its data.
        var folder = Import(Bare("old-style", ("ui/a.tga", new byte[] { 1 }), ("Codex/ModTrap.class", new byte[] { 0xCA, 0xFE }),
                                 ("Codex/SP/ModScene.java", Encoding.ASCII.GetBytes("public class ModScene { }")), ("Codex/notes.txt", new byte[] { 2 })),
                            allowCode: false);
        Assert.True(folder.Module is not null, folder.Refusal);
        Assert.True(folder.Module!.Scripts);
        Assert.Equal(["Codex/ModTrap.class", "Codex/SP/ModScene.java"], folder.Module.Record.Code.Select(c => c.Path).Order(StringComparer.Ordinal));
        Assert.Contains(folder.LeftOut, l => l.Path.EndsWith("Codex/notes.txt", StringComparison.Ordinal) && l.Class == "code");
        Assert.Contains(folder.Notes, n => n.StartsWith("it carries scripts (1.1's, its Codex folder)", StringComparison.Ordinal));

        // A Codex.nob of compiled classes: they are taken out into the module's Codex folder; an archive in it, and a program, are left out.
        var nob = Import(Bare("old-nob", ("ui/a.tga", new byte[] { 1 }),
                              ("Codex.nob", new (string, byte[])[] { ("ModOne.class", [0xCA, 0xFE, 1]), ("System/CodexPlayer.class", [0xCA, 0xFE, 2]),
                                                                     ("Codex.zip", [3]), ("javac.exe", [4]) })),
                         allowCode: false);
        Assert.True(nob.Module is not null, nob.Refusal);
        var m = nob.Module!;
        Assert.Equal(["Codex/ModOne.class", "Codex/System/CodexPlayer.class"], m.Record.Code.Select(c => c.Path).Order(StringComparer.Ordinal));
        Assert.Equal([0xCA, 0xFE, 2], File.ReadAllBytes(Path.Combine(m.Folder, "Codex", "System", "CodexPlayer.class")));
        Assert.False(File.Exists(Path.Combine(m.Folder, "Codex.nob")));
        Assert.Contains(nob.LeftOut, l => l.Path.EndsWith("Codex.nob/Codex.zip", StringComparison.Ordinal) && l.Why.Contains("which 1.1 does not search", StringComparison.Ordinal));
        Assert.Contains(nob.LeftOut, l => l.Path.EndsWith("Codex.nob/javac.exe", StringComparison.Ordinal) && l.Class == "program");
        Assert.DoesNotContain(m.Record.Archives, a => a.Path.Equals("Codex.nob", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Age_of_Redemption_is_recognised_its_rules_go_where_its_scripts_read_them_and_its_programs_are_left_out()
    {
        var report = Import(Bare("cab",
            ("AoR.nob", new (string, byte[])[] { ("Chronicles/aor_sp.nsc", [1]), ("ui/aor.tga", [2]) }),
            ("Codex.nob", new (string, byte[])[] { ("AoRSystem.class", [0xCA, 0xFE]), ("Codex.zip", [3]) }),
            ("config.txt", Encoding.ASCII.GetBytes("{sysaor_loot: False}")), ("config_bosses.txt", new byte[] { 4 }),
            ("ammoOverhaul_weapons.txt", new byte[] { 5 }), ("recipes_craftables.txt", new byte[] { 6 }), ("global_0.txt", new byte[] { 7 }),
            ("AnimeValues.txt", new byte[] { 8 }), ("README.txt", new byte[] { 9 }), ("Josef_12_1_503_N.mp3", new byte[] { 12 }),
            ("Josef_12_1_503_N.nlp", new byte[] { 13 }),
            ("Vampire_aor.exe", new byte[] { 10 }), ("AgeOfRedemptionConfig.exe", new byte[] { 11 })), allowCode: false);
        Assert.True(report.Module is not null, report.Refusal);
        var m = report.Module!;
        Assert.Equal(("age-of-redemption", "Age of Redemption", "AoR_Saves", "aor_sp"), (m.Id, m.Manifest.Name, m.Manifest.Saves, m.Manifest.Chronicle));
        Assert.Equal(new Vitomir.Platform.Modules.ModuleVersion(0, 0, 0), m.Manifest.Version);     // not a build it knows by its Codex.nob
        Assert.Contains(report.Notes, n => n.StartsWith("Age of Redemption: its data (AoR.nob) and its scripts", StringComparison.Ordinal));
        Assert.Contains(m.Record.Archives, a => a.Path == "AoR.nob");
        Assert.Equal(["Codex/AoRSystem.class", "Files/AoR/AoR.nob", "Files/AoR/Config/Animations/global_0.txt", "Files/AoR/Config/ammoOverhaul_weapons.txt",
                      "Files/AoR/Config/config.txt", "Files/AoR/Config/config_bosses.txt", "Files/AoR/Config/recipes_craftables.txt"],
                     m.Record.Code.Select(c => c.Path).Order(StringComparer.Ordinal));
        Assert.Equal("{sysaor_loot: False}", File.ReadAllText(Path.Combine(m.Folder, "Files", "AoR", "Config", "config.txt")));
        Assert.Contains(report.LeftOut, l => l.Path.EndsWith("Vampire_aor.exe", StringComparison.Ordinal) && l.Why.Contains("AoR_Saves", StringComparison.Ordinal));
        Assert.Contains(report.LeftOut, l => l.Path.EndsWith("AgeOfRedemptionConfig.exe", StringComparison.Ordinal) && l.Why.Contains("settings program", StringComparison.Ordinal));
        // Its dialogue lines go where its installer puts them, the game's Sounds\Dialog.
        Assert.Contains(m.Record.Files, f => f.Path == "sounds/dialog/Josef_12_1_503_N.mp3");
        Assert.Contains(m.Record.Files, f => f.Path == "sounds/dialog/Josef_12_1_503_N.nlp");
        Assert.True(File.Exists(Path.Combine(m.Folder, PlayerModule.DocumentsFolderName, "README.txt")));
        Assert.True(File.Exists(Path.Combine(m.Folder, PlayerModule.DocumentsFolderName, "AnimeValues.txt")));
    }
}
