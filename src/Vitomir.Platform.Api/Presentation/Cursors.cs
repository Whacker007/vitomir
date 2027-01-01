// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Adapted from src/Vitomir.Engine/Ui/Cursors.cs (the eight cursors in 1.1's order, their files, anchors and hotspots) and
// reworked for the platform. Choosing a cursor by verb is Vitomir's own addition.
using System.Numerics;
using Vitomir.Platform.Cameras;

using Vitomir.Platform.Modules;
namespace Vitomir.Platform.Presentation;

/// <summary>1.1's eight cursors, in the order 1.1 registers them.</summary>
[Preview]
public enum CursorId : byte
{
    Default = 0,
    Attack = 1,
    Pickup = 2,
    Talk = 3,
    Negative = 4,
    Select = 5,
    Scroll = 6,
    Target = 7,
}

/// <summary>Which point of a cursor's art is the pointer's position (1.1's anchor modes 1 and 0; no cursor uses the others).</summary>
[Preview]
public enum CursorAnchor : byte
{
    Centre = 0,
    TopLeft = 1,
}

/// <summary>
/// 1.1's cursors: each one's art in 1.1's archives (<c>ui/Materials/cursor*.tga</c>, all 32 × 32, 32-bit; read from the player's
/// install at run time and never shipped), its anchor (the blade's tip at the top left for the default, attack, pick-up and scroll
/// cursors, the center for the rest), and which ones the Reimagined game's verbs show: <c>cursorDefault</c> for none,
/// <c>cursorTalk</c> for talk, <c>cursorTarget</c> for a target, <c>cursorNegative</c> for a refusal, and the hand's,
/// <c>cursorPickup</c>, for working a part that moves.
/// </summary>
[Preview]
public static class Cursors
{
    /// <summary>The size of every cursor's square art (pixels, at 1.1's 640 × 480).</summary>
    public const int Size = 32;

    /// <summary>
    /// How large the platform draws a cursor: 64 interface units square, which is the art's 32 pixels doubled on the interface's 1440
    /// lines at a player scale of 100%, so it stays sharp at 2560 × 1440 (1.1 itself drew it at 1/15 of the screen's height, 96 of
    /// these units).
    /// </summary>
    public const int Units = 64;

    /// <summary>The folder in 1.1's archives that holds the art.</summary>
    public const string Folder = "ui/Materials/";

    static readonly (string Name, CursorAnchor Anchor)[] Table =
    [
        ("cursorDefault", CursorAnchor.TopLeft),
        ("cursorAttack", CursorAnchor.TopLeft),
        ("cursorPickup", CursorAnchor.TopLeft),
        ("cursorTalk", CursorAnchor.Centre),
        ("cursorNegative", CursorAnchor.Centre),
        ("cursorSelect", CursorAnchor.Centre),
        ("cursorScroll", CursorAnchor.TopLeft),
        ("cursorTarget", CursorAnchor.Centre),
    ];

    public static int Count => Table.Length;

    /// <summary>Returns the art's name (<c>cursorTalk</c>).</summary>
    public static string Name(CursorId id) => (uint)id < Table.Length ? Table[(int)id].Name : Table[0].Name;

    /// <summary>Returns the art's path in 1.1's archives.</summary>
    public static string Path(CursorId id) => Folder + Name(id) + ".tga";

    public static CursorAnchor Anchor(CursorId id) => (uint)id < Table.Length ? Table[(int)id].Anchor : CursorAnchor.TopLeft;

    /// <summary>Returns where the pointer is in a cursor drawn <paramref name="size"/> pixels square, from its top left.</summary>
    public static Vector2 Hotspot(CursorId id, float size) => Anchor(id) == CursorAnchor.Centre ? new Vector2(size / 2f) : Vector2.Zero;

    /// <summary>Returns the cursor a verb shows.</summary>
    public static CursorId For(PointerVerb verb) => verb switch
    {
        PointerVerb.Talk => CursorId.Talk,
        PointerVerb.Target => CursorId.Target,
        PointerVerb.Refused => CursorId.Negative,
        PointerVerb.Work => CursorId.Pickup,   // ours: a part that moves, worked by the hand
        _ => CursorId.Default,
    };
}

/// <summary>
/// The freed pointer as the picture shows it: its position on the picture (0 to 1 across and down), which of 1.1's cursors it uses,
/// the name of the thing under it (or null), and whether no verb applies there (the name is then dimmed).
/// </summary>
[Preview]
public readonly record struct PointerCursor(Vector2 Place, CursorId Cursor, string? Name, bool Dimmed);
