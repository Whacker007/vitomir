// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Two commands on one key (Vitomir's own): when one press does both, and when the two should not share it at all.
namespace Vitomir.Engine.Ui;

public sealed partial class KeyBindings
{
    /// <summary>
    /// The commands that contradict each other on one key (Vitomir's own; the key page warns before two of them share
    /// one): each group with why, any two of its commands, or for <see cref="Contradiction.Against"/> the first against
    /// each of the rest. Every other pair shares a key without a question, the page marking the cell.
    /// </summary>
    public readonly record struct Contradiction(string Why, KeyCommand[] Commands, bool Against = false);

    /// <summary>The survey's groups (GitHub #22's change): what can't sensibly be done by one press.</summary>
    public static readonly Contradiction[] Contradictions =
    [
        new("they turn the camera opposite ways", [KeyCommand.TurnLeft, KeyCommand.TurnRight]),
        new("they tilt the camera opposite ways", [KeyCommand.TiltUp, KeyCommand.TiltDown]),
        new("they zoom opposite ways", [KeyCommand.ZoomOut, KeyCommand.ZoomIn]),
        new("they drive opposite ways", [KeyCommand.Forward, KeyCommand.Back]),
        new("they drive opposite ways", [KeyCommand.StepLeft, KeyCommand.StepRight]),
        new("they fly opposite ways", [KeyCommand.FlyForward, KeyCommand.FlyBack]),
        new("they fly opposite ways", [KeyCommand.FlyLeft, KeyCommand.FlyRight]),
        new("they fly opposite ways", [KeyCommand.FlyUp, KeyCommand.FlyDown]),
        new("they turn opposite ways", [KeyCommand.FlyTurnLeft, KeyCommand.FlyTurnRight]),
        new("they look opposite ways", [KeyCommand.FlyLookDown, KeyCommand.FlyLookUp]),
        new("they roll opposite ways", [KeyCommand.FlyRollLeft, KeyCommand.FlyRollRight]),
        new("they step through the menus opposite ways", [KeyCommand.MenuUp, KeyCommand.MenuDown]),
        new("they step through the menus opposite ways", [KeyCommand.MenuLeft, KeyCommand.MenuRight]),
        new("one undoes the other", [KeyCommand.Regroup, KeyCommand.Ungroup]),
        new("only one stance can hold", [KeyCommand.StanceAttack, KeyCommand.StanceNeutral, KeyCommand.StanceDefense]),
        new("only one character can be steered", [KeyCommand.NextCharacter, KeyCommand.Character1, KeyCommand.Character2,
                                                  KeyCommand.Character3, KeyCommand.Character4]),
        new("one press would both save and load", [KeyCommand.QuickSave, KeyCommand.QuickLoad]),
        new("one button makes one click", [KeyCommand.Act, KeyCommand.Cast, KeyCommand.SecondaryClick, KeyCommand.PartyClick,
                                           KeyCommand.AltClick, KeyCommand.HoldClick]),
        new("it shuts what the other opens", [KeyCommand.ClosePanes, KeyCommand.CharacterSheet, KeyCommand.Inventory, KeyCommand.Quests,
                                              KeyCommand.Disciplines, KeyCommand.Map], Against: true),
    ];

    /// <summary>Why two commands should not share a key (<see cref="Contradictions"/>), or null when they may.</summary>
    public static string? Contradicts(KeyCommand a, KeyCommand b)
    {
        if (a == b) return null;
        foreach (var c in Contradictions)
        {
            int i = Array.IndexOf(c.Commands, a), j = Array.IndexOf(c.Commands, b);
            if (i < 0 || j < 0) continue;
            if (!c.Against || i == 0 || j == 0) return c.Why;
        }
        return null;
    }

    /// <summary>
    /// Returns whether one press of a key both commands have can do both (Vitomir's own): what <see cref="Pressed"/> keeps
    /// apart never does — the free camera's keys and the rest, driving's and a press beside it, <c>[qol] camera</c>'s and
    /// a press beside it, the Storyteller seat's and a press beside it — nor the full-screen toggle, taken before
    /// anything hears its key. A flag and a press do (Space's Hold and Skip Line), and so do two presses.
    /// </summary>
    public static bool Together(KeyCommand a, KeyCommand b)
    {
        if (a == b) return false;
        if (IsHostFirst(a) || IsHostFirst(b)) return false;
        var (ka, kb) = (Of(a).Kind, Of(b).Kind);
        if ((ka == CommandKind.Fly) != (kb == CommandKind.Fly)) return false;
        static bool Pressing(CommandKind k) => k is CommandKind.Press or CommandKind.Click;
        bool Apart(KeyCommand[] group) =>
            Array.IndexOf(group, a) >= 0 != Array.IndexOf(group, b) >= 0
            && Pressing(Array.IndexOf(group, a) >= 0 ? kb : ka);
        return !Apart(Driving) && !Apart(Camera) && !Apart(Seat);
    }

    /// <summary>The other commands a chord of <paramref name="command"/>'s is on that one press of it also does (<see cref="Together"/>).</summary>
    public IEnumerable<KeyCommand> AlsoOn(KeyCommand command, KeyChord chord) =>
        BoundTo(chord).Where(other => Together(command, other));
}
