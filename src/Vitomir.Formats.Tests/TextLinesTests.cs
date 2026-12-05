// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Formats.Tests;

/// <summary>Patches of 1.1's keyed-line text files (<see cref="TextLines"/>): a key's lines replace all of that key's where the first stood.</summary>
public class TextLinesTests
{
    static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    static string S(byte[] b) => Encoding.Latin1.GetString(b);
    static TextLines.Kind K(string path) => TextLines.KindOf(path)!;

    [Fact]
    public void An_AI_s_key_is_set_where_it_stands_a_discipline_by_its_name_and_comments_are_kept()
    {
        const string ai = "; boss\r\nattackRate\t0.5\r\nmoveDist\t512.0\r\n\r\n// DISCIPLINE name level\r\ndiscipline Feed 2\r\ndiscipline Potence 2\r\n";
        var made = S(TextLines.Apply(K("misc/AI/boss.nai"), B(ai),
            B("attackRate 0.75\r\ndiscipline Potence 4\r\ndiscipline Celerity 1\r\nremove moveDist\r\n"), "t"));
        Assert.Equal("; boss\r\nattackRate 0.75\r\n\r\n// DISCIPLINE name level\r\ndiscipline Feed 2\r\ndiscipline Potence 4\r\ndiscipline Celerity 1\r\n", made);
    }

    [Fact]
    public void A_motion_set_s_mode_is_all_its_variants_together_and_a_tag_is_by_its_name()
    {
        const string nms = "stand a_stand.nad lowpriority\nswordslash a1.nad noloop\nswordslash a2.nad noloop\ntag Head 21\ntag Jaw 23\n";
        var made = S(TextLines.Apply(K("3d/Motions/a.nms"), B(nms), B("swordslash b1.nad noloop\ntag Jaw 24\n"), "t"));
        Assert.Equal("stand a_stand.nad lowpriority\nswordslash b1.nad noloop\ntag Head 21\ntag Jaw 24\n", made);    // the file's \n kept
    }

    [Fact]
    public void A_material_s_pass_is_by_its_number_its_frames_go_together_and_null_leaves_the_key_bare()
    {
        const string nam = "pass 0 water.tga full\r\npass 1 shell.tga full\r\nslide 0 (0.1,0.1)\r\nsound wet\r\n";
        var made = S(TextLines.Apply(K("materials/x.nam"), B(nam), B("pass 1 other.tga full\r\nsound null\r\n"), "t"));
        Assert.Equal("pass 0 water.tga full\r\npass 1 other.tga full\r\nslide 0 (0.1,0.1)\r\nsound\r\n", made);
        var frames = S(TextLines.Apply(K("materials/x.nam"), B("numframes 2\r\ntexture a.tga\r\ntexture b.tga\r\n"), B("texture c.tga\r\ntexture d.tga\r\ntexture e.tga\r\nnumframes 3\r\n"), "t"));
        Assert.Equal("numframes 3\r\ntexture c.tga\r\ntexture d.tga\r\ntexture e.tga\r\n", frames);
    }

    [Fact]
    public void An_interface_element_is_by_its_name_and_a_journal_s_block_by_its_id()
    {
        const string nui = "name=Pane\r\npos=0,0\r\nquad mat=a pos=0,0 size=8,8\r\nelement button name=okButton pos=1,1 size=2,2\r\nelement button name=noButton pos=5,5 size=2,2\r\n";
        var made = S(TextLines.Apply(K("ui/pane.nui"), B(nui), B("element button name=noButton pos=9,9 size=4,4\r\npos=3,3\r\n"), "t"));
        Assert.Equal("name=Pane\r\npos=3,3\r\nquad mat=a pos=0,0 size=8,8\r\nelement button name=okButton pos=1,1 size=2,2\r\nelement button name=noButton pos=9,9 size=4,4\r\n", made);

        const string ntx = "<TEXT One a.mp3 0>\r\n<TITLE First>\r\nold words\r\n</TEXT>\r\n\r\n<TEXT Two b.mp3 0>\r\n<TITLE Second>\r\n</TEXT>\r\n";
        var book = S(TextLines.Apply(K("strings/london.ntx"), B(ntx), B("<TEXT One a.mp3 0>\r\n<TITLE First>\r\nnew words\r\n</TEXT>\r\nremove Two\r\n"), "t"));
        Assert.Equal("<TEXT One a.mp3 0>\r\n<TITLE First>\r\nnew words\r\n</TEXT>\r\n\r\n", book);
        var read = NtxFile.Parse(book, "london.ntx");
        Assert.Equal("new words", Assert.Single(read.Entries).Text);
    }

    [Fact]
    public void A_patch_that_names_a_key_twice_or_leaves_a_block_open_is_refused_naming_its_line_and_its_changes_are_its_keys()
    {
        var twice = Assert.Throws<InvalidDataException>(() => TextLines.Check(K("misc/Foley/bat.nag"), B("vox_idle a.wav\r\nmoving b.wav\r\nvox_idle c.wav\r\n"), "p"));
        Assert.StartsWith("p(3): vox_idle is named twice", twice.Message, StringComparison.Ordinal);
        var open = Assert.Throws<InvalidDataException>(() => TextLines.Check(K("strings/x.ntx"), B("<TEXT One a 0>\r\nwords\r\n"), "p"));
        Assert.StartsWith("p(1): the block One has no </TEXT>", open.Message, StringComparison.Ordinal);
        Assert.Equal(TextPatch.Form.Lines, TextPatch.FormOf("stores/ClubTen.nbs"));
        Assert.Equal(TextPatch.Form.None, TextPatch.FormOf("misc/Explosions/alpha1.nex"));
        var changes = TextPatch.Changes("stores/ClubTen.nbs", B("R 5 0\r\nR 5 2\r\nremove D sword\r\n"), "p");
        Assert.Equal(["R 5", "D sword"], changes.Select(c => c.Entry));
        Assert.Equal(["sets 0 | 2", "takes it out"], changes.Select(c => c.Does));
    }
}
