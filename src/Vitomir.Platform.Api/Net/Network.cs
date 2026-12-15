// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The network as a game reaches it through the services door.
using System.Net;
using System.Net.Sockets;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Net;

/// <summary>
/// The network, a platform service. A game asks it for a transport (<see cref="Open"/>: one UDP socket, a reliable ordered
/// channel and an unreliable one, with every connection sealed), sends and receives its own messages on it, and reads its
/// connections' state. The sealing, the router connector, the conditions simulator and the tape machinery belong to the platform,
/// behind this interface; a game's own messages, their reader and writer, and their meaning belong to the game.
/// </summary>
[Preview]
public interface INetwork
{
    /// <summary>
    /// Opens a transport on <paramref name="port"/> (0 for any free port), running on <paramref name="clock"/> (milliseconds; null for
    /// the wall clock), making its connection tokens from <paramref name="seed"/> (null for unseeded), and recorded or replayed through
    /// <paramref name="tape"/> (null for none).
    /// </summary>
    INetPeer Open(int port = 0, Func<long>? clock = null, int? seed = null, INetTape? tape = null);

    /// <summary>
    /// Sets the conditions simulator for every transport opened from now on, from <c>--net-sim</c>'s text (latency, jitter, loss, and
    /// so on; null keeps the environment's, <c>VITOMIR_NET_SIM</c>). Returns the line to show (what is simulated, or why the text
    /// couldn't be read), or null when nothing is simulated.
    /// </summary>
    string? Simulate(string? text);

    /// <summary>What the simulator does for a transport opened now, as a line, or null when nothing is simulated.</summary>
    string? Simulated { get; }

    /// <summary>Sets where a transport's trace is written (null keeps the folder set before), and the trace's first line, naming the game and its build.</summary>
    void Trace(string? folder, string heading);

    /// <summary>
    /// Parses <c>host</c>, <c>host:port</c>, <c>[v6]:port</c> or a bare IPv6 address, using <paramref name="defaultPort"/> when no
    /// port is given; host names are looked up. Returns null when it can't be parsed.
    /// </summary>
    IPEndPoint? ParseAddress(string text, int defaultPort = NetLimits.DefaultPort);

    /// <summary>How one machine reaches the other: the current connector (the direct one: a typed address, with the router asked to map the port).</summary>
    IConnector Connector { get; }

    /// <summary>
    /// Returns the proof of <paramref name="password"/> for the session named by the connection's <paramref name="binding"/>
    /// (<see cref="NetLimits.ProofLength"/> bytes; empty for no password). A joining machine sends this proof, never the password
    /// itself. The stretching and the keyed hash belong to the platform.
    /// </summary>
    byte[] Proof(string password, ReadOnlySpan<byte> binding);

    /// <summary>Returns whether <paramref name="proof"/> proves <paramref name="password"/> for the session named by <paramref name="binding"/> (in constant time).</summary>
    bool Proves(string password, ReadOnlySpan<byte> binding, ReadOnlySpan<byte> proof);
}

/// <summary>
/// How one machine reaches the other. The host offers itself (<see cref="Offer"/>: its port is made reachable, with a line that says
/// where players can join); a player finds the host from what it was given (<see cref="Find"/>: a typed address, or a code a future
/// connector provides), and the transport knocks on the address returned. <see cref="BeforeKnock"/> is when a connector that opens a
/// path first (hole punching: both ends sending to each other's outside address at once) does so on the game's own socket. A relay
/// would return its own address from <see cref="Find"/> and forward the sealed datagrams, which it can't read.
/// </summary>
[Preview]
public interface IConnector
{
    /// <summary>Its name, for console lines ("direct" for the direct connector).</summary>
    string Name { get; }

    /// <summary>The host's side: makes UDP <paramref name="port"/> reachable from outside, reporting the result on <paramref name="log"/>.</summary>
    Task Offer(int port, Action<string> log);

    /// <summary>The player's side: returns where to knock for <paramref name="given"/> (an address, <c>host[:port]</c>), or null when it can't be parsed.</summary>
    IPEndPoint? Find(string given, int defaultPort = NetLimits.DefaultPort);

    /// <summary>Called just before the transport knocks on <paramref name="host"/> from <paramref name="peer"/>'s socket (the direct connector does nothing).</summary>
    void BeforeKnock(INetPeer peer, IPEndPoint host);
}

/// <summary>The wire's limits and constants, as a game needs them.</summary>
[Preview]
public static class NetLimits
{
    /// <summary>1.1's own port (<c>htons(0x1382)</c>), kept for continuity.</summary>
    public const int DefaultPort = 4994;
    /// <summary>The wire's version: 2, the sealed session (previously 1; an older build's join is answered with the game's refusal).</summary>
    public const byte Version = 2;
    /// <summary>The largest message that fits in one datagram (a longer reliable message is split into pieces, up to <see cref="MaxReliableMessage"/>).</summary>
    public const int MaxMessage = 1168;
    /// <summary>The largest reliable message: 1 MiB, about nine hundred pieces.</summary>
    public const int MaxReliableMessage = 1 << 20;
    /// <summary>How long a connection attempt keeps knocking.</summary>
    public const int ConnectTimeoutMs = 5_000;
    /// <summary>The length of a password proof (<see cref="INetwork.Proof"/>).</summary>
    public const int ProofLength = 32;
    /// <summary>Returns whether a reliable message of <paramref name="length"/> bytes can be sent.</summary>
    public static bool Fits(int length) => length <= MaxReliableMessage;
}

/// <summary>Which channel a message goes on.</summary>
[Preview]
public enum Channel : byte
{
    /// <summary>For messages superseded by the next one: positions, headings, animations. Can be lost or reordered.</summary>
    Unreliable = 0,
    /// <summary>Arrives exactly once, in the order sent: joins, chat, things created and removed, orders.</summary>
    Reliable = 1,
}

/// <summary>One end of a connection, as the transport tracks it.</summary>
[Preview]
public interface INetConnection
{
    /// <summary>Where the other end is.</summary>
    IPEndPoint Remote { get; }
    /// <summary>The number the connecting side chose, which identifies this connection in every packet.</summary>
    uint Token { get; }
    /// <summary>Whether this end requested the connection (a player) rather than accepted it.</summary>
    bool Outgoing { get; }
    /// <summary>Whether the handshake has finished.</summary>
    bool Open { get; }
    /// <summary>Whether it has closed.</summary>
    bool Closed { get; }
    /// <summary>Why it closed, or null.</summary>
    string? Reason { get; }
    /// <summary>The smoothed round trip, in milliseconds.</summary>
    float RoundTripMs { get; }
    /// <summary>The number of round trips measured on it since it began.</summary>
    int RoundTripsMeasured { get; }
    /// <summary>The shortest round trip measured (0 before the first).</summary>
    float RoundTripLeastMs { get; }
    /// <summary>The longest round trip measured (0 before the first).</summary>
    float RoundTripMostMs { get; }
    /// <summary>When it began, on its transport's clock (milliseconds).</summary>
    long StartedMs { get; }
    /// <summary>Whatever the game wants to attach to it (the player's slot).</summary>
    object? Tag { get; set; }
    /// <summary>The session's identity: the same at both ends once the handshake is done (a password proof is made over it). Empty before that.</summary>
    byte[] Binding { get; }
    /// <summary>How many reliable messages are waiting for their acknowledgement.</summary>
    int Unacknowledged { get; }
}

/// <summary>What <see cref="INetPeer.Poll"/> reports.</summary>
[Preview]
public readonly record struct NetEvent(NetEventKind Kind, INetConnection? Connection, byte[] Data, IPEndPoint? From = null)
{
    /// <summary>Why the connection closed, or null.</summary>
    public string? Reason => Connection?.Reason;
}

/// <summary>What happened on a transport.</summary>
[Preview]
public enum NetEventKind
{
    /// <summary>A connection finished its handshake.</summary>
    Connected,
    /// <summary>A connection closed: a goodbye, a timeout, or a refusal.</summary>
    Disconnected,
    /// <summary>A message arrived on a connection.</summary>
    Message,
    /// <summary>A datagram from outside any connection: a LAN query, or the answer to one.</summary>
    Datagram,
}

/// <summary>
/// What a transport has received and dropped: every datagram read and sent, and each kind of rejected input from a remote. These are
/// counts for the tests and the trace, never a reason to throw.
/// </summary>
[Preview]
public sealed class NetStats
{
    /// <summary>Datagrams and bytes read and sent.</summary>
    public long DatagramsIn, DatagramsOut, BytesIn, BytesOut;
    /// <summary>Dropped datagrams: too short, not Vitomir's, an unknown kind, or a body that can't be read.</summary>
    public long Junk;
    /// <summary>Sealed datagrams that didn't open (no such connection, a wrong key, tampered), or plain ones where only sealed ones are allowed.</summary>
    public long Unsealed;
    /// <summary>Sealed datagrams whose packet number was already used (resent by someone on the path).</summary>
    public long Replayed;
    /// <summary>Knocks and datagrams past an address's limit, and knocks past the connections' bound.</summary>
    public long Limited;
    /// <summary>Records in an opened datagram that can't be read, or that would exceed a limit.</summary>
    public long BadRecords;
    /// <summary>Messages the game couldn't read (<see cref="INetPeer.Nonsense"/>).</summary>
    public long BadMessages;
    /// <summary>Knocks from an older build answered with the game's refusal (wire version 1; <see cref="WireRules.OlderRefusal"/>).</summary>
    public long OldWire;
    /// <summary>Connections closed for nonsense.</summary>
    public long ClosedForNonsense;

    public override string ToString() =>
        $"{DatagramsIn} in ({BytesIn:N0} B), {DatagramsOut} out ({BytesOut:N0} B); dropped: {Junk} junk, {Unsealed} unsealed, {Replayed} replayed, " +
        $"{Limited} past a limit, {BadRecords} bad records, {BadMessages} bad messages; {OldWire} older builds refused, {ClosedForNonsense} closed for nonsense";
}

/// <summary>
/// One UDP socket and every connection over it (<see cref="INetwork.Open"/>): the host's connections with its players, or a
/// player's connection with the host. <see cref="Poll"/> reads whatever has arrived and writes whatever is due, from the game's own
/// loop, so a game never sees a message arrive in the middle of its step.
/// </summary>
[Preview]
public interface INetPeer : IDisposable
{
    /// <summary>The port it is bound to.</summary>
    int Port { get; }
    /// <summary>The tape it was opened with, or null.</summary>
    INetTape? Tape { get; }
    /// <summary>What it must know about the game's messages (a secret masked on a tape, an older wire's refusal), or null.</summary>
    WireRules? Rules { get; set; }
    /// <summary>The fraction of outgoing datagrams to drop (for tests), 0 to 1.</summary>
    double DropRate { get; set; }
    /// <summary>What it has received and dropped.</summary>
    NetStats Stats { get; }
    /// <summary>Where its log lines go (a connection closed for nonsense, and so on), or null.</summary>
    Action<string>? Log { get; set; }
    /// <summary>Whether it accepts connections (a host).</summary>
    bool Listening { get; set; }
    /// <summary>How many unreadable messages a connection can send in a window before it is closed.</summary>
    int NonsenseAllowed { get; set; }
    /// <summary>How many knocks an address can make in a window.</summary>
    int KnocksAllowed { get; set; }
    /// <summary>When it last polled, on its clock (milliseconds).</summary>
    long LastPolledMs { get; }
    /// <summary>Its connections, open or opening.</summary>
    IEnumerable<INetConnection> Connections { get; }

    /// <summary>Requests a connection to <paramref name="host"/>: knocks until it answers, then raises <see cref="NetEventKind.Connected"/>.</summary>
    INetConnection Connect(IPEndPoint host);
    /// <summary>Queues a message on <paramref name="channel"/>, sent with the next <see cref="Poll"/> or <see cref="Flush"/>.</summary>
    void Send(INetConnection connection, Channel channel, byte[] message);
    /// <summary>Sends whatever is due now.</summary>
    void Flush();
    /// <summary>Sends a datagram outside any connection (a LAN query, or the answer to one).</summary>
    void SendDatagram(IPEndPoint to, byte[] payload);
    /// <summary>Closes the connection once everything sent on it is acknowledged, or after <paramref name="withinMs"/> regardless.</summary>
    void DisconnectWhenDelivered(INetConnection connection, string reason, int withinMs = 2000);
    /// <summary>Closes the connection now, telling the far end <paramref name="reason"/>.</summary>
    void Disconnect(INetConnection connection, string reason = "bye");
    /// <summary>Reads what has arrived and writes what is due; returns what happened.</summary>
    IReadOnlyList<NetEvent> Poll();
    /// <summary>Sends a heartbeat on every connection without reading anything (for a machine busy loading).</summary>
    void KeepAlive();
    /// <summary>Runs <see cref="KeepAlive"/> on its own thread until the returned object is disposed.</summary>
    IDisposable KeepAliveWhile();
    /// <summary>
    /// Reports that the game couldn't read a message: it is counted, and the connection is closed if it keeps sending them. Returns
    /// whether it was the first in its window (so the game logs its line once).
    /// </summary>
    bool Nonsense(INetConnection connection, string what);
}

/// <summary>
/// The game's UDP port is held by another program. (A second host started while the first was still running used to die with an
/// unhandled <c>SocketException (10013)</c>.) The platform's transport (<see cref="INetwork.Open"/>) throws this instead of the
/// socket's own exception, with a single plain line for the host to show (<see cref="Message"/>): the port, that another program
/// holds it, and <c>--port</c> to choose another. It is still a <see cref="SocketException"/>, so the menus' own refusal (1.1's
/// <c>UI_NET_CREATEGAMEERROR</c> box) shows the line as it would for any socket error.
/// </summary>
[Preview]
public sealed class PortTakenException(int port, SocketException inner) : SocketException(inner.ErrorCode)
{
    /// <summary>The requested port.</summary>
    public int Port { get; } = port;

    public override string Message =>
        $"UDP port {Port} is already held by another program (another Vitomir host?): close it, or choose another port with --port";

    /// <summary>Returns whether a bind failed because the port is in use: EADDRINUSE, or Windows's WSAEACCES (10013) for a port held exclusively.</summary>
    public static bool Taken(SocketException e) => e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied;
}
