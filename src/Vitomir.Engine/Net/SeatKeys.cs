// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The host's keys in the game camera's key hook, read: `\` takes and leaves the Storyteller's seat, `.` in the seat gives the
// host their own character back (its host-only branch); and in the seat, A, O, V, L and S put its five panes up or away and
// P presses Possess (the seat's own branch). None was built before; a comparison with 1.1 had read `\` as the chat
// box's, and the seat's six were found from GitHub #12. All eight are commands to move on the key page (Vitomir's own).
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Net;

/// <summary>
/// The keys the host's branch of the key hook reads (DirectInput's scan codes, as SDL's are), and the seat's own six, which
/// the hook reads only while the host is in the seat: each a press, the interface sound 0, then its pane put up or away
/// or, for P, the Storyteller bar's Possess button pressed (its click).
/// </summary>
public enum SeatKey
{
    None,
    /// <summary>The \ key (`DIK_BACKSLASH` 0x2B): the seat taken, or left.</summary>
    Seat,
    /// <summary>The . key (`DIK_PERIOD` 0x34) — not the keypad's: back to the host's own character.</summary>
    Home,
    /// <summary>A, in the seat: the actor pane (`stActorPane`) up or away.</summary>
    Actors,
    /// <summary>O, in the seat: the object pane (`stObjectPane`).</summary>
    Objects,
    /// <summary>V, in the seat: the controls pane (`stControlPane`).</summary>
    Controls,
    /// <summary>L, in the seat: the location pane (`stLocationPane`).</summary>
    Locations,
    /// <summary>S, in the seat: the scene pane (`stScenePane`).</summary>
    Scenes,
    /// <summary>P, in the seat: the Storyteller bar's Possess button (`sbPossessButton`) pressed.</summary>
    Possess,
}

/// <summary>
/// The host's keys. The branch is read <b>on a host only</b>
/// (net mode 2) and under the whole hook's gates (the game camera with no dialog, vault, advancement
/// screen, shop or chat line up — <see cref="ChatKeys.Read"/>). Each key is a press (the key's state stamped with
/// this frame) and plays the interface sound 0 first, whatever follows:
/// <list type="bullet">
/// <item><b>\</b>: when the status bar's current menu is the Storyteller's (the bar's current menu is its Storyteller menu) the seat is
/// left (the multiplayer bar back, the control made the target), otherwise it is taken
/// (only on the network bar, with no vault up and in a game made with Storyteller moderation, game flag
/// 0x400; without it nothing happens). So it is the same as the multiplayer bar's Storyteller button and the
/// Storyteller bar's character button, from the keyboard.</item>
/// <item><b>.</b>: only <b>in the seat</b> and only when the host has a character of their own
/// (`*`, slot 0's): <see cref="Home"/>.</item>
/// </list>
/// </summary>
public static class SeatKeys
{
    /// <summary>The interface sound each key plays.</summary>
    public const int Sound = 0;

    /// <summary>
    /// Which of the host's keys a press is, from the command it was pressed as (<see cref="KeyBindings.HostKeys"/> and
    /// <see cref="KeyBindings.Seat"/>; 1.1's \ and ., and A, O, V, L, S and P, by default; Vitomir's to move). The bindings
    /// name the seat's six only in the seat, and a chord driving has is driving's: with driving on, A and S drive.
    /// </summary>
    public static SeatKey Of(KeyCommand? command) => command switch
    {
        KeyCommand.StorySeat => SeatKey.Seat,
        KeyCommand.StoryHome => SeatKey.Home,
        KeyCommand.StoryActors => SeatKey.Actors,
        KeyCommand.StoryObjects => SeatKey.Objects,
        KeyCommand.StoryControls => SeatKey.Controls,
        KeyCommand.StoryLocations => SeatKey.Locations,
        KeyCommand.StoryScenes => SeatKey.Scenes,
        KeyCommand.StoryPossess => SeatKey.Possess,
        _ => SeatKey.None,
    };

    /// <summary>Returns whether a key is one of the seat's six, read only in the seat.</summary>
    public static bool SeatOnly(SeatKey key) => key >= SeatKey.Actors;

    /// <summary>
    /// Returns whether the press plays the interface sound: \ and . always (whatever follows, 1.1's own), the seat's six only
    /// in the seat — out of it the hook does not read them at all.
    /// </summary>
    public static bool Sounds(SeatKey key, bool inSeat) => key != SeatKey.None && (!SeatOnly(key) || inSeat);

    /// <summary>The Storyteller bar's box for a pane key: the box the bar's own click toggles, so the key and the box do one thing.</summary>
    public static string? PaneBox(SeatKey key) => key switch
    {
        SeatKey.Actors => "sbActorPaneCheck",
        SeatKey.Objects => "sbObjectPaneCheck",
        SeatKey.Controls => "sbControlsPaneCheck",
        SeatKey.Locations => "sbLocationPaneCheck",
        SeatKey.Scenes => "sbScenePaneCheck",
        _ => null,
    };

    /// <summary>Returns whether the branch is read at all: a host's (net mode 2), under the hook's gates (<see cref="ChatKeys.Read"/>).</summary>
    public static bool Read(bool host, bool hookReads) => host && hookReads;

    /// <summary>
    /// . in the seat, with <paramref name="inSeat"/> the seat's flag:
    /// the host's own character (<c>*</c>) becomes <b>the control</b> (the white
    /// shell flashed over it for 0x5000 ms, and its panes) — a
    /// body the Storyteller possessed, here or carried to another place, is let go — then <b>the target</b>
    /// (set directly), and <b>the camera</b> goes to it; the ghost, when it is in
    /// the world and is not the host's character, is taken out of it (tested before and
    /// after the target changes, which comes to that). The Storyteller's panes are redone by the caller.
    /// Resetting the cursor is not needed: in the seat the multiplayer bar and its
    /// discipline pane are down, so no discipline is being dragged. False, doing nothing, out of the seat or with
    /// no character of the host's (a host who does not play).
    /// </summary>
    public static bool Home(StoryPowers powers, bool inSeat, WorldCamera? camera)
    {
        if (!inSeat || powers.Server.Slots.Count == 0 || powers.Server.Slots[0]?.Avatar is not { } own) return false;
        if (powers.Server.Possessed is { } held && !ReferenceEquals(held, own))
        {
            StoryHand.LetGo(held);                                                   // one control for the game
            powers.Server.Possessed = null;
        }
        own.Place?.SetSteered(own);                                                  // the control
        powers.Clicked(own, own, camera);                                            // the target, the ghost, the camera
        return true;
    }
}
