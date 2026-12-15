// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine;
using Vitomir.Engine.Net;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Net;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// `CodexThing.GetLocationNum` on a host answers as in single player for a GUID nothing answers to: −1. The host's
/// several live places had it answer the scripts' own place for anything, and Age of Redemption's Teutonic base, which asks
/// it of the GUID 0 its corpse starts as ("is my corpse still about?"), never made the corpse and failed on it, in its
/// multiplayer chronicle only. A thing in the place still answers the place's location.
/// </summary>
[Collection("scripts")]
public class HostLocationNumTests(Scripts s)
{
    [Fact]
    public void On_a_host_a_guid_nothing_answers_to_is_in_no_location_and_a_thing_here_is_here()
    {
        s.Ready();
        using var files = new GameFiles(GameFiles.Locate()!);
        var set = ChronicleSet.Load(files);
        var story = set["MP_CurseDarkness"]!;
        var settings = GameSettings.For(story, "Anna's game", GameFlags.AutoStoryteller);
        var inn = Location.Load(files, settings.Level, scene: settings.Scene.Length > 0 ? settings.Scene : null, entrance: settings.Entrance);
        var session = new Session { Here = inn };
        inn.Session = session;
        var scenes = new CodexScenes(s.Runtime!) { Chronicles = set };
        using var server = new GameServer(settings, new NetPeer(0)) { Qol = new Qol(), Fixes = new Fixes() };
        NetNatives.Register(scenes, server);
        scenes.Enter(inn);
        server.Places.Chronicle = scenes.Chronicle;
        server.Start();
        server.Enter(inn, null);
        int here = server.Places.IndexOf(inn);
        Assert.True(here >= 0);

        var someone = inn.Things.First(t => t.InWorld && t.Actor is not null);
        Assert.Equal(here, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime!.NewThingRef("CodexThing", someone.Guid))));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime.NewThingRef("CodexThing", 0))));
        Assert.Equal(-1, Place.Int(Place.Call(s, "CodexThing.GetLocationNum", s.Runtime.NewThingRef("CodexThing", 999_999))));
    }
}
