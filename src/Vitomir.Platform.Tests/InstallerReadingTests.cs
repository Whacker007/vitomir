// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using System.Text;
using Vitomir.Platform.PlayerModules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// **Installers read without running them** (2026-12-02, Q157): a cabinet (MSZIP, its blocks' window carried over) and a Windows
/// Installer package (its compound file, its string pool and tables, its embedded cabinet, its shortcut's <c>-user</c>). Both made
/// for these tests with the free tools (gcab; wixl, msitools'): nothing of any game's in them.
/// </summary>
public sealed class InstallerReadingTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("vitomir-installers-").FullName;

    public void Dispose() { try { Directory.Delete(root, recursive: true); } catch (IOException) { } }

    /// <summary><c>a.txt</c> (<c>abcdefgh</c> ten thousand times: 80,000 bytes, three MSZIP blocks reaching back into each other) and
    /// <c>sub\c.txt</c> (<c>hello</c>), by <c>gcab -c -z</c>.</summary>
    static readonly byte[] Cab = Convert.FromBase64String(
        "TVNDRgAAAAA9AQAAAAAAACwAAAAAAAAAAwEBAAIAAAAAAAAAXAAAAAMAAQCAOAEAAAAAAAAAg13RCSAAYS50eHQABQAAAIA4AQAAAINd0QkgAH" +
        "N1YlxjLnR4dACP7fNwSgAAgENL7cUxAQAgCACwrAgI/RMYxO1ZnKy+s2Hbtm3btm3btm3btm3btm3btm3btm3btm3btm3btm3btm3btm3btm3b" +
        "tm3btm3b9sc/j+3zcEoAAIBDS+3FMQEAIAgAsKwICP0TGMTtWZysvrNh27Zt27Zt27Zt27Zt27Zt27Zt27Zt27Zt27Zt27Zt27Zt27Zt27Zt27" +
        "Zt27Zt2/bHP/urNGc1AIU4Q0vtxaENACAMALBbBwwmlvC/w3BGaxpjrtynwrZt27Zt27Zt27Zt27Zt27Zt27Zt+1/ZfR8=");

    /// <summary>
    /// A package (gzipped) that installs <c>Game\MyMod\mymod.nob</c> (a zip holding <c>materials/mymod/stone.tga</c>) and
    /// <c>Game\materials\Prague\wall.tga</c>, with a shortcut started <c>-console -user MyMod</c>, its cabinet embedded; by wixl.
    /// </summary>
    static readonly byte[] MsiGz = Convert.FromBase64String(
        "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" +
        "+++t/prrjyH3SSW5IAKgAA");

    static byte[] Msi()
    {
        using var gz = new GZipStream(new MemoryStream(MsiGz), CompressionMode.Decompress);
        var m = new MemoryStream(); gz.CopyTo(m); return m.ToArray();
    }

    [Fact]
    public void A_cabinet_reads_whole_across_its_MSZIP_blocks()
    {
        var files = Cabinet.Read(Cab).ToDictionary(f => f.Name, f => f.Data);
        Assert.Equal(["a.txt", "sub/c.txt"], files.Keys.Order());
        Assert.Equal(string.Concat(Enumerable.Repeat("abcdefgh", 10000)), Encoding.ASCII.GetString(files["a.txt"]));
        Assert.Equal("hello", Encoding.ASCII.GetString(files["sub/c.txt"]));
    }

    [Fact]
    public void A_Windows_Installer_package_gives_its_files_where_it_installs_them_and_its_start_line()
    {
        string path = Path.Combine(root, "mod.msi");
        File.WriteAllBytes(path, Msi());
        var msi = new WindowsInstaller(path);
        Assert.Equal(["MyMod/mymod.nob", "materials/Prague/wall.tga"], msi.Files.Select(f => f.Path).Order(StringComparer.Ordinal));
        Assert.Equal(["-console -user MyMod"], msi.StartLines);
        using var zip = new ZipArchive(new MemoryStream(msi.Files.Single(f => f.Path.EndsWith(".nob", StringComparison.Ordinal)).Data));
        Assert.Equal("materials/mymod/stone.tga", Assert.Single(zip.Entries).FullName);
    }

    [Fact]
    public void A_package_added_is_imported_as_the_folder_it_installs_with_its_user_folder_the_mods_data()
    {
        string path = Path.Combine(root, "mod.msi");
        File.WriteAllBytes(path, Msi());
        var report = PlayerModuleImport.Run(path, Path.Combine(root, "store"), new ModuleImportOptions(), TestContext.Current.CancellationToken);
        Assert.True(report.Accepted, report.Refusal);
        Assert.True(File.Exists(Path.Combine(report.Module!.DataFolder, "mymod.nob")));
        Assert.True(File.Exists(Path.Combine(report.Module.DataFolder, "materials", "Prague", "wall.tga")));
        Assert.Contains(report.Notes, n => n.Contains("-user MyMod (its shortcut)", StringComparison.Ordinal));
    }
}
