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

/// <summary>A row with a button that does something once each time it is pressed.</summary>
[Preview]
public sealed class DeveloperButton(string name, string label, Action press, string? hint = null) : DeveloperRow(name, hint)
{
    /// <summary>The button's label.</summary>
    public string Label { get; } = label;

    /// <summary>What a press does.</summary>
    public Action Press { get; } = press;
}
