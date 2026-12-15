// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Control;

/// <summary>
/// A game's part of the program's Controls page. A game whose manifest asks for the program's menus
/// (<c>"menus": "program"</c>) gets the program's pause menu (Resume, Controls, Quit), opened by the action <c>menu</c> (Escape
/// when nothing else uses it), and its Controls page; while either is open, the world's time is held. The page belongs to the
/// program: the bindings, mouse sensitivity and inverting the view (saved as that game's own controls in its folder of the user
/// folder) and streamer mode. Through this service, registered in its world (<c>WorldBuilder.Service</c>), the game says
/// which actions the page lists and in what words (<see cref="Actions"/>), which of its own options it adds to the page
/// (<see cref="OpenOptions"/>), and what it does with them when the player presses OK (<see cref="Accept"/>). A game that asks
/// for the menus but registers no service gets a page listing every action in the bindings, named from their identifiers, and
/// no options of its own.
/// </summary>
[Preview]
public interface IGameControls
{
    /// <summary>The actions the page lists, and the words it uses for them.</summary>
    ControlsActions Actions { get; }

    /// <summary>A line the page shows under the options (for example, when the changes take effect), or empty.</summary>
    string Note => "";

    /// <summary>Returns the game's own options for the page, created fresh each time the page opens (so Cancel leaves them unchanged); null for none.</summary>
    IControlsOptions? OpenOptions();

    /// <summary>Called when the player presses OK; <paramref name="options"/> (the one <see cref="OpenOptions"/> created, or null) holds what they set.</summary>
    void Accept(IControlsOptions? options);
}
