// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Formats.Tests;

/// <summary>
/// **Partial overwrites of the text tables** (Q168): a discipline's column, a treasure class's lines, an emitter's key, a player
/// character's own keys, a chronicle's location and exit — each changed where it stands, every other line kept as it was. The
/// tables here are made up for the tests, in the shape of 1.1's.
/// </summary>
public class TextRecordsTests
{
    static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    static string S(byte[] b) => Encoding.Latin1.GetString(b);
    static string[] Lines(byte[] b) => S(b).Split("\r\n", StringSplitOptions.None)[..^1];

    static string Row(string name, int cast) =>
        $"{name}\tDGRP_Mine\tmyIcon\tMyScript\t-\t0x01\t1\t0.0\t100.0\t0.0\t{cast}\t500\t5\t5\t5\t5\t5\t1000\t1000\t1000\t1000\t1000\t3\t25\t-\t-\t-\t-";

    static readonly string Disciplines = "# my disciplines\r\n" + Row("Alpha", 1) + "\r\n\r\n# the second\r\n" + Row("Beta", 2) + "\r\n";

    static TextRecords.Layout At(string path) => TextRecords.LayoutOf(path)!;

    [Fact]
    public void The_tables_have_their_layouts_and_other_files_none()
    {
        foreach (var p in new[] { "misc/game.ndd", "misc/game.ndg", "MISC/GAME.NCD", "misc/effects.ned", "misc/game.ntt", "misc/game.npd",
                                  "misc/Christof.NPC", "Chronicles/Prague.nsc" })
        {
            Assert.NotNull(TextRecords.LayoutOf(p));
            Assert.Equal(TextPatch.Form.Records, TextPatch.FormOf(p));
        }
        Assert.Null(TextRecords.LayoutOf("misc/AI/game.ndd"));
        Assert.Null(TextRecords.LayoutOf("misc/mpcharacters.txt"));
    }

    [Fact]
    public void A_column_is_changed_where_its_row_stands_and_every_other_line_is_kept()
    {
        var after = Lines(TextRecords.Apply(At("misc/game.ndd"), B(Disciplines), B("[discipline Beta]\r\ncast = 4\r\nxpc = 900\r\n"), "p"));
        Assert.Equal("# my disciplines", after[0]);
        Assert.Equal(Row("Alpha", 1), after[1]);
        Assert.Equal("", after[2]);
        Assert.Equal("# the second", after[3]);
        var beta = after[4].Split('\t');
        Assert.Equal(28, beta.Length);
        Assert.Equal("4", beta[10]);
        Assert.Equal("900", beta[11]);
        Assert.Equal(Row("Beta", 2).Split('\t')[..10], beta[..10]);
        Assert.Equal(Row("Beta", 2).Split('\t')[12..], beta[12..]);
    }

    [Fact]
    public void A_new_row_needs_every_column_and_one_with_them_all_is_added_at_the_end()
    {
        Assert.Throws<InvalidDataException>(() => TextRecords.Apply(At("misc/game.ndg"), B("DGRP_A\tA.tga\t0\t0x0\r\n"), B("[group DGRP_B]\r\nicon = B.tga\r\n"), "p"));
        var after = Lines(TextRecords.Apply(At("misc/game.ndg"), B("DGRP_A\tA.tga\t0\t0x0\r\n"),
                                            B("[group DGRP_B]\r\nicon = B.tga\r\nxpCost = 500\r\nflags = 0x0\r\n"), "p"));
        Assert.Equal(["DGRP_A\tA.tga\t0\t0x0", "DGRP_B\tB.tga\t500\t0x0"], after);
    }

    [Fact]
    public void A_row_is_taken_out_with_its_line()
    {
        var after = Lines(TextRecords.Apply(At("misc/game.ndd"), B(Disciplines), B("remove [discipline alpha]\r\n"), "p"));
        Assert.DoesNotContain(after, l => l.StartsWith("Alpha", StringComparison.Ordinal));
        Assert.Contains(after, l => l.StartsWith("Beta", StringComparison.Ordinal));
    }

    const string Treasure =
        "// groups\r\nGROUP:   GMINE   ef_one  ef_two\r\nALTER:   altOne  P  GMINE  1  2  0  0  0  0\r\nCATEG:   catA   tplA  tplB\r\n" +
        "CLASS:   1\r\nCITEM:   catA   30   -   0   -   0   -   0\r\nCITEM:   catA   90   -   0   -   0   -   0\r\n\r\n// the next\r\nCLASS:   2\r\nCITEM:   catA   50   -   0   -   0   -   0\r\n";

    [Fact]
    public void A_treasure_class_s_lines_are_replaced_together_and_a_group_s_list_is_one_column()
    {
        var after = Lines(TextRecords.Apply(At("misc/game.ntt"), B(Treasure),
            B("[CLASS 1]\r\nCITEM = catA 10 - 0 - 0 - 0\r\n[GROUP GMINE]\r\neffects = ef_three ef_four ef_five\r\nremove [ALTER altOne]\r\n"), "p"));
        Assert.Equal("GROUP:\tGMINE\tef_three\tef_four\tef_five", after[1]);
        Assert.DoesNotContain(after, l => l.StartsWith("ALTER:", StringComparison.Ordinal));
        int one = Array.IndexOf(after, "CLASS:   1");
        Assert.Equal("CITEM:\tcatA 10 - 0 - 0 - 0", after[one + 1]);
        Assert.Equal("", after[one + 2]);
        Assert.Equal("// the next", after[one + 3]);
        Assert.Equal("CLASS:   2", after[one + 4]);
        Assert.Equal(2, after.Count(l => l.StartsWith("CITEM", StringComparison.Ordinal)));
    }

    const string Emitters = "; emitters\r\ngas\t\tmist\r\nmaterial\tsprite\r\nlifespan\t50\r\nend\r\nfire\t\tflame\r\nlifespan\t10\r\nend\r\n";

    [Fact]
    public void An_emitter_s_key_is_set_one_is_added_and_one_taken_out()
    {
        var after = Lines(TextRecords.Apply(At("misc/game.npd"), B(Emitters),
            B("[gas mist]\r\nlifespan = 80\r\ngravity = -10.0\r\n[fire flame]\r\nremove lifespan\r\n[spurt jet]\r\nlifespan = 5\r\n"), "p"));
        Assert.Equal(["; emitters", "gas\t\tmist", "material\tsprite", "lifespan\t80", "gravity\t-10.0", "end",
                      "fire\t\tflame", "end", "spurt\tjet", "lifespan\t5", "end"], after);
    }

    const string Player = "// a player\r\nname\tHero\r\ncash\t50\r\nbloodpool\t0 1000 100\r\nblood\t0 1000 100\r\nitem\tletter\tbelt\r\nitem\tsword\tequip\r\n";

    [Fact]
    public void A_player_character_s_own_keys_change_in_place_in_their_order()
    {
        var after = Lines(TextRecords.Apply(At("misc/Hero.npc"), B(Player),
            B("cash = 500\r\nitem = axe equip\r\nitem = letter belt\r\nitem = torch belt\r\nremove bloodpool\r\nstrength = 0 100 40\r\n"), "p"));
        Assert.Equal(["// a player", "name\tHero", "cash\t500", "blood\t0 1000 100", "item\taxe equip", "item\tletter belt", "item\ttorch belt",
                      "strength\t0 100 40"], after);
    }

    const string Chronicle = "# a chronicle\r\nlocation Hall  L1.nil  HALL_1.nsd  map.nui  mapHall  0x20\r\nlocation Yard  L2.nil  YARD_1.nsd  map.nui  mapYard\r\n" +
                             "exit  Hall,1   Yard,0\r\nscript MyChronicle\r\n";

    [Fact]
    public void A_chronicle_s_location_exit_and_own_keys_are_patched()
    {
        var after = Lines(TextRecords.Apply(At("Chronicles/Mine.nsc"), B(Chronicle),
            B("[location Yard]\r\nscene = YARD_2.nsd\r\nflags = 0x60\r\n[exit Hall,1]\r\nflags = 0x1\r\n[location Gate]\r\nlevel = L3.nil\r\nscene = GATE_1.nsd\r\nnui = map.nui\r\nmap = mapGate\r\n" +
              "[exit Gate,0]\r\nto = Hall,2\r\n"), "p"));
        Assert.Equal("location Hall  L1.nil  HALL_1.nsd  map.nui  mapHall  0x20", after[1]);
        Assert.Equal("location\tYard\tL2.nil\tYARD_2.nsd\tmap.nui\tmapYard\t0x60", after[2]);
        Assert.Equal("exit\tHall,1\tYard,0\t0x1", after[3]);
        Assert.Equal("script MyChronicle", after[4]);
        Assert.Equal("location\tGate\tL3.nil\tGATE_1.nsd\tmap.nui\tmapGate", after[5]);
        Assert.Equal("exit\tGate,0\tHall,2", after[6]);
        var read = NscChronicle.Read(TextRecords.Apply(At("Chronicles/Mine.nsc"), B(Chronicle), B("[location Yard]\r\nscene = YARD_2.nsd\r\n"), "p"), "Mine.nsc");
        Assert.Equal("YARD_2.nsd", read.Locations.Single(l => l.Name == "Yard").Scene);
    }

    [Theory]
    [InlineData("misc/game.ndd", "[discipline Alpha]\r\npower = 3\r\n", "no column power")]
    [InlineData("misc/game.ndd", "[spell Alpha]\r\ncast = 3\r\n", "has no [spell]")]
    [InlineData("misc/game.ndd", "[discipline Alpha]\r\nremove cast\r\n", "cannot be taken out")]
    [InlineData("misc/game.ndd", "cast = 3\r\n", "outside any section")]
    [InlineData("misc/game.ndd", "remove\r\n", "cannot be taken out whole")]
    [InlineData("misc/game.ndd", "[discipline Alpha]\r\ncast = null\r\n", "always has a value")]
    [InlineData("misc/game.ndd", "[discipline Alpha]\r\nicon = two words\r\n", "one word")]
    [InlineData("misc/game.ntt", "[CLASS 1]\r\nCATEG = x\r\n", "only CITEM")]
    [InlineData("misc/game.npd", "[cloud mist]\r\nlifespan = 3\r\n", "has no [cloud]")]
    [InlineData("misc/game.ndd", "[discipline]\r\ncast = 3\r\n", "needs a name")]
    public void A_patch_the_table_cannot_take_is_refused_naming_its_line(string path, string patch, string says)
    {
        var e = Assert.Throws<InvalidDataException>(() => TextPatch.Check(path, B(patch), "p"));
        Assert.Contains(says, e.Message, StringComparison.Ordinal);
        Assert.Contains("p(", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_player_s_key_with_null_is_there_with_no_value()
    {
        var after = Lines(TextRecords.Apply(At("misc/Hero.npc"), B(Player), B("cash = null\r\n"), "p"));
        Assert.Contains("cash", after);
    }
}
