// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Net;
using Vitomir.Platform.Core;
using Vitomir.Platform.Net;
using Vitomir.Platform.Saves;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// Rounds over the network (the platform's session, <see cref="SessionHost"/> and <see cref="SessionPlayer"/>, on its transport):
/// the tactical game hosted and joined on loopback. The player takes a seat and the host's world; her orders go to the host, which
/// takes them on its next tick as her seat's (refusing one for a token not hers) and tells her the tick; every state she is sent is
/// the host's world at its tick, digest for digest. The host's recording (its orders by tick) replays its game alone, and hers (what
/// her transport received) replays every state she saw alone; a join of another game, another session or the wrong password is
/// refused with why.
/// </summary>
public sealed class TacticalNetworkTests
{
    sealed class Side
    {
        public Side(ulong seed, bool tokens)
        {
            (World, Module, Saves) = TacticalModuleTests.Saved(seed);
            if (tokens)
            {
                Module.Board!.Put(2, 2, side: 0, initiative: 3);
                Module.Board.Put(4, 3, side: 0, initiative: 1);
                Module.Board.Put(3, 12, side: 1, initiative: 2);
            }
            Game = new SessionGame(World, Module.Orders!, Saves);
        }

        public World World { get; }
        public TacticalModule Module { get; }
        public SaveService Saves { get; }
        public SessionGame Game { get; }
    }

    static IPEndPoint At(INetPeer peer) => new(IPAddress.Loopback, peer.Port);

    /// <summary>A live game: the host stepping on its clock and the player polled between frames, until <paramref name="done"/>.</summary>
    sealed class Live : IDisposable
    {
        public readonly Side Host = new(7, tokens: true);
        public readonly Side Player = new(99, tokens: false);
        public readonly SessionHost Hosting;
        public readonly SessionPlayer Joining;
        public readonly NetRecording Tape = NetRecording.Record();
        public readonly Dictionary<long, ulong> HostDigests = [];
        public readonly List<(long Tick, string Line)> HostTaken = [];
        public readonly List<(long Tick, ulong Digest)> Seen = [];
        public readonly List<OrderDone> Answers = [];
        public int Polls;

        public Live(string hostPassword = "", string playerPassword = "")
        {
            Hosting = new SessionHost(new NetPeer(0, seed: 1) { Sim = null }, Host.Game, hostPassword);
            Host.Module.Orders!.Done += d => HostTaken.Add((d.Tick, Platform.Core.Orders.Line(d.Order)));
            Joining = new SessionPlayer(new NetPeer(0, seed: 2, tape: Tape) { Sim = null }, At(Hosting.Peer), Player.Game, playerPassword);
            Joining.Received += tick => Seen.Add((tick, Player.World.Digest()));
            Joining.Taken += Answers.Add;
        }

        /// <summary>One frame of a sixtieth: the host polled and stepped as its clock says, then the player polled.</summary>
        public void Frame(Action<int>? afterPoll = null)
        {
            Host.Module.Time!.Elapse(1.0 / 60);
            Hosting.Poll();
            while (Host.Module.Time.TakeTick())
            {
                Host.World.Step();
                HostDigests[Host.World.Tick] = Host.World.Digest();
                Hosting.Stepped();
                Hosting.Poll();
            }
            Joining.Poll();
            Polls++;
            afterPoll?.Invoke(Polls);
            Thread.Sleep(1);
        }

        public bool Until(Func<bool> done, Action<int>? afterPoll = null, int frames = 3000)
        {
            for (int f = 0; f < frames; f++)
            {
                if (done()) return true;
                Frame(afterPoll);
            }
            return done();
        }

        public void Dispose()
        {
            Tape.Stop();
            Joining.Dispose();
            Hosting.Dispose();
        }
    }

    /// <summary>Her orders, asked once she is seated: steps for her side's token, and steps for a token not hers.</summary>
    static void Orders(Side player, PersistentId[] tokens)
    {
        Assert.True(player.Module.Orders!.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(tokens[2], Step.North, Step.North, Step.West)));
        Assert.True(player.Module.Orders.Ask(TacticalModule.GiveOrder, TacticalModule.GiveWords(tokens[0], Step.South)));
    }

    [Fact]
    public void A_player_joins_on_loopback_takes_a_seat_and_the_host_s_world_and_her_orders_are_the_host_s_to_take()
    {
        using var live = new Live();
        var tokens = live.Host.Module.Board!.Tokens.ToArray();
        int joinedAt = -1;
        Assert.True(live.Until(() => live.Joining.State != SessionState.Joining), "never seated");
        Assert.Equal(SessionState.Playing, live.Joining.State);
        Assert.Equal(1, live.Joining.Seat);
        Assert.Equal(1, Assert.Single(live.Hosting.Seats).Number);
        joinedAt = live.Polls;
        Assert.Equal(tokens, live.Player.Module.Board!.Tokens);                                     // the host's board, here
        Assert.Empty(live.Player.Module.Orders!.Waiting);

        Orders(live.Player, tokens);
        Assert.Equal(2, live.Joining.Waiting);
        Assert.True(live.Until(() => live.Answers.Count == 2), "the orders were never answered");
        Assert.Null(live.Answers[0].Refused);
        Assert.Equal($"the token {tokens[0]} is not seat 1's to order", live.Answers[1].Refused);
        Assert.Equal(live.Answers[0].Tick, live.Answers[1].Tick);                                    // asked together, taken on one tick
        Assert.Equal([$"1 {TacticalModule.GiveOrder} {TacticalModule.GiveWords(tokens[2], Step.North, Step.North, Step.West)}",
                      $"1 {TacticalModule.GiveOrder} {TacticalModule.GiveWords(tokens[0], Step.South)}"],
                     live.HostTaken.Select(t => t.Line));
        Assert.Empty(live.Host.Module.Board.Queued(tokens[0]));                                      // the refused one, nowhere

        // Three rounds on, her token has taken its three steps in the host's world (north is up the board), and in hers as the
        // host's states said.
        (int, int) Where(Side side) => (side.Module.Board!.Of(tokens[2]).X, side.Module.Board.Of(tokens[2]).Y);
        Assert.True(live.Until(() => Where(live.Player) == (2, 14)), $"her token is at {Where(live.Player)}");
        Assert.Equal((2, 14), Where(live.Host));
        Assert.Empty(live.Host.Module.Board.Queued(tokens[2]));
        Assert.True(live.Seen.Count >= 4, $"only {live.Seen.Count} states");
        foreach (var (tick, digest) in live.Seen) Assert.Equal(live.HostDigests.GetValueOrDefault(tick, live.Host.World.Digest()), digest);
        Assert.True(joinedAt > 0);
    }

    [Fact]
    public void The_host_s_recording_replays_its_game_alone_and_hers_replays_every_state_she_saw_alone()
    {
        int askedAt = -1;
        List<(long Tick, string Line)> hostTaken;
        List<(long Tick, ulong Digest)> seen;
        Dictionary<long, ulong> hostDigests;
        long hostTicks;
        NetRecording tape;
        IPEndPoint host;
        PersistentId[] tokens;
        using (var live = new Live())
        {
            tokens = [.. live.Host.Module.Board!.Tokens];
            host = At(live.Hosting.Peer);
            Assert.True(live.Until(() => live.Joining.State == SessionState.Playing));
            Orders(live.Player, tokens);
            askedAt = live.Polls;
            long target = live.Host.Module.Board.Rounds + 4;
            Assert.True(live.Until(() => live.Answers.Count == 2 && live.Host.Module.Board.Rounds >= target));
            hostTaken = [.. live.HostTaken];
            seen = [.. live.Seen];
            hostDigests = new(live.HostDigests);
            hostTicks = live.Host.World.Tick;
            tape = live.Tape;
            tape.Stop();
        }
        Assert.Equal(2, hostTaken.Count);

        // The host's game from its seed, its tokens and its orders by tick: no network at all.
        var again = new Side(7, tokens: true);
        Assert.Equal(tokens, again.Module.Board!.Tokens);
        while (again.World.Tick < hostTicks)
        {
            foreach (var (_, line) in hostTaken.Where(t => t.Tick == again.World.Tick)) again.Module.Orders!.Ask(Platform.Core.Orders.FromLine(line)!.Value);
            again.World.Step();
            Assert.Equal(hostDigests[again.World.Tick], again.World.Digest());
        }

        // Hers from what her transport received: no host, the same states read into her world, digest for digest.
        var replay = NetRecording.Replay(tape);
        var her = new Side(99, tokens: false);
        using var player = new SessionPlayer(new NetPeer(0, seed: 2, tape: replay) { Sim = null }, host, her.Game);
        var replayed = new List<(long Tick, ulong Digest)>();
        player.Received += tick => replayed.Add((tick, her.World.Digest()));
        int polls = 0;
        while (replay.Remaining > 0)
        {
            player.Poll();
            if (++polls == askedAt) Orders(her, tokens);
            Assert.True(polls < 1_000_000);
        }
        Assert.Equal(seen, replayed);
        Assert.Equal(SessionState.Playing, player.State);
    }

    [Fact]
    public void A_join_with_the_wrong_password_is_refused_with_why_and_the_right_one_is_seated()
    {
        using (var wrong = new Live(hostPassword: "nightfall", playerPassword: "daybreak"))
        {
            Assert.True(wrong.Until(() => wrong.Joining.State != SessionState.Joining));
            Assert.Equal(SessionState.Gone, wrong.Joining.State);
            Assert.Equal("the password is not this game's", wrong.Joining.Reason);
            Assert.Empty(wrong.Hosting.Seats);
            Assert.False(wrong.Player.Module.Orders!.Ask(TacticalModule.GiveOrder, "1 N"));            // nowhere to send it
        }
        using var right = new Live(hostPassword: "nightfall", playerPassword: "nightfall");
        Assert.True(right.Until(() => right.Joining.State != SessionState.Joining));
        Assert.Equal(SessionState.Playing, right.Joining.State);
        // Nothing of the password is on her tape: her Hello's proof is the host's to read, and hers to send, never to receive.
        Assert.DoesNotContain(right.Tape.Entries, e => e.Datagram is { } d && System.Text.Encoding.UTF8.GetString(d).Contains("nightfall", StringComparison.Ordinal));
    }

    [Fact]
    public void A_join_of_another_game_or_other_modules_is_refused_naming_what_differs()
    {
        using var live = new Live();
        live.Player.Saves.Modules = [new SaveModule("tactical", "9.9.9", "")];
        Assert.True(live.Until(() => live.Joining.State != SessionState.Joining));
        Assert.Equal(SessionState.Gone, live.Joining.State);
        Assert.Contains("tactical 9.9.9", live.Joining.Reason, StringComparison.Ordinal);
        Assert.Contains($"tactical {TacticalModule.Version}", live.Joining.Reason, StringComparison.Ordinal);
    }
}
