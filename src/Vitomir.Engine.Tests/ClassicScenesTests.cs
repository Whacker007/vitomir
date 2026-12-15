// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ai;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The Classic game's cutscenes said in its places' scenes (Vitomir's own; <see cref="ClassicScenes"/>, <see cref="PlatformWorld.Mirror"/>):
/// the camera taken holds the camera and the player's input, the minds' off switch holds the minds, a scene of the game's own
/// begun and ended with the story's triggers, another module's scene shared, the camera's holds following the camera.
/// </summary>
public class ClassicScenesTests
{
    static Location Open(GameFiles files, ThingGuids? guids = null)
    {
        var place = Location.Load(files, "P1_OTDY", things: true, sky: false, scene: "OTDY_4_1", player: "Christof", guids: guids);
        place.Awaken(new AiClasses(files));
        return place;
    }

    static List<string> Heard(PlatformWorld world)
    {
        var heard = new List<string>();
        world.Story.On(Scenes.Began, t => heard.Add($"began {t.Word} {(SceneHolds)(int)t.A}"));
        world.Story.On(Scenes.Ended, t => heard.Add($"ended {t.Word} {(SceneHolds)(int)t.A}"));
        return heard;
    }

    const SceneHolds All = SceneHolds.Camera | SceneHolds.Input | SceneHolds.Minds;

    [Fact]
    public void The_camera_taken_and_the_minds_off_are_said_in_the_place_s_scene_begun_and_ended_with_the_story_s_triggers()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var heard = Heard(world);
        var christof = place.Player!.Thing;
        var camera = new WorldCamera();
        camera.Start(christof);
        var sim = new Simulation(place) { Camera = camera };
        var id = world.PlaceOf(place);

        sim.Step(1f / 30f);
        Assert.False(world.Scenes.IsRunning(id));                                     // the game camera, the minds on: nothing

        place.Minds!.MainFlags |= AiMainFlag.Paused;                                  // AIOff
        sim.Step(1f / 30f);
        Assert.Equal(ClassicScenes.Name, world.Scenes.Name(id));
        Assert.Equal(SceneHolds.Minds, world.Scenes.Holds(id));

        camera.SetupCutscene(christof, null);                                         // the camera taken: the orders with it
        sim.Step(1f / 30f);
        Assert.Equal(All, world.Scenes.Holds(id));
        Assert.Equal(All, world.Mirrored(id));

        camera.Release(christof);
        sim.Step(1f / 30f);
        Assert.Equal(SceneHolds.Minds, world.Scenes.Holds(id));

        place.Minds.MainFlags &= ~AiMainFlag.Paused;                                  // AIOn
        sim.Step(1f / 30f);
        Assert.False(world.Scenes.IsRunning(id));
        // Ended holding what it held last, not after letting it go.
        Assert.Equal(["began classic:cutscene Minds", "ended classic:cutscene Minds"], heard);

        // A path is a cutscene too, and the bit the gate tests beside PAUSED stops the minds as it does.
        place.Minds.MainFlags |= AiMainFlag.Unnamed4;
        sim.Step(1f / 30f);
        Assert.Equal(SceneHolds.Minds, world.Scenes.Holds(id));
        place.Minds.MainFlags &= ~AiMainFlag.Unnamed4;
        sim.Step(1f / 30f);
        Assert.False(world.Scenes.IsRunning(id));
        Assert.Equal(SceneHolds.Camera | SceneHolds.Input, ClassicScenes.Wanted(CameraMode.Path, 0));
        Assert.Equal(SceneHolds.None, ClassicScenes.Wanted(CameraMode.Look, 0));
        Assert.Equal(SceneHolds.None, ClassicScenes.Wanted(CameraMode.Free, AiMainFlag.StopPeds));
    }

    [Fact]
    public void In_another_module_s_scene_the_game_holds_only_what_it_wants_and_lets_go_of_only_what_it_took()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var christof = place.Player!.Thing;
        var camera = new WorldCamera();
        camera.Start(christof);
        var sim = new Simulation(place) { Camera = camera };
        var id = world.PlaceOf(place);
        var heard = Heard(world);

        Assert.True(world.Scenes.Begin(id, "tactical:ambush", SceneHolds.Input));
        place.Minds!.MainFlags |= AiMainFlag.Paused;
        camera.SetupCutscene(christof, null);
        sim.Step(1f / 30f);
        Assert.Equal("tactical:ambush", world.Scenes.Name(id));                       // the game begins none of its own
        Assert.Equal(All, world.Scenes.Holds(id));
        Assert.Equal(SceneHolds.Camera | SceneHolds.Minds, world.Mirrored(id));       // the input was the module's already

        camera.Release(christof);
        place.Minds.MainFlags &= ~AiMainFlag.Paused;
        sim.Step(1f / 30f);
        Assert.Equal("tactical:ambush", world.Scenes.Name(id));                       // not the game's to end
        Assert.Equal(SceneHolds.Input, world.Scenes.Holds(id));                       // the module's input still held
        Assert.Equal(SceneHolds.None, world.Mirrored(id));

        // Ended by its owner while the game still wants the minds: the game's own scene begins at the next step.
        place.Minds.MainFlags |= AiMainFlag.Paused;
        sim.Step(1f / 30f);
        Assert.True(world.Scenes.End(id));
        sim.Step(1f / 30f);
        Assert.Equal(ClassicScenes.Name, world.Scenes.Name(id));
        Assert.Equal(SceneHolds.Minds, world.Scenes.Holds(id));
        Assert.Equal(["began tactical:ambush Input", "ended tactical:ambush Input, Minds", "began classic:cutscene Minds"], heard);
    }

    [Fact]
    public void The_camera_s_holds_follow_the_camera_to_its_place_and_a_place_let_go_ends_the_game_s_scene_there()
    {
        using var files = Install.Open();
        var first = Open(files);
        var world = first.Guids.Platform;
        var second = Open(files, first.Guids);
        var christof = first.Player!.Thing;
        var camera = new WorldCamera();
        camera.Start(christof);
        var one = world.PlaceOf(first);
        var two = world.PlaceOf(second);
        var heard = Heard(world);

        camera.SetupCutscene(christof, null);
        first.Minds!.MainFlags |= AiMainFlag.Paused;
        new Simulation(first) { Camera = camera }.Step(1f / 30f);
        Assert.Equal(All, world.Scenes.Holds(one));

        // A place stepped beside it with no camera says only its own minds.
        var beside = new Simulation(second);
        beside.Step(1f / 30f);
        Assert.False(world.Scenes.IsRunning(two));
        Assert.Equal(All, world.Scenes.Holds(one));

        // The camera's place changes (a journey): the camera's holds go with it, the first place keeps its minds' hold.
        new Simulation(second) { Camera = camera }.Step(1f / 30f);
        Assert.Equal(SceneHolds.Camera | SceneHolds.Input, world.Scenes.Holds(two));
        Assert.Equal(SceneHolds.Minds, world.Scenes.Holds(one));

        second.LetGoOfThings();
        Assert.False(world.Scenes.IsRunning(two));
        Assert.Equal(["began classic:cutscene Input, Camera, Minds", "began classic:cutscene Input, Camera",
                      "ended classic:cutscene Input, Camera"], heard);
    }

    static Formats.NcoConversation Asked() => Formats.NcoFile.Read(System.Text.Encoding.Latin1.GetBytes(
        "CONVERSATION: T 0\r\nEVENT: ev_0\r\n\tLINE: a Christof\r\n\tANSWERGOTO: b ev_1\r\n\tANSWERRETURN: c 1\r\n"
        + "EVENT: ev_1\r\n\tLINE: d Christof\r\n"), "Test.nco").Conversations[0];

    /// <summary>
    /// A conversation's pick is said in the scene: while it offers its replies and none is picked, the player's input is held
    /// (1.1's pick is modal), in the place the camera is in; picked, it is let go, and a scene the game began for it alone ends.
    /// Nothing else of a conversation is said: its speakers' hold is 1.1's own, its camera a script's cutscene.
    /// </summary>
    [Fact]
    public void A_conversation_s_modal_pick_holds_the_input_in_the_camera_s_place_until_a_reply_is_picked()
    {
        using var files = Install.Open();
        var place = Open(files);
        var world = place.Guids.Platform;
        var heard = Heard(world);
        var camera = new WorldCamera();
        camera.Start(place.Player!.Thing);
        var talk = new Rpg.Conversations();
        var sim = new Simulation(place) { Camera = camera, Talk = talk };
        var id = world.PlaceOf(place);

        var made = talk.Run(place, Asked(), Rpg.ConversationFlag.Callbacks, 1, sim.Milliseconds);
        for (int i = 0; i < 600 && !made.Offering; i++) sim.Step(1f / 30f);
        Assert.True(made.Offering);                                                  // said at the end of the step that offered
        Assert.Equal(SceneHolds.Input, world.Scenes.Holds(id));
        sim.Step(1f / 30f);
        Assert.Equal(SceneHolds.Input, world.Scenes.Holds(id));

        Assert.True(made.Pick(0, sim.Milliseconds));                                 // on to ev_1
        Assert.False(made.Offering);
        sim.Step(1f / 30f);
        Assert.False(world.Scenes.IsRunning(id));
        Assert.Equal(["began classic:cutscene Input", "ended classic:cutscene Input"], heard);

        // In a cutscene the camera holds the input already: the pick adds nothing, and takes nothing away when it is made.
        heard.Clear();
        for (int i = 0; i < 600 && made.Running; i++) sim.Step(1f / 30f);
        Assert.False(made.Running);
        camera.SetupCutscene(place.Player!.Thing, null);
        var again = talk.Run(place, Asked(), Rpg.ConversationFlag.Callbacks, 2, sim.Milliseconds);
        for (int i = 0; i < 600 && !again.Offering; i++) sim.Step(1f / 30f);
        sim.Step(1f / 30f);
        Assert.Equal(SceneHolds.Camera | SceneHolds.Input, world.Scenes.Holds(id));
        Assert.True(again.Pick(1, sim.Milliseconds));                                // c: ends with 1
        sim.Step(1f / 30f);
        Assert.Equal(SceneHolds.Camera | SceneHolds.Input, world.Scenes.Holds(id));
        Assert.Equal(["began classic:cutscene Input, Camera"], heard);
    }
}
