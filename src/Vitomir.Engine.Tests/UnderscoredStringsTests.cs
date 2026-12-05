// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using Vitomir.Engine.Ui;
using Vitomir.Engine.Vfs;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **A mod's string table by its name alone**: as the game starts, 1.1 loads every `strings\` table whose name begins with an
/// underscore, after its four; Age of Redemption's `_aorMod.nls` is found that way, and a key the game states keeps the game's
/// text. A table without the underscore is not loaded until a chronicle names it.
/// </summary>
public sealed class UnderscoredStringsTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "vitomir-underscored-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(root, true); } catch (IOException) { } }

    [Fact]
    public void A_table_whose_name_begins_with_an_underscore_is_loaded_after_the_four_and_cannot_change_theirs()
    {
        Directory.CreateDirectory(root);
        using (var nob = ZipFile.Open(Path.Combine(root, "Resource.nob"), ZipArchiveMode.Create))
        {
            void Put(string name, string text)
            {
                using var w = new StreamWriter(nob.CreateEntry(name, CompressionLevel.NoCompression).Open());
                w.Write(text);
            }
            Put("strings/system.nls", "CAITIFF\tCaitiff\r\n");
            Put("strings/_mymod.nls", "CAITIFF\tClanless\r\nRPG_DISC_NOBLOODHEALINGSLOW\tMust wait until Blood Healing ritual is finished\r\n");
            Put("strings/_another.nls", "MY_OTHER\tAnother\r\n");
            Put("strings/prague.nls", "PRAGUE_ONLY\tPrague\r\n");
        }
        using var files = new GameFiles(root);

        var text = new Strings(files);

        Assert.Equal(["_another", "_mymod"], Strings.Underscored(files));
        Assert.Equal("Must wait until Blood Healing ritual is finished", text["RPG_DISC_NOBLOODHEALINGSLOW"]);
        Assert.Equal("Another", text["MY_OTHER"]);
        Assert.Equal("Caitiff", text["CAITIFF"]);                       // the game's own first
        Assert.Equal("PRAGUE_ONLY", text["PRAGUE_ONLY"]);               // a chronicle's table waits for its chronicle
        Assert.Equal(["system", "_another", "_mymod"], text.Loaded);
    }
}
