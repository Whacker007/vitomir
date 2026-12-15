// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The network trace of the last session (Vitomir's own, for a tester's log bundle): what the transport saw, a line per event, and every
// ten seconds each connection's round trip and counts, written to the game's Logs folder as net-trace.log (the previous session's kept
// as net-trace.prev.log), for a player to send with the bundle (LogBundle).
using System.Globalization;

namespace Vitomir.Platform.Net;

/// <summary>
/// The transport's trace. The first transport a process makes opens it once the program has named its folder (<see cref="Folder"/>);
/// each line is the wall-clock time and the line. It never throws (a trace that can't be written isn't written). It holds no message's
/// contents and no key: only knocks, answers, closes and their reasons, the limits and the drops, and the counts.
/// </summary>
public static class NetTrace
{
    /// <summary>The trace's file names in the Logs folder (the current one and the previous one).</summary>
    public const string FileName = "net-trace.log", Previous = "net-trace.prev.log";

    /// <summary>Where the trace goes (the game's Logs folder), set by the program at its start; null writes none (in a test).</summary>
    public static string? Folder { get; set; }

    /// <summary>What the trace's first line names after its date: the program and its build, set along with <see cref="Folder"/>.</summary>
    public static string Heading { get; set; } = "";

    static StreamWriter? writer;
    static readonly object gate = new();

    /// <summary>The trace's path, once it is open.</summary>
    public static string? Path { get; private set; }

    /// <summary>Writes a line to the trace, opening it the first time (and setting the previous session's aside).</summary>
    public static void Line(string line)
    {
        if (Folder is null) return;
        lock (gate)
        {
            try
            {
                if (writer is null)
                {
                    Directory.CreateDirectory(Folder);
                    string path = System.IO.Path.Combine(Folder, FileName), prev = System.IO.Path.Combine(Folder, Previous);
                    if (File.Exists(path)) File.Move(path, prev, overwrite: true);
                    writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
                    Path = path;
                    writer.WriteLine($"# Vitomir's network trace, {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}; {Heading}");
                    if (NetSim.Default is { } sim) writer.WriteLine($"# the wire simulated: {sim}");
                }
                writer.WriteLine($"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}  {line}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Closes the trace (for a test, or for the bundle before it reads the file).</summary>
    public static void Close()
    {
        lock (gate)
        {
            writer?.Dispose();
            writer = null;
        }
    }
}
