// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Control;

/// <summary>
/// The actions the player's bindings make from the input (<see cref="IActions"/>), from the host's neutral input (<see cref="LoopInput"/>),
/// taken unchanged from the program's own input collector. Each frame begins (<see cref="BeginFrame"/>), its input is taken
/// (<see cref="Take"/>), and each tick ends (<see cref="EndTick"/>).
/// </summary>
public sealed class ActionInput : IActions
{
    BindingTable table;
    readonly string? orbitAction;
    // Shared keys: how many sources hold each action down, and what each source that is down pressed (so that releasing it releases exactly
    // those, and an action triggered by two keys stays down while either is).
    readonly Dictionary<string, int> down = new(StringComparer.Ordinal);
    readonly Dictionary<InputSource, List<string>> pressedBy = [];
    readonly Stack<List<string>> spare = new();
    readonly HashSet<string> pressedThisFrame = new(StringComparer.Ordinal);
    readonly HashSet<string> pressedSinceTick = new(StringComparer.Ordinal);   // a tap shorter than a tick still reaches one
    float sensitivity;
    bool invertY;
    Vector2 look, orbitLook, flyLook;
    float wheelTurn;
    Vector2 pointer = new(0.5f, 0.5f);
    // The picture's place in the window (in window coordinates) and its shape; the whole window until told otherwise.
    float pictureX, pictureY, pictureW, pictureH, aspect;

    /// <param name="table">The player's bindings.</param>
    /// <param name="sensitivity">How far one pixel of the pointer's motion turns the view.</param>
    /// <param name="invertY">Whether moving the pointer up looks down.</param>
    /// <param name="orbitAction">The action that swings the camera around the player while held, or null for none.</param>
    public ActionInput(BindingTable table, float sensitivity, bool invertY, string? orbitAction = null)
    {
        this.table = table;
        this.sensitivity = sensitivity;
        this.invertY = invertY;
        this.orbitAction = orbitAction;
    }

    public BindingTable Table => table;

    /// <summary>Applies changed bindings and pointer settings, and releases everything.</summary>
    public void Apply(BindingTable table, float sensitivity, bool invertY)
    {
        this.table = table;
        this.sensitivity = sensitivity;
        this.invertY = invertY;
        ReleaseAll();
    }

    public bool PointerFree { get; set; }
    public bool OrbitAllowed { get; set; }
    public bool Flying { get; set; }
    public bool OrbitHeld => OrbitAllowed && orbitAction is not null && down.ContainsKey(orbitAction);
    public Vector2 Pointer => pointer;
    public float Aspect => aspect;
    public bool QuitAsked { get; private set; }

    /// <summary>Sets the picture's place in the window (in window coordinates) and its shape, for the pointer's place on it.</summary>
    public void SetPicture(float x, float y, float width, float height, float pictureAspect)
    {
        (pictureX, pictureY, pictureW, pictureH) = (x, y, width, height);
        aspect = pictureAspect;
    }

    public void CentrePointer() => pointer = new Vector2(0.5f, 0.5f);

    public bool Held(string action) => down.ContainsKey(action) || pressedSinceTick.Contains(action);
    public bool Down(string action) => down.ContainsKey(action);
    public bool Pressed(string action) => pressedThisFrame.Contains(action);

    /// <summary>Begins a frame: what went down in the last one is forgotten.</summary>
    public void BeginFrame() => pressedThisFrame.Clear();

    public void EndTick() => pressedSinceTick.Clear();

    public Vector2 TakeLook()
    {
        var taken = look;
        look = Vector2.Zero;
        return taken;
    }

    public (Vector2 Look, float Wheel) TakeOrbit()
    {
        var taken = (orbitLook, wheelTurn);
        orbitLook = Vector2.Zero;
        wheelTurn = 0f;
        return taken;
    }

    public (Vector2 Look, float Wheel) TakeFlyLook()
    {
        var taken = (flyLook, wheelTurn);
        flyLook = Vector2.Zero;
        wheelTurn = 0f;
        return taken;
    }

    public void ReleaseAll()
    {
        flyLook = Vector2.Zero;
        LetGoOfAll();
        pressedSinceTick.Clear();
        look = Vector2.Zero;
        orbitLook = Vector2.Zero;
        wheelTurn = 0f;
    }

    /// <summary>
    /// Takes one event of the frame's input. <paramref name="looking"/>: the view holds the pointer (its motion looks around); otherwise its
    /// place is read on the picture (or on the window, <paramref name="windowWidth"/> × <paramref name="windowHeight"/>, until the picture's
    /// place is set). A wheel turn is <see cref="LoopInput.DY"/>, positive away from the player.
    /// </summary>
    public void Take(in LoopInput e, bool looking, int windowWidth, int windowHeight)
    {
        switch (e.Kind)
        {
            case LoopInputKind.Quit:
            case LoopInputKind.CloseRequested:
                QuitAsked = true;
                break;
            case LoopInputKind.KeyDown:
                if (e.Repeat) break;
                // Escape always opens the menu when nothing else has it, so a player who unbound "menu" is never locked in.
                if (!Press(InputSource.Key(e.Code)) && e.Code == LoopScancode.Escape) pressedThisFrame.Add("menu");
                break;
            case LoopInputKind.KeyUp:
                Release(InputSource.Key(e.Code));
                break;
            case LoopInputKind.ButtonDown:
                Press(InputSource.Mouse(e.Code));
                break;
            case LoopInputKind.ButtonUp:
                Release(InputSource.Mouse(e.Code));
                break;
            case LoopInputKind.Wheel:
            {
                // A wheel turn is a tap: down for the tick it reaches, then up.
                float turn = e.DY;
                if (turn != 0f && Press(InputSource.Wheel(turn > 0f ? 1 : -1))) Release(InputSource.Wheel(turn > 0f ? 1 : -1));
                else if (turn != 0f) wheelTurn += turn;   // a wheel no binding takes zooms the third-person camera
                break;
            }
            case LoopInputKind.PointerMove:
                // While captured, the pointer waits at the center (where the reticle is), so a freed pointer starts there.
                if (looking)
                {
                    var moved = new Vector2(-e.DX, invertY ? e.DY : -e.DY) * sensitivity;
                    if (Flying) flyLook += moved;                // the fly view turns; the player does not
                    else if (OrbitHeld) orbitLook += moved; else look += moved;   // the swing's key held, the camera swings and the player does not turn
                    pointer = new Vector2(0.5f, 0.5f);
                }
                else if (pictureW > 0 && pictureH > 0) pointer = new Vector2((e.X - pictureX) / pictureW, (e.Y - pictureY) / pictureH);
                else if (windowWidth > 0 && windowHeight > 0) pointer = new Vector2(e.X / windowWidth, e.Y / windowHeight);
                break;
            case LoopInputKind.FocusLost:
                LetGoOfAll();                 // nothing stays held across a change of focus (as the old program)
                look = Vector2.Zero;
                break;
        }
    }

    bool Press(InputSource source)
    {
        var all = table.ActionsOf(source);
        if (all.Count == 0) return false;
        if (pressedBy.ContainsKey(source)) return true;     // already down (a second press without a release)
        var list = spare.Count > 0 ? spare.Pop() : [];
        list.Clear();
        if (PointerFree && table.Clicks(source)) list.Add(BindingTable.PointerClick);
        else foreach (var a in all) if (a != BindingTable.PointerClick) list.Add(a);
        pressedBy[source] = list;
        foreach (var a in list) GoDown(a);
        return true;
    }

    void Release(InputSource source)
    {
        if (!pressedBy.Remove(source, out var list)) return;
        foreach (var a in list)
            if (down.TryGetValue(a, out int n)) { if (n <= 1) down.Remove(a); else down[a] = n - 1; }
        spare.Push(list);
    }

    void GoDown(string action)
    {
        down[action] = down.TryGetValue(action, out int n) ? n + 1 : 1;
        pressedThisFrame.Add(action);
        pressedSinceTick.Add(action);
    }

    void LetGoOfAll()
    {
        foreach (var (_, list) in pressedBy) spare.Push(list);
        pressedBy.Clear();
        down.Clear();
    }
}
