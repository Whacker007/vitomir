// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A controller's center aim (Vitomir's own; GitHub #21): what the game's pointer is while a controller plays.
using System.Numerics;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Platform.Modules;

namespace Vitomir.Classic;

unsafe sealed partial class ClassicGame
{
    // **The center aim.** With the camera stick turning the camera, or the movement stick walking, the pointer is held at the middle
    // of the world's view, as the swivel lock's centered look holds it (CentreLook): the cursor drawn there, what is under it shown,
    // and every click a click there — so the controller's Act acts on what the camera is turned to. It begins at the middle, and the
    // system's pointer is put there too, so the mouse goes on from it; where the pointer was is not kept.
    //
    // A controller's click while the pointer lies where the mouse left it begins the aim too, there and then (the click is the
    // middle's, not a stale place's). Moving the mouse ends it, and so does Pointer Hold, or a stick or a step moving the pointer:
    // then a controller's click is where the pointer was put. Anything open over the world (a pane, a menu, the replies, the
    // advancement) holds it off while it is up, the pointer free for the panes' steps, and it is back once they close.
    bool padAim;
    bool padAimed;                 // whether the aim holds the pointer now (lockAt is its)
    bool mouseLast = true;         // whether the mouse last put the pointer where it is

    // Each frame, after the swivel lock's centered look: the aim begun by a stick, held off, or holding the pointer.
    void PadAim()
    {
        if (swivelHold.Locked && looking) { padAimed = false; return; }    // the lock's own centered look has the pointer
        bool pointerHold = KeyInput.Held(KeyCommand.PointerHold);
        if (pointerHold) padAim = false;
        else if (KeyInput.CameraStick() != Vector2.Zero || KeyInput.MoveStick() != Vector2.Zero) padAim = true;
        if (!padAim || !SwivelCamera() || OpenNow() != OpenPanes.None) { LetAimGo(); return; }
        int lw = 0, lh = 0; host.PictureSize(&lw, &lh);
        if (CentreLook.At(lw, lh, frame.WorldRows(lh), Pick.View) is not { } at) { LetAimGo(); return; }
        if (!padAimed)
        {
            host.Warp(at.X, at.Y);                     // the system's pointer to the middle, so the mouse goes on from there
            swallowMotion = 1;                         // and the warp's own move is not the mouse's
            padAimed = true;
            mouseLast = false;
            Console.WriteLine("  keys: center aim on (a controller)");
        }
        lockAt = at;
        (pointerX, pointerY, winW, winH) = (at.X, at.Y, lw, lh);
        Pointer(at.X, at.Y, lw, lh);
        (cursorPass.X, cursorPass.Y) = (at.TipX, at.TipY);
    }

    // The aim no longer holding the pointer: left at the middle, free.
    void LetAimGo()
    {
        if (!padAimed) return;
        padAimed = false;
        if (!(swivelHold.Locked && looking)) lockAt = null;
    }

    // A controller's click (KeyInput.FromPad): with the pointer where the mouse left it, the aim begins now, for this click.
    void PadClick()
    {
        if (!mouseLast || padAimed || KeyInput.Held(KeyCommand.PointerHold)) return;
        padAim = true;
        PadAim();
    }

    // The pointer moved, by the mouse or by a controller (KeyInput.PadPointing): the aim ends, and which of them put it there is kept.
    void PointerMoved()
    {
        mouseLast = !KeyInput.PadPointing;
        if (!padAim && !padAimed) return;
        padAim = false;
        LetAimGo();
        Console.WriteLine($"  keys: center aim off ({(mouseLast ? "the mouse" : "a controller")} moved the cursor)");
    }
}
