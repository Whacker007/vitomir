// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Vitomir.Platform.Reports;

/// <summary>What a bug report package is asked to hold, and where it goes.</summary>
/// <param name="UserData">The user folder the logs, settings and saves are taken from (and its <c>Bug Reports</c> folder written).</param>
/// <param name="Report">The report itself (<c>report.txt</c>): the launcher's details, redacted again here.</param>
/// <param name="Redaction">What is removed from every text in the package; the host names found in the logs are added to it.</param>
/// <param name="When">When it is made (the zip's name).</param>
/// <param name="MadeBy">The version that made it (the README's first lines).</param>
public sealed record BugReportRequest(string UserData, string Report, Redaction Redaction, DateTime When, string MadeBy)
{
    /// <summary>The save folder whose newest save goes in, or null for none (<b>Include Most Recent Save</b> not checked).</summary>
    public string? SavesFolder { get; init; }

    /// <summary>The folder a copy goes to (<b>Copy Package to Desktop</b>), or null for none.</summary>
    public string? CopyTo { get; init; }

    /// <summary>The largest the zip may be, in bytes (<see cref="BugReportPackage.Limit"/>; a test may use a smaller one).</summary>
    public long Limit { get; init; } = BugReportPackage.Limit;
}

/// <summary>A package made: where it is, what is in it, and what was skipped to keep it under the limit.</summary>
public sealed record BugReportResult(string Path, long Bytes, int Files, string? Save, IReadOnlyList<string> Skipped)
{
    /// <summary>The copy on the desktop, or null.</summary>
    public string? Copied { get; init; }

    /// <summary>Why the copy couldn't be made, or null.</summary>
    public string? CopyProblem { get; init; }
}

/// <summary>
/// The bug report package: one zip a player attaches to a bug report on GitHub. It holds the launcher's report, the settings files, the
/// five most recent logs of each kind (the launcher's, the platform's and each game's, including the game's earlier runs), and the most
/// recent save when the player asks for it. Every text in it is redacted (<see cref="Redaction"/>), a README says what is in it and what
/// was removed, and it is kept under GitHub's 25 MB limit for an attachment. The packages are kept in the user folder's
/// <c>Bug Reports</c> folder, the ten most recent. [Q396–Q399]
/// </summary>
public static partial class BugReportPackage
{
    /// <summary>The folder in the user folder the packages are kept in.</summary>
    public const string FolderName = "Bug Reports";

    /// <summary>The start of a package's file name (<c>Vitomir-bug-report-20261214-023015.zip</c>).</summary>
    public const string Prefix = "Vitomir-bug-report-";

    /// <summary>How many packages the folder keeps, and how many logs of each kind a package holds.</summary>
    public const int Keep = 10, PerKind = 5;

    /// <summary>The largest a package may be: under GitHub's 25 MB limit for an attachment.</summary>
    public const long Limit = 24L << 20;

    /// <summary>A log longer than this keeps its start (<see cref="TextHead"/>) and its end, and says how much was cut.</summary>
    public const int TextCap = 16 << 20, TextHead = 2 << 20;

    /// <summary>The kind of file each item is.</summary>
    public enum ItemType { Text, Archive, Save }

    /// <summary>A file of the user folder a package may hold, under <see cref="Entry"/> (its path in the user folder, with /).</summary>
    public sealed record Item(string Path, string Entry, string Kind, DateTime WrittenUtc, ItemType Type, int Rank = 0);

    /// <summary>Returns the folder the packages are kept in.</summary>
    public static string FolderIn(string userData) => System.IO.Path.Combine(userData, FolderName);

    /// <summary>
    /// Returns the logs a package holds: in the user folder's <c>Logs</c> and each game's <c>Modules\&lt;id&gt;\Logs</c>, the five most
    /// recent of each kind (a kind is the name without its date or number: <c>game-…</c>, <c>platform-…</c>, <c>vitomir</c>,
    /// <c>net-trace</c>), and the five most recent earlier runs the game archived (<c>Archive\*.zip</c>). The newest of every kind
    /// comes first, then the next newest of every kind, and so on, which is the order a package keeps them in when it must skip some.
    /// </summary>
    public static IReadOnlyList<Item> Logs(string userData)
    {
        var folders = new List<(string Folder, string Entry)> { (System.IO.Path.Combine(userData, "Logs"), "Logs") };
        string modules = System.IO.Path.Combine(userData, "Modules");
        if (Directory.Exists(modules))
            foreach (var game in Directory.EnumerateDirectories(modules).Order(StringComparer.OrdinalIgnoreCase))
                folders.Add((System.IO.Path.Combine(game, "Logs"), $"Modules/{System.IO.Path.GetFileName(game)}/Logs"));
        var items = new List<Item>();
        foreach (var (folder, entry) in folders)
        {
            if (!Directory.Exists(folder)) continue;
            var texts = Directory.EnumerateFiles(folder)
                .Where(f => f.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                .Select(f => new FileInfo(f));
            foreach (var kind in texts.GroupBy(f => KindOf(f.Name)).OrderBy(g => g.Key, StringComparer.Ordinal))
                items.AddRange(kind.OrderByDescending(f => f.LastWriteTimeUtc).Take(PerKind)
                    .Select((f, rank) => new Item(f.FullName, $"{entry}/{f.Name}", kind.Key, f.LastWriteTimeUtc, ItemType.Text, rank)));
            string archive = System.IO.Path.Combine(folder, "Archive");
            if (Directory.Exists(archive))
                items.AddRange(new DirectoryInfo(archive).GetFiles("*.zip").OrderByDescending(f => f.LastWriteTimeUtc).Take(PerKind)
                    .Select((f, rank) => new Item(f.FullName, $"{entry}/Archive/{System.IO.Path.GetFileNameWithoutExtension(f.Name)}", "archive",
                                                  f.LastWriteTimeUtc, ItemType.Archive, rank)));
        }
        // Stable: within a rank, the folders' order and the kinds' order as found.
        return [.. items.Select((item, i) => (item, i)).OrderBy(p => p.item.Rank).ThenBy(p => p.i).Select(p => p.item)];
    }

    /// <summary>Returns a log's kind: its name up to the first digit or dot, in lower case (<c>game-20261214-0102.log</c> is <c>game</c>).</summary>
    public static string KindOf(string fileName) =>
        KindWord().Match(fileName) is { Success: true } m ? m.Value.ToLowerInvariant() : "other";

    /// <summary>
    /// Returns the settings files a package holds: the user folder's own (<c>settings.json</c>, <c>streamer.json</c>, its mark), the
    /// launcher's, each game's window settings (<c>Games\&lt;id&gt;</c>) and each game's own (<c>Modules\&lt;id&gt;\vitomir.ini</c>).
    /// </summary>
    public static IReadOnlyList<Item> Settings(string userData)
    {
        var items = new List<Item>();
        void Take(string folder, string entry)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var f in new DirectoryInfo(folder).GetFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                if ((f.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".ini", StringComparison.OrdinalIgnoreCase))
                    && f.Length <= 1 << 20)
                    items.Add(new Item(f.FullName, entry.Length == 0 ? f.Name : $"{entry}/{f.Name}", "settings", f.LastWriteTimeUtc, ItemType.Text));
        }
        Take(userData, "");
        Take(System.IO.Path.Combine(userData, "Launcher"), "Launcher");
        foreach (var top in new[] { "Games", "Modules" })
        {
            string folder = System.IO.Path.Combine(userData, top);
            if (!Directory.Exists(folder)) continue;
            foreach (var game in Directory.EnumerateDirectories(folder).Order(StringComparer.OrdinalIgnoreCase))
                Take(game, $"{top}/{System.IO.Path.GetFileName(game)}");
        }
        return items;
    }

    /// <summary>
    /// Returns the most recently written save in <paramref name="savesFolder"/> (a <c>.vsave</c> file, or a save kept as a folder of
    /// that name), its entry its path under <paramref name="userData"/>; null when there is none.
    /// </summary>
    public static Item? NewestSave(string savesFolder, string userData)
    {
        if (!Directory.Exists(savesFolder)) return null;
        var dir = new DirectoryInfo(savesFolder);
        var newest = dir.EnumerateFileSystemInfos("*.vsave").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
        if (newest is null) return null;
        string entry = System.IO.Path.GetRelativePath(userData, newest.FullName).Replace('\\', '/');
        if (entry.StartsWith("..", StringComparison.Ordinal)) entry = "Saves/" + newest.Name;
        return new Item(newest.FullName, entry, "save", newest.LastWriteTimeUtc, ItemType.Save);
    }

    /// <summary>Makes the package; throws an <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when it can't be written.</summary>
    public static BugReportResult Make(BugReportRequest request)
    {
        string folder = FolderIn(request.UserData);
        Directory.CreateDirectory(folder);
        string path = Unique(System.IO.Path.Combine(folder, Prefix + request.When.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".zip"));
        string part = path + ".part";

        // Everything is read first, so that every host name typed to join a game, wherever it shows, is hidden in every file.
        var settings = Settings(request.UserData);
        var logs = Logs(request.UserData);
        var save = request.SavesFolder is { } saves ? NewestSave(saves, request.UserData) : null;
        var notRead = new List<string>();
        var read = new Dictionary<Item, IReadOnlyList<(string Entry, string Text)>>();
        foreach (var item in settings.Concat(logs))
        {
            try
            {
                read[item] = item.Type == ItemType.Archive
                    ? [.. ArchiveTexts(item.Path).Select(t => ($"{item.Entry}/{t.Name}", t.Text))]
                    : [(item.Entry, ReadText(item.Path))];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { notRead.Add($"{item.Entry} - {e.Message}"); }
        }
        var secrets = read.Values.SelectMany(t => t).SelectMany(t => Redaction.JoinedHosts(t.Text).Concat(Redaction.LastAddresses(t.Text)));
        var redaction = request.Redaction.With(secrets);

        var skipped = new List<string>();
        int files = 0;
        string? saveIn = null;
        try
        {
            using (var stream = new FileStream(part, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    const long reserve = 64 << 10;                               // the README and the zip's directory
                    bool Fits(long estimate) => stream.Position + estimate + reserve <= request.Limit;
                    void Put(string entry, byte[] bytes, CompressionLevel level)
                    {
                        using var to = zip.CreateEntry(entry, level).Open();
                        to.Write(bytes);
                        files++;
                    }

                    Put("report.txt", Utf8(redaction.Apply(request.Report, addresses: false)), CompressionLevel.Optimal);
                    foreach (var item in settings)
                        if (read.TryGetValue(item, out var texts))
                            foreach (var (entry, text) in texts) Put(entry, Utf8(redaction.Apply(text)), CompressionLevel.Optimal);

                    if (save is not null)
                    {
                        var saveFiles = SaveFiles(save, notRead);
                        if (saveFiles.Count > 0 && Fits(saveFiles.Sum(f => (long)f.Bytes.Length)))
                        {
                            foreach (var (entry, bytes) in saveFiles) Put(entry, bytes, CompressionLevel.NoCompression);
                            saveIn = save.Entry;
                        }
                        else if (saveFiles.Count > 0) skipped.Add($"{save.Entry} - the save is too large to fit");
                    }

                    foreach (var item in logs)
                    {
                        if (!read.TryGetValue(item, out var texts)) continue;
                        var bytes = texts.Select(t => (t.Entry, Bytes: Utf8(redaction.Apply(t.Text)))).ToList();
                        if (!Fits(bytes.Sum(b => Deflated(b.Bytes)))) { skipped.Add(item.Entry); continue; }
                        foreach (var (entry, b) in bytes) Put(entry, b, CompressionLevel.Optimal);
                    }

                    Put("README.txt", Utf8(Readme(request, saveIn, skipped, notRead)), CompressionLevel.Optimal);
                }
            }
            File.Move(part, path);
        }
        catch
        {
            try { File.Delete(part); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
        Prune(folder);

        var result = new BugReportResult(path, new FileInfo(path).Length, files, saveIn, skipped);
        if (request.CopyTo is { } desk)
        {
            try
            {
                string copy = Unique(System.IO.Path.Combine(desk, System.IO.Path.GetFileName(path)));
                File.Copy(path, copy);
                result = result with { Copied = copy };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { result = result with { CopyProblem = e.Message }; }
        }
        return result;
    }

    /// <summary>Removes the oldest packages in <paramref name="folder"/> beyond the ten most recent (its own files only).</summary>
    public static void Prune(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var old in new DirectoryInfo(folder).GetFiles(Prefix + "*.zip").OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(Keep))
            try { old.Delete(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Returns a text file as it stands (one still being written is read as far as it is written). A file longer than
    /// <see cref="TextCap"/> keeps its first <see cref="TextHead"/> bytes and its end, with a line saying how much was cut.
    /// </summary>
    public static string ReadText(string path)
    {
        using var from = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return ReadText(from, from.Length);
    }

    static string ReadText(Stream from, long length)
    {
        if (length <= TextCap)
        {
            using var all = new StreamReader(from, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            return all.ReadToEnd();
        }
        var head = new byte[TextHead];
        from.ReadExactly(head);
        long cut = length - TextCap;
        if (from.CanSeek) from.Seek(length - (TextCap - TextHead), SeekOrigin.Begin);
        else { var skip = new byte[81920]; for (long left = cut; left > 0;) left -= from.Read(skip, 0, (int)Math.Min(skip.Length, left)); }
        using var tail = new StreamReader(from, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        return Encoding.UTF8.GetString(head)
               + $"{Environment.NewLine}[... {MachineFacts.Size(cut)} from the middle of this log not included ...]{Environment.NewLine}"
               + tail.ReadToEnd();
    }

    /// <summary>Returns the texts of an archived run (<c>Archive\Vitomir_….zip</c>): each of its log files, read as <see cref="ReadText(string)"/> reads one.</summary>
    public static IReadOnlyList<(string Name, string Text)> ArchiveTexts(string zipPath)
    {
        var texts = new List<(string, string)>();
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries.Where(e => e.Name.Length > 0).OrderBy(e => e.FullName, StringComparer.Ordinal))
        {
            using var from = entry.Open();
            texts.Add((entry.FullName.Replace('\\', '/'), ReadText(from, entry.Length)));
        }
        return texts;
    }

    static List<(string Entry, byte[] Bytes)> SaveFiles(Item save, List<string> notRead)
    {
        var files = new List<(string, byte[])>();
        try
        {
            if (File.Exists(save.Path)) files.Add((save.Entry, ReadBytes(save.Path)));
            else if (Directory.Exists(save.Path))
                foreach (var f in Directory.EnumerateFiles(save.Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                    files.Add(($"{save.Entry}/{System.IO.Path.GetRelativePath(save.Path, f).Replace('\\', '/')}", ReadBytes(f)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notRead.Add($"{save.Entry} - {e.Message}");
            files.Clear();
        }
        return files;

        static byte[] ReadBytes(string path)
        {
            using var from = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[from.Length];
            from.ReadExactly(bytes);
            return bytes;
        }
    }

    static string Readme(BugReportRequest request, string? save, IReadOnlyList<string> skipped, IReadOnlyList<string> notRead)
    {
        var w = new StringBuilder();
        w.AppendLine("Vitomir Bug Report Package");
        w.AppendLine($"Made {request.When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} by {request.MadeBy}.");
        w.AppendLine();
        w.AppendLine("Attach this zip file to your bug report on GitHub (https://github.com/Whacker007/vitomir/issues): drag it into the");
        w.AppendLine("comment box, or click the bar under the box and choose it. You can open the zip and read every file in it first.");
        w.AppendLine();
        w.AppendLine("What is in it:");
        w.AppendLine("- report.txt: Vitomir's version, your Windows and .NET versions, the processor, memory, display adapters and displays,");
        w.AppendLine("  the free space on the drives Vitomir uses, the graphics settings, the enabled modules, and the state of the imported");
        w.AppendLine("  original game files.");
        w.AppendLine("- Settings files: Vitomir's settings, the launcher's, and each game's.");
        w.AppendLine("- Logs: the five most recent logs of each kind from the launcher, the platform and each game, including the game's");
        w.AppendLine("  earlier runs (the Archive folders).");
        w.AppendLine(save is null
            ? "- No save. Check Include Most Recent Save when you make the package to include one."
            : $"- Save: {save}, the most recent save. It is included as the game saved it.");
        w.AppendLine();
        w.AppendLine("What was removed from the text files:");
        w.AppendLine("- Your Windows folder is written %USERPROFILE%, your Windows user name %USERNAME%, and the computer's name");
        w.AppendLine("  %COMPUTERNAME%.");
        w.AppendLine("- Network addresses and their ports, and any host name typed to join a network game, are written (hidden). The");
        w.AppendLine("  local loopback address (127.0.0.1) is kept.");
        w.AppendLine("- Passwords are never written to Vitomir's logs or settings.");
        w.AppendLine();
        w.AppendLine("What is still in it:");
        w.AppendLine("- In a network game, the logs include the chat lines and the names of the characters and the game.");
        w.AppendLine("- Folder names outside your Windows folder, such as where the original game and Vitomir are installed.");
        if (save is not null) w.AppendLine("- The save holds your character and your progress as the game saved them.");
        if (skipped.Count > 0)
        {
            w.AppendLine();
            w.AppendLine($"Skipped - to keep the package under {MachineFacts.Size(request.Limit)}:");
            foreach (var s in skipped) w.AppendLine("- " + s);
        }
        if (notRead.Count > 0)
        {
            w.AppendLine();
            w.AppendLine("Not read:");
            foreach (var s in notRead) w.AppendLine("- " + request.Redaction.Apply(s));
        }
        return w.ToString();
    }

    static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    /// <summary>Returns about how many bytes <paramref name="bytes"/> take compressed (deflated as the zip will deflate them).</summary>
    static long Deflated(byte[] bytes)
    {
        var counter = new CountingStream();
        using (var deflate = new DeflateStream(counter, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(bytes);
        return counter.Count + 128;
    }

    static string Unique(string path)
    {
        if (!File.Exists(path)) return path;
        string stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, System.IO.Path.GetFileNameWithoutExtension(path));
        for (int n = 2; ; n++)
            if (!File.Exists($"{stem}-{n}.zip")) return $"{stem}-{n}.zip";
    }

    sealed class CountingStream : Stream
    {
        public long Count;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => Count;
        public override long Position { get => Count; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Count += count;
        public override void Write(ReadOnlySpan<byte> buffer) => Count += buffer.Length;
    }

    [GeneratedRegex(@"^[A-Za-z]+(?:[-_][A-Za-z]+)*", RegexOptions.CultureInvariant)]
    private static partial Regex KindWord();
}
