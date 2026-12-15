// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Vitomir.Platform.Net;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The transport as the platform's (<see cref="NetPeer"/>, moved out of the classic game's engine with its seal, simulator,
/// connector seam, router work and trace): it carries a game's messages without knowing the game. Two transports connect,
/// sealed, and a reliable message crosses with no game's rules given; a tape is each transport's own, not the process's; and
/// with no rules (<see cref="WireRules"/>) a taped datagram is written as it was opened and an older wire is answered by silence.
/// The classic game's own use of it (its Hello's proof masked, an older build refused with 1.1's words) is the engine's tests'.
/// </summary>
public sealed class TransportTests
{
    /// <summary>A tape that records nothing and counts the clock readings and seeds it is asked for.</summary>
    sealed class Counting : INetTape
    {
        public int Clocks, Seeds;
        public long Clock(long live) { Clocks++; return live; }
        public int Seed(int live) { Seeds++; return live; }
        public bool Receive(Socket socket, byte[] buffer, ReceiveRead read, Func<byte[], int, byte[]> taped, out int length, out EndPoint from) =>
            read(buffer, out length, out from);
        public bool WrongPassword(bool live) => live;
    }

    static IPEndPoint Local(NetPeer peer) => new(IPAddress.Loopback, peer.Port);

    static bool Until(Func<bool> done, int ms, Action turn)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            turn();
            if (done()) return true;
            Thread.Sleep(2);
        }
        return done();
    }

    [Fact]
    public void Two_transports_connect_sealed_and_a_reliable_message_crosses_with_no_game_s_rules()
    {
        using var host = new NetPeer(0, seed: 1) { Listening = true, Sim = null };
        using var player = new NetPeer(0, seed: 2) { Sim = null };
        Assert.Null(host.Rules);
        var link = player.Connect(Local(host));
        INetConnection? there = null;
        byte[]? heard = null;
        bool ok = Until(() => heard is not null, 5_000, () =>
        {
            foreach (var e in host.Poll())
            {
                if (e.Kind == NetEventKind.Connected) there = e.Connection;
                if (e.Kind == NetEventKind.Message) heard = e.Data;
            }
            foreach (var e in player.Poll())
                if (e.Kind == NetEventKind.Connected) player.Send(link, Channel.Reliable, [7, 1, 2, 3]);
        });
        Assert.True(ok, "the message never crossed");
        Assert.NotNull(there);
        Assert.Equal([7, 1, 2, 3], heard!);
        Assert.Equal(link.Binding, there!.Binding);                                                  // one sealed session, both ends
        Assert.Equal(0, host.Stats.Junk + host.Stats.Unsealed + host.Stats.BadRecords);
    }

    [Fact]
    public void A_tape_is_its_own_transport_s_not_the_process_s()
    {
        var tape = new Counting();
        using var taped = new NetPeer(0, tape: tape) { Sim = null };
        Assert.Same(tape, taped.Tape);
        Assert.Equal(1, tape.Seeds);                                                                 // its tokens' seed, from the tape
        using var other = new NetPeer(0) { Sim = null };
        Assert.Null(other.Tape);
        int before = tape.Clocks;
        for (int i = 0; i < 5; i++) other.Poll();
        Assert.Equal(before, tape.Clocks);                                                           // another transport's clock is its own
        taped.Poll();
        Assert.True(tape.Clocks > before);                                                           // this one's goes through its tape
        using var seeded = new NetPeer(0, seed: 3, tape: new Counting()) { Sim = null };
        Assert.Equal(0, ((Counting)seeded.Tape!).Seeds);                                             // a seed given is not taped
    }

    [Fact]
    public void With_no_rules_a_taped_datagram_is_written_as_it_was_opened()
    {
        // An opened data packet whose first reliable record (message 0) begins with a kind and a length byte, as a game's hello might.
        var record = new byte[] { 2, 0, 0, 0, 0, 4, 9, 9, 9, 9, 1 };
        var packet = new byte[15 + 7 + record.Length];
        (packet[0], packet[1], packet[2]) = (NetPeer.Magic, NetPeer.Version, 0x84);
        packet[15] = (byte)Channel.Reliable;
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(20), (ushort)record.Length);
        record.CopyTo(packet, 22);
        Assert.Equal(packet, NetPeer.Masked(packet, packet.Length, null));
        // The same with rules naming that kind and place: the four bytes after the length zeroed, the rest as it was.
        var masked = NetPeer.Masked(packet, packet.Length, new WireRules(2, 5, null));
        Assert.Equal(new byte[4], masked.AsSpan(22 + 6, 4).ToArray());
        Assert.Equal(packet[..(22 + 6)], masked[..(22 + 6)]);
        Assert.Equal(packet[^1], masked[^1]);
        // Rules naming another kind change nothing.
        Assert.Equal(packet, NetPeer.Masked(packet, packet.Length, new WireRules(3, 5, null)));
    }

    [Fact]
    public void A_host_given_no_refusal_answers_an_older_wire_by_silence()
    {
        using var host = new NetPeer(0, seed: 1) { Listening = true, Sim = null };
        using var raw = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        raw.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        raw.ReceiveTimeout = 300;
        raw.SendTo(new byte[7] { NetPeer.Magic, NetPeer.OldVersion, 1, 0x34, 0x12, 0, 0 }, Local(host));
        Assert.True(Until(() => host.Stats.DatagramsIn > 0, 2_000, () => host.Poll()));
        var buffer = new byte[2048];
        var e = Assert.Throws<SocketException>(() => raw.Receive(buffer));
        Assert.Equal(SocketError.TimedOut, e.SocketErrorCode);
        Assert.Equal(0, host.Stats.OldWire);
        Assert.Equal(1, host.Stats.Junk);
    }
}
