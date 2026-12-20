// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Windowing;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's Display page (2.0.1; Vitomir's own): the window's mode and size for a game played with the program's menus, as the
/// Classic game's own Display screen offers them. Two drop-down lists: <b>Display Mode</b> (<see cref="WindowModes.Names"/>: a window,
/// one without a title bar, borderless full screen, full screen) and <b>Resolution</b>, the sizes the chosen mode offers
/// (<see cref="IWindowModes.ModesFor"/>), the mode's size now chosen when the mode changes. Nothing changes until OK, which hands the
/// mode and size to the host (<see cref="IWindowModes.SetDisplay"/>, which keeps them in the game's <c>window.json</c>, as a change on
/// the Classic game's screen is kept); Cancel or Escape leaves the window as it was.
/// </summary>
public sealed class DisplayPage
{
    readonly IWindowModes modes;
    readonly Action<int, int, int> apply;
    int row;
    IReadOnlyList<(int Width, int Height)> sizes = [];
    (int Width, int Height) size;

    const string Hint = "OK applies the mode and the resolution; the game keeps them for its next start. Cancel or Escape leaves the window as it is.";

    /// <summary>Makes the page, loaded by <paramref name="loader"/>; <paramref name="apply"/> is given the row, width and height on OK.</summary>
    public DisplayPage(ScreenLoader loader, IWindowModes modes, Action<int, int, int> apply)
        : this(modes, apply, loader.LoadEmbedded("display")) { }

    DisplayPage(IWindowModes modes, Action<int, int, int> apply, Screen screen)
    {
        this.modes = modes;
        this.apply = apply;
        Screen = screen;
        row = Math.Clamp(modes.Mode(), 0, WindowModes.Names.Count - 1);
        List(modes.CurrentFor(row));
        Message = "";
        Show();
    }

    /// <summary>The page's screen.</summary>
    public Screen Screen { get; }

    /// <summary>The mode chosen (a row of <see cref="WindowModes.Names"/>).</summary>
    public int Row => row;

    /// <summary>The size chosen.</summary>
    public (int Width, int Height) Size => size;

    /// <summary>How the page ended, once it has.</summary>
    public PageOutcome Outcome { get; private set; } = PageOutcome.Open;

    /// <summary>The line over the buttons.</summary>
    public string Message { get; private set; }

    /// <summary>Returns a size as the Resolution list shows it: "1920 x 1080".</summary>
    public static string Shown((int Width, int Height) s) => $"{s.Width} x {s.Height}";

    /// <summary>Handles one of the page's actions.</summary>
    public void Handle(UiAction a) => Handle(a.Name);

    /// <summary>Handles one of the page's actions, by its name.</summary>
    public void Handle(string action)
    {
        var d = Screen.Data;
        switch (action)
        {
            case "modeChanged":
                int picked = WindowModes.Names.ToList().IndexOf(d.Text("displayMode"));
                if (picked >= 0 && picked != row)
                {
                    row = picked;
                    List(modes.CurrentFor(row));   // the new mode's own size now, chosen
                }
                break;
            case "changed":
                int at = sizes.Select(Shown).ToList().IndexOf(d.Text("resolution"));
                if (at >= 0) size = sizes[at];
                break;
            case "cancel":
                Outcome = PageOutcome.Cancelled;
                break;
            case "ok":
                Outcome = PageOutcome.Accepted;
                apply(row, size.Width, size.Height);
                break;
        }
        Show();
    }

    /// <summary>The chosen mode's sizes listed, <paramref name="now"/> chosen (added to the list when the mode does not offer it).</summary>
    void List((int Width, int Height) now)
    {
        var offered = modes.ModesFor(row).ToList();
        if (!offered.Contains(now) && now.Width > 0 && now.Height > 0) offered.Insert(0, now);
        if (offered.Count == 0) offered.Add(now);
        sizes = offered;
        size = now;
    }

    void Show()
    {
        var d = Screen.Data;
        d.Set("displayModeOptions", string.Join("|", WindowModes.Names));
        d.Set("displayMode", WindowModes.Names[row]);
        d.Set("resolutionOptions", string.Join("|", sizes.Select(Shown)));
        d.Set("resolution", Shown(size));
        d.Set("message", Message);
        d.Set("hint", Hint);
    }
}
