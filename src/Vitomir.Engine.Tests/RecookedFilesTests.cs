// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using Vitomir.Engine.Vfs;
using Vitomir.Formats;
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **The recooked base game as the game reads it** (ours, <see cref="Recooked"/>): its text read as the original's files, over the
/// archives; a change to it read; a module's single template's text over it, the rest kept and in order; a module's original binary
/// read whole as ever; a scene with a thing taken out, its references to the things after it kept; and a folder with no marker
/// passed over.
/// </summary>
public sealed class RecookedFilesTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), $"vitomir-recooked-{Guid.NewGuid():n}");
    static readonly string? Game = GameFiles.Locate();

    public RecookedFilesTests() => Directory.CreateDirectory(root);
    public void Dispose() { try { Directory.Delete(root, recursive: true); } catch (IOException) { } }

    string Made()
    {
        Assert.SkipWhen(Game is null, "game install not found (set VTMR_GAME_DIR to the folder holding Resource.nob)");
        string to = Path.Combine(root, Recooked.FolderName);
        var r = Recooked.Make(Game!, to, "test");
        Assert.Equal((4, 2619, 291, 174, 24), (r.TemplateFiles, r.Templates, r.Scenes, r.Paths, r.TextFiles));
        return to;
    }

    /// <summary>The game as the original's files alone: no recooked folder, even when the imported data has one beside it.</summary>
    GameFiles Original(IReadOnlyList<PlayerModuleLayer>? modules = null) => new(Game!, modules: modules, recookedFolder: Path.Combine(root, "none"));

    static NotFile Templates(GameFiles files, string which = "darkAges") => NotFile.Read(files.Read($"misc/Templates/{which}.not"), which);

    PlayerModuleLayer Module(string id, params (string Path, byte[] Data)[] files)
    {
        string data = Path.Combine(root, "modules", id, "Data");
        foreach (var (path, bytes) in files)
        {
            string full = Path.Combine(data, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }
        return new PlayerModuleLayer(id, "1.0.0", new string(id[0], 64), PackKinds.World, data, []);
    }

    [Fact]
    public void The_recooked_text_is_read_as_the_original_files()
    {
        string rc = Made();
        using var original = Original();
        using var recooked = new GameFiles(Game!, recookedFolder: rc);
        Assert.Null(original.RecookedFolder);
        Assert.Equal(rc, recooked.RecookedFolder);
        foreach (var which in new[] { "Global", "darkAges", "modernDay", "Multiplayer" })
        {
            var (a, b) = (Templates(original, which), Templates(recooked, which));
            Assert.Equal(a.Templates.Select(t => t.Name), b.Templates.Select(t => t.Name));
            for (int i = 0; i < a.Templates.Length; i++)
                Assert.Equal(a.Templates[i].Tags.Select(TagTable.Meaningful).Select(Convert.ToHexString), b.Templates[i].Tags.Select(t => Convert.ToHexString(t.Raw)));
        }
        var scene = NsdScene.Read(recooked.Read("scenes/P1_HAVN.nsd"));
        Assert.Equal(NsdScene.Read(original.Read("scenes/P1_HAVN.nsd")).Things.Length, scene.Things.Length);
        Assert.Equal(NcpCameraPath.Read(original.Read("paths/intro.ncp")).Keyframes.Length, NcpCameraPath.Read(recooked.Read("paths/intro.ncp")).Keyframes.Length);
    }

    [Fact]
    public void A_change_to_a_template_s_text_is_read_and_a_module_s_template_goes_over_it_alone()
    {
        string rc = Made();
        string boss = Path.Combine(rc, "misc", "Templates", "darkAges", "NosferatuBoss.txt");
        var text = File.ReadAllText(boss, Encoding.Latin1).Replace("ACTOR_HEALTH = 200", "ACTOR_HEALTH = 250");
        File.WriteAllText(boss, text, Encoding.Latin1);
        using (var files = new GameFiles(Game!, recookedFolder: rc))
            Assert.Equal(250u, Templates(files).ByName["NosferatuBoss"].Tag(TagTable.Of("ACTOR_HEALTH")!.Id)!.Value.AsUInt());

        // A module that carries one template's text: that one is the module's, every other the recooked one's, the order kept.
        var module = Module("bossmod", ("misc/Templates/darkAges/NosferatuBoss.txt", Encoding.Latin1.GetBytes(
            "PARENT = Nosferatu_DA\r\nACTOR_HEALTH = 999\r\nTREASURECLASS = 249\r\n")));
        using var modded = new GameFiles(Game!, modules: [module], recookedFolder: rc);
        using var plain = Original();
        var (m, p) = (Templates(modded), Templates(plain));
        Assert.Equal(p.Templates.Select(t => t.Name), m.Templates.Select(t => t.Name));
        var mine = m.ByName["NosferatuBoss"];
        Assert.Equal(["PARENT", "ACTOR_HEALTH", "TREASURECLASS"], mine.Tags.Select(t => TagTable.NameOf(t.Id)));
        Assert.Equal(249u, m.Resolve("NosferatuBoss", Templates(modded, "Global"))[TagTable.Of("TREASURECLASS")!.Id].AsUInt());
        Assert.Equal(p.ByName["Wilhem"].Tags.Length, m.ByName["Wilhem"].Tags.Length);

        // A template the module adds goes after the others.
        var adding = Module("adding", ("misc/Templates/darkAges/MyNewSword.txt", Encoding.Latin1.GetBytes("PARENT = broadSword\r\nWEAPON_DAMAGE1 = 55\r\n")));
        using var added = new GameFiles(Game!, modules: [adding], recookedFolder: rc);
        Assert.Equal("MyNewSword", Templates(added).Templates[^1].Name);
    }

    /// <summary>
    /// **Patches** (TextPatch, Q159 to Q166): a module's <c>Patches</c> folder changes one template's fields, field by field, over the
    /// recooked base and over the original's binary alike; a later module's patch goes over an earlier one's; a template is taken out.
    /// </summary>
    [Fact]
    public void A_module_s_patch_changes_a_template_field_by_field_and_a_later_module_s_wins()
    {
        string rc = Made();
        var first = Module("first", ("Patches/misc/Templates/darkAges/NosferatuBoss.txt", Encoding.Latin1.GetBytes("ACTOR_HEALTH = 300\r\nTREASURECLASS = 12\r\n")));
        var later = Module("later", ("Patches/misc/Templates/darkAges/NosferatuBoss.txt", Encoding.Latin1.GetBytes("ACTOR_HEALTH = 450\r\n")),
                                    ("Patches/misc/Templates/darkAges/broadSword.txt", Encoding.Latin1.GetBytes("remove\r\n")));
        using var plain = Original();
        var p = Templates(plain);
        foreach (var files in new[] { new GameFiles(Game!, modules: [first, later], recookedFolder: rc), Original([first, later]) })
            using (files)
            {
                Assert.True(files.HasPatches);
                var m = Templates(files);
                var boss = m.ByName["NosferatuBoss"];
                Assert.Equal(450u, boss.Tag(TagTable.Of("ACTOR_HEALTH")!.Id)!.Value.AsUInt());
                Assert.Equal(12u, boss.Tag(TagTable.Of("TREASURECLASS")!.Id)!.Value.AsUInt());
                Assert.Equal(p.ByName["NosferatuBoss"].Tags.Length + 1, boss.Tags.Length);
                Assert.False(m.ByName.ContainsKey("broadSword"));
                Assert.Equal(p.Templates.Length - 1, m.Templates.Length);
            }
    }

    /// <summary>
    /// **The text tables patched** (Q168): a discipline's column, an emitter's key, a player character's own key and a chronicle's
    /// location, each read back by the game's own reader changed, every other row as the original's; a later module's column wins.
    /// </summary>
    [Fact]
    public void A_module_s_patch_changes_a_table_s_row_an_emitter_a_player_and_a_chronicle_and_leaves_the_rest()
    {
        Assert.SkipWhen(Game is null, "game install not found (set VTMR_GAME_DIR to the folder holding Resource.nob)");
        var first = Module("first",
            ("Patches/misc/game.ndd", Encoding.Latin1.GetBytes("[discipline Feed]\r\nxpc = 1234\r\ncast = 9\r\n")),
            ("Patches/misc/game.npd", Encoding.Latin1.GetBytes("[gas coldMist]\r\nlifespan = 4321\r\n")),
            ("Patches/misc/Christof.NPC", Encoding.Latin1.GetBytes("cash = 777\r\n")),
            ("Patches/Chronicles/Prague.nsc", Encoding.Latin1.GetBytes("[location Haven]\r\nscene = HAVN_7_1.nsd\r\n")));
        var later = Module("later", ("Patches/misc/game.ndd", Encoding.Latin1.GetBytes("[discipline Feed]\r\nxpc = 2000\r\n")));
        using var plain = Original();
        using var files = Original([first, later]);
        Assert.True(files.HasPatches);

        var (a, b) = (NddFile.Read(plain.Read("misc/game.ndd")), NddFile.Read(files.Read("misc/game.ndd")));
        Assert.Equal(a.All.Count, b.All.Count);
        var feed = b.All.Single(d => d.Name == "Feed");
        Assert.Equal((2000, 9), (feed.Experience, feed.CastAnimation));
        Assert.Equal(a.All.Single(d => d.Name == "Feed") with { Experience = 2000, CastAnimation = 9, BloodCost = feed.BloodCost, RecastMs = feed.RecastMs, Checks = feed.Checks },
                     feed);
        foreach (var (x, y) in a.All.Zip(b.All).Where(p => p.First.Name != "Feed"))
            Assert.Equal((x.Name, x.Group, x.Experience, x.CastAnimation, string.Join(",", x.BloodCost)), (y.Name, y.Group, y.Experience, y.CastAnimation, string.Join(",", y.BloodCost)));

        var (pe, pa) = (NpdFile.Read(plain.Read("misc/game.npd")), NpdFile.Read(files.Read("misc/game.npd")));
        Assert.Equal(pe.Emitters.Count, pa.Emitters.Count);
        Assert.Contains(pa.Emitters.Single(e => e.Name == "coldMist").Lines, l => l.Value == "4321");

        Assert.Equal(777, NpcFile.Read(files.Read("misc/Christof.NPC"), "Christof.NPC").Cash);
        Assert.Equal(NpcFile.Read(plain.Read("misc/Christof.NPC"), "Christof.NPC").Name, NpcFile.Read(files.Read("misc/Christof.NPC"), "Christof.NPC").Name);

        var (ca, cb) = (NscChronicle.Read(plain.Read("Chronicles/Prague.nsc"), "Prague.nsc"), NscChronicle.Read(files.Read("Chronicles/Prague.nsc"), "Prague.nsc"));
        Assert.Equal(ca.Locations.Count, cb.Locations.Count);
        Assert.Equal("HAVN_7_1.nsd", cb.Locations.Single(l => l.Name == "Haven").Scene);
        Assert.Equal(ca.Locations.Single(l => l.Name == "Convent").Scene, cb.Locations.Single(l => l.Name == "Convent").Scene);
    }

    [Fact]
    public void A_module_s_patch_changes_a_scene_s_thing_and_a_string()
    {
        string rc = Made();
        var mod = Module("mod",
            ("Patches/scenes/P1_HAVN.txt", Encoding.Latin1.GetBytes("[thing 0]\r\nDESCRIPTIONID = MY_EXIT\r\n")),
            ("Patches/strings/game.nls", Encoding.Latin1.GetBytes("MY_EXIT A door of mine\r\n")));
        using var plain = Original();
        using var files = new GameFiles(Game!, modules: [mod], recookedFolder: rc);
        var before = NsdScene.Read(plain.Read("scenes/P1_HAVN.nsd"));
        var after = NsdScene.Read(files.Read("scenes/P1_HAVN.nsd"));
        Assert.Equal(before.Things.Length, after.Things.Length);
        var tag = TagTable.Of("DESCRIPTIONID")!.Id;
        Assert.Equal("MY_EXIT", after.Things[0].Tags.Single(t => t.Id == tag).AsString());
        var strings = NlsFile.Parse(Encoding.Latin1.GetString(files.Read("strings/game.nls")));
        var original = NlsFile.Parse(Encoding.Latin1.GetString(plain.Read("strings/game.nls")));
        Assert.Equal("A door of mine", strings.Entries["MY_EXIT"]);
        Assert.Equal(original.Entries.Count + 1, strings.Entries.Count);
    }

    /// <summary>
    /// **1.1's keyed-line files patched** (TextLines): an AI's rate and one discipline by its name, a material's blend, a journal's
    /// block by its id; each read by its own reader as the game reads it, the rest as 1.1 has it.
    /// </summary>
    [Fact]
    public void A_module_s_patch_changes_an_AI_a_material_and_a_journal_and_leaves_the_rest()
    {
        Assert.SkipWhen(Game is null, "game install not found (set VTMR_GAME_DIR to the folder holding Resource.nob)");
        var mod = Module("lines",
            ("Patches/misc/AI/bossAl.nai", Encoding.Latin1.GetBytes("attackRate 0.25\r\ndiscipline Potence 4\r\n")),
            ("Patches/materials/General/ankhs.nam", Encoding.Latin1.GetBytes("remove addblend\r\nmasked\r\n")),
            ("Patches/strings/london.ntx", Encoding.Latin1.GetBytes("<TEXT SocietyJournal1 Society1_27_2_946.mp3 0>\r\n<TITLE Mine>\r\n<P 0xFFFFFFFF>\r\nMy own words.\r\n</TEXT>\r\n")));
        using var plain = Original();
        using var files = Original([mod]);
        var (a, b) = (NaiFile.Read(plain.Read("misc/AI/bossAl.nai")), NaiFile.Read(files.Read("misc/AI/bossAl.nai")));
        Assert.NotEqual(a.AttackRate, b.AttackRate);
        Assert.Equal(a.MoveDist, b.MoveDist);
        Assert.Equal(a.Disciplines.Length, b.Disciplines.Length);
        Assert.Equal(4, b.Disciplines.Single(d => d.Name == "Potence").Level);
        Assert.Equal(a.Disciplines.Single(d => d.Name == "Feed"), b.Disciplines.Single(d => d.Name == "Feed"));

        var (m0, m1) = (NamMaterial.Read(plain.Read("materials/General/ankhs.nam")), NamMaterial.Read(files.Read("materials/General/ankhs.nam")));
        Assert.True(m0.AddBlend && !m0.Masked);
        Assert.True(!m1.AddBlend && m1.Masked);
        Assert.Equal(m0.Textures, m1.Textures);

        var (n0, n1) = (NtxFile.Read(plain.Read("strings/london.ntx"), "london.ntx"), NtxFile.Read(files.Read("strings/london.ntx"), "london.ntx"));
        Assert.Equal(n0.Entries.Count, n1.Entries.Count);
        Assert.Equal(("Mine", "My own words."), (n1.Find("SocietyJournal1")!.Title, n1.Find("SocietyJournal1")!.Text.Trim()));
        Assert.Equal(n0.Entries[1].Text, n1.Entries[1].Text);
        Assert.Empty(n1.Warnings);
    }

    /// <summary>
    /// Every shipped file of the keyed-line kinds comes back the same through a patch that names nothing, and every line of it gets
    /// the key the patch grammar would give it: the reader of the patches takes 1.1's own files as they are.
    /// </summary>
    [Fact]
    public void Every_shipped_keyed_line_file_comes_back_the_same_through_an_empty_patch()
    {
        Assert.SkipWhen(Game is null, "game install not found (set VTMR_GAME_DIR to the folder holding Resource.nob)");
        int seen = 0;
        foreach (var archive in Directory.GetFiles(Game!, "*.nob"))
        foreach (var path in new NobArchive(archive) is var nob ? nob.Names.Where(p => TextLines.KindOf(p) is not null).ToList() : [])
        {
            var kind = TextLines.KindOf(path)!;
            Assert.True(nob.TryRead(path, out var data), path);
            var back = TextLines.Apply(kind, data, Encoding.Latin1.GetBytes("; nothing\r\n"), path);
            static string Norm(byte[] b) => Encoding.Latin1.GetString(b).Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
            Assert.True(Norm(data) == Norm(back), path);
            seen++;
        }
        Assert.Equal(2881, seen);                                               // 136 AIs, 214 motion sets, 2,221 materials, 222 foley sets, 15 stores, 63 layouts, 7 journals, 3 voice tables
    }

    /// <summary>
    /// **A module that gives a file whole replaces earlier modules' patches of it** (Q164: the later module wins): only the patches of
    /// the modules after it apply, over its file.
    /// </summary>
    [Fact]
    public void A_file_given_whole_by_a_later_module_replaces_the_earlier_patches_and_the_patches_after_it_apply()
    {
        Assert.SkipWhen(Game is null, "game install not found (set VTMR_GAME_DIR to the folder holding Resource.nob)");
        using var plain = Original();
        var whole = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(plain.Read("strings/game.nls")) + "WHOLE_ONE From the whole file\r\n");
        var first = Module("first", ("Patches/strings/game.nls", Encoding.Latin1.GetBytes("EARLY_ONE An early patch\r\n")));
        var middle = Module("middle", ("strings/game.nls", whole));
        var last = Module("last", ("Patches/strings/game.nls", Encoding.Latin1.GetBytes("LATE_ONE A later patch\r\n")));
        using var files = Original([first, middle, last]);
        var strings = NlsFile.Parse(Encoding.Latin1.GetString(files.Read("strings/game.nls")));
        Assert.False(strings.Entries.ContainsKey("EARLY_ONE"));
        Assert.Equal("From the whole file", strings.Entries["WHOLE_ONE"]);
        Assert.Equal("A later patch", strings.Entries["LATE_ONE"]);

        using var before = Original([middle, first]);                        // the patch after the whole file: applied over it
        var both = NlsFile.Parse(Encoding.Latin1.GetString(before.Read("strings/game.nls")));
        Assert.Equal(("An early patch", "From the whole file"), (both.Entries["EARLY_ONE"], both.Entries["WHOLE_ONE"]));
    }

    /// <summary>The text data files are in it laid out as tables, and read from it: as the original reads, a change to one read, a module's over it.</summary>
    [Fact]
    public void The_text_data_files_are_laid_out_in_it_and_read_from_it()
    {
        string rc = Made();
        using (var original = Original())
        using (var recooked = new GameFiles(Game!, recookedFolder: rc))
            foreach (var path in original.List("misc/").Where(TextTable.Knows).Where(p => p.IndexOf('/', 5) < 0))
            {
                var laid = recooked.Read(path);
                Assert.Equal(TextTable.Checked(original.Read(path), out _), laid);                     // every one passes the check
                Assert.Equal(FormatCommands.Reading(path, original.Read(path)), FormatCommands.Reading(path, laid));
            }
        string ntt = Path.Combine(rc, "misc", "game.ntt");
        var edited = Encoding.Latin1.GetString(File.ReadAllBytes(ntt)).Replace("GSTATSTRENGTH ", "GSTATSTRENGTX ");
        File.WriteAllBytes(ntt, Encoding.Latin1.GetBytes(edited));
        using (var recooked = new GameFiles(Game!, recookedFolder: rc))
            Assert.Contains("GSTATSTRENGTX", Encoding.Latin1.GetString(recooked.Read("misc/game.ntt")));
        var mine = Encoding.Latin1.GetBytes("GROUP: MINE ef_stat_wits\r\n");
        using (var moded = new GameFiles(Game!, modules: [Module("mine", ("misc/game.ntt", mine))], recookedFolder: rc))
            Assert.Equal(mine, moded.Read("misc/game.ntt"));
    }

    [Fact]
    public void A_module_s_original_binary_is_read_whole_as_ever()
    {
        string rc = Made();
        using var plain = Original();
        var original = Templates(plain);
        var sword = original.ByName["broadSword"];
        var only = NotFileWrite.Write([sword]);
        using var files = new GameFiles(Game!, modules: [Module("old", ("misc/Templates/darkAges.not", only))], recookedFolder: rc);
        Assert.Equal([sword.Name], Templates(files).Templates.Select(t => t.Name));
        // ... unless a module over it carries a template's text: then that one goes over the binary's.
        var over = Module("over", ("misc/Templates/darkAges/" + NotText.FileName(sword.Name), Encoding.Latin1.GetBytes("PARENT = _Swords\r\nWEAPON_DAMAGE1 = 77\r\n")));
        using var both = new GameFiles(Game!, modules: [Module("old2", ("misc/Templates/darkAges.not", only)), over], recookedFolder: rc);
        Assert.Equal("77", TagTable.Write(Templates(both).ByName["broadSword"].Tag(TagTable.Of("WEAPON_DAMAGE1")!.Id)!.Value));
    }

    [Fact]
    public void A_thing_taken_out_of_a_scene_keeps_the_references_to_the_others()
    {
        string rc = Made();
        string path = Path.Combine(rc, "scenes", "P1_HAVN.txt");
        using var plain = Original();
        var before = NsdScene.Read(plain.Read("scenes/P1_HAVN.nsd"));
        // Take out the first thing that no parameter names.
        var named = before.Things.SelectMany(t => t.Params).Where(p => NsdParam.IsThingReference(p.Type) && p.Bits >= 0).Select(p => p.Bits).ToHashSet();
        int gone = Enumerable.Range(0, before.Things.Length).First(i => !named.Contains(i) && before.Things[i].ModelBytes is null);
        var lines = File.ReadAllLines(path, Encoding.Latin1).ToList();
        int at = lines.IndexOf($"[thing {gone}]");
        int end = lines.FindIndex(at + 1, l => l.StartsWith('['));
        lines.RemoveRange(at, (end < 0 ? lines.Count : end) - at);
        File.WriteAllLines(path, lines, Encoding.Latin1);
        using var files = new GameFiles(Game!, recookedFolder: rc);
        var after = NsdScene.Read(files.Read("scenes/P1_HAVN.nsd"));
        Assert.Equal(before.Things.Length - 1, after.Things.Length);
        var left = Enumerable.Range(0, before.Things.Length).Where(i => i != gone).ToList();
        for (int i = 0; i < after.Things.Length; i++)
        {
            var (was, now) = (before.Things[left[i]], after.Things[i]);
            Assert.Equal(was.Template, now.Template);
            for (int k = 0; k < was.Params.Length; k++)
                if (NsdParam.IsThingReference(was.Params[k].Type) && was.Params[k].Bits >= 0)
                    Assert.Equal(before.Things[was.Params[k].Bits].Position, after.Things[now.Params[k].Bits].Position);
        }
    }

    /// <summary>A module's recooked text is the game's data at its import, not a document set aside; a readme is still a readme.</summary>
    [Fact]
    public void A_module_s_text_is_taken_in_as_data()
    {
        foreach (var path in new[] { "misc/Templates/darkAges/NosferatuBoss.txt", "scenes/P1_HAVN.txt", "paths/intro.txt", "scenes/P1_HAVN.geometry" })
        {
            var c = PackFiles.Classify(path);
            Assert.True(c.Class == PackFileClass.Data && c.Kind == PackKinds.World, $"{path}: {c.Class} {c.Kind}");
        }
        Assert.Equal(PackFileClass.Document, PackFiles.Classify("readme.txt").Class);
        Assert.Equal(PackFileClass.Document, PackFiles.Classify("scenes/notes/readme.txt").Class);
        Assert.Equal("a template", PackFiles.What("misc/Templates/darkAges/NosferatuBoss.txt"));
        Assert.Equal("a scene", PackFiles.What("scenes/P1_HAVN.txt"));
    }

    [Fact]
    public void A_folder_with_no_marker_is_not_read()
    {
        string rc = Made();
        File.Delete(Path.Combine(rc, Recooked.MarkerName));
        using var files = new GameFiles(Game!, recookedFolder: rc);
        Assert.Null(files.RecookedFolder);
        Assert.Equal(Path.Combine(root, "Imported", Recooked.FolderName), GameFiles.RecookedBeside(Path.Combine(root, "Imported", "vtmr-1.1")));
    }
}
