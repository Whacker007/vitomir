// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The platform's own session over the transport (Vitomir's own).
using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Text;
using Vitomir.Platform.Core;
using Vitomir.Platform.Saves;

namespace Vitomir.Platform.Net;

/// <summary>
/// A game as the platform's session sees it: its world, the world's orders (<see cref="Orders"/>), the save service that holds its state
/// (the world's section and the modules', <see cref="SaveService.Parts"/>), and what identifies it for a join's check: the game and its
/// modules, with their versions and file hashes, which must be the same on every machine.
/// </summary>
public sealed record SessionGame(World World, Orders Orders, SaveService Saves)
{
    /// <summary>The game's name (the save service's).</summary>
    public string Name => Saves.Game;

    /// <summary>The modules, as a join compares them: <c>id version hash</c>, in order.</summary>
    public IEnumerable<string> Modules => Saves.Modules.Select(m => $"{m.Id} {m.Version} {m.Hash}");
}

/// <summary>
/// The platform's session messages (Vitomir's own). One byte names a message; numbers are little-endian; a text is its UTF-8 length (two
/// bytes) followed by its bytes. Everything a remote sends is read within bounds, and what doesn't read is nonsense
/// (<see cref="INetPeer.Nonsense"/>).
/// </summary>
public static class SessionWire
{
    /// <summary>The session's version, sent in every Hello: a join with a different version is refused, naming both.</summary>
    public const int Version = 1;

    /// <summary>The most seats a game has, including the host's (0).</summary>
    public const int MostSeats = 8;

    /// <summary>The host sends its state, when it has changed, at most every this many ticks (ten a second, as in the <c>rounds</c> style).</summary>
    public const int StateEveryTicks = 12;

    /// <summary>The messages.</summary>
    public enum Kind : byte
    {
        /// <summary>A player's first message: the session's version, the password's proof, the game and its modules.</summary>
        Hello = 1,
        /// <summary>The host's answer: the player's seat, and the world as it stands.</summary>
        Welcome = 2,
        /// <summary>The host's refusal of a join, with the reason.</summary>
        Refused = 3,
        /// <summary>A player's order: its number, its kind and its words.</summary>
        Order = 4,
        /// <summary>The host's answer to an order: its number, the tick it was taken at, and why it was refused (if it was).</summary>
        Taken = 5,
        /// <summary>The world as it stands at a tick, from the host.</summary>
        State = 6,
    }

    /// <summary>Where a Hello's password proof is: its length byte, after the kind and the version's four bytes.</summary>
    public const int HelloProofAt = 5;

    /// <summary>What the transport must know about the session's messages: the Hello's proof, masked on a recording; no older wire is answered.</summary>
    public static readonly WireRules Rules = new((byte)Kind.Hello, HelloProofAt, null);

    /// <summary>A message being written.</summary>
    internal sealed class Writer(Kind kind)
    {
        readonly List<byte> bytes = [(byte)kind];

        public Writer I32(int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); bytes.AddRange(b); return this; }

        public Writer I64(long v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, v); bytes.AddRange(b); return this; }

        public Writer U32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); bytes.AddRange(b); return this; }

        public Writer Str(string s)
        {
            var b = Encoding.UTF8.GetBytes(s);
            if (b.Length > ushort.MaxValue) throw new ArgumentException("a text too long for the session's messages", nameof(s));
            Span<byte> n = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(n, (ushort)b.Length);
            bytes.AddRange(n);
            bytes.AddRange(b);
            return this;
        }

        /// <summary>Writes bytes with their length in one byte (at most 255).</summary>
        public Writer Short(byte[] b)
        {
            if (b.Length > 255) throw new ArgumentException("too long", nameof(b));
            bytes.Add((byte)b.Length);
            bytes.AddRange(b);
            return this;
        }

        /// <summary>Writes bytes with their length in four bytes.</summary>
        public Writer Long(byte[] b) { I32(b.Length); bytes.AddRange(b); return this; }

        public byte[] ToArray() => [.. bytes];
    }

    /// <summary>A message being read; every read stays in bounds, and <see cref="Bad"/> is set once one doesn't.</summary>
    internal sealed class Reader(byte[] data)
    {
        int at = 1;

        public Kind Kind => data.Length > 0 ? (Kind)data[0] : 0;

        public bool Bad { get; private set; }

        bool Take(int n, out int from)
        {
            from = at;
            if (Bad || n < 0 || at + n > data.Length) { Bad = true; return false; }
            at += n;
            return true;
        }

        public int I32() => Take(4, out int f) ? BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(f)) : 0;

        public long I64() => Take(8, out int f) ? BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(f)) : 0;

        public uint U32() => Take(4, out int f) ? BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(f)) : 0;

        public string Str()
        {
            if (!Take(2, out int f)) return "";
            int n = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(f));
            return Take(n, out int s) ? Encoding.UTF8.GetString(data, s, n) : "";
        }

        public byte[] Short()
        {
            if (!Take(1, out int f)) return [];
            int n = data[f];
            return Take(n, out int s) ? data.AsSpan(s, n).ToArray() : [];
        }

        public byte[] Long()
        {
            int n = I32();
            return Take(n, out int s) ? data.AsSpan(s, n).ToArray() : [];
        }

        /// <summary>Whether everything was read, and in bounds.</summary>
        public bool Whole => !Bad && at == data.Length;
    }

    /// <summary>Packs the game's state for the wire: its save's parts, deflated.</summary>
    internal static byte[] Pack(SaveService saves)
    {
        using var raw = new MemoryStream();
        using (var z = new DeflateStream(raw, CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new BinaryWriter(z, Encoding.UTF8, leaveOpen: true))
        {
            var parts = saves.Parts();
            w.Write(parts.Count);
            foreach (var (name, text) in parts) { w.Write(name); w.Write(text); }
        }
        return raw.ToArray();
    }

    /// <summary>Unpacks the game's state from the wire (<see cref="Pack"/>), or returns null when it can't be read.</summary>
    internal static Dictionary<string, string>? Unpack(byte[] packed)
    {
        try
        {
            using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var r = new BinaryReader(z, Encoding.UTF8);
            int n = r.ReadInt32();
            if (n is < 0 or > 10_000) return null;
            var parts = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < n; i++) parts[r.ReadString()] = r.ReadString();
            return parts;
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException or IOException) { return null; }
    }
}

/// <summary>A seat in a hosted game: its number, its connection, and the orders it sent that are waiting to be taken (their numbers, in order).</summary>
public sealed class SessionSeat
{
    internal SessionSeat(int number, INetConnection connection)
    {
        Number = number;
        Connection = connection;
    }

    public int Number { get; }

    public INetConnection Connection { get; }

    internal readonly Queue<(uint Number, Order Order)> Asked = new();
}

/// <summary>
/// The host of a game played over the platform's session (Vitomir's own; host-authoritative: the host's world is the only one). A
/// player's machine joins with the session's version, its game and modules, and the password proved (never sent); the host checks them (a
/// replay takes the recording's answers to the password and to the game's check) and gives it a seat and the world as it stands, or
/// refuses it with the reason. The player's orders are put to the host's world as its seat's, in the order they arrive, and the player is
/// told the tick each was taken at. The world's state goes to every player at most every <see cref="SessionWire.StateEveryTicks"/> ticks
/// when it has changed, and after every tick in which an order was taken. A player that leaves, or is lost, frees its seat. The program
/// polls it before each tick (<see cref="Poll"/>) and tells it about each tick afterwards (<see cref="Stepped"/>).
/// </summary>
public sealed class SessionHost : IDisposable
{
    readonly INetPeer peer;
    readonly SessionGame game;
    readonly string password;
    readonly SessionSeat?[] seats = new SessionSeat?[SessionWire.MostSeats];
    readonly List<OrderDone> taken = [];
    long lastStateTick = long.MinValue;
    ulong lastStateDigest;

    public SessionHost(INetPeer peer, SessionGame game, string password = "")
    {
        this.peer = peer;
        this.game = game;
        this.password = password;
        peer.Rules = SessionWire.Rules;
        peer.Listening = true;
        peer.Log ??= line => Log?.Invoke(line);
        game.Orders.Done += d => { if (d.Order.Seat > 0) taken.Add(d); };
    }

    /// <summary>The transport.</summary>
    public INetPeer Peer => peer;

    /// <summary>The session's own lines (joins, refusals, leaves), and the transport's.</summary>
    public Action<string>? Log { get; set; }

    /// <summary>The players' seats now (the host's seat, 0, isn't one of them).</summary>
    public IEnumerable<SessionSeat> Seats => seats.OfType<SessionSeat>();

    /// <summary>Raised as a player takes a seat (with its number) and as one leaves (with the reason).</summary>
    public event Action<int>? Joined;
    public event Action<int, string>? Left;

    /// <summary>Reads what has arrived: joins, players' orders (put to the world now, for its next tick), and leaves.</summary>
    public void Poll()
    {
        foreach (var e in peer.Poll())
        {
            switch (e.Kind)
            {
                case NetEventKind.Message: Heard(e.Connection!, e.Data); break;
                case NetEventKind.Disconnected when e.Connection!.Tag is SessionSeat seat:
                    seats[seat.Number] = null;
                    Log?.Invoke($"session: seat {seat.Number} left ({e.Reason})");
                    Left?.Invoke(seat.Number, e.Reason ?? "");
                    break;
            }
        }
    }

    void Heard(INetConnection c, byte[] data)
    {
        var r = new SessionWire.Reader(data);
        switch (r.Kind)
        {
            case SessionWire.Kind.Hello when c.Tag is null: Hello(c, r); break;
            case SessionWire.Kind.Order when c.Tag is SessionSeat seat:
            {
                uint number = r.U32();
                string kind = r.Str(), words = r.Str();
                if (!r.Whole || kind.Length == 0) { peer.Nonsense(c, "an order that does not read"); return; }
                var order = new Order(seat.Number, kind, words);
                seat.Asked.Enqueue((number, order));
                game.Orders.Ask(order);
                break;
            }
            default:
                peer.Nonsense(c, $"a message {data.FirstOrDefault()} out of its place");
                break;
        }
    }

    void Hello(INetConnection c, SessionWire.Reader r)
    {
        int version = r.I32();
        if (version != SessionWire.Version) { Refuse(c, $"the session's version is {version} there, {SessionWire.Version} here"); return; }
        byte[] proof = r.Short();
        string name = r.Str();
        int count = r.I32();
        if (count is < 0 or > 256) { peer.Nonsense(c, "a Hello that does not read"); return; }
        var modules = new List<string>();
        for (int i = 0; i < count && !r.Bad; i++) modules.Add(r.Str());
        if (!r.Whole) { peer.Nonsense(c, "a Hello that does not read"); return; }
        string? differs = name != game.Name ? $"it plays {name}, this host {game.Name}"
            : !modules.SequenceEqual(game.Modules) ? $"its modules ({string.Join(", ", modules)}) are not this host's ({string.Join(", ", game.Modules)})" : null;
        differs = peer.Tape is { } tape ? tape.Differs(differs) : differs;                 // a replay takes the recording's answer
        if (differs is not null) { Refuse(c, differs); return; }
        bool wrong = password.Length > 0 && !PasswordProof.Holds(password, c.Binding, proof);
        if (password.Length > 0) wrong = peer.Tape?.WrongPassword(wrong) ?? wrong;
        if (wrong) { Refuse(c, "the password is not this game's"); return; }
        int free = Array.FindIndex(seats, 1, s => s is null);
        if (free < 0) { Refuse(c, "the game is full"); return; }
        var seat = seats[free] = new SessionSeat(free, c);
        c.Tag = seat;
        peer.Send(c, Channel.Reliable, new SessionWire.Writer(SessionWire.Kind.Welcome).I32(free).I64(game.World.Tick).Long(SessionWire.Pack(game.Saves)).ToArray());
        Log?.Invoke($"session: {c.Remote} took seat {free}");
        Joined?.Invoke(free);
    }

    void Refuse(INetConnection c, string why)
    {
        Log?.Invoke($"session: a join from {c.Remote} refused: {why}");
        peer.Send(c, Channel.Reliable, new SessionWire.Writer(SessionWire.Kind.Refused).Str(why).ToArray());
        peer.DisconnectWhenDelivered(c, why);
    }

    /// <summary>
    /// Called after each tick of the host's world: each player is told about its orders taken (their ticks, and any refusal), and the world's
    /// state is sent to every player when it is due and has changed, or when an order was taken.
    /// </summary>
    public void Stepped()
    {
        bool orders = taken.Count > 0;
        foreach (var d in taken)
        {
            if (seats[d.Order.Seat] is not { } seat || seat.Asked.Count == 0) continue;     // the seat left
            var (number, order) = seat.Asked.Dequeue();
            if (order != d.Order) throw new InvalidOperationException($"the orders of seat {seat.Number} were taken out of their order");
            var w = new SessionWire.Writer(SessionWire.Kind.Taken).U32(number).I64(d.Tick).I32(d.Refused is null ? 0 : 1);
            if (d.Refused is { } why) w.Str(why);
            peer.Send(seat.Connection, Channel.Reliable, w.ToArray());
        }
        taken.Clear();
        long tick = game.World.Tick;
        if (!orders && tick - lastStateTick < SessionWire.StateEveryTicks) return;
        ulong digest = game.World.Digest();
        if (!orders && digest == lastStateDigest) { lastStateTick = tick; return; }
        lastStateTick = tick;
        lastStateDigest = digest;
        if (!Seats.Any()) return;
        var state = new SessionWire.Writer(SessionWire.Kind.State).I64(tick).Long(SessionWire.Pack(game.Saves)).ToArray();
        foreach (var seat in Seats) peer.Send(seat.Connection, Channel.Reliable, state);
    }

    public void Dispose() => peer.Dispose();
}

/// <summary>What a player's machine is doing in a session.</summary>
public enum SessionState
{
    /// <summary>Knocking, and waiting for the host's welcome.</summary>
    Joining,
    /// <summary>Seated: the world is the host's, and its own orders go to the host.</summary>
    Playing,
    /// <summary>The host refused it, or it was lost (<see cref="SessionPlayer.Reason"/>).</summary>
    Gone,
}

/// <summary>
/// A player's machine in a game played over the platform's session (Vitomir's own). It joins a host and takes the seat it is given and
/// the world as it stands; from then on its world is the host's: each state the host sends is read into it whole, and its own orders
/// (<see cref="Orders.Ask(string, string)"/>) go to the host, numbered, instead of into its world, each answered with the tick it was
/// taken at. Its world isn't stepped here. Its recording is its transport's (<see cref="INetPeer.Tape"/>): what it received replays its
/// states alone.
/// </summary>
public sealed class SessionPlayer : IDisposable
{
    readonly INetPeer peer;
    readonly SessionGame game;
    readonly string password;
    readonly INetConnection link;
    readonly Dictionary<uint, Order> sent = [];
    uint nextOrder = 1;

    public SessionPlayer(INetPeer peer, IPEndPoint host, SessionGame game, string password = "")
    {
        this.peer = peer;
        this.game = game;
        this.password = password;
        peer.Rules = SessionWire.Rules;
        peer.Log ??= line => Log?.Invoke(line);
        link = peer.Connect(host);
        game.Orders.Elsewhere = Send;
    }

    /// <summary>The transport.</summary>
    public INetPeer Peer => peer;

    public Action<string>? Log { get; set; }

    public SessionState State { get; private set; } = SessionState.Joining;

    /// <summary>Why it is gone.</summary>
    public string? Reason { get; private set; }

    /// <summary>Its seat, once playing.</summary>
    public int Seat { get; private set; }

    /// <summary>The host's tick for the world as last received (−1 before the welcome).</summary>
    public long Tick { get; private set; } = -1;

    /// <summary>Raised for each state read into the world (with the host's tick), the welcome's first.</summary>
    public event Action<long>? Received;

    /// <summary>Raised for each of its orders as the host answers it: done, or refused with the reason, at the host's tick.</summary>
    public event Action<OrderDone>? Taken;

    /// <summary>How many of its orders have been sent and not yet answered.</summary>
    public int Waiting => sent.Count;

    bool Send(Order order)
    {
        if (State != SessionState.Playing) return false;
        uint number = nextOrder++;
        sent[number] = order;
        peer.Send(link, Channel.Reliable, new SessionWire.Writer(SessionWire.Kind.Order).U32(number).Str(order.Kind).Str(order.Words).ToArray());
        return true;
    }

    /// <summary>Reads what has arrived: the welcome or a refusal, states, its orders' answers, and a loss.</summary>
    public void Poll()
    {
        foreach (var e in peer.Poll())
        {
            if (!ReferenceEquals(e.Connection, link)) continue;
            switch (e.Kind)
            {
                case NetEventKind.Connected:
                {
                    var w = new SessionWire.Writer(SessionWire.Kind.Hello).I32(SessionWire.Version).Short(PasswordProof.Make(password, link.Binding)).Str(game.Name);
                    var modules = game.Modules.ToList();
                    w.I32(modules.Count);
                    foreach (var m in modules) w.Str(m);
                    peer.Send(link, Channel.Reliable, w.ToArray());
                    break;
                }
                case NetEventKind.Message: Heard(e.Data); break;
                case NetEventKind.Disconnected:
                    if (State != SessionState.Gone) { State = SessionState.Gone; Reason ??= e.Reason; }
                    game.Orders.Elsewhere = _ => false;
                    break;
            }
        }
    }

    void Heard(byte[] data)
    {
        var r = new SessionWire.Reader(data);
        switch (r.Kind)
        {
            case SessionWire.Kind.Welcome when State == SessionState.Joining:
            {
                int seat = r.I32();
                long tick = r.I64();
                byte[] packed = r.Long();
                if (!r.Whole || seat is < 1 or >= SessionWire.MostSeats || !Load(tick, packed)) { peer.Nonsense(link, "a welcome that does not read"); return; }
                Seat = seat;
                game.Orders.Seat = seat;
                State = SessionState.Playing;
                Log?.Invoke($"session: seated at {seat}, the host's tick {tick}");
                break;
            }
            case SessionWire.Kind.Refused when State == SessionState.Joining:
                Reason = r.Str();
                State = SessionState.Gone;
                Log?.Invoke($"session: refused: {Reason}");
                break;
            case SessionWire.Kind.State when State == SessionState.Playing:
            {
                long tick = r.I64();
                byte[] packed = r.Long();
                if (!r.Whole || !Load(tick, packed)) peer.Nonsense(link, "a state that does not read");
                break;
            }
            case SessionWire.Kind.Taken when State == SessionState.Playing:
            {
                uint number = r.U32();
                long tick = r.I64();
                bool refused = r.I32() != 0;
                string? why = refused ? r.Str() : null;
                if (!r.Whole || !sent.Remove(number, out var order)) { peer.Nonsense(link, "an answer to no order"); return; }
                Taken?.Invoke(new OrderDone(tick, order, why));
                break;
            }
            default:
                peer.Nonsense(link, $"a message {data.FirstOrDefault()} out of its place");
                break;
        }
    }

    bool Load(long tick, byte[] packed)
    {
        if (SessionWire.Unpack(packed) is not { } parts) return false;
        try { game.Saves.Read(parts); }
        catch (SaveRefusedException e)
        {
            Reason = "the host's world does not load here: " + string.Join("; ", e.Reasons);
            State = SessionState.Gone;
            peer.Disconnect(link, Reason);
            return true;
        }
        Tick = tick;
        Received?.Invoke(tick);
        return true;
    }

    public void Dispose() => peer.Dispose();
}
