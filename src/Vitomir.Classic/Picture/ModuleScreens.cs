// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The modules' screens in the Classic game (Vitomir's own): the interface framework's screens the program offers its games, drawn over
// 1.1's interface and under its cursor, and given the input first when one is modal.
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Classic;

/// <summary>
/// The modules' screens in the Classic game (the platform's, offered by the program at the services door: <see cref="IScreensOver"/>). 1.1's whole
/// interface is one screen at the bottom of the game layer, drawn by the game in 1.1's order; the screens the modules have open go
/// over it, bottom to top by their layers, and under 1.1's cursor (<see cref="Layer"/>). A modal one takes every event but the
/// window's before the game does; with the pointer free, the top one hears the pointer's moves and takes a press over one of its
/// worked pieces (<see cref="Hear"/>). With none open, nothing of the game's frame changes.
/// </summary>
public sealed class ModuleScreens(IScreensOver service)
{
    readonly DrawList merged = new();

    /// <summary>The program's screens.</summary>
    public IScreensOver Service => service;

    /// <summary>Whether a screen open stops the game's clock.</summary>
    public bool Pauses => service.Pauses;

    /// <summary>
    /// The screens open laid out and drawn for a picture of <paramref name="width"/> × <paramref name="height"/>, one list bottom to top;
    /// null when none is open.
    /// </summary>
    public DrawList? Lay(int width, int height)
    {
        if (service.Opened.Count == 0 || width <= 0 || height <= 0) return null;
        merged.Begin(width, height);
        foreach (var list in service.Draw(new UiMetrics(width, height, service.Scale))) merged.Append(list);
        return merged;
    }

    /// <summary>
    /// <paramref name="under"/> (1.1's interface but its cursor) and <paramref name="cursor"/> said over a frame, the screens
    /// open between them; with no screens (<paramref name="screens"/> null or none open) the
    /// one list 1.1's order makes, as before.
    /// </summary>
    public static IFrameLayer Layer(IUiPass under, IUiPass cursor, ModuleScreens? screens) =>
        new ScreensLayer(under, cursor, screens);

    /// <summary>
    /// Gives <paramref name="e"/> to the screen it goes to (the program's rules, <see cref="IScreensOver.Hear"/>): true when the game should not hear it
    /// as well. A modal screen keeps all it takes (a key none of its own included); the pointer's moves go on to the game.
    /// </summary>
    public bool Hear(in LoopInput e, bool pointerFree)
    {
        return service.Hear(e, pointerFree);
    }

    /// <summary>The actions the screens fired since the last frame, to the modules (once a frame, after the input).</summary>
    public void Dispatch() => service.Dispatch();

    sealed class ScreensLayer(IUiPass under, IUiPass cursor, ModuleScreens? screens) : IFrameLayer
    {
        public void Emit(ClassicOver into, int width, int height, ClassicFrame? frame, FreeCamera camera, Simulation sim)
        {
            var ui = under.Ui;
            ui.Clear();
            under.Emit(width, height, camera, sim);
            if (screens?.Lay(width, height) is not { } over)
            {
                cursor.Emit(width, height, camera, sim);
                into.List(ui.List);
                return;
            }
            int split = ui.List.Count;
            cursor.Emit(width, height, camera, sim);
            into.List(ui.List, 0, split);
            into.Screens(over);
            if (ui.List.Count > split) into.List(ui.List, split, ui.List.Count);
        }
    }
}
