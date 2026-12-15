// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The connector seam (Vitomir's own). How a machine comes to have its peer's address, and how a host makes itself reachable, is one
// interface, so that a way that needs someone's server (a rendezvous for hole punching, or a relay) can be put in its place later without
// the game, the session or the transport changing. Today's one way is the direct one: the player types the host's address (or the LAN
// finder's row gives it), and the host asks its router (UPnP, NAT-PMP, PCP; PortMapping).
using System.Net;

namespace Vitomir.Platform.Net;

/// <summary>
/// The direct way: the address as typed (with names looked up), and the host's router asked to map the port
/// (<see cref="PortMapping.MapInBackground"/>); no server, Vitomir's or anyone else's.
/// </summary>
public sealed class DirectConnector : IConnector
{
    public string Name => "direct";

    public Task Offer(int port, Action<string> log) => PortMapping.MapInBackground(port, log);

    public IPEndPoint? Find(string given, int defaultPort = NetPeer.DefaultPort) => NetPeer.ParseAddress(given, defaultPort);

    public void BeforeKnock(INetPeer peer, IPEndPoint host) { }
}

/// <summary>The way in force: the direct one, until another is built and chosen.</summary>
public static class Connectors
{
    /// <summary>The connector every host and player uses.</summary>
    public static IConnector Current { get; set; } = new DirectConnector();
}
