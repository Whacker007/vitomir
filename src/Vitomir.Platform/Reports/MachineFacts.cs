// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Runtime.InteropServices;

namespace Vitomir.Platform.Reports;

/// <summary>
/// The computer as a bug report describes it: the processor, the memory, the display adapters with their drivers, and the language
/// Windows runs in. Nothing that names the player or the computer. [Q397]
/// </summary>
public sealed record MachineFacts(string Processor, int LogicalProcessors, long MemoryBytes, IReadOnlyList<string> Adapters, string Language)
{
    /// <summary>
    /// Returns this computer's facts. The processor's name and the display adapters come from Windows' registry; elsewhere, or when it can't be
    /// read, the processor is "not known" and there are no adapters.
    /// </summary>
    public static MachineFacts ThisMachine() => new(
        ProcessorName() ?? "Not known",
        Environment.ProcessorCount,
        GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
        DisplayAdapters(),
        CultureInfo.CurrentCulture.Name is { Length: > 0 } culture ? culture : "Invariant");

    /// <summary>Returns the lines a report uses to describe these facts.</summary>
    public IEnumerable<string> Lines()
    {
        yield return $"Processor: {Processor} ({LogicalProcessors} logical processors)";
        yield return $"Memory: {Size(MemoryBytes)}";
        yield return Adapters.Count == 0 ? "Display Adapters: Not known" : $"Display Adapters: {string.Join("; ", Adapters)}";
        yield return $"Language: {Language}";
    }

    /// <summary>
    /// Returns the drive <paramref name="folder"/> is on, with its free and total space (<c>C: 120.4 GB free of 931.5 GB</c>), or why that
    /// can't be told.
    /// </summary>
    public static string FreeSpace(string folder)
    {
        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(folder));
            if (string.IsNullOrEmpty(root)) return "Not known";
            var drive = new DriveInfo(root);
            string name = root.TrimEnd('\\', '/') is { Length: > 0 } r ? r : root;
            return $"{name} {Size(drive.AvailableFreeSpace)} free of {Size(drive.TotalSize)}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return $"Not known ({e.Message})"; }
    }

    /// <summary>Returns a size as a player reads it: <c>63.7 GB</c>, <c>412 MB</c>.</summary>
    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 30):0.0} GB"),
        >= 1L << 20 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 20):0.0} MB"),
        >= 1L << 10 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 10):0} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes} bytes"),
    };

    static string? ProcessorName()
    {
        if (!OperatingSystem.IsWindows()) return RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim();
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }

    // Windows' class of display adapters (its GUID, GUID_DEVCLASS_DISPLAY): each adapter is a numbered key with its name and its driver's
    // version and date.
    static readonly string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\"
        + new Guid(0x4d36e968, 0xe325, 0x11ce, 0xbf, 0xc1, 0x08, 0x00, 0x2b, 0xe1, 0x03, 0x18).ToString("B");

    static IReadOnlyList<string> DisplayAdapters()
    {
        if (!OperatingSystem.IsWindows()) return [];
        var found = new List<string>();
        try
        {
            using var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(DisplayClass);
            if (root is null) return found;
            foreach (var name in root.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsAsciiDigit)).Order(StringComparer.Ordinal))
            {
                try
                {
                    using var adapter = root.OpenSubKey(name);
                    if (adapter?.GetValue("DriverDesc") is not string desc || desc.Length == 0) continue;
                    string version = adapter.GetValue("DriverVersion") as string ?? "";
                    string date = adapter.GetValue("DriverDate") as string ?? "";
                    string line = version.Length > 0 ? $"{desc.Trim()} (driver {version}{(date.Length > 0 ? $", {date}" : "")})" : desc.Trim();
                    if (!found.Contains(line, StringComparer.OrdinalIgnoreCase)) found.Add(line);
                }
                catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        return found;
    }
}
