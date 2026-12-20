// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Control;

namespace Vitomir.Platform.Interface.Tests;

/// <summary>What the tests share: a stand-in for SDL's key names, and the program's default controls.</summary>
internal static class Fixtures
{
    // A stand-in for SDL's key names: SDL's own scancodes for these keys.
    static readonly Dictionary<string, int> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["A"] = 4, ["C"] = 6, ["D"] = 7, ["E"] = 8, ["Q"] = 20, ["S"] = 22, ["V"] = 25, ["W"] = 26, ["X"] = 27,
        ["F"] = 9, ["G"] = 10, ["1"] = 30, ["2"] = 31, ["3"] = 32, ["4"] = 33, ["5"] = 34, ["6"] = 35, ["7"] = 36, ["8"] = 37,
        ["Escape"] = 41, ["Tab"] = 43, ["Space"] = 44, ["CapsLock"] = 57, ["F5"] = 62, ["F9"] = 66, ["F12"] = 69,
        ["Left Ctrl"] = 224, ["Left Shift"] = 225, ["Left Alt"] = 226, ["Right Alt"] = 230,
    };

    public static int? Code(string name) => Keys.TryGetValue(name.Trim(), out var c) ? c : null;
    public static string Name(int code) => Keys.FirstOrDefault(k => k.Value == code).Key ?? $"key {code}";

    /// <summary>The program's default controls (PlatformSettings's): the bindings, the mouse's sensitivity, inverting the view.</summary>
    public static ControlValues Defaults() => new(new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["forward"] = ["W"], ["back"] = ["S"], ["left"] = ["A"], ["right"] = ["D"],
        ["jump"] = ["Space"], ["sprint"] = ["Left Shift"], ["walk"] = ["Left Ctrl"], ["crouch"] = ["C"],
        ["use"] = ["E"], ["switchView"] = ["V"], ["freePointer"] = ["Left Alt"],     // no swapShoulder (retired)
        ["switchMode"] = [], ["attack"] = ["Mouse Left"], ["block"] = ["Mouse Right"], ["pointerClick"] = ["Mouse Left"],
        ["screenshot"] = ["F12"], ["menu"] = ["Escape"], ["masquerade"] = ["CapsLock"], ["quickSave"] = ["F5"], ["quickLoad"] = ["F9"], ["cancel"] = ["C"], ["reach"] = [], ["awareness"] = [], ["hitVolumes"] = [],
        ["swingTrail"] = [],     // the swing trail's toggle, unbound
        ["swingArc"] = [],       // the swing's arc's toggle, unbound
        ["combatLog"] = [],      // the combat log's toggle, unbound
        ["crouchToggle"] = [], ["walkToggle"] = [], ["freePointerToggle"] = [],     // the toggled halves, unbound
        // The quick slots on 1 to 8, the HUD's toggle unbound.
        ["slot1"] = ["1"], ["slot2"] = ["2"], ["slot3"] = ["3"], ["slot4"] = ["4"], ["slot5"] = ["5"], ["slot6"] = ["6"], ["slot7"] = ["7"], ["slot8"] = ["8"],
        ["hud"] = [],
        ["dodge"] = ["Mouse 4"],     // Dodge (the host's default; Mouse 4, was Q)
        ["freeLook"] = [], ["freeLookToggle"] = [],     // free look, held and toggled, unbound
        ["swapWeapon"] = ["F"], ["aim"] = ["Q"],     // the sword and the bow swapped on F; the bow's aim held (on Q; the host's defaults)
        ["aimToggle"] = [], ["showImpact"] = [], ["showPath"] = [],     // aim's toggle and the bow's two aids, unbound
        ["orbitCamera"] = ["Right Alt"],     // the orbit camera, held (the host's default)
        ["stealth"] = [],     // stealth's toggle, unbound in the host's defaults (C is crouch's and cancel's there)
        ["fly"] = [], ["flyPlace"] = [],     // the fly view and its place's key, unbound (the host's defaults)
    }, 0.0022f, false);

    // The reimagined campaign's actions as its page lists them (a copy of that game's own list: the page is tested with them).
    /// <summary>The actions in the order the page lists them, with the words it shows (Title Case, 2a); an action not here follows, named from its identifier.</summary>
    public static readonly IReadOnlyList<ActionRow> Main =
    [
        new("forward", "Move Forward"), new("back", "Move Back"), new("left", "Move Left"), new("right", "Move Right"),
        new("jump", "Jump"), new("crouch", "Crouch"), new("crouchToggle", "Crouch (Toggle)"), new("cancel", "Cancel"),
        new("sprint", "Sprint"), new("walk", "Walk"), new("walkToggle", "Walk (Toggle)"),
        new("use", "Use"), new("attack", "Attack"), new("block", "Block"), new("dodge", "Dodge"),
        new("swapWeapon", "Swap Weapon"), new("aim", "Aim"),   // the sword and the bow; the bow raised undrawn (on Q, "Aim")
        new("aimToggle", "Aim (Toggle)"),   // aim mode latched (unbound)
        new("freeLook", "Free Look"), new("freeLookToggle", "Free Look (Toggle)"),
        new("orbitCamera", "Orbit Camera"),   // hold and move the mouse to swing the third-person camera round the player; double tap: back behind
        new("masquerade", "Masquerade Mode"), new("stealth", "Stealth"), new("reach", "Reach Highlight"), new("awareness", "Awareness Overlay"), new("swingTrail", "Swing Trail"), new("swingArc", "Swing Arc"),
        new("showImpact", "Bow Impact Point"), new("showPath", "Bow Arrow Path"),   // the bow's developer aids (unbound)
        new("combatLog", "Combat Log"), new("hud", "HUD"),
        new("fly", "Fly"), new("flyPlace", "Say the Place"),   // the fly view and its place in the log (--sandbox or --developer; unbound)
        new("switchView", "Switch View"), new("freePointer", "Free the Pointer"),   // no Swap Shoulder row (retired)
        new("freePointerToggle", "Free the Pointer (Toggle)"),
        new("pointerClick", "Click the Pointer"), new("quickSave", "Quick Save"), new("quickLoad", "Quick Load"),
        new("screenshot", "Screenshot"), new("menu", "Menu"),
    ];

    /// <summary>
    /// The group <b>Quick Slots</b>: the eight slots' keys, listed under their own heading after the
    /// other actions (the list scrolls to them), in the same form — two cells each.
    /// </summary>
    public static readonly IReadOnlyList<ActionRow> QuickSlots =
    [
        new("slot1", "Quick Slot 1"), new("slot2", "Quick Slot 2"), new("slot3", "Quick Slot 3"), new("slot4", "Quick Slot 4"),
        new("slot5", "Quick Slot 5"), new("slot6", "Quick Slot 6"), new("slot7", "Quick Slot 7"), new("slot8", "Quick Slot 8"),
    ];

    /// <summary>
    /// Actions the page does not list: <c>switchMode</c>, click mode's, which the reimagined campaign does not have (DI);
    /// a file's key on it is kept and does nothing, and a key bound here elsewhere is still taken from it.
    /// <c>hitVolumes</c>, the developer's hit volumes overlay, bound with <c>--bind hitVolumes=&lt;key&gt;</c> (a file's key
    /// on it works): the page's rows are full at the design size.
    /// </summary>
    public static readonly IReadOnlyList<string> NotListed = ["switchMode", "hitVolumes"];

    /// <summary>The page's declaration: the main actions, the quick slots under "Quick Slots", the two not listed.</summary>
    public static readonly ControlsActions Actions = new(Main, "Quick Slots", QuickSlots, NotListed);

    public static ControlsPage Page(ControlValues? current = null) =>
        new(new ScreenLoader(), Actions, null, current ?? Defaults(), Defaults(), Code, Name);

    public static ControlsPage LaidPage(int w, int h, float scale = 1f, ControlValues? current = null)
    {
        var p = Page(current);
        p.Screen.Layout(new UiMetrics(w, h, scale));
        return p;
    }

    /// <summary>The middle of a piece, in the picture's pixels.</summary>
    public static (float X, float Y) Middle(Screen s, Piece p)
    {
        var r = p.Rect;
        return ((r.X + r.Width / 2f) * s.Metrics.Pixel, (r.Y + r.Height / 2f) * s.Metrics.Pixel);
    }

    public static void Click(Screen s, Piece p)
    {
        var (x, y) = Middle(s, p);
        s.PointerMove(x, y);
        s.PointerDown();
        s.PointerUp();
    }
}
