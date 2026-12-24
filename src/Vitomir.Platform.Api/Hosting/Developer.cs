// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Hosting;

/// <summary>
/// The developer window's pages (through the services door, in developer mode only). The
/// program's window shows a list of pages on the left and the selected page's rows on the right, opened with its key while the
/// game keeps running behind it. The program adds its own pages, and each game (or a modder's module) adds its own the same way.
/// A row is bound to the game's state through its getter and setter or its action, which the window calls on the game's thread
/// between frames.
/// </summary>
[Preview]
public interface IDeveloperPages
{
    /// <summary>Adds <paramref name="page"/>, or replaces the page with the same name.</summary>
    void Add(DeveloperPage page);

    /// <summary>Removes the page named <paramref name="name"/>; returns false when there is none.</summary>
    bool Remove(string name);

    /// <summary>Whether the window is open.</summary>
    bool IsOpen { get; }

    /// <summary>
    /// Opens the window when it is closed and closes it when it is open (for a game's own key); returns true when it is open afterwards.
    /// The key that opened it closes it again, as does Escape.
    /// </summary>
    bool Toggle();

    /// <summary>
    /// Whether the game opens the window with a key in its own bindings (remappable like its other keys, <see cref="Toggle"/>), so the
    /// program's own key for it (F10) is left for the game to bind. False (the program's F10) until the game sets it.
    /// </summary>
    bool GameBindsKey { get; set; }

    /// <summary>
    /// Returns the names of the game's keys for the window as its key page shows them (one key, <c>F10</c>, or a chord, <c>Ctrl+F9</c>).
    /// It is read each time the window's last line is written, so a key moved on the key page shows up immediately; empty when the
    /// window's command is bound to nothing. Read only while <see cref="GameBindsKey"/> is true; null just calls it the game's key.
    /// </summary>
    Func<IReadOnlyList<string>>? GameKeyNames { get; set; }

    /// <summary>
    /// Opens the window at the page named <paramref name="page"/> with the typing begun in its text row (<see cref="DeveloperText"/>) named
    /// <paramref name="row"/> (Vitomir's own: a note asked for at once). When this opened the window, it closes again once the line is
    /// given. Returns false when there is no such page or row, or no screens to open it on; a host without it answers false.
    /// </summary>
    bool Type(string page, string row) => false;
}

/// <summary>A page of the developer window: its name (its heading), an optional shorter name for the window's list, and its rows.</summary>
[Preview]
public sealed class DeveloperPage(string name, IReadOnlyList<DeveloperRow> rows, string? listName = null)
{
    /// <summary>The page's name: its heading, and how it is looked up.</summary>
    public string Name { get; } = name;

    /// <summary>The page's name in the window's list (its own short name, or <see cref="Name"/>).</summary>
    public string ListName { get; } = listName ?? name;

    /// <summary>The page's rows, top to bottom.</summary>
    public IReadOnlyList<DeveloperRow> Rows { get; } = rows;
}

/// <summary>A row of a developer page: its name and an optional line saying what it does (shown while the row has keyboard focus).</summary>
[Preview]
public abstract class DeveloperRow
{
    private protected DeveloperRow(string name, string? hint) => (Name, Hint) = (name, hint);

    /// <summary>The row's name.</summary>
    public string Name { get; }

    /// <summary>What it does, or null.</summary>
    public string? Hint { get; }

    /// <summary>
    /// The window's own key for the row, or null (Vitomir's own): while the window is open, from any page, it presses the button or begins
    /// the typing in the box, and the game never hears it. Not while a box is being typed in: every key is the box's then.
    /// </summary>
    public DeveloperKey? Key { get; init; }

    /// <summary>
    /// Whether <see cref="Key"/> works with the window closed too: it is then taken out of the game's input. Give such a key a chord no
    /// game binds (Shift with a function key, say): the game never hears it while the developer window is there.
    /// </summary>
    public bool KeyWhenClosed { get; init; }
}

/// <summary>
/// A key the developer window answers for a row (<see cref="DeveloperRow.Key"/>; Vitomir's own): <see cref="Code"/>, a key's position
/// (<see cref="Modules.LoopScancode"/>), with <see cref="Mods"/> held (Shift for either Shift key, and the same for Ctrl, Alt and the system
/// key; the lock keys aside), and <see cref="Name"/>, the key as the pages say it (<c>Shift+F11</c>).
/// </summary>
[Preview]
public readonly record struct DeveloperKey(int Code, Modules.LoopMods Mods, string Name)
{
    /// <summary>Returns whether a key at <paramref name="code"/> pressed with <paramref name="held"/> held is this one: the same key, and of
    /// Shift, Ctrl, Alt and the system key, the ones it names held and no others.</summary>
    public bool Matches(int code, Modules.LoopMods held)
    {
        if (code != Code) return false;
        foreach (var group in (ReadOnlySpan<Modules.LoopMods>)[Modules.LoopMods.Shift, Modules.LoopMods.Ctrl, Modules.LoopMods.Alt, Modules.LoopMods.Gui])
            if (((Mods & group) != 0) != ((held & group) != 0)) return false;
        return true;
    }
}

/// <summary>A row that steps through a few choices (on or off, a mode, a level of detail): its current choice, and what selecting one sets.</summary>
[Preview]
public sealed class DeveloperChoice(string name, IReadOnlyList<string> options, Func<string> get, Action<string> set, string? hint = null)
    : DeveloperRow(name, hint)
{
    /// <summary>The choices it steps through.</summary>
    public IReadOnlyList<string> Options { get; } = options;

    /// <summary>Returns the current choice.</summary>
    public Func<string> Get { get; } = get;

    /// <summary>Sets one of the choices.</summary>
    public Action<string> Set { get; } = set;

    /// <summary>A row that is Off or On.</summary>
    public static DeveloperChoice Toggle(string name, Func<bool> get, Action<bool> set, string? hint = null) =>
        new(name, ["Off", "On"], () => get() ? "On" : "Off", v => set(v == "On"), hint);
}

/// <summary>A read-only row that shows a value (read again a few times a second while it is visible).</summary>
[Preview]
public sealed class DeveloperValue(string name, Func<string> get, string? hint = null) : DeveloperRow(name, hint)
{
    /// <summary>Returns the value's current text.</summary>
    public Func<string> Get { get; } = get;
}

/// <summary>
/// A row with a line of text the developer types (Vitomir's own; a note pinned to a capture, first): a click on its box, or Enter while it
/// has the focus, begins the typing, and Enter gives the line to <see cref="Submit"/>; Escape puts the box back as it was. The box shows
/// <see cref="Get"/> when the page is shown and again after each Enter (so a game that empties its line once it is used has the box
/// emptied), never while it is typed in.
/// </summary>
[Preview]
public sealed class DeveloperText(string name, Func<string> get, Action<string> submit, string placeholder = "", string? hint = null)
    : DeveloperRow(name, hint)
{
    /// <summary>Returns the line the box shows.</summary>
    public Func<string> Get { get; } = get;

    /// <summary>What Enter does with the line typed.</summary>
    public Action<string> Submit { get; } = submit;

    /// <summary>What the empty box shows, dimmed.</summary>
    public string Placeholder { get; } = placeholder;
}

/// <summary>A row with a button that does something once each time it is pressed.</summary>
[Preview]
public sealed class DeveloperButton(string name, string label, Action press, string? hint = null) : DeveloperRow(name, hint)
{
    /// <summary>The button's label.</summary>
    public string Label { get; } = label;

    /// <summary>What a press does.</summary>
    public Action Press { get; } = press;
}
