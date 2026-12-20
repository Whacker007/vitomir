// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Control;

/// <summary>
/// A game's own options on the Controls page. The page belongs to the platform (the bindings, mouse
/// sensitivity, inverting the view, streamer mode), and a game adds its own options to it (the Reimagined game's view, camera,
/// movement and combat rows) as one of its screen files (<see cref="Part"/>, whose root goes where the page's options go). The
/// screen is bound to the page's data: the game fills it (<see cref="Show"/>) and reads back what the player set
/// (<see cref="Read"/>). The page works on a copy of the game's values until OK; the game makes a fresh one each time the page
/// opens, so Cancel leaves its settings unchanged.
/// </summary>
[Preview]
public interface IControlsOptions
{
    /// <summary>The game's screen file whose root goes into the page (<c>&lt;module&gt;:screens/&lt;name&gt;</c>).</summary>
    AssetId Part { get; }

    /// <summary>Writes the game's values into the page's data (each time the page redraws its contents).</summary>
    void Show(IScreenData data);

    /// <summary>Reads what the player set from the page's data (after any change, and on OK).</summary>
    void Read(IScreenData data);

    /// <summary>Restores the game's own defaults (the page's Defaults button).</summary>
    void Defaults();
}
