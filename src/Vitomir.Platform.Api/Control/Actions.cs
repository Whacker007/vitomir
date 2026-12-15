// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Control;

/// <summary>
/// The actions the player's bindings make from the input. The platform keeps the player's bindings
/// and reads the keys, buttons, wheel and pointer through them. Each tick a game asks which of its declared actions are held, each
/// frame which went down, and it takes the look, the camera's swing and the fly view's turn the pointer produced. An action bound
/// to two keys stays down while either is held; a tap shorter than a tick still reaches that tick.
/// </summary>
[Preview]
public interface IActions
{
    /// <summary>The player's current bindings.</summary>
    BindingTable Table { get; }

    /// <summary>Returns whether <paramref name="action"/> is down, or went down since the last tick (<see cref="EndTick"/>).</summary>
    bool Held(string action);

    /// <summary>Returns whether <paramref name="action"/> is down now.</summary>
    bool Down(string action);

    /// <summary>Returns whether <paramref name="action"/> went down during this frame's input.</summary>
    bool Pressed(string action);

    /// <summary>Where the pointer is on the picture, 0 to 1 across and down (the center while the mouse is turning the view).</summary>
    Vector2 Pointer { get; }

    /// <summary>The picture's width divided by its height (0 until the host reports it).</summary>
    float Aspect { get; }

    /// <summary>Whether the window was asked to close.</summary>
    bool QuitAsked { get; }

    /// <summary>Whether the pointer is freed from the view, so a click belongs to the pointer (<see cref="BindingTable.PointerClick"/>).</summary>
    bool PointerFree { get; set; }

    /// <summary>Whether the camera may swing around the player while its action is held (the game decides when).</summary>
    bool OrbitAllowed { get; set; }

    /// <summary>Whether the fly view is on: the pointer turns it and nothing else.</summary>
    bool Flying { get; set; }

    /// <summary>Whether the camera's swing is held now (<see cref="OrbitAllowed"/> and its action down).</summary>
    bool OrbitHeld { get; }

    /// <summary>Takes the look the pointer produced since the last call (it turns the player).</summary>
    Vector2 TakeLook();

    /// <summary>Takes the camera's swing, and any wheel turn no binding used, since the last call.</summary>
    (Vector2 Look, float Wheel) TakeOrbit();

    /// <summary>Takes the fly view's turn, and any wheel turn no binding used, since the last call.</summary>
    (Vector2 Look, float Wheel) TakeFlyLook();

    /// <summary>Ends a tick: releases the presses kept for it (keys still held stay down).</summary>
    void EndTick();

    /// <summary>Releases everything and drops any look, swing or turn not yet taken (when a menu opens or the window loses focus).</summary>
    void ReleaseAll();

    /// <summary>Moves the pointer back to the center of the picture.</summary>
    void CentrePointer();
}
