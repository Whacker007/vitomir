// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Interface;

namespace Vitomir.Platform.Host;

/// <summary>
/// The developer window (<see cref="IDeveloperPages"/>; since 2.0; Vitomir's own): the program's window of pages, opened with its key
/// (<see cref="Key"/>) in developer mode as one of the screens over the game (<c>platform:screens/developer</c>). It takes the keys
/// while it is open, and the game keeps running behind it. The list of pages is on its left and the selected page's rows on its right:
/// a choice steps through its words and sets the game's state at once, a value is read again a few times a second, and a button acts.
/// The program adds its own pages, and each game adds its own (<see cref="IDeveloperPages.Add"/>). When a row's getter, setter or
/// action throws, the error is shown on the window's last line and in the log, and the game carries on. [Q329–Q333]
/// </summary>
public sealed class DeveloperWindow : IDeveloperPages
{
    /// <summary>The window's screen, the program's own.</summary>
    public static readonly Modules.AssetId Id = ScreenService.Platform("developer");

    /// <summary>
    /// The program's key that opens and closes the window: F10 (the key under Escape always opens 1.1's own console in the Classic game, and
    /// other games may bind it to their consoles, so it stays theirs). A game that binds a key of its own to the window
    /// (<see cref="GameBindsKey"/>: the Classic game does, remappable on its key page) leaves F10 to its bindings. [Q335]
    /// </summary>
    public const int Key = Modules.LoopScancode.F10;

    /// <inheritdoc/>
    public bool GameBindsKey { get; set; }

    /// <inheritdoc/>
    public Func<IReadOnlyList<string>>? GameKeyNames { get; set; }

    /// <summary>What the window's last line says when its command isn't bound to any key.</summary>
    public const string Unbound = "-unbound-";

    // The keys that went down in the frame being read (the one a game's binding opened the window with closes it again).
    readonly List<int> frameKeys = [];
    int closeKey = Key;

    /// <summary>How often the values shown are read again, in nanoseconds (a quarter of a second).</summary>
    public const long RefreshNs = 250_000_000;

    readonly List<DeveloperPage> pages = [];
    readonly List<IScreenData> rowItems = [];
    readonly Action<string> say;
    IScreens? screens;
    IScreen? screen;
    int current;
    long lastRefreshNs = long.MinValue;
    string message = "";
    string? wanted;

    public DeveloperWindow(Action<string>? say = null) => this.say = say ?? (_ => { });

    /// <summary>Sets the screens the window opens on (the game's, once loaded).</summary>
    public void Attach(IScreens over)
    {
        if (ReferenceEquals(screens, over)) return;
        if (screens is not null) screens.Acted -= Heard;
        screens = over;
        screens.Acted += Heard;
    }

    /// <summary>The pages, in the order they were added.</summary>
    public IReadOnlyList<DeveloperPage> Pages => pages;

    /// <summary>The page shown (its place in <see cref="Pages"/>).</summary>
    public int Current => current;

    public bool IsOpen => screen?.IsOpen == true;

    public void Add(DeveloperPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        int at = pages.FindIndex(p => p.Name == page.Name);
        if (at >= 0) pages[at] = page; else pages.Add(page);
        if (wanted is not null && Named(page, wanted)) (current, wanted) = (pages.IndexOf(page), null);
        if (IsOpen) Show();
    }

    public bool Remove(string name)
    {
        int at = pages.FindIndex(p => p.Name == name);
        if (at < 0) return false;
        pages.RemoveAt(at);
        if (current >= pages.Count) current = Math.Max(0, pages.Count - 1);
        if (IsOpen) Show();
        return true;
    }

    /// <summary>
    /// Shows the page named <paramref name="name"/>. Returns false when there is none yet; the page is then shown when a page of that name
    /// is added (a game adds its own once its place is loaded).
    /// </summary>
    public bool Choose(string name)
    {
        int at = pages.FindIndex(p => Named(p, name));
        wanted = at < 0 ? name : null;
        if (at < 0) return false;
        current = at;
        if (IsOpen) Show();
        return true;
    }

    /// <summary>Returns whether <paramref name="page"/> is the one <paramref name="name"/> asks for (by its name or its list name, in any case).</summary>
    static bool Named(DeveloperPage page, string name) =>
        string.Equals(page.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(page.ListName, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Opens the window (returns false when there are no screens to open it on).</summary>
    public bool Open()
    {
        if (IsOpen) return true;
        if (screens is null || !screens.Has(Id)) return false;
        screen = screens.Open(Id);
        Show();
        return true;
    }

    /// <summary>Closes the window.</summary>
    public void Close()
    {
        screen?.Close();
        screen = null;
    }

    /// <summary>Handles the window's key: opens the window when closed, and closes it when open (the key that opened it closes it).</summary>
    public bool Toggle()
    {
        if (IsOpen) { Close(); return false; }
        closeKey = GameBindsKey && frameKeys.Count > 0 ? frameKeys[^1] : Key;
        return Open();
    }

    /// <summary>
    /// Takes a frame's input before the game reads it: the program's key (F10, while no game binds its own) opens or closes the window,
    /// and while it is open, the key that opened it closes it. Their presses and releases are taken out (the game never sees them); the
    /// rest is returned as it came.
    /// </summary>
    public IReadOnlyList<Modules.LoopInput> Take(IReadOnlyList<Modules.LoopInput> input)
    {
        frameKeys.Clear();
        foreach (var e in input)
            if (e.Kind == Modules.LoopInputKind.KeyDown && !e.Repeat) frameKeys.Add(e.Code);
        int key = IsOpen ? closeKey : GameBindsKey ? -1 : Key;
        List<Modules.LoopInput>? kept = null;
        for (int i = 0; i < input.Count; i++)
        {
            var e = input[i];
            bool ours = key >= 0 && e.Kind is Modules.LoopInputKind.KeyDown or Modules.LoopInputKind.KeyUp && e.Code == key;
            if (ours && kept is null) kept = [.. input.Take(i)];
            if (ours)
            {
                if (e.Kind == Modules.LoopInputKind.KeyDown && !e.Repeat) Toggle();
                continue;
            }
            kept?.Add(e);
        }
        return kept ?? input;
    }

    /// <summary>Called for each of the program's frames at <paramref name="nowNs"/>: reads the values shown again when their time comes.</summary>
    public void Frame(long nowNs)
    {
        if (!IsOpen || nowNs - lastRefreshNs < RefreshNs) return;
        lastRefreshNs = nowNs;
        Refresh();
    }

    void Show()
    {
        if (screen is null) return;
        var d = screen.Data;
        d.Clear("pages");
        for (int i = 0; i < pages.Count; i++)
            d.Add("pages").Set("name", pages[i].ListName).Set("index", i.ToString(CultureInfo.InvariantCulture)).Set("current", i == current);
        d.Clear("rows");
        rowItems.Clear();
        var page = current < pages.Count ? pages[current] : null;
        d.Set("pageName", page?.Name ?? "No pages");
        if (page is not null)
            for (int i = 0; i < page.Rows.Count; i++)
            {
                var row = page.Rows[i];
                var item = d.Add("rows").Set("name", row.Name).Set("index", i.ToString(CultureInfo.InvariantCulture))
                            .Set("isChoice", row is DeveloperChoice).Set("isValue", row is DeveloperValue).Set("isButton", row is DeveloperButton);
                if (row is DeveloperChoice c) item.Set("options", string.Join('|', c.Options));
                if (row is DeveloperButton b) item.Set("label", b.Label);
                rowItems.Add(item);
            }
        Refresh();
    }

    /// <summary>Reads the page's values and choices from the game again.</summary>
    void Refresh()
    {
        if (screen is null) return;
        var page = current < pages.Count ? pages[current] : null;
        if (page is not null)
            for (int i = 0; i < page.Rows.Count && i < rowItems.Count; i++)
            {
                string? now = page.Rows[i] switch
                {
                    DeveloperChoice c => Read(c, c.Get),
                    DeveloperValue v => Read(v, v.Get),
                    _ => null,
                };
                if (now is not null) rowItems[i].Set("value", now);
            }
        screen.Data.Set("hint", message.Length > 0 ? message
            : $"{Hint(page)}The game runs unpaused in the background. Press {KeysNamed()} or Escape to close the developer window.");
    }

    static string Hint(DeveloperPage? page) => page is null ? "No game has added a page yet. " : "";

    /// <summary>
    /// Returns the window's keys as the last line names them: the program's F10, or the game's keys read from its key page (one key or a
    /// chord as the page shows it; two or three as <c>F10, Ctrl+F9</c>), or <see cref="Unbound"/> when the game's command has none.
    /// </summary>
    public string KeysNamed()
    {
        if (!GameBindsKey) return "F10";
        IReadOnlyList<string> names;
        try { names = GameKeyNames?.Invoke() ?? []; }
        catch (Exception e) when (e is not OutOfMemoryException) { say($"The developer window could not read the game's key: {e.Message}"); names = []; }
        return names.Count == 0 ? (GameKeyNames is null ? "its key" : Unbound) : string.Join(", ", names);
    }

    string? Read(DeveloperRow row, Func<string> get)
    {
        try { return get(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Failed(row, "reading", e); return "?"; }
    }

    void Failed(DeveloperRow row, string doing, Exception e)
    {
        message = $"{row.Name}: {doing} it failed ({e.GetType().Name}: {e.Message})";
        say($"developer window: {message}");
    }

    /// <summary>Handles the window's own actions (the screens' other actions belong to their modules).</summary>
    void Heard(ScreenAction a)
    {
        if (a.Screen != Id || screen is null) return;
        int.TryParse(a.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int at);
        var page = current < pages.Count ? pages[current] : null;
        var row = page is not null && at >= 0 && at < page.Rows.Count ? page.Rows[at] : null;
        switch (a.Name)
        {
            case "close":
                Close();
                return;
            case "page" when at >= 0 && at < pages.Count:
                (current, message) = (at, "");
                Show();
                return;
            case "changed" when row is DeveloperChoice c && at < rowItems.Count:
                message = "";
                try { c.Set(rowItems[at].Text("value")); }
                catch (Exception e) when (e is not OutOfMemoryException) { Failed(c, "setting", e); }
                Refresh();
                return;
            case "press" when row is DeveloperButton b:
                message = "";
                try { b.Press(); }
                catch (Exception e) when (e is not OutOfMemoryException) { Failed(b, "pressing", e); }
                Refresh();
                return;
        }
    }
}
