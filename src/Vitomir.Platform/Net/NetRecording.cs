// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A transport's recording, held in memory (Vitomir's own).
using System.Net;
using System.Net.Sockets;

namespace Vitomir.Platform.Net;

/// <summary>
/// A transport's recording, held in memory (<see cref="INetTape"/>). Recording writes, in order, every clock reading the transport takes,
/// its tokens' seed, every read of a datagram (what was taken, opened and masked as the game's rules say, or that nothing was waiting)
/// and the session's recorded answers. A replay gives them back in the same order, reading neither the clock nor the socket (whose
/// datagrams it drains and drops), so that a machine in a network game replays alone. A replay asked for anything other than what comes
/// next in the recording is out of step, and says so. Once <see cref="Stop"/>ped, or played to its end, it reads the live values and
/// writes nothing.
/// </summary>
public sealed class NetRecording : INetTape
{
    /// <summary>One thing the transport read: its kind, a number (a clock reading, a seed, an answer), and a datagram with where it came from.</summary>
    public readonly record struct Entry(string Kind, long Value, byte[]? Datagram = null, IPEndPoint? From = null, string? Text = null);

    readonly List<Entry> entries;
    int next;
    bool stopped;

    NetRecording(List<Entry> entries, bool replaying)
    {
        this.entries = entries;
        Replaying = replaying;
    }

    /// <summary>Returns a new, empty recording.</summary>
    public static NetRecording Record() => new([], replaying: false);

    /// <summary>Returns a replay of what <paramref name="recording"/> wrote.</summary>
    public static NetRecording Replay(NetRecording recording) => new([.. recording.Entries], replaying: true);

    /// <summary>Whether this is a replay (the transport's datagrams come from the recording).</summary>
    public bool Replaying { get; }

    /// <summary>What was written (a recording), or what is played (a replay).</summary>
    public IReadOnlyList<Entry> Entries => entries;

    /// <summary>How many of a replay's entries are still to be played (0 for a recording).</summary>
    public int Remaining => Replaying ? entries.Count - next : 0;

    /// <summary>Stops writing and playing: the live readings are used from now on (for a recording ended before its transport closes).</summary>
    public void Stop() => stopped = true;

    bool Live => stopped || (Replaying && next >= entries.Count);

    Entry Next(string kind)
    {
        var e = entries[next++];
        if (e.Kind != kind) throw new InvalidOperationException($"the network tape is out of step at its entry {next - 1}: it holds {e.Kind}, the replay asked for {kind}");
        return e;
    }

    public long Clock(long live)
    {
        if (Live) return live;
        if (Replaying) return Next("clock").Value;
        entries.Add(new Entry("clock", live));
        return live;
    }

    public int Seed(int live)
    {
        if (Live) return live;
        if (Replaying) return (int)Next("seed").Value;
        entries.Add(new Entry("seed", live));
        return live;
    }

    public bool Receive(Socket socket, byte[] buffer, ReceiveRead read, Func<byte[], int, byte[]> taped, out int length, out EndPoint from)
    {
        if (Live) return read(buffer, out length, out from);
        if (Replaying)
        {
            var drop = new byte[2048];
            EndPoint any = new IPEndPoint(IPAddress.IPv6Any, 0);
            try { while (socket.Available > 0) socket.ReceiveFrom(drop, ref any); }
            catch (SocketException) { }
            var e = Next("datagram");
            if (e.Datagram is not { } d)
            {
                (length, from) = (0, new IPEndPoint(IPAddress.Any, 0));
                return false;
            }
            d.CopyTo(buffer, 0);
            (length, from) = (d.Length, e.From!);
            return true;
        }
        bool got = read(buffer, out length, out from);
        entries.Add(got ? new Entry("datagram", length, taped(buffer, length), (IPEndPoint)from) : new Entry("datagram", -1));
        return got;
    }

    public bool WrongPassword(bool live)
    {
        if (Live) return live;
        if (Replaying) return Next("password").Value != 0;
        entries.Add(new Entry("password", live ? 1 : 0));
        return live;
    }

    public string? Differs(string? live)
    {
        if (Live) return live;
        if (Replaying) return Next("differs").Text;
        entries.Add(new Entry("differs", 0, Text: live));
        return live;
    }
}
