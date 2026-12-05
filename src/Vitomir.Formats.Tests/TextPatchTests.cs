// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Formats.Tests;

/// <summary>**Partial overwrites** (Q159 to Q166): a patch's grammar, field by field, with <c>remove</c> and <c>null</c>.</summary>
public class TextPatchTests
{
    static byte[] B(string s) => Encoding.Latin1.GetBytes(s);

    const string Thing = "; a scene\r\n[scene]\r\nmusic = Haven.mp3\r\n\r\n[thing 0]\r\nPARENT = tracker_thing\r\nSCRIPT = ClickExit\r\nparam = int 0\r\nparam = int 1\r\n\r\n[thing 1]\r\nPARENT = rat\r\n";

    /// <summary>What a patch changes, entry by entry (the override report's unit): a key of a section, one of a string table, a section or
    /// the record taken out; and which changes meet (the same key, or a section either takes out).</summary>
    [Fact]
    public void A_patch_s_changes_are_its_entries_and_they_meet_on_one_key_or_a_section_taken_out()
    {
        var table = TextPatch.Changes("misc/game.ndd", Encoding.Latin1.GetBytes("[discipline Feed]\r\ncast = 2\r\nxpc = null\r\nremove [discipline Awe]\r\n"), "t");
        Assert.Equal(["[discipline Feed] cast", "[discipline Feed] xpc", "[discipline Awe]"], table.Select(c => c.Entry));
        Assert.Equal(["sets 2", "blanks it", "takes it out"], table.Select(c => c.Does));
        var strings = TextPatch.Changes("strings/game.nls", Encoding.Latin1.GetBytes("RPG_DIED fell\r\nremove RPG_X\r\n"), "t");
        Assert.Equal(["RPG_DIED", "RPG_X"], strings.Select(c => c.Entry));
        var whole = Assert.Single(TextPatch.Changes("misc/Templates/darkAges/broadSword.txt", Encoding.Latin1.GetBytes("remove\r\n"), "t"));
        Assert.Equal("the whole record", whole.Entry);

        var cast = table[0];
        Assert.True(cast.Meets(new TextPatch.Change("[DISCIPLINE Feed]", "CAST", "3")));
        Assert.False(cast.Meets(table[1]));
        Assert.True(cast.Meets(new TextPatch.Change("[discipline Feed]", null, null)));
        Assert.True(cast.Meets(whole));
        Assert.False(cast.Meets(table[2]));
    }

    [Fact]
    public void A_patch_sets_a_field_adds_one_removes_one_and_keeps_the_rest()
    {
        var merged = RecookText.Parse(TextPatch.ApplySections(Thing, B("[thing 0]\r\nSCRIPT = MyExit\r\nDESCRIPTIONID = MINE\r\nremove PARENT\r\n"), "p")!, "m");
        var thing = merged.Of("thing").Single(s => s.Label == "0");
        Assert.Equal(["SCRIPT", "param", "param", "DESCRIPTIONID"], thing.Entries.Select(e => e.Key));
        Assert.Equal("MyExit", thing["SCRIPT"]);
        Assert.Equal("Haven.mp3", merged.Of("scene").Single()["music"]);
        Assert.Equal("rat", merged.Of("thing").Single(s => s.Label == "1")["PARENT"]);
    }

    [Fact]
    public void Lines_of_one_key_replace_all_of_that_key_where_they_stood()
    {
        var merged = RecookText.Parse(TextPatch.ApplySections(Thing, B("[thing 0]\r\nparam = int 7\r\nparam = int 8\r\nparam = int 9\r\n"), "p")!, "m");
        var thing = merged.Of("thing").Single(s => s.Label == "0");
        Assert.Equal(["int 7", "int 8", "int 9"], thing.All("param").Select(e => e.Value));
        Assert.Equal(["PARENT", "SCRIPT", "param", "param", "param"], thing.Entries.Select(e => e.Key));
    }

    [Fact]
    public void A_section_is_taken_out_or_added_and_null_keeps_a_key_with_no_data()
    {
        var merged = RecookText.Parse(TextPatch.ApplySections(Thing, B("remove [thing 1]\r\n[thing 5]\r\nPARENT = bat\r\nSCRIPT = null\r\n"), "p")!, "m");
        Assert.Equal(["0", "5"], merged.Of("thing").Select(s => s.Label));
        Assert.Equal("null", merged.Of("thing").Single(s => s.Label == "5")["SCRIPT"]);
        Assert.Null(TextPatch.ApplySections(Thing, B("; gone\r\nremove\r\n"), "p"));
        Assert.Equal("PARENT = bat\r\n", TextPatch.ApplySections(null, B("PARENT = bat\r\n"), "p"));
    }

    [Theory]
    [InlineData("remove\r\nPARENT = x\r\n")]
    [InlineData("PARENT = x\r\nremove\r\n")]
    [InlineData("PARENT = x\r\nSCRIPT = y\r\nPARENT = z\r\n")]
    [InlineData("just words\r\n")]
    public void A_patch_that_is_not_well_made_is_refused_with_its_line(string patch) =>
        Assert.Throws<InvalidDataException>(() => TextPatch.CheckSections(B(patch), "p"));

    [Fact]
    public void A_string_table_patch_changes_a_line_where_it_stands_takes_one_out_and_adds_one_at_the_end()
    {
        var under = B("# the game's\r\nUI_A\tFirst\r\nUI_B  Second\r\nUI_C\tThird\r\n");
        var merged = Encoding.Latin1.GetString(TextPatch.ApplyStrings(under, B("UI_B Changed text\r\nremove UI_C\r\nUI_NEW New one\r\nUI_A null\r\n"), "p"));
        Assert.Equal("# the game's\r\nUI_A\t\r\nUI_B\tChanged text\r\nUI_NEW\tNew one\r\n", merged);
        Assert.Equal(["UI_B", "UI_NEW"], NlsFile.Parse(merged).Entries.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Only_text_files_can_be_patched()
    {
        Assert.Equal(TextPatch.Form.Strings, TextPatch.FormOf("strings/game.nls"));
        Assert.Equal(TextPatch.Form.Sections, TextPatch.FormOf("misc/Templates/darkAges/broadSword.txt"));
        Assert.Equal(TextPatch.Form.Sections, TextPatch.FormOf("scenes/P1_HAVN.txt"));
        Assert.Equal(TextPatch.Form.None, TextPatch.FormOf("3d/models/christof.nod"));
        Assert.Equal(TextPatch.Form.None, TextPatch.FormOf("misc/Templates/darkAges.not"));
        Assert.Equal("strings/game.nls", TextPatch.Patched("Patches/strings/game.nls"));
    }

    [Fact]
    public void A_template_field_of_no_data_is_its_tag_with_zero_bytes_and_a_text_of_the_word_is_quoted()
    {
        var id = TagTable.Of("MODEL")!.Id;
        Assert.All(TagTable.Read(id, "null", out _)!.Value.Raw, b => Assert.Equal(0, b));
        var word = TagTable.Read(id, "\"null\"", out _)!.Value;
        Assert.Equal("null", word.AsString());
        Assert.Equal("\"null\"", TagTable.Write(word));
    }
}
