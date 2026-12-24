// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Interface;

/// <summary>
/// An action fired by a piece of a screen (a button pressed, a choice made): the screen's id, the action's name as written in the
/// screen file, and its argument filled from the screen's data (empty when it has none). An action is player input: a module that
/// changes the game in response does so in its own system, so a replay sees the same game.
/// </summary>
/// <param name="Screen">The screen it was fired on.</param>
/// <param name="Name">The action's name, as written in the screen's file.</param>
/// <param name="Argument">Its argument, filled from the screen's data (empty when it has none).</param>
public readonly record struct ScreenAction(AssetId Screen, string Name, string Argument)
{
    /// <summary>
    /// Returns the action as the log writes it: the screen, the action's name, and its argument in brackets when it has one.
    /// </summary>
    public override string ToString() => Argument.Length == 0 ? $"{Screen}: {Name}" : $"{Screen}: {Name}({Argument})";
}

/// <summary>
/// The data a screen shows (bound to it, not written into it): named words, numbers and yes-or-no values, and named lists of items,
/// each item with its own data. A piece of the screen names what it shows (<c>"{round}"</c> in its text); inside a list, a name is
/// looked up in the item first and then in the screen's data.
/// </summary>
public interface IScreenData
{
    /// <summary>Sets a named value to words (null unsets it); returns this data, for chaining.</summary>
    IScreenData Set(string name, string? value);

    /// <summary>Sets a named value to a number; returns this data, for chaining.</summary>
    IScreenData Set(string name, float value);

    /// <summary>Sets a named value to yes or no; returns this data, for chaining.</summary>
    IScreenData Set(string name, bool value);

    /// <summary>Returns the value's words ("" when it isn't set).</summary>
    string Text(string name);

    /// <summary>Returns the value as a number (0 when it isn't set or isn't a number).</summary>
    float Number(string name);

    /// <summary>Returns whether the value is set and true (words that aren't empty count as true).</summary>
    bool Flag(string name);

    /// <summary>Adds a new item at the end of the list <paramref name="list"/> and returns it.</summary>
    IScreenData Add(string list);

    /// <summary>Empties the list <paramref name="list"/>.</summary>
    void Clear(string list);

    /// <summary>Returns how many items the list <paramref name="list"/> holds.</summary>
    int Count(string list);
}

/// <summary>An open screen, as the module that opened it holds it.</summary>
public interface IScreen
{
    /// <summary>The screen's asset id (<c>&lt;module&gt;:screens/&lt;name&gt;</c>).</summary>
    AssetId Id { get; }

    /// <summary>What it shows (<see cref="IScreenData"/>).</summary>
    IScreenData Data { get; }

    /// <summary>Whether it is still open.</summary>
    bool IsOpen { get; }

    /// <summary>Removes it from the open screens (closing a closed screen does nothing).</summary>
    void Close();
}

/// <summary>
/// The screens (the platform's interface, provided through the services door). A module's screens are its assets: a file
/// <c>Interface/screens/&lt;name&gt;.json</c> is the screen <c>&lt;module&gt;:screens/&lt;name&gt;</c>, so another module can
/// replace one through the overrides door (<c>Overrides/&lt;module&gt;/screens/&lt;name&gt;.json</c>, declared in its manifest).
/// A piece's text that starts with <c>@</c> is a string id, shown in the game's language (<see cref="Text.IStrings"/>). A module
/// never draws: it opens a screen, keeps its data up to date, and handles its actions. The program draws the open screens from
/// bottom to top and gives the input to the top one.
/// </summary>
public interface IScreens
{
    /// <summary>Returns whether the screen <paramref name="id"/> exists.</summary>
    bool Has(AssetId id);

    /// <summary>Opens the screen <paramref name="id"/> on top of the open ones, with its own data; throws, naming it, when there is no such screen.</summary>
    IScreen Open(AssetId id);

    /// <summary>The open screens, bottom to top.</summary>
    IReadOnlyList<IScreen> Opened { get; }

    /// <summary>Raised for every action a piece of a screen fires, between the world's ticks, in the order fired.</summary>
    event Action<ScreenAction>? Acted;
}

/// <summary>
/// The screens over a game's own interface (the program's, provided at the services door next to <see cref="IScreens"/>). A game
/// that draws its own interface (the Classic game, with 1.1's) has the program draw the open screens into lists that it puts over
/// its own, and gives those screens the input first. The layout, the drawing into lists and the input rules stay with the platform.
/// </summary>
[Preview]
public interface IScreensOver : IScreens
{
    /// <summary>Whether an open screen stops the game's clock.</summary>
    bool Pauses { get; }

    /// <summary>The player's scale for the screens.</summary>
    float Scale { get; }

    /// <summary>Lays out and draws the open screens for <paramref name="metrics"/>: one list per screen, bottom to top.</summary>
    IReadOnlyList<DrawList> Draw(UiMetrics metrics);

    /// <summary>
    /// Passes <paramref name="e"/> to the screen it belongs to (a modal screen takes every event except the window's; with the pointer
    /// free, <paramref name="pointerFree"/>, the top screen receives pointer moves and takes a press over one of its active pieces).
    /// Returns true when the game should not also receive it.
    /// </summary>
    bool Hear(in LoopInput e, bool pointerFree);

    /// <summary>Delivers the actions the screens fired since the last call to their modules (once a frame, after the input).</summary>
    void Dispatch();

    /// <summary>
    /// Whether a text field of the screen the keys go to is being typed in (Vitomir's own): the host turns its typed text on while it
    /// holds, so the field receives letters as typed (with the keyboard's layout and its accents), and off again after. False unless a
    /// screen says.
    /// </summary>
    bool Typing => false;

    /// <summary>
    /// Whether an open screen takes every event, the pointer's too (a modal screen: the program's menus, or the developer window,
    /// which leaves the game running; Vitomir's own). A game that holds the pointer to steer its view gives it back while this holds, so
    /// the screen can be pointed at. By default the same as <see cref="Pauses"/>.
    /// </summary>
    bool Modal => Pauses;
}
