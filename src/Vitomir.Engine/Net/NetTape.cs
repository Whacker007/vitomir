// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The replay harness's network half: Vitomir's own.
using System.Net;
using System.Net.Sockets;
using Vitomir.Platform.Net;

namespace Vitomir.Engine.Net;

/// <summary>
/// The program's tape for the network games it makes (Vitomir's own; <c>--record</c>, <c>--replay</c> and <c>--replay-check</c>). A
/// recording or a replay of the classic game puts its network half here (<see cref="Tape"/>, installed by the program's
/// <c>InputTape</c>), and every transport the game makes for its network play is made on it (<see cref="Peer"/>): the
/// transport's clock readings, its tokens' seed and the datagrams it takes go through the tape (the platform's
/// <see cref="INetTape"/>), and the session's own two answers a replay cannot work out again, the password's check and the
/// build and data check, are the transport's tape's (<see cref="GameServer"/>). With no tape (a test, a run not recorded) each
/// is the machine's own. The tape is each transport's, given when it is made: a test may give a host and its players their own.
/// </summary>
public static class NetTape
{
    /// <summary>The tape in force, or null.</summary>
    public static INetTape? Tape { get; set; }

    /// <summary>
    /// The network the game's transports are opened from: the platform's, given to the Classic game at the services door
    /// (<see cref="INetwork"/>, Q272 (a); <see cref="PlatformDoor.Network"/>), or one a test sets itself. A game with no door that
    /// offers one has no network: asked for, it says so.
    /// </summary>
    public static INetwork Network
    {
        get => network ?? PlatformDoor.Network
               ?? throw new InvalidOperationException("the game has no network: the program offers it at the services door (INetwork)");
        set => network = value;
    }
    static INetwork? network;

    /// <summary>A transport for the game's network play on <paramref name="port"/> (0: any free one), on the tape in force.</summary>
    public static INetPeer Peer(int port = 0) => Network.Open(port, tape: Tape);
}
