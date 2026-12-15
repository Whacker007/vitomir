// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The network half of the replay harness, as the transport sees it.
using System.Net;
using System.Net.Sockets;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Net;

/// <summary>
/// What a transport reads from outside, exposed so a replay harness can reach it. A host's world depends on its players'
/// datagrams, which arrive by the wall clock; the transport keeps time by its own clock (resends, heartbeats, timeouts) and makes
/// its connection tokens from an unseeded generator. A transport given a tape (<see cref="INetwork.Open"/>) routes all three
/// through it: a recording writes each datagram read, each clock reading and the tokens' seed; a replay reads them from the tape
/// instead of the socket or the clock, so a host or a player can replay alone, without the other machine. A transport with no tape
/// (a test, an unrecorded run) reads its own. The tape belongs to the transport, not the process: a host and its players in one
/// process each have their own, or none.
/// </summary>
[Preview]
public interface INetTape
{
    /// <summary>Returns a clock reading: the live one (written to the tape), or the recorded one.</summary>
    long Clock(long live);

    /// <summary>Returns a generator's seed: the live one (written to the tape), or the recorded one.</summary>
    int Seed(int live);

    /// <summary>
    /// Gets the next datagram for the transport, or returns false when none is waiting: either read and written to the tape, or the
    /// recorded one (with the socket's own drained and dropped). <paramref name="read"/> is the transport's own read of one datagram
    /// <b>after it is opened</b> (a sealed datagram's plain packet, so a tape holds the messages and never a key; false when nothing is
    /// waiting), and <paramref name="taped"/> returns the part the tape writes (with a secret the game names masked:
    /// <see cref="WireRules"/>).
    /// </summary>
    bool Receive(Socket socket, byte[] buffer, ReceiveRead read, Func<byte[], int, byte[]> taped, out int length, out EndPoint from);

    /// <summary>Returns a join's password check in a game with a password: the live answer (written to the tape), or the recorded one.</summary>
    bool WrongPassword(bool live);

    /// <summary>Returns a join's build and data check: the live answer (written to the tape; null means they match), or the recorded one.</summary>
    string? Differs(string? live) => live;

    /// <summary>
    /// Whether this tape is being replayed. If so, the transport's datagrams come from the tape, not the socket, whose datagrams are
    /// dropped. A recording returns false: it reads the socket as a game does and writes what it read.
    /// </summary>
    bool Replaying => false;
}

/// <summary>The transport's own read of one datagram (false when none is waiting).</summary>
[Preview]
public delegate bool ReceiveRead(byte[] buffer, out int length, out EndPoint from);

/// <summary>
/// What the transport has to know about a game's own messages. The transport carries a game's messages without reading them, except
/// in two places, and a game describes both here. (1) <b>A secret on a tape</b>: a connection's first reliable message of kind
/// <see cref="SecretKind"/> (a game's hello) holds, at <see cref="SecretAt"/>, a length byte followed by that many bytes derived from
/// a password; a tape writes them as zeros. (2) <b>A join on an older wire</b>: a knock in wire version 1 (before sealing) is accepted
/// in that version and its first reliable message is answered with <see cref="OlderRefusal"/>, the game's own refusal, so the older
/// build can say why. Without one, an older wire's datagrams are dropped. A transport given no rules masks nothing and doesn't
/// answer older wires.
/// </summary>
/// <param name="SecretKind">The kind (first byte) of the first reliable message that carries the secret.</param>
/// <param name="SecretAt">The position of the secret's length byte in that message; the secret's bytes follow it.</param>
/// <param name="OlderRefusal">The message sent in answer to an older wire's first reliable message, or null.</param>
[Preview]
public sealed record WireRules(byte SecretKind, int SecretAt, byte[]? OlderRefusal);
