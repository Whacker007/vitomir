// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Vitomir.Platform.Control;
using Vitomir.Platform.Presentation;

namespace Vitomir.Platform.Host;



/// <summary>
/// The player's settings for the platform's program, kept as JSON in the player's own folder (<see cref="UserData.SettingsPath"/>)
/// and written back when the program closes: the advanced graphics rows, the interface's scale, the mouse and the bindings, and the
/// 1.1 install. A game's own settings belong to its module, in its own file. The window, VSync and the frame limit belong to each
/// game's window file (<c>Games\&lt;id&gt;\window.json</c>), which the launcher's Play page sets. A file from before 2.0
/// (<see cref="SettingsVersion"/> below 6) also held all of the 1.x program's own gameplay settings and its controls, and 2.0's first
/// release candidates (6) still held the window and picture settings (<see cref="MovedToTheGames"/>); a start takes them out of the
/// file, once (<see cref="Load"/>). A missing or unreadable file gives the defaults, and fields this build doesn't know (from a later
/// build) are kept.
/// </summary>
public sealed class PlatformSettings
{
    /// <summary>The 1.1 install the characters were last read from, used when <c>--game</c> isn't given.</summary>
    public string GameFolder { get; set; } = "";

    // ---- the file's version ----

    /// <summary>
    /// The file's layout version (for the controls' carry-overs): 0 to 4 are earlier ones; 5 is the last with the 1.x program's own
    /// gameplay settings and controls in it; 6 holds the program's own settings with the window and picture settings; then
    /// <see cref="CurrentVersion"/>, without them.
    /// </summary>
    public int SettingsVersion { get; set; }
    public const int CurrentVersion = 7;

    /// <summary>The first version whose file holds only the program's own settings (<see cref="Load"/>).</summary>
    public const int ProgramsOwnAlone = 6;

    /// <summary>The first version whose file holds no window, picture, GPU, quality, VSync or frame cap settings (<see cref="Load"/>).</summary>
    public const int WindowInTheGames = 7;

    /// <summary>
    /// The settings a version 6 file still held that now belong to each game: the window's mode and size and the picture's size (the
    /// window is in the game's window file, and the picture is set by <c>--picture</c> and the Graphics page's Render Scale), the GPU
    /// and the modern look's quality (<c>--gpu</c>, <c>--quality</c>, as for every game), and VSync and the frame cap (the game's window
    /// file's <c>vsync</c> and <c>framelimit</c>, as the Classic game has always kept them, set on the launcher's Play page).
    /// </summary>
    public static readonly string[] MovedToTheGames =
        ["window", "windowWidth", "windowHeight", "pictureWidth", "pictureHeight", "driver", "quality", "vSync", "frameCap"];

    // ---- the advanced graphics ----
    /// <summary>
    /// The Advanced Graphical Settings page's rows (since 2.0), read by whichever look the window draws. Each one left empty (null) uses
    /// the look's own setting: the 1.1 look as 1.1 drew it, or the modern look's quality preset. They affect presentation only.
    /// <c>anisotropy</c> 1 to 16 (<c>--anisotropy</c>), <c>ambientOcclusion</c> off, half or full (<c>--ambient-occlusion</c>),
    /// <c>antiAliasing</c> off, fxaa or temporal (<c>--anti-aliasing</c>), <c>bloom</c> 0 to 100 % (<c>--bloom</c>), <c>sharpen</c>
    /// 0 to 100 % (<c>--sharpen</c>), <c>renderScale</c> 50 to 200 % (<c>--render-scale</c>), <c>multisample</c> 1 (none), 2, 4 or 8
    /// (<c>--multisample</c>), <c>drawDistance</c> 100 to 400 % (<c>--draw-distance</c>, the Classic game's).
    /// </summary>
    public int? Anisotropy { get; set; }
    public string? AmbientOcclusion { get; set; }
    public string? AntiAliasing { get; set; }
    public int? Bloom { get; set; }
    public int? Sharpen { get; set; }
    public int? RenderScale { get; set; }
    public int? Multisample { get; set; }
    public int? DrawDistance { get; set; }

    /// <summary>The rows as kept (a value outside its range is dropped, so the look's own setting is used).</summary>
    [JsonIgnore]
    public Render.GraphicsChoice Graphics => new Render.GraphicsChoice
    {
        Anisotropy = Anisotropy, AmbientOcclusion = AmbientOcclusion, AntiAliasing = AntiAliasing, BloomPercent = Bloom, SharpenPercent = Sharpen,
        RenderScalePercent = RenderScale, Multisample = Multisample, DrawDistancePercent = DrawDistance,
    }.Checked();

    /// <summary>Keeps the Graphics page's rows as the settings (OK on the page).</summary>
    public void KeepGraphics(Render.GraphicsChoice g)
    {
        var c = g.Checked();
        (Anisotropy, AmbientOcclusion, AntiAliasing, Bloom, Sharpen) = (c.Anisotropy, c.AmbientOcclusion, c.AntiAliasing, c.BloomPercent, c.SharpenPercent);
        (RenderScale, Multisample, DrawDistance) = (c.RenderScalePercent, c.Multisample, c.DrawDistancePercent);
    }

    /// <summary>Returns the rows for a run: each switch given overrides the setting (a switch outside its range stops the run, with the reason).</summary>
    public Render.GraphicsChoice GraphicsFor(Cli cli)
    {
        var g = Graphics;
        if (cli.Arg("--anisotropy") is { } af)
            g = g with { Anisotropy = int.TryParse(af, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int a) && a is >= 1 and <= 16
                ? a : throw new CommandLineException($"--anisotropy is 1 (none) to 16, not '{af}'") };
        if (cli.Arg("--ambient-occlusion") is { } ao)
            g = g with { AmbientOcclusion = new Render.GraphicsChoice { AmbientOcclusion = ao }.Checked().AmbientOcclusion
                ?? throw new CommandLineException($"--ambient-occlusion is {string.Join(", ", Render.GraphicsChoice.AmbientOcclusions)}, not '{ao}'") };
        if (cli.Arg("--anti-aliasing") is { } aa)
            g = g with { AntiAliasing = new Render.GraphicsChoice { AntiAliasing = aa }.Checked().AntiAliasing
                ?? throw new CommandLineException($"--anti-aliasing is {string.Join(", ", Render.GraphicsChoice.AntiAliasings)}, not '{aa}'") };
        if (cli.Arg("--bloom") is { } bloom)
            g = g with { BloomPercent = int.TryParse(bloom, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int b) && b is >= 0 and <= 100
                ? b : throw new CommandLineException($"--bloom is 0 to 100 (per cent), not '{bloom}'") };
        if (cli.Arg("--sharpen") is { } sharpen)
            g = g with { SharpenPercent = int.TryParse(sharpen, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int sh) && sh is >= 0 and <= 100
                ? sh : throw new CommandLineException($"--sharpen is 0 to 100 (per cent), not '{sharpen}'") };
        if (cli.Arg("--render-scale") is { } scale)
            g = g with { RenderScalePercent = scale.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase) ? Render.GraphicsChoice.AutoRenderScale
                : int.TryParse(scale, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int rs)
                && rs is >= Render.GraphicsChoice.MinRenderScale and <= Render.GraphicsChoice.MaxRenderScale
                ? rs : throw new CommandLineException($"--render-scale is auto or {Render.GraphicsChoice.MinRenderScale} to {Render.GraphicsChoice.MaxRenderScale} (per cent), not '{scale}'") };
        if (cli.Arg("--multisample") is { } multisample)
            g = g with { Multisample = int.TryParse(multisample, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int ms)
                && ms is 1 or 2 or 4 or 8 ? ms : throw new CommandLineException($"--multisample is 1 (none), 2, 4 or 8, not '{multisample}'") };
        if (cli.Arg("--draw-distance") is { } distance)
            g = g with { DrawDistancePercent = int.TryParse(distance, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int dd)
                && dd is >= Render.GraphicsChoice.MinDrawDistance and <= Render.GraphicsChoice.MaxDrawDistance
                ? dd : throw new CommandLineException($"--draw-distance is {Render.GraphicsChoice.MinDrawDistance} to {Render.GraphicsChoice.MaxDrawDistance} (per cent), not '{distance}'") };
        return g;
    }
    // ---- end of the advanced graphics


    // ---- the controls: each game's own ----
    // Platform-wide settings are few, and apply to every module and every function. The program's Controls page (the bindings, the
    // mouse's sensitivity, inverting the view) is for the game that asks for the program's menus, so what it keeps belongs to that game:
    // ControlsFileName in the game's own folder of the user folder (ControlsPathFor), not the program's file. Before 2.0 the program's
    // file kept one set, the 1.x program's own; a start takes it out of the file with that program's other gameplay settings (Load), and
    // no game is given it. A load with no game (a test's or a tool's) reads and writes them in the program's file as before.

    /// <summary>Radians the view turns per pixel of mouse movement (the running game's own setting, <see cref="ControlsPath"/>).</summary>
    [JsonIgnore]
    public float MouseSensitivity { get; set; } = 0.0022f;
    /// <summary>Whether the view's up and down are inverted (the running game's own setting, <see cref="ControlsPath"/>).</summary>
    [JsonIgnore]
    public bool InvertY { get; set; }
    /// <summary>
    /// The free-pointer key's earlier setting (<c>held</c> or <c>toggle</c>), read only to bring a file up to the held and toggled actions
    /// (<see cref="ApplyControls"/>) and never written again: the free pointer now has <c>freePointer</c> (held) and
    /// <c>freePointerToggle</c> (<see cref="MovePointerKeysToToggle"/>).
    /// </summary>
    [JsonIgnore]
    public string? PointerKey { get; set; }

    /// <summary>
    /// The running game's own controls file (<see cref="ControlsPathFor"/>), where <see cref="Bindings"/>, <see cref="MouseSensitivity"/>
    /// and <see cref="InvertY"/> are kept; null for a load with no game (a test's or a tool's), which keeps them in the program's file as
    /// before.
    /// </summary>
    [JsonIgnore]
    public string? ControlsPath { get; set; }

    /// <summary>The controls as loaded (<see cref="ControlsNode"/>'s text). A save writes the game's file only when they changed, so a game that never uses the program's Controls page (the Classic game) gets no file.</summary>
    string? controlsLoaded;

    /// <summary>The name of a game's controls file, in the game's own folder of the user folder (<c>Modules\&lt;game&gt;</c>).</summary>
    public const string ControlsFileName = "controls.json";

    /// <summary>Returns the controls file of the game <paramref name="game"/> next to the program's settings file <paramref name="programPath"/>: <c>Modules\&lt;game&gt;\controls.json</c>.</summary>
    public static string ControlsPathFor(string programPath, string game) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(programPath))!, "Modules", game, ControlsFileName);

    /// <summary>The controls' names in a file (camel case): the program's before 2.0, and a game's own since.</summary>
    public static readonly string[] ControlNames = ["bindings", "mouseSensitivity", "invertY", "pointerKey"];
    /// <summary>The player's own scale for the interface's screens, 0.75 to 1.5.</summary>
    public float InterfaceScale { get; set; } = 1f;

    /// <summary>
    /// Maps each action to what triggers it (<see cref="BindingNames"/>): SDL's key names, <c>Mouse Left</c>, <c>Mouse Right</c>,
    /// <c>Mouse Middle</c>, <c>Mouse 4</c>, <c>Mouse 5</c> (or <c>Mouse1</c> to <c>Mouse5</c>, numbered as Windows and Quake number them,
    /// with 2 the right button), <c>Wheel Up</c> and <c>Wheel Down</c>. Changed on the Controls page (Escape, the pause menu) or with
    /// <c>--bind</c>. The action <c>menu</c> opens the pause menu (it used to be <c>quit</c>; a file's <c>quit</c> is read as <c>menu</c>).
    /// </summary>
    [JsonIgnore]
    public Dictionary<string, string[]> Bindings { get; set; } = DefaultBindings();

    public static Dictionary<string, string[]> DefaultBindings() => new(StringComparer.Ordinal)
    {
        ["forward"] = ["W"], ["back"] = ["S"], ["left"] = ["A"], ["right"] = ["D"],
        ["jump"] = ["Space"], ["sprint"] = ["Left Shift"], ["walk"] = ["Left Ctrl"], ["crouch"] = ["C"],
        // No swapShoulder: switchView's V cycles through first person, the right shoulder and the left shoulder.
        ["use"] = ["E"], ["switchView"] = ["V"], ["freePointer"] = ["Left Alt"],
        // Click mode has no default key, so switchMode is unbound (a file's Tab is kept and does nothing). The free pointer's click shares
        // attack's Mouse Left (the program sends it to one or the other depending on the pointer).
        ["switchMode"] = [], ["attack"] = ["Mouse Left"], ["block"] = ["Mouse Right"], ["pointerClick"] = ["Mouse Left"],
        ["screenshot"] = ["F12"], ["menu"] = ["Escape"], ["masquerade"] = ["CapsLock"],
        ["quickSave"] = ["F5"], ["quickLoad"] = ["F9"],   // the quick slot (the platform's own game)
        // Cancel is on crouch's key by default: a press with something to cancel cancels, and otherwise it crouches.
        ["cancel"] = ["C"],
        ["reach"] = [],   // the reach highlight's toggle: no key until one is given on the Controls page
        ["awareness"] = [],   // the awareness overlay's toggle: no key until one is given on the Controls page
        ["hitVolumes"] = [],  // the hit volumes overlay's toggle: no key until one is given on the Controls page
        ["swingTrail"] = [],  // the swing trail's toggle: no key until one is given on the Controls page
        ["swingArc"] = [],    // the swing's arc's toggle: no key until one is given on the Controls page
        ["combatLog"] = [],   // the combat log's toggle: no key until one is given on the Controls page
        // Each two-state action's toggled half is unbound (HoldAndToggle); the held halves keep their keys.
        ["crouchToggle"] = [], ["walkToggle"] = [], ["freePointerToggle"] = [],
        // The quick slots on the number keys 1 to 8 (SDL's names; the keypad's keys are left free), and the HUD's toggle, which is
        // unbound.
        ["slot1"] = ["1"], ["slot2"] = ["2"], ["slot3"] = ["3"], ["slot4"] = ["4"],
        ["slot5"] = ["5"], ["slot6"] = ["6"], ["slot7"] = ["7"], ["slot8"] = ["8"],
        ["hud"] = [],
        // Dodge is on Mouse 4 (it used to be on Q, which is now aim's). An older file gets Mouse 4, or else Mouse 5, where nothing in the
        // file has it (GiveDodgeItsKey).
        ["dodge"] = [DodgeKey],
        // Free look, held and toggled, both unbound until given a key.
        ["freeLook"] = [], ["freeLookToggle"] = [],
        // Swapping between the sword and the bow is on F; the bow's aim mode is held on Q.
        ["swapWeapon"] = [SwapWeaponKey], ["aim"] = [AimKey],
        // Aim mode's toggled half and the bow's two developer aids are unbound.
        ["aimToggle"] = [], ["showImpact"] = [], ["showPath"] = [],
        // The orbit camera, swung around the player while held, is on Right Alt (Left Alt frees the pointer).
        [OrbitAction] = [OrbitKey],
        // Stealth's toggle gets C where nothing else has it (GiveStealthItsKey: for a set with crouch and cancel on X). In these defaults C
        // belongs to crouch and cancel, so stealth waits for a key on the Controls page.
        [StealthAction] = [],
        // The fly view (with --sandbox or --developer) and the key that writes its position (walking, the player's) to the log, both
        // unbound until given a key on the Controls page.
        ["fly"] = [], ["flyPlace"] = [],
        // A developer's capture of the place with a note (Vitomir's own; a request of the levels'): in developer mode, on F11.
        ["developerCapture"] = ["F11"],
    };

    /// <summary>Stealth's toggle action, and the key an older file is given when it is free there (C; unbound in one set of defaults).</summary>
    public const string StealthAction = "stealth", StealthKey = "C";

    /// <summary>
    /// Gives stealth a key in an older file (one with no <c>stealth</c>): <see cref="StealthKey"/> (C), unless another action in the file
    /// has it. The player's own choice wins: stealth then has no key, which is logged, for the Controls page. Returns the key given, or null.
    /// </summary>
    public static string? GiveStealthItsKey(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        if (bindings.ContainsKey(StealthAction)) return null;
        if (WillWork(bindings, StealthKey, StealthAction) is { } other)
        {
            bindings[StealthAction] = [];
            say?.Invoke($"settings: {StealthKey} works {other} in your bindings, so Stealth has no key yet; give it one on the Controls page");
            return null;
        }
        bindings[StealthAction] = [StealthKey];
        return StealthKey;
    }

    /// <summary>The orbit camera's key in the defaults (hold Right Alt and move the mouse), and the one an older file is given when it is free there.</summary>
    public const string OrbitKey = "Right Alt";

    /// <summary>The orbit camera's action (these defaults, and the upgrades of older files, are the bindings of the game that uses the program's menus).</summary>
    public const string OrbitAction = "orbitCamera";

    /// <summary>The quick slots' actions, slot 1 first (<c>slot1</c> … <c>slot8</c>).</summary>
    public static readonly IReadOnlyList<string> QuickSlotActions = ["slot1", "slot2", "slot3", "slot4", "slot5", "slot6", "slot7", "slot8"];

    /// <summary>
    /// Gives the orbit camera a key in an older file (one with no <c>orbitCamera</c>): <see cref="OrbitKey"/> (Right Alt), unless another
    /// action in the file has it. The player's own choice wins: the camera then has no key, which is logged, for the Controls page.
    /// Returns the key given, or null.
    /// </summary>
    public static string? GiveOrbitItsKey(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        if (bindings.ContainsKey(OrbitAction)) return null;
        if (WillWork(bindings, OrbitKey, OrbitAction) is { } other)
        {
            bindings[OrbitAction] = [];
            say?.Invoke($"settings: {OrbitKey} works {other} in your bindings, so Orbit Camera has no key yet; give it one on the Controls page");
            return null;
        }
        bindings[OrbitAction] = [OrbitKey];
        return OrbitKey;
    }

    /// <summary>Moves an older file's free-pointer keys, when set to toggle, onto <c>freePointerToggle</c> (leaving the held <c>freePointer</c> with none). Returns the keys moved.</summary>
    static IReadOnlyList<string> MovePointerKeysToToggle(Dictionary<string, string[]> bindings)
    {
        if (!bindings.TryGetValue("freePointer", out var keys) || keys.Length == 0) return [];
        var moved = keys.Where(k => !string.IsNullOrWhiteSpace(k)).ToArray();
        var had = bindings.TryGetValue("freePointerToggle", out var t) ? t : [];
        bindings["freePointerToggle"] = [.. had, .. moved.Where(k => !had.Contains(k))];
        bindings["freePointer"] = [];
        return moved;
    }

    /// <summary>Aim's key in the defaults, and the one an older file is given when it is free there (<see cref="AimTakesQ"/>).</summary>
    public const string AimKey = "Q";

    /// <summary>The weapon swap's key in the defaults, and the one an older file is given when nothing in the file has it.</summary>
    public const string SwapWeaponKey = "F";

    /// <summary>
    /// Gives the weapon swap a key in an older file (one with no <c>swapWeapon</c>): <see cref="SwapWeaponKey"/> (F), unless another action
    /// in the file has it. The player's own choice wins: the swap then has no key, which is logged, for the Controls page.
    /// </summary>
    public static string? GiveSwapWeaponItsKey(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        if (bindings.ContainsKey("swapWeapon")) return null;
        foreach (var (action, names) in bindings)
            if (Array.Exists(names, k => string.Equals(k?.Trim(), SwapWeaponKey, StringComparison.OrdinalIgnoreCase)))
            {
                bindings["swapWeapon"] = [];
                say?.Invoke($"settings: {SwapWeaponKey} works {action} in your bindings, so Swap Weapon (the sword and the bow) has no key yet; give it one on the Controls page");
                return null;
            }
        bindings["swapWeapon"] = [SwapWeaponKey];
        return SwapWeaponKey;
    }

    /// <summary>
    /// Dodge's key in the defaults (<c>Mouse 4</c>; dodge is on Mouse 4 or Mouse 5, depending on the game), and <see cref="DodgeKeySecond"/>
    /// (<c>Mouse 5</c>), the one an older file is given when Mouse 4 isn't free there (<see cref="GiveDodgeItsKey"/>,
    /// <see cref="AimTakesQ"/>).
    /// </summary>
    public const string DodgeKey = "Mouse 4", DodgeKeySecond = "Mouse 5";

    /// <summary>
    /// Gives dodge a key in an older file (one with no <c>dodge</c>): <see cref="DodgeKey"/> (Mouse 4), unless another action in the file
    /// has it, or will have it by default (an action the file leaves out); otherwise <see cref="DodgeKeySecond"/> (Mouse 5), unless it is
    /// taken; otherwise none (the log says so, and the Controls page gives it one). A file that names <c>dodge</c> keeps what it says.
    /// Returns the key given, or null. (Earlier builds tried C, then Q; Q is now aim's, and dodge can go on a side button.)
    /// </summary>
    public static string? GiveDodgeItsKey(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        if (bindings.ContainsKey("dodge")) return null;
        foreach (var key in new[] { DodgeKey, DodgeKeySecond })
        {
            if (WillWork(bindings, key, "dodge") is not null) continue;
            bindings["dodge"] = [key];
            say?.Invoke($"settings: Dodge is on {key}; change it on the Controls page");
            return key;
        }
        bindings["dodge"] = [];
        say?.Invoke($"settings: {DodgeKey} and {DodgeKeySecond} both work other actions in your bindings, so Dodge has no key yet; give it one on the Controls page");
        return null;
    }

    /// <summary>
    /// Returns whether two binding names name the same input: mouse buttons and the wheel by what they name (<c>Mouse4</c> is
    /// <c>Mouse 4</c>, <see cref="BindingNames.Parse"/>), and keys by their names, ignoring case and surrounding spaces.
    /// </summary>
    public static bool SameInput(string? a, string b)
    {
        if (a is null) return false;
        InputSource? pa = BindingNames.Parse(a, _ => null), pb = BindingNames.Parse(b, _ => null);
        return pa is not null || pb is not null ? pa == pb : string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the action other than <paramref name="except"/> that will be triggered by <paramref name="key"/> once the file is loaded
    /// (one of the file's own, or an action the file leaves out whose default has it), or null when there is none (the key is free).
    /// </summary>
    static string? WillWork(Dictionary<string, string[]> bindings, string key, string except)
    {
        foreach (var (action, names) in bindings)
            if (action != except && Array.Exists(names, k => SameInput(k, key))) return action;
        foreach (var (action, names) in DefaultBindings())
            if (action != except && !bindings.ContainsKey(action) && Array.Exists(names, k => SameInput(k, key))) return action;
        return null;
    }

    /// <summary>
    /// Removes <c>swapShoulder</c>, which was retired: the change-camera key cycles through first person, the right shoulder and the left
    /// shoulder instead. A file of any version that names it loses it (a key it had is logged once, and the file is never saved with it
    /// again). Returns the keys it had.
    /// </summary>
    public static string[] DropSwapShoulder(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        if (!bindings.Remove(RetiredSwapShoulder, out var keys)) return [];
        keys = [.. keys.Where(k => !string.IsNullOrWhiteSpace(k))];
        if (keys.Length > 0)
            say?.Invoke($"settings: Swap Shoulder is gone, so {string.Join(" and ", keys)} no longer works it; Switch View cycles first person, the right shoulder and the left");
        return keys;
    }

    /// <summary>The retired action's name, which an older settings file may hold (<see cref="DropSwapShoulder"/>).</summary>
    public const string RetiredSwapShoulder = "swapShoulder";

    /// <summary>
    /// Runs once for an older file (version 4 or earlier; <see cref="ApplyControls"/>), after <see cref="DropSwapShoulder"/>. First,
    /// <b>dodge on Q</b> (the earlier default) moves to <see cref="DodgeKey"/> (Mouse 4) when nothing else will have it, or else to
    /// <see cref="DodgeKeySecond"/> (Mouse 5), or else it stays on Q. Then <b>aim</b>, when the file gives it no key (the earlier default
    /// left it unbound, or the file is older and leaves it out), takes <see cref="AimKey"/> (Q) when nothing else will have it (including
    /// a file where Swap Shoulder's removal freed Q); otherwise it is left with no key (written that way, so the defaults don't put Q on it
    /// beside its owner). A key the player gave aim, and any other binding, stays. Each change is logged once. Returns what changed (for
    /// the tests).
    /// </summary>
    public static IReadOnlyList<string> AimTakesQ(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        var changes = new List<string>();
        if (bindings.TryGetValue("dodge", out var dodge) && Array.FindIndex(dodge, k => SameInput(k, AimKey)) is var q && q >= 0)
        {
            if (Array.Find(dodge, k => SameInput(k, DodgeKey) || SameInput(k, DodgeKeySecond)) is { } side)
            {
                // Dodge already has a side button besides Q: Q is removed, and the side button stays.
                bindings["dodge"] = [.. dodge.Where((_, i) => i != q)];
                changes.Add($"dodge {AimKey} dropped (kept {side.Trim()})");
                say?.Invoke($"settings: Dodge keeps {side.Trim()} and gives up {AimKey} (Q is Aim's now); change it on the Controls page");
            }
            else
                foreach (var key in new[] { DodgeKey, DodgeKeySecond })
                {
                    if (WillWork(bindings, key, "dodge") is not null) continue;
                    var moved = (string[])dodge.Clone();
                    moved[q] = key;
                    bindings["dodge"] = moved;
                    changes.Add($"dodge {AimKey} -> {key}");
                    say?.Invoke($"settings: Dodge moved from {AimKey} to {key} (a side button; Q is Aim's now); change it on the Controls page");
                    break;
                }
        }
        bool aimUnbound = !bindings.TryGetValue("aim", out var aim) || !Array.Exists(aim, k => !string.IsNullOrWhiteSpace(k));
        if (aimUnbound)
        {
            if (WillWork(bindings, AimKey, "aim") is { } owner)
            {
                bindings["aim"] = [];
                changes.Add($"aim none ({AimKey} is {owner}'s)");
                say?.Invoke($"settings: {AimKey} works {owner} in your bindings, so it stays there and Aim (the bow, by default {AimKey}) has no key yet; give it one on the Controls page");
            }
            else
            {
                bindings["aim"] = [AimKey];
                changes.Add($"aim -> {AimKey}");
                say?.Invoke($"settings: Aim (the bow raised, held) is on {AimKey}; change it on the Controls page");
            }
        }
        return changes;
    }

    /// <summary>
    /// Gives the quick slots keys in an older file (version 2 or earlier): <c>slot</c><i>n</i> gets the key <i>n</i> unless another action
    /// in the file already has it (the player's own choice wins: that slot is left with no key, and the log says so); a slot the file
    /// already names is left as it is. Returns the slots left with no key.
    /// </summary>
    public static IReadOnlyList<string> GiveQuickSlotsTheirKeys(Dictionary<string, string[]> bindings, Action<string>? say = null)
    {
        var unbound = new List<string>();
        for (int n = 1; n <= QuickSlotActions.Count; n++)
        {
            var action = QuickSlotActions[n - 1];
            if (bindings.ContainsKey(action)) continue;
            var key = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string? owner = null;
            foreach (var (other, names) in bindings)
                if (Array.Exists(names, k => string.Equals(k?.Trim(), key, StringComparison.OrdinalIgnoreCase))) { owner = other; break; }
            if (owner is null) { bindings[action] = [key]; continue; }
            bindings[action] = [];
            unbound.Add(action);
            say?.Invoke($"settings: the key {key} works {owner} in your bindings, so it stays there and quick slot {n} ({action}) has no key yet; give it one on the Controls page");
        }
        return unbound;
    }

    /// <summary>
    /// The file's fields this build doesn't know, kept and written back as they were, so that a setting from a later build survives a
    /// save here (earlier builds dropped them). Read and set them by name with <see cref="Named"/> and <see cref="SetNamed"/>.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>
    /// Returns a setting by its name in the file (<c>attackDirection</c>), as a word: the property's value when this build has one by that
    /// name (an enumeration in camel case: <c>automatic</c>), or else the file's own value kept in <see cref="Unknown"/>, or else null.
    /// The Controls page reads the attack direction this way.
    /// </summary>
    public string? Named(string name)
    {
        if (Property(name) is { } p) return p.GetValue(this) is { } v ? Word(v) : null;
        return Unknown is not null && Unknown.TryGetValue(name, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
    }

    /// <summary>Sets a setting by its name in the file: its property when this build has one (a string, or an enumeration by its name), or else keeps it in <see cref="Unknown"/>. Returns whether it was accepted.</summary>
    public bool SetNamed(string name, string value)
    {
        if (Property(name) is { CanWrite: true } p)
        {
            if (p.PropertyType == typeof(string)) { p.SetValue(this, value); return true; }
            if (p.PropertyType.IsEnum && Enum.TryParse(p.PropertyType, value, ignoreCase: true, out var e)) { p.SetValue(this, e); return true; }
            return false;
        }
        if (Property(name) is not null) return false;
        (Unknown ??= new(StringComparer.Ordinal))[name] = JsonSerializer.SerializeToElement(value);
        return true;
    }

    static System.Reflection.PropertyInfo? Property(string name) =>
        string.IsNullOrEmpty(name) || name == nameof(Unknown) ? null
        : typeof(PlatformSettings).GetProperty(char.ToUpperInvariant(name[0]) + name[1..], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

    static string Word(object v) => v is Enum ? JsonNamingPolicy.CamelCase.ConvertName(v.ToString()!) : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static PlatformSettings Load(string path, Action<string>? say = null, string? game = null)
    {
        PlatformSettings s;
        JsonObject? legacy = null;
        int version = CurrentVersion;
        try
        {
            if (!File.Exists(path)) s = new PlatformSettings { SettingsVersion = CurrentVersion };
            else
            {
                string text = File.ReadAllText(path);
                s = JsonSerializer.Deserialize<PlatformSettings>(text, Json) ?? new PlatformSettings();
                // The controls this file kept before 2.0 (ControlNames) are taken out (the properties belong to the running game, so the serializer
                // skips them; the file's own words are read).
                legacy = TakeControls(JsonNode.Parse(text) as JsonObject);
                version = s.SettingsVersion;
                s.UpgradeProgram(say);
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            say?.Invoke($"settings: {path} could not be read ({e.Message}); the defaults are used");
            s = new PlatformSettings { SettingsVersion = CurrentVersion };
            legacy = null;
        }
        if (game is null)
        {
            // A load with no game (a test's or a tool's) uses the controls in the program's file, as before; nothing is moved.
            if (legacy is not null) s.ApplyControls(legacy, version, say);
            return s;
        }
        s.ControlsPath = ControlsPathFor(path, game);
        if (version < ProgramsOwnAlone) s.TakeOutTheOldPlay(path, legacy, say);
        else
        {
            if (legacy is not null)
                foreach (var (name, value) in legacy)   // a tool's save put them there: left in the program's file, so nothing is lost
                    (s.Unknown ??= new(StringComparer.Ordinal))[name] = JsonSerializer.SerializeToElement(value, Json);
            if (version < WindowInTheGames) s.TakeOutTheWindow(path, say);
        }
        if (ReadControls(s.ControlsPath, say) is var (own, ownVersion)) s.ApplyControls(own, ownVersion, say);
        s.controlsLoaded = s.ControlsNode().ToJsonString();
        return s;
    }

    /// <summary>
    /// Brings a file from before 2.0 (version 5 or earlier) down to the program's own settings. The 1.x program wrote every setting of its
    /// own gameplay into it, defaults and all (character movement, its camera, its HUD, its saves, the level and the models folder it
    /// used last, and its controls). No game in this build reads them from it, so they are taken out and the file is written again
    /// without them, once. A file that can't be written now is tried again at the next start.
    /// </summary>
    void TakeOutTheOldPlay(string path, JsonObject? legacy, Action<string>? say)
    {
        var names = new HashSet<string>(Unknown?.Keys ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        if (legacy is not null) names.UnionWith(legacy.Select(f => f.Key));
        int count = names.Count;
        if (count == 0) return;
        Unknown = null;
        try
        {
            WriteFile(path, JsonSerializer.SerializeToNode(this, Json)!.ToJsonString(Json));
            say?.Invoke($"settings: {count} settings of the 1.x program's own play taken out of {path} (no game of this version reads them from it)");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            say?.Invoke($"settings: {path} could not be written without the 1.x program's own play's settings ({e.Message}); they are passed over");
        }
    }

    /// <summary>
    /// Brings a version 6 file up to <see cref="WindowInTheGames"/>: the window, picture, GPU, quality, VSync and frame cap settings
    /// (<see cref="MovedToTheGames"/>), which no part of this build reads from it, are taken out and the file is written again without
    /// them, once (a file that can't be written now is tried again at the next start). Each game's window file keeps its own: the window,
    /// and VSync and the frame limit, as the Classic game's always did.
    /// </summary>
    void TakeOutTheWindow(string path, Action<string>? say)
    {
        if (Unknown is null) return;
        int count = 0;
        foreach (var name in MovedToTheGames) if (Unknown.Remove(name)) count++;
        if (Unknown.Count == 0) Unknown = null;
        if (count == 0) return;
        try
        {
            WriteFile(path, JsonSerializer.SerializeToNode(this, Json)!.ToJsonString(Json));
            say?.Invoke($"settings: {count} settings of the window and the picture taken out of {path} (each game's window file keeps "
                      + $"them: {Windowing.GameWindowSettings.GamesFolder}\\<game>\\{Windowing.GameWindowSettings.FileName})");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            say?.Invoke($"settings: {path} could not be written without the window's and the picture's settings ({e.Message}); they are passed over");
        }
    }

    /// <summary>Returns the controls a program's file has (<see cref="ControlNames"/>), or null when it has none.</summary>
    static JsonObject? TakeControls(JsonObject? file)
    {
        if (file is null) return null;
        JsonObject? taken = null;
        foreach (var name in ControlNames)
            if (file.TryGetPropertyValue(name, out var value)) (taken ??= [])[name] = value?.DeepClone();
        return taken;
    }

    /// <summary>Reads a game's controls file as its fields and its version; null when it isn't there (the defaults) or can't be read (which is logged).</summary>
    static (JsonObject Controls, int Version)? ReadControls(string path, Action<string>? say)
    {
        try
        {
            if (!File.Exists(path)) return null;
            if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject file) throw new JsonException("not an object");
            int version = file["settingsVersion"]?.GetValueKind() == JsonValueKind.Number ? file["settingsVersion"]!.GetValue<int>() : CurrentVersion;
            return (file, version);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        {
            say?.Invoke($"settings: {path} could not be read ({e.Message}); the default controls are used");
            return null;
        }
    }

    /// <summary>
    /// Takes the controls from a file (<paramref name="file"/>: the program's before 2.0, or a game's own) and brings them up to date from
    /// its <paramref name="version"/>: the bindings' carry-overs in the order each was added, then every action the file leaves out, at its
    /// default.
    /// </summary>
    void ApplyControls(JsonObject file, int version, Action<string>? say)
    {
        if (file["bindings"] is JsonObject b) Bindings = b.Deserialize<Dictionary<string, string[]>>(Json) is { } kept ? new(kept, StringComparer.Ordinal) : DefaultBindings();
        if (file["mouseSensitivity"]?.GetValueKind() == JsonValueKind.Number) MouseSensitivity = file["mouseSensitivity"]!.GetValue<float>();
        if (file["invertY"]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False) InvertY = file["invertY"]!.GetValue<bool>();
        PointerKey = file["pointerKey"]?.GetValueKind() == JsonValueKind.String ? file["pointerKey"]!.GetValue<string>() : null;
        DropSwapShoulder(Bindings, say);   // before the carry-overs, so Q is free for aim there
        if (version < 3) GiveQuickSlotsTheirKeys(Bindings, say);
        // Version 4's carry-over (third person facing the view) is left to the game whose settings need it.
        if (version < 5) AimTakesQ(Bindings, say);
        if (version < 2 && string.Equals(PointerKey?.Trim(), "toggle", StringComparison.OrdinalIgnoreCase))
        {
            var moved = MovePointerKeysToToggle(Bindings);
            say?.Invoke(moved.Count > 0
                ? $"settings: the free-pointer key toggled, so {string.Join(" and ", moved)} now works freePointerToggle and freePointer has no key (a held and a toggled action)"
                : "settings: the free-pointer key toggled, but freePointer had no key to move to freePointerToggle");
        }
        PointerKey = null;
        // Escape used to quit instead of opening anything: a file's quit binding now opens the pause menu.
        if (Bindings.Remove("quit", out var quit) && !Bindings.ContainsKey("menu")) Bindings["menu"] = quit;
        // A file from before cancel existed gets its own crouch keys for it (X in one scheme), not the default C.
        if (!Bindings.ContainsKey("cancel"))
            Bindings["cancel"] = Bindings.TryGetValue("crouch", out var crouch) ? [.. crouch] : DefaultBindings()["cancel"];
        // Dodge for a file from before it existed (Mouse 4 where free, or else Mouse 5), before the defaults fill in the rest.
        GiveDodgeItsKey(Bindings, say);
        GiveSwapWeaponItsKey(Bindings, say);
        GiveOrbitItsKey(Bindings, say);
        GiveStealthItsKey(Bindings, say);
        // A binding the file leaves out keeps its default, so a new action added later is bound.
        foreach (var (action, keys) in DefaultBindings())
            if (!Bindings.ContainsKey(action)) Bindings[action] = keys;
    }

    /// <summary>Brings the program's own fields up to date (the window); the controls are handled by <see cref="ApplyControls"/>.</summary>
    void UpgradeProgram(Action<string>? say)
    {
        if (SettingsVersion >= CurrentVersion) return;
        SettingsVersion = CurrentVersion;
    }

    /// <summary>Returns the controls as a file holds them (<see cref="ControlNames"/>, except the retired one).</summary>
    JsonObject ControlsNode() => new()
    {
        ["bindings"] = JsonSerializer.SerializeToNode(Bindings, Json),
        ["mouseSensitivity"] = MouseSensitivity,
        ["invertY"] = InvertY,
    };

    static void WriteFile(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>
    /// Writes the program's settings to <paramref name="path"/>, and the running game's controls to its own file (<see cref="ControlsPath"/>;
    /// with none, into the program's file, as before).
    /// </summary>
    public void Save(string path)
    {
        var mine = JsonSerializer.SerializeToNode(this, Json)!.AsObject();
        if (ControlsPath is null)
            foreach (var (name, value) in ControlsNode().ToList()) mine[name] = value?.DeepClone();
        WriteFile(path, mine.ToJsonString(Json));
        if (ControlsPath is { } controls && ControlsNode().ToJsonString() != controlsLoaded)
        {
            var own = ControlsNode();
            controlsLoaded = own.ToJsonString();
            own.Insert(0, "settingsVersion", CurrentVersion);
            WriteFile(controls, own.ToJsonString(Json));
        }
    }
}
