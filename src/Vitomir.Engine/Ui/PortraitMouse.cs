// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The character screens' model window turned and zoomed with the mouse (Vitomir's own; 1.1 turns it with two held keys only).
namespace Vitomir.Engine.Ui;

/// <summary>
/// A part of a screen that takes the mouse itself while the pointer is over it, asked before the screen's controls
/// (<see cref="FrontEnd.Grabber"/>). Positions are the menus' pointer's: the interface's 640 × 480 space as 1.1 counts it,
/// up from the bottom (<see cref="StatusBar.FromWindow(float, float, int, int)"/>).
/// </summary>
public interface IMenuPointer
{
    /// <summary>The left button going down: true when this part takes it, and the screen's controls are not pressed.</summary>
    bool Press(float x, float y);
    /// <summary>The pointer moving, wherever it is (a drag goes on past the part's edge while the button is held).</summary>
    void Move(float x, float y);
    /// <summary>The left button coming up.</summary>
    void Release();
    /// <summary>A turn of the wheel (positive away from the player): true when this part takes it.</summary>
    bool Wheel(int turn, float x, float y);
    /// <summary>The middle button going down: true when this part takes it. None by default.</summary>
    bool Middle(float x, float y) => false;
}

/// <summary>What the mouse changes in the model window: the model's turn and the camera's zoom (<see cref="PortraitPass"/>).</summary>
public interface IPortraitView
{
    /// <summary>The model's turn about its own up axis, degrees.</summary>
    float Turn { get; set; }
    /// <summary>−1, twice as far out as the whole character, through 0, the whole character, to 1, the face close up.</summary>
    float Zoom { get; set; }
}

/// <summary>
/// The model window of <c>mpPlayerCreate</c> and <c>mpPlayerSelect</c> under the mouse: a left drag turns the character
/// (the pointer's way across, the side facing the player following it), the wheel zooms from twice as far out as the whole
/// character to the face (for a character too large for the window), and the middle button puts the turn and the zoom back
/// to the start. Taken only while a character is shown in the window and its screen is the one in front
/// (<paramref name="shown"/>); a click or a turn of the wheel anywhere else is the screen's as before. The arrow keys turn it
/// as in 1.1.
/// </summary>
public sealed class PortraitMouse(IPortraitView view, Func<bool> shown) : IMenuPointer
{
    /// <summary>The turn for one pixel of the interface's 640 across: half a degree, so a drag across the window is two turns' worth.</summary>
    public const float DegreesPerPixel = 0.5f;
    /// <summary>One notch of the wheel: an eighth of the way from the whole character to the face, or out to twice as far.</summary>
    public const float ZoomStep = 0.125f;
    /// <summary>The farthest out the wheel takes the camera (<see cref="IPortraitView.Zoom"/>).</summary>
    public const float ZoomOut = -1f;

    bool dragging;
    float lastX;

    /// <summary>Whether a drag is under way.</summary>
    public bool Dragging => dragging;

    /// <summary>
    /// Whether a point of the interface, as the menus' pointer has it (counted up from the bottom), is inside the model window,
    /// whose place (<see cref="PortraitPass.ViewX"/> and the rest) is counted down from the top.
    /// </summary>
    public static bool Over(float x, float y)
    {
        float down = UiAssets.Height - 1 - y;
        return x >= PortraitPass.ViewX && x < PortraitPass.ViewX + PortraitPass.ViewW
            && down >= PortraitPass.ViewY && down < PortraitPass.ViewY + PortraitPass.ViewH;
    }

    public bool Press(float x, float y)
    {
        if (!Over(x, y) || !shown()) return false;
        dragging = true;
        lastX = x;
        return true;
    }

    public void Move(float x, float y)
    {
        if (!dragging) return;
        view.Turn += (x - lastX) * DegreesPerPixel;
        lastX = x;
    }

    public void Release() => dragging = false;

    public bool Wheel(int turn, float x, float y)
    {
        if (turn == 0 || !Over(x, y) || !shown()) return false;
        view.Zoom = Math.Clamp(view.Zoom + Math.Sign(turn) * ZoomStep, ZoomOut, 1f);
        return true;
    }

    public bool Middle(float x, float y)
    {
        if (!Over(x, y) || !shown()) return false;
        dragging = false;
        view.Turn = 0f;
        view.Zoom = 0f;
        return true;
    }
}
