// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The network game's keys in the key bindings (Vitomir's own): 1.1 reads the chat line's three, the host's two and the
// Storyteller seat's six as keys in its key hook, with no table to move them; here they are commands on the key page,
// with 1.1's keys as their defaults.
namespace Vitomir.Engine.Ui;

/// <summary>Where the network game's keys are read: on a host (<see cref="Host"/>), and in the Storyteller's seat (<see cref="Seat"/>).</summary>
public readonly record struct NetPlace(bool Host, bool Seat);

public sealed partial class KeyBindings
{
    /// <summary>The chat line's three: Enter, Shift + ; and /, read in every game (single player only plays their sound).</summary>
    public static readonly KeyCommand[] ChatLine = [KeyCommand.Chat, KeyCommand.ChatEmote, KeyCommand.ChatWhisper];

    /// <summary>The host's two: \ (the seat taken or left) and . (the host's own character back), read on a host.</summary>
    public static readonly KeyCommand[] HostKeys = [KeyCommand.StorySeat, KeyCommand.StoryHome];

    /// <summary>The Storyteller seat's six: A, O, V, L and S for its panes, P for Possess, read only in the seat.</summary>
    public static readonly KeyCommand[] Seat =
    [
        KeyCommand.StoryActors, KeyCommand.StoryObjects, KeyCommand.StoryControls,
        KeyCommand.StoryLocations, KeyCommand.StoryScenes, KeyCommand.StoryPossess,
    ];

    /// <summary>
    /// The network game's keys (<see cref="ChatLine"/>, <see cref="HostKeys"/>, <see cref="Seat"/>). They are not
    /// handed on as 1.1's keys: the key goes on <b>as it was pressed</b>, named as the command (<c>KeyInput.Command</c>), and
    /// the network game reads the name. So a moved chat key opens the line where it now is, and the Enter it left is a
    /// dialog's and the advancement screen's Enter as before, read by them and not taken for the chat. Out of the place
    /// they are read (<see cref="Live"/>) they take nothing from anybody, as the free camera's do.
    /// </summary>
    public static readonly KeyCommand[] Network = [.. ChatLine, .. HostKeys, .. Seat];

    /// <summary>Returns whether a command is one of the network game's keys.</summary>
    public static bool IsNetwork(KeyCommand c) => Array.IndexOf(Network, c) >= 0;

    /// <summary>Returns whether a command is one of the Storyteller seat's six.</summary>
    public static bool IsSeat(KeyCommand c) => Array.IndexOf(Seat, c) >= 0;

    /// <summary>Returns whether a command is read where the game is now: the chat line's everywhere, the host's on a host, the seat's in the seat; every other always.</summary>
    public static bool Live(KeyCommand c, NetPlace net) =>
        Array.IndexOf(HostKeys, c) >= 0 ? net.Host : !IsSeat(c) || net.Seat;
}
