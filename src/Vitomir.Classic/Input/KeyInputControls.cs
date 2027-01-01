// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A controller's events in the binding layer (Vitomir's own; GitHub #21): its buttons, the ways its sticks and triggers are
// pushed and its hats, each an input like a key's, bound on the key page and to nothing until then.
using Vitomir.Engine.Ui;
using Vitomir.Platform.Modules;

namespace Vitomir;

static partial class KeyInput
{
    /// <summary>
    /// How far a stick is pushed before that way of it is held (0..1), and a trigger pulled (Vitomir's own;
    /// <see cref="ControllerSettings"/>, the key page's dead zone and the ini's trigger). Let go a fifth nearer the middle than
    /// that, so a stick resting at the line does not flicker.
    /// </summary>
    static (float Stick, float Trigger) Reach => (ControllerSettings.Current.DeadZone, ControllerSettings.Current.Trigger);

    /// <summary>The controller inputs held now (<see cref="KeyChord.Control"/>): buttons, ways of the sticks and triggers, hats.</summary>
    static readonly HashSet<int> controlsHeld = [];

    /// <summary>Where each of a controller's axes is now, −1 to 1 (a trigger 0 to 1), by the platform's number for it.</summary>
    static readonly Dictionary<int, float> axes = [];

    /// <summary>Where a controller's axis is now (<see cref="LoopControl"/>'s number), 0 when it has not moved.</summary>
    public static float AxisNow(int code) => axes.TryGetValue(code, out float v) ? v : 0f;

    /// <summary>A controller's event: its presses and releases queued; false when the game hears nothing of it.</summary>
    static bool TranslateControl(in LoopInput given)
    {
        // A joystick's under the number the bindings know it by (ControllerDevices.Bound: they follow the joystick, not its plug-in order).
        var e = Bound(given);
        switch (e.Kind)
        {
            case LoopInputKind.ControlDown:
            {
                int input = KeyChord.Control(e.Code).Input;
                if (!controlsHeld.Add(input)) return pending.Count > 0;
                Down(input, e);
                return pending.Count > 0;
            }
            case LoopInputKind.ControlUp:
            {
                int input = KeyChord.Control(e.Code).Input;
                if (!controlsHeld.Remove(input)) return pending.Count > 0;
                Up(input, e);
                return pending.Count > 0;
            }
            case LoopInputKind.ControlAxis:
                foreach (var (input, on) in Ways(e))
                {
                    if (on ? !controlsHeld.Add(input) : !controlsHeld.Remove(input)) continue;
                    if (on) Down(input, e); else Up(input, e);
                }
                return pending.Count > 0;
            case LoopInputKind.ControlRemoved:
                // What it held is let go, for the game too (every gamepad is one to the game; a joystick by its number).
                int device = e.Code;
                foreach (int input in controlsHeld.Where(i => LoopControl.JoystickOf(new KeyChord(i).ControlCode) == device).ToList())
                {
                    controlsHeld.Remove(input);
                    heldSince.Remove(input);
                    if (waiting.Remove(input, out var w) && !w.Fired) continue;   // a tap never made: nothing to let go
                    Lift(input, e);
                }
                foreach (int code in axes.Keys.Where(c => LoopControl.JoystickOf(c) == device).ToList()) axes.Remove(code);
                return pending.Count > 0;
        }
        return false;
    }

    /// <summary>
    /// A controller's input gone down in the game: a menu step's when the game has something up to step through; one with a long
    /// press bound waits to be told tap or hold (<see cref="LongPresses"/>); anything else is pressed at once, as a key.
    /// </summary>
    static void Down(int input, in LoopInput e)
    {
        heldSince[input] = holdClock;
        if (GameStepped(input)) return;
        if (Bindings.WaitsForLong(input, IsDown)) { waiting[input] = (heldSince[input], false, e with { Kind = LoopInputKind.ControlDown }); return; }
        Press(input, KeyMods.None, e);
    }

    /// <summary>
    /// A controller's input let go in the game: one still waiting was a tap, pressed and let go now; one whose long press came,
    /// or that never waited, lets go of what it pressed.
    /// </summary>
    static void Up(int input, in LoopInput e)
    {
        heldSince.Remove(input);
        menuHeld.Remove(input);                          // the game menu's button, let go after the menu it opened closed
        if (waiting.Remove(input, out var w) && !w.Fired)
        {
            Press(input, KeyMods.None, w.Down);
            Lift(input, e);
            return;
        }
        Lift(input, e);
    }

    /// <summary>The controller inputs down in the game waiting to be told tap or hold: when each went down, whether its long press came, and its press.</summary>
    static readonly Dictionary<int, (double At, bool Fired, LoopInput Down)> waiting = [];
    /// <summary>When each controller input held went down, on <see cref="holdClock"/>.</summary>
    static readonly Dictionary<int, double> heldSince = [];

    /// <summary>
    /// The game's frames' seconds, added up (<see cref="HoldClock"/>): what a long press is timed by, so a replay's are the
    /// recording's whatever its own machine's pace (the frames' steps are on the tape).
    /// </summary>
    static double holdClock;

    /// <summary>The game's frame's step, for timing long presses (Vitomir's own).</summary>
    public static void HoldClock(float dt) => holdClock += dt;

    /// <summary>Returns whether a controller input has been held its long press's time (a held command's long binding is then down).</summary>
    static bool LongDown(int input) =>
        controlsHeld.Contains(input) && heldSince.TryGetValue(input, out double at) && holdClock - at >= ControllerSettings.Current.HoldTime;

    /// <summary>
    /// Each poll (Vitomir's own): an input waiting past its long press's time is pressed as its long press (<c>Hold Pad Y</c>), once;
    /// letting it go then lets that go. Nothing while a menu is up.
    /// </summary>
    static void LongPresses(bool menusUp)
    {
        if (waiting.Count == 0 || menusUp) return;
        foreach (var (input, w) in waiting.ToList())
        {
            if (w.Fired || holdClock - w.At < ControllerSettings.Current.HoldTime) continue;
            waiting[input] = w with { Fired = true };
            Press(input, KeyMods.None, w.Down, longPress: true);
        }
    }

    /// <summary>A controller's button or axis event with its input as the bindings name it (<see cref="ControllerDevices.Bound"/>).</summary>
    static LoopInput Bound(in LoopInput e) =>
        e.Kind is LoopInputKind.ControlDown or LoopInputKind.ControlUp or LoopInputKind.ControlAxis ? e with { Code = ControllerDevices.Bound(e.Code) } : e;

    /// <summary>What to tell the player about a controller plugged in or taken away (<see cref="ControllerDevices.Notices"/>); none, nothing is said.</summary>
    public static Action<string>? Told { get; set; }

    /// <summary>A controller plugged in or taken away: what is plugged in asked again, and anything the player should know said.</summary>
    static void DevicesChanged()
    {
        ControllerDevices.Refresh();
        if (InputTape.Replaying) return;
        foreach (string notice in ControllerDevices.Notices(Bindings)) { Console.WriteLine($"controllers: {notice}"); Told?.Invoke(notice); }
        foreach (string notice in KeyboardDevices.Notices(Bindings)) { Console.WriteLine($"keyboards: {notice}"); Told?.Invoke(notice); }
    }

    /// <summary>When the keyboards were last asked after (<see cref="Keyboards"/>), on the real clock; 0 before the first time.</summary>
    static long keyboardsAt;

    /// <summary>
    /// Each frame, the game's and the title's (Vitomir's own): every two seconds, which keyboards are plugged in, asked of the host
    /// (the system sends no word of every one coming). The first time, they are said in the log, and stand for the ones the
    /// bindings are made with if none are recorded (<see cref="KeyboardDevices.Baseline"/>); whenever they change, what the player
    /// should know is said.
    /// </summary>
    public static void Keyboards()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (keyboardsAt != 0 && now - keyboardsAt < 2 * System.Diagnostics.Stopwatch.Frequency) return;
        bool first = keyboardsAt == 0;
        keyboardsAt = now;
        if (!KeyboardDevices.Refresh() && !first) return;
        Console.WriteLine($"keyboards: {(KeyboardDevices.Connected.Count == 0 ? "none listed" : string.Join(", ", KeyboardDevices.Connected))}");
        if (first && KeyboardDevices.Baseline())
            Console.WriteLine("keyboards: none recorded with the key bindings yet; these stand for them this run (OK on the key page records them)");
        DevicesChanged();
    }

    /// <summary>
    /// A stick's push past the dead zone as a way and how far (each of across and down −1..1, its length 0..1 over the stick's way
    /// beyond the dead zone), or zero when the stick is none or at rest.
    /// </summary>
    static System.Numerics.Vector2 Stick(string which)
    {
        if (which == "none") return default;
        int across = which == "right" ? LoopControl.RightX : LoopControl.LeftX;
        float x = AxisNow(across), y = AxisNow(across + 1), push = MathF.Sqrt(x * x + y * y), zone = ControllerSettings.Current.DeadZone;
        if (push <= zone) return default;
        float beyond = MathF.Min(1f, (push - zone) / (1f - zone));
        return new(x / push * beyond, y / push * beyond);
    }

    /// <summary>
    /// The camera stick's push (<see cref="ControllerSettings.CameraStick"/>; across right, down positive), or zero while
    /// <see cref="KeyCommand.PointerHold"/> is held, when it moves the pointer instead.
    /// </summary>
    public static System.Numerics.Vector2 CameraStick() => Held(KeyCommand.PointerHold) ? default : Stick(ControllerSettings.Current.CameraStick);

    /// <summary>The movement stick's push (<see cref="ControllerSettings.MoveStick"/>; across right, down positive).</summary>
    public static System.Numerics.Vector2 MoveStick() => Stick(ControllerSettings.Current.MoveStick);

    /// <summary>
    /// An axis's event as the ways of it held now: a stick's two ways past <see cref="Reach"/> (let go a fifth nearer the
    /// middle), a trigger's one, a hat's four by its bits; where the axis is kept for <see cref="AxisNow"/>.
    /// </summary>
    static IEnumerable<(int Input, bool On)> Ways(LoopInput e)
    {
        axes[e.Code] = e.X;
        int code = e.Code;
        int own = code % LoopControl.JoystickSpan;
        if (LoopControl.JoystickOf(code) > 0 && own >= LoopControl.JoystickHats)
        {
            int bits = (int)e.X;
            for (int way = 0; way < 4; way++) yield return (KeyChord.Control(code, way).Input, (bits & (1 << way)) != 0);
            yield break;
        }
        bool trigger = code is LoopControl.LeftTrigger or LoopControl.RightTrigger;
        float reach = trigger ? Reach.Trigger : Reach.Stick;
        bool Past(int input, float along) => controlsHeld.Contains(input) ? along > reach * 0.8f : along > reach;
        int negative = KeyChord.Control(code, 1).Input, positive = KeyChord.Control(code, 2).Input;
        if (!trigger) yield return (negative, Past(negative, -e.X));
        yield return (positive, Past(positive, e.X));
    }

    /// <summary>
    /// A controller's event while a menu or a text field has the input (Vitomir's own): what it holds is kept, and a press of a
    /// control bound to <see cref="KeyCommand.Act"/> or <see cref="KeyCommand.Cast"/> is the left or the right button at the
    /// pointer, so the menus can be worked from a controller. Returns that click, if there is one.
    /// </summary>
    static bool ControlUnderMenu(in LoopInput given, out LoopInput click, FrontEnd? menus = null)
    {
        var e = Bound(given);
        click = default;
        var changed = new List<(int Input, bool On)>();
        switch (e.Kind)
        {
            case LoopInputKind.ControlDown: changed.Add((KeyChord.Control(e.Code).Input, true)); break;
            case LoopInputKind.ControlUp: changed.Add((KeyChord.Control(e.Code).Input, false)); break;
            case LoopInputKind.ControlAxis: changed.AddRange(Ways(e)); break;
            default: return false;
        }
        bool made = false;
        foreach (var (input, on) in changed)
        {
            if (on ? !controlsHeld.Add(input) : !controlsHeld.Remove(input)) continue;
            if (!on) { heldSince.Remove(input); waiting.Remove(input); }   // a wait for tap or hold ends with the menu: neither
            // Held into the menu from the game and let go here: let go for the game too, after (as a key, KeyInputMenu.cs).
            if (!on && down.Lift(input, out var was))
            {
                Release(was, null);
                while (pending.TryDequeue(out var up)) worldReleases.Enqueue(up.Event);
            }
            // A step through the menus (ours): the pointer to the next item that way.
            if (on && menus is not null && StepOf(input) is { } step) { Step(menus, step.Dx, step.Dy); continue; }
            // The game menu's button (ours): Escape, pressed and let go with it — backing out of what is open.
            if (!made && (on ? Bindings.Answers(KeyCommand.Menu, input, IsDown) : menuHeld.Remove(input)))
            {
                if (on) menuHeld.Add(input);
                click = Key(e, KeyNames.Escape, KeyMods.None, pressed: on);
                made = true;
                continue;
            }
            int button = Bindings.Answers(KeyCommand.Act, input, IsDown) ? LoopButton.Left
                       : Bindings.Answers(KeyCommand.Cast, input, IsDown) ? LoopButton.Right : 0;
            if (button == 0 || made) continue;
            click = Button(e, button, pressed: on);
            made = true;
        }
        return made;
    }

    /// <summary>
    /// For a loop that hands its menus every event as it came (the title's front end; the game's own goes through
    /// <see cref="Poll"/>): a controller's event as the menus are to hear it. The key page waiting for a key hears it as it came;
    /// otherwise a press of what is bound to <see cref="KeyCommand.Act"/> or <see cref="KeyCommand.Cast"/> is a click at the pointer
    /// (<paramref name="e"/> made it), and anything else of a controller's is nobody's (false: drop it).
    /// </summary>
    public static bool ForMenus(ref LoopInput e, FrontEnd menus)
    {
        if (e.Kind is LoopInputKind.ControlAdded or LoopInputKind.ControlRemoved) DevicesChanged();
        if (!e.IsControl || menus.Options?.Keys is { Capturing: true }) return true;
        if (!ControlUnderMenu(e, out var click, menus)) return false;
        e = click;
        return true;
    }

    /// <summary>When the pointer was last moved by a stick, on the system's clock, and the part of a pixel it was moved short of.</summary>
    static long pointerAt;
    static float pointerOwedX, pointerOwedY;

    /// <summary>
    /// The pointer moved by a stick (Vitomir's own; <see cref="ControllerSettings.PointerStick"/>), each frame of the game's and
    /// of the menus': past the dead zone it goes the way the stick is pushed, faster the further (the square of the push beyond
    /// the dead zone, a full push <see cref="ControllerSettings.PointerSpeed"/> of the picture's height a second), on the real
    /// clock whatever the game's pace. Not while the pointer is held for turning the camera (<paramref name="held"/>), and not on
    /// a replay, whose tape has the moves it made.
    /// </summary>
    public static void MovePointer(Action<float, float> warp, (int Width, int Height) picture, bool held, bool menusUp = false)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double seconds = pointerAt == 0 ? 0 : Math.Min(0.1, (now - pointerAt) / (double)System.Diagnostics.Stopwatch.Frequency);
        pointerAt = now;
        picturePixels = picture;
        var settings = ControllerSettings.Current;
        // The pointer stick always moves it; the camera stick too in the menus, where there is no camera to turn, and with Pointer Hold held.
        var push = Stick(settings.PointerStick);
        if (menusUp || Held(KeyCommand.PointerHold)) push += Stick(settings.CameraStick);
        float length = push.Length();
        // Whether a controller moved the pointer this frame, its move heard next frame as the mouse's is: told apart from the mouse's
        // by the center aim (ClassicGame's PadAim), and read from the sticks and the steps, so a replay's is the recording's.
        PadPointing = !held && (jump is not null || length > 0f);
        // A step through the menus (MenuSteps) puts the pointer on its item at once.
        if (jump is { } to && !InputTape.Replaying) { warp(to.X, to.Y); jump = null; (pointerOwedX, pointerOwedY) = (0f, 0f); return; }
        if (held || InputTape.Replaying || seconds <= 0 || picture.Width <= 0 || picture.Height <= 0 || length <= 0f)
        {
            (pointerOwedX, pointerOwedY) = (0f, 0f);
            return;
        }
        float beyond = MathF.Min(1f, length);
        float pixels = beyond * beyond * settings.PointerSpeed * picture.Height * (float)seconds;
        pointerOwedX += push.X / length * pixels;
        pointerOwedY += push.Y / length * pixels;
        float dx = MathF.Truncate(pointerOwedX), dy = MathF.Truncate(pointerOwedY);
        if (dx == 0f && dy == 0f) return;
        (pointerOwedX, pointerOwedY) = (pointerOwedX - dx, pointerOwedY - dy);
        InputTape.Buttons(out float px, out float py);
        warp(Math.Clamp(px + dx, 0f, picture.Width - 1), Math.Clamp(py + dy, 0f, picture.Height - 1));
    }

    /// <summary>Whether a controller moved the pointer the last frame (<see cref="MovePointer"/>): the pointer's motion now is its, not the mouse's.</summary>
    public static bool PadPointing { get; private set; }

    /// <summary>The picture's size at the last frame, and where a menu step has asked the pointer to go (in its pixels).</summary>
    static (int Width, int Height) picturePixels;
    static (float X, float Y)? jump;

    /// <summary>The way a menu step command bound to an input goes (<see cref="KeyCommand.MenuUp"/> and the rest; up +1), or null.</summary>
    static (int Dx, int Dy)? StepOf(int input) =>
        Bindings.Answers(KeyCommand.MenuUp, input, IsDown) ? (0, 1)
        : Bindings.Answers(KeyCommand.MenuDown, input, IsDown) ? (0, -1)
        : Bindings.Answers(KeyCommand.MenuLeft, input, IsDown) ? (-1, 0)
        : Bindings.Answers(KeyCommand.MenuRight, input, IsDown) ? (1, 0)
        : null;

    /// <summary>
    /// A step through the menus (Vitomir's own): the nearest item that way on the pane in front (<see cref="MenuSteps.Next"/>; the key
    /// page's list scrolled a row when nothing is shown that way), the menus told the pointer is there, and the pointer put there at
    /// the next frame. True when it moved.
    /// </summary>
    public static bool Step(FrontEnd menus, int dx, int dy)
    {
        if (menus.Active() is not { } pane) return false;
        var to = MenuSteps.Next(pane, menus.PointerX, menus.PointerY, dx, dy);
        if (to is null && dy != 0 && menus.Options?.Keys is { } keys && ReferenceEquals(pane, keys.Pane))
        {
            int was = keys.Scroll;
            keys.ScrollTo(keys.Scroll - dy);
            if (keys.Scroll != was) to = MenuSteps.Next(pane, menus.PointerX, menus.PointerY + (keys.Scroll - was) * KeysPage.RowH, dx, dy);
        }
        if (to is not { } t) return false;
        menus.PointerAt(t.X, t.Y);
        if (picturePixels.Width > 0) jump = Vitomir.Engine.Ui.StatusBar.ToWindow(t.X, t.Y, picturePixels.Width, picturePixels.Height);
        return true;
    }

    /// <summary>
    /// A step through what the game itself has up to choose from (Vitomir's own): the conversation's replies. Given the way
    /// (up +1), true when it took the step — the press is then the step's and nothing else's. Set by the game.
    /// </summary>
    public static Func<int, int, bool>? GameStep { get; set; }

    /// <summary>A press in the game of what is bound to a menu step, taken as the game's step (<see cref="GameStep"/>). True when it was.</summary>
    static bool GameStepped(int input) => GameStep is { } step && StepOf(input) is { } way && step(way.Dx, way.Dy);

    /// <summary>A key in the game bound to a menu step, taken as the game's step (<see cref="GameStep"/>). True when it was.</summary>
    static bool GameStepKey(in LoopInput e)
    {
        if (e.Kind != LoopInputKind.KeyDown || GameStep is null) return false;
        var mods = HeldMods(e.Mods);
        int code = e.Code;
        foreach (var (command, dx, dy) in new[] { (KeyCommand.MenuUp, 0, 1), (KeyCommand.MenuDown, 0, -1), (KeyCommand.MenuLeft, -1, 0), (KeyCommand.MenuRight, 1, 0) })
            if (Bindings[command].Any(b => !b.IsControl && b.Input == code && b.Mods == mods)) return GameStep(dx, dy);
        return false;
    }

    /// <summary>The pointer put on a window pixel at the next frame (the game's steps through its panes).</summary>
    public static void PointAtWindow(float x, float y) => jump = (x, y);

    /// <summary>The pointer put on a point in the 640 x 480 menu space at the next frame (the game's steps).</summary>
    public static void PointAt(float x, float y)
    {
        if (picturePixels.Width > 0) jump = Vitomir.Engine.Ui.StatusBar.ToWindow(x, y, picturePixels.Width, picturePixels.Height);
    }

    /// <summary>A key under a menu bound to a menu step (ours; nothing is by default): the step taken. True when it was one.</summary>
    static bool StepKey(in LoopInput e, FrontEnd menus)
    {
        if (e.Kind != LoopInputKind.KeyDown || InputTape.Live.TextInputActive || menus.Options?.Keys is { Capturing: true }) return false;
        var mods = HeldMods(e.Mods);
        int code = e.Code;
        foreach (var (command, dx, dy) in new[] { (KeyCommand.MenuUp, 0, 1), (KeyCommand.MenuDown, 0, -1), (KeyCommand.MenuLeft, -1, 0), (KeyCommand.MenuRight, 1, 0) })
            if (Bindings[command].Any(b => !b.IsControl && b.Input == code && b.Mods == mods)) { Step(menus, dx, dy); return true; }
        return false;
    }

    /// <summary>The controller inputs pressed as the game menu's Escape under a menu, so their letting go lets go of it.</summary>
    static readonly HashSet<int> menuHeld = [];

    /// <summary>Every controller input held let go and forgotten, with where the axes are (a focus change: their releases may never come).</summary>
    static void ForgetControls()
    {
        controlsHeld.Clear();
        axes.Clear();
        waiting.Clear();
        heldSince.Clear();
        menuHeld.Clear();
        capturing.Clear();
        captureAxes.Clear();
    }

    /// <summary>
    /// A controller's event while the key page waits (Vitomir's own): a button, or a stick or trigger pushed well past its dead
    /// zone (or a hat's way), is the chord for the waiting cell. True when the event was the page's.
    /// </summary>
    static bool CaptureControl(KeysPage page, in LoopInput given)
    {
        var e = Bound(given);
        // The event's own time (a tape's is the recording's), else the system's clock.
        long now = e.TimeNs != 0 ? (long)e.TimeNs : (long)(System.Diagnostics.Stopwatch.GetTimestamp() * (1e9 / System.Diagnostics.Stopwatch.Frequency));
        if (captureFor != page.Chosen) { capturing.Clear(); captureFor = page.Chosen; }
        switch (e.Kind)
        {
            case LoopInputKind.ControlDown:
                CaptureDown(KeyChord.Control(e.Code).Input, now);
                return true;
            case LoopInputKind.ControlUp:
                CaptureUp(page, KeyChord.Control(e.Code).Input, now);
                return true;
            case LoopInputKind.ControlAxis:
            {
                int own = e.Code % LoopControl.JoystickSpan;
                var ways = new List<int>();
                if (LoopControl.JoystickOf(e.Code) > 0 && own >= LoopControl.JoystickHats)
                {
                    int bits = (int)e.X;
                    for (int way = 0; way < 4; way++)
                        if ((bits & (1 << way)) != 0) ways.Add(KeyChord.Control(e.Code, way).Input);
                }
                else
                {
                    // Well past the middle, the way it is pushed; let go nearer it than half that.
                    bool trigger = e.Code is LoopControl.LeftTrigger or LoopControl.RightTrigger;
                    captureAxes.TryGetValue(e.Code, out int was);
                    if (was != 0 && Math.Abs(e.X) >= 0.3f && (e.X < 0) == (new KeyChord(was).ControlWhich == 1)) ways.Add(was);
                    else if (Math.Abs(e.X) >= 0.6f && (!trigger || e.X > 0)) ways.Add(KeyChord.Control(e.Code, e.X < 0 ? 1 : 2).Input);
                }
                foreach (int way in ways) CaptureDown(way, now);
                foreach (int was in captureAxes.Where(p => p.Key == e.Code).Select(p => p.Value).ToList())
                    if (!ways.Contains(was)) CaptureUp(page, was, now);
                if (ways.Count > 0) captureAxes[e.Code] = ways[0]; else captureAxes.Remove(e.Code);
                return true;
            }
            case LoopInputKind.ControlAdded or LoopInputKind.ControlRemoved:
                return true;
        }
        return false;
    }

    /// <summary>The key page's waiting cell's controller inputs held, in the order they went down, with when; the cell they are for.</summary>
    static readonly List<(int Input, long At)> capturing = [];
    static (KeyCommand Command, int Col)? captureFor;
    /// <summary>Each axis's way held while the cell waits (its input), so its letting go is known.</summary>
    static readonly Dictionary<int, int> captureAxes = [];

    static void CaptureDown(int input, long now)
    {
        if (capturing.Count < 2 && !capturing.Any(c => c.Input == input)) capturing.Add((input, now));
    }

    /// <summary>
    /// An input let go while the cell waits (Vitomir's own): what was held is the binding. Two, the first held and the second
    /// pressed, are a pair (<c>Pad LB+Pad A</c>); the one pressed held past <see cref="ControllerSettings.HoldTime"/> is a long press
    /// (<c>Hold Pad Y</c>), for a command that acts when pressed (a held one's binding is held as it is).
    /// </summary>
    static void CaptureUp(KeysPage page, int input, long now)
    {
        if (!capturing.Any(c => c.Input == input)) return;
        var pressed = capturing[^1];
        int with = capturing.Count >= 2 ? capturing[0].Input : 0;
        bool pressKind = page.Chosen is { } cell && KeyBindings.Of(cell.Command).Kind is CommandKind.Press or CommandKind.Click;
        bool held = pressKind && now - pressed.At >= (long)(ControllerSettings.Current.HoldTime * 1e9);
        capturing.Clear();
        page.Capture(new KeyChord(pressed.Input, KeyMods.None, with, held));
    }
}
