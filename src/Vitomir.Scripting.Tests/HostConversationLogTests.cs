// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine;
using Vitomir.Engine.Net;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Net;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// A conversation a host refuses is logged as refused, not as missing. On a host a conversation starts for a player's
/// character only (<see cref="HostScenes"/>), and the log line said the file "is not there" when it was — which sent the
/// multiplayer story sweep's first run looking for conversation files Age of Redemption ships.
/// </summary>
[Collection("scripts")]
public class HostConversationLogTests(Scripts s)
{
    [Fact]
    public void A_server_with_nobody_playing_says_it_started_the_conversation_for_nobody()
    {
        s.Ready();
        using var files = new GameFiles(GameFiles.Locate()!);
        var set = ChronicleSet.Load(files);
        var settings = GameSettings.For(set["MP_CurseDarkness"]!, "Anna's game", GameFlags.AutoStoryteller);
        var inn = Location.Load(files, settings.Level, scene: settings.Scene.Length > 0 ? settings.Scene : null, entrance: settings.Entrance);
        inn.Session = new Session { Here = inn };
        var scenes = new CodexScenes(s.Runtime!) { Chronicles = set, Talk = new Conversations() };
        using var server = new GameServer(settings, new NetPeer(0)) { Qol = new Qol(), Fixes = new Fixes() };
        NetNatives.Register(scenes, server);
        scenes.Enter(inn);
        server.Places.Chronicle = scenes.Chronicle;
        server.Start();
        server.Enter(inn, null);
        var said = new List<string>();
        var log = s.Engine.Log;
        s.Engine.Log = said.Add;
        try
        {
            var someone = inn.Things.First(t => t.InWorld && t.Actor is not null);
            var self = s.Runtime!.NewThingRef("CodexThing", someone.Guid);
            Place.Call(s, "Codex.ExecuteConversation", self, 0, "Bargain", "10_1_Bargain", 0, someone.Guid, 0);
            Place.Call(s, "Codex.ExecuteConversation", self, 0, "Bargain", "no_such_file", 0, someone.Guid, 0);
        }
        finally { s.Engine.Log = log; }

        Assert.Contains(said, l => l.Contains("10_1_Bargain, which the host started for nobody", StringComparison.Ordinal));
        Assert.Contains(said, l => l.Contains("no_such_file, which is not there", StringComparison.Ordinal));
    }
}
