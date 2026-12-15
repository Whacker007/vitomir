// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using Vitomir.Engine.Save;
using Vitomir.Formats.Saves;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The Classic save as a platform save (Q278 (a)): the platform's manifest first, the game's parts as the Classic module's
/// sections, a save checked against the game's modules before any of it is read, and 1.0 to 1.2's layout (the parts at the top
/// of the file, no manifest) still read as it was. No install needed: the save is made by hand.
/// </summary>
public sealed class SaveLayoutTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("vitomir-layout-").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    static SaveGame Small()
    {
        var save = new SaveGame
        {
            Header = new SaveHeader { Description = "The Convent (00:24:25)", Saved = "2026-12-10T23:00:00", Chronicle = "Prague", Location = "convent" },
            Chronicle = new ChronicleSave(),
        };
        save.Session.Gold = 512;
        save.World["convent"] = new LocationSave { Level = "convent", Scene = "convent" };
        save.World["prague-haven"] = new LocationSave { Level = "haven" };
        save.Modules["whacker007.notes"] = new ModuleSave();
        return save;
    }

    static string[] OwnParts = ["chronicle.jsonc", "modules/whacker007.notes.jsonc", "party.jsonc", "save.jsonc", "session.jsonc",
                                "world/convent.jsonc", "world/prague-haven.jsonc"];

    static void Same(SaveGame expected, SaveGame read) =>
        Assert.Equal(SaveArchive.Parts(expected).Select(p => (p.Name, p.Text)), SaveArchive.Parts(read).Select(p => (p.Name, p.Text)));

    [Fact]
    public void A_save_is_the_platform_s_manifest_with_the_game_s_parts_as_its_section()
    {
        var save = Small();
        string path = Path.Combine(root, "SP3.vsave");
        SaveArchive.Write(save, path);
        using (var zip = ZipFile.OpenRead(path)) Assert.Equal("platform.jsonc", zip.Entries[0].FullName);   // the manifest first
        var texts = SaveContainer.Read(path);
        Assert.Equal(["platform.jsonc", .. OwnParts.Select(p => "sections/classic/" + p)], texts.Keys.Order(StringComparer.Ordinal));

        var manifest = SaveManifest.Read(texts["platform.jsonc"]);
        Assert.Equal(("classic", PlatformApi.Version.ToString(), "frame", "2026-12-10T23:00:00"),
                     (manifest.Game, manifest.Platform, manifest.Time, manifest.Saved));
        Assert.Equal(["classic:save", "classic:chronicle", "classic:session", "classic:party", "classic:world:convent",
                      "classic:world:prague-haven", "classic:modules:whacker007.notes"], manifest.Sections.Select(s => s.Name));
        Assert.All(manifest.Sections, s => Assert.Equal(("classic", SaveArchive.FormatVersion, false), (s.Owner, s.Version, s.Optional)));
        Assert.All(manifest.Sections, s => Assert.Contains(SaveManifest.PartOf(s.Name), texts.Keys));

        Same(save, SaveArchive.Read(path));
        Assert.Equal("The Convent (00:24:25)", SaveArchive.ReadHeader(path).Description);

        // The loose folder is the same parts.
        string plain = Path.Combine(root, "plain");
        SaveArchive.WritePlain(save, plain);
        Assert.Equal(texts.Keys.Order(StringComparer.Ordinal), SaveContainer.Read(plain).Keys.Order(StringComparer.Ordinal));
        Same(save, SaveArchive.Read(plain));
        Assert.Equal("The Convent (00:24:25)", SaveArchive.ReadHeader(plain).Description);
    }

    [Fact]
    public void A_save_made_in_developer_mode_is_marked_on_the_save_and_load_screens_and_one_made_without_is_as_before()
    {
        // Q337 (Vitomir's own): the header's developer mark, left out of a save made without developer mode, so that save is as before.
        var plainSave = Small();
        var marked = Small();
        marked.Header.Developer = true;
        var slots = new SaveSlotFiles(root);
        SaveArchive.Write(plainSave, slots.PathOf(1));
        SaveArchive.Write(marked, slots.PathOf(2));
        Assert.DoesNotContain("developer", SaveContainer.Read(slots.PathOf(1))["sections/classic/save.jsonc"], StringComparison.Ordinal);
        Assert.Contains("\"developer\": true", SaveContainer.Read(slots.PathOf(2))["sections/classic/save.jsonc"], StringComparison.Ordinal);
        Assert.Equal(("The Convent (00:24:25)", "The Convent (00:24:25) (developer mode)"), (slots.Description(1), slots.Description(2)));
        Same(marked, SaveArchive.Read(slots.PathOf(2)));
    }

    [Fact]
    public void A_save_of_1_0_to_1_2_s_layout_still_reads_as_it_was()
    {
        var save = Small();
        string path = Path.Combine(root, "SP4.vsave");
        SaveContainer.Write(path, SaveArchive.Parts(save));                    // the parts at the top, no manifest: as 1.2 wrote it
        Assert.Equal(OwnParts, SaveContainer.Read(path).Keys.Order(StringComparer.Ordinal));
        Same(save, SaveArchive.Read(path));
        Assert.Equal("The Convent (00:24:25)", SaveArchive.ReadHeader(path).Description);

        // And with a game's saves at hand, nothing to check it against: it loads.
        var game = new SaveService("classic") { Modules = [new SaveModule("classic", "0.1.0", "h")] };
        Same(save, SaveArchive.FromFile(SaveContainer.Read(path), game));
    }

    [Fact]
    public void A_save_is_checked_against_the_game_s_modules_before_any_of_it_is_read()
    {
        var game = new SaveService("classic") { Modules = [new SaveModule("classic", "0.1.0", "h")] };
        var texts = SaveArchive.Packed(Small()).ToDictionary(p => p.Name, p => p.Text, StringComparer.OrdinalIgnoreCase);
        Same(Small(), SaveArchive.FromFile(texts, game));

        // Another game's save, with a module this game lacks that kept a section of its own: every reason at once, as a save the
        // game cannot read.
        var manifest = SaveManifest.Read(texts["platform.jsonc"]);
        manifest.Game = "enhanced";
        manifest.Modules = [new SaveModule("classic", "0.1.0", "h"), new SaveModule("enhanced", "0.1.0", "h")];
        manifest.Sections.Add(new SaveSectionInfo("enhanced:look", "enhanced", 1, Optional: false));
        var other = new Dictionary<string, string>(texts, StringComparer.OrdinalIgnoreCase)
        {
            ["platform.jsonc"] = manifest.Write(),
            ["sections/enhanced/look.jsonc"] = "{}",
        };
        var refused = Assert.Throws<InvalidDataException>(() => SaveArchive.FromFile(other, game));
        var reasons = Assert.IsType<SaveRefusedException>(refused.InnerException).Reasons;
        Assert.Equal(["it is a save of the game enhanced, not classic", "it was played with the module enhanced 0.1.0, which this game does not have"], reasons);
        Assert.StartsWith("this save cannot be loaded: it is a save of the game enhanced", refused.Message);
        Same(Small(), SaveArchive.FromFile(other, saves: null));               // a tool's run checks nothing

        // A section the manifest lists and the file lacks.
        texts.Remove("sections/classic/party.jsonc");
        refused = Assert.Throws<InvalidDataException>(() => SaveArchive.FromFile(texts, game));
        Assert.Equal(["its section classic:party is missing"], Assert.IsType<SaveRefusedException>(refused.InnerException).Reasons);
    }
}
