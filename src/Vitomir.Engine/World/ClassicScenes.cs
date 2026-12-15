// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's cutscenes as the platform's scenes (Vitomir's own).
using Vitomir.Engine.Ai;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// The Classic game's cutscenes as the platform's scenes (Vitomir's own): what the original game's own state holds, said in each
/// place's scene (<see cref="Scenes"/>) so the other modules and services hear it (<see cref="Scenes.Began"/>,
/// <see cref="Scenes.Ended"/>) and can read it. The state stays the game's own, where its rules read it; the scene says what it
/// comes to:
/// <list type="bullet">
/// <item><b>The camera and the player's input</b> while the game's camera is in its cutscene or path mode (a script's
/// <c>SetupCutscene</c>, <c>PlayPath</c> or <c>BeginCutscene</c>, until its <c>Release</c>): the game takes the player's orders only
/// while its own camera has the screen, so the input is held exactly as long as the camera is.</item>
/// <item><b>The place's minds</b> while the AI's main flags word stops every mind's thinking (<c>AIOff</c>'s paused bit, or the other
/// bit the gate tests with it): the word of the place, which goes with the party from place to place.</item>
/// <item><b>The player's input</b> while the place's conversation offers its replies and none is picked yet
/// (<see cref="Rpg.Conversation.Offering"/>): 1.1's pick is modal (<c>dialog=1</c>), the reply list taking the clicks and the
/// game's keys standing aside. A conversation's camera is a script's cutscene (its shots), said already.</item>
/// </list>
/// The rest of a conversation's hold is 1.1's own, on its speakers (each one's in-conversation bit, which their minds read). A
/// Classic scene names no cast: the scripts order their actors themselves (1.1's natives).
/// </summary>
public static class ClassicScenes
{
    /// <summary>The name of a scene the Classic game begins (<see cref="Scenes.Begin"/>).</summary>
    public const string Name = "classic:cutscene";

    /// <summary>What the game's camera holds while it is taken: the view, and with it the player's orders.</summary>
    public const SceneHolds CameraHolds = SceneHolds.Camera | SceneHolds.Input;

    /// <summary>The main flags word's bits that stop every mind's thinking (<see cref="Minds"/>' gate: <c>(byte)flags &amp; 5</c>).</summary>
    public const uint MindsOff = AiMainFlag.Paused | AiMainFlag.Unnamed4;

    /// <summary>
    /// Returns what the game holds in a place: its camera's (<paramref name="camera"/>, null for a place the game's camera is not in), its
    /// minds' (<paramref name="mainFlags"/>, the place's main flags word) and its conversation's pick (<paramref name="offering"/>:
    /// the input, a hold of the camera's place as the camera's own are).
    /// </summary>
    public static SceneHolds Wanted(CameraMode? camera, uint mainFlags, bool offering = false) =>
        (camera is CameraMode.Cutscene or CameraMode.Path ? CameraHolds : SceneHolds.None)
        | ((mainFlags & MindsOff) != 0 ? SceneHolds.Minds : SceneHolds.None)
        | (offering ? SceneHolds.Input : SceneHolds.None);

    /// <summary>Returns whether <paramref name="place"/>'s conversation is offering its replies, none picked yet (its pick modal).</summary>
    public static bool Offering(Location place) => place.Talk?.Current is { Offering: true };
}
