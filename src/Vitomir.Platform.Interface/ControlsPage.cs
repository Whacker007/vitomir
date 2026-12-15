// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Text;
using Vitomir.Platform.Control;

namespace Vitomir.Platform.Interface;

/// <summary>
/// What the Controls page sets itself: the bindings, the mouse's sensitivity and inverting the view. A game's own options on the
/// page are the game's (<see cref="IControlsOptions"/>), and Streamer Mode is the running game's own setting (kept in its user
/// folder by the platform), applied on OK (<see cref="ControlsPage.Streamer"/>).
/// </summary>
public sealed record ControlValues(Dictionary<string, string[]> Bindings, float MouseSensitivity, bool InvertY)
{
    /// <summary>Returns a copy that shares nothing with this one (the page edits a copy until OK).</summary>
    public ControlValues Copy() => this with { Bindings = Bindings.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.Ordinal) };
}

/// <summary>How the page ended, when it has.</summary>
public enum PageOutcome { Open, Accepted, Cancelled }

/// <summary>
/// The Controls page (Vitomir's own, so that the player can remap keys). It lists every action the game gives
/// (<see cref="ControlsActions"/>) with two key cells; each two-state action is listed twice, held and toggled, and the toggled
/// rows are empty while unbound. A game's second group of actions has its own heading, and then come the mouse's sensitivity,
/// inverting the view and Streamer Mode, the game's own options where the page's file has its part (<see cref="IControlsOptions"/>),
/// and Defaults, Cancel and OK.
/// The page edits a copy of the player's values. A click or Enter on a cell makes it wait for the next key, mouse button or wheel
/// turn (<see cref="Press"/>), which is then bound there. When another action already has that key, the page asks whether to
/// share it, move it (taking it off the other action, <see cref="BindingTable.Rebind"/>, which is highlighted and named in a
/// line) or cancel. Escape while a cell waits clears that cell (<see cref="ClearWaiting"/>).
/// The host gives the page the input while a cell waits, and takes <see cref="Values"/> on OK. There is no SDL here: a key's
/// name comes from the host's <c>keyCode</c> and <c>keyName</c>.
/// </summary>
public sealed class ControlsPage
{
    const string IdleHint = "Click a cell, or choose it and press Enter, then press a key, a mouse button or turn the wheel. Escape while a cell waits clears it.";

    readonly Func<string, int?> keyCode;
    readonly Func<int, string> keyName;
    readonly ControlValues defaults;

    /// <summary>The actions the page lists, the game's (<see cref="ControlsActions"/>).</summary>
    public ControlsActions Listed { get; }

    /// <summary>The game's own options set into the page (<see cref="IControlsOptions"/>), or null when the page has only its own.</summary>
    public IControlsOptions? Options { get; }

    public ControlsPage(ScreenLoader loader, ControlsActions listed, IControlsOptions? options, ControlValues current, ControlValues defaults,
                        Func<string, int?> keyCode, Func<int, string> keyName, string viewNote = "")
    {
        Listed = listed;
        Options = options;
        this.keyCode = keyCode;
        this.keyName = keyName;
        this.defaults = defaults.Copy();
        Values = current.Copy();
        // The game's own options go where the page's file has its part "options".
        Screen = options is null ? loader.LoadEmbedded("controls")
                                 : loader.Load("controls", new Dictionary<string, Modules.AssetId>(StringComparer.Ordinal) { ["options"] = options.Part });
        Screen.Data.Set("viewNote", viewNote).Set("secondHeading", listed.SecondHeading);
        Refresh();
    }

    public Screen Screen { get; }

    /// <summary>The values as the page has them now (they become the player's only on OK).</summary>
    public ControlValues Values { get; private set; }

    /// <summary>The cell waiting for a key: its action and 0 (primary) or 1 (secondary); null when none waits.</summary>
    public (string Action, int Slot)? Waiting { get; private set; }

    /// <summary>The action that last lost a key to another, highlighted until the next change, or null.</summary>
    public string? Lost { get; private set; }

    /// <summary>
    /// The question the page is asking when a key pressed for a cell already triggers other actions: <b>Share</b> (both use it),
    /// <b>Move</b> (take it off the others) or <b>Cancel</b> (nothing changes). Null when it isn't asking. Answered by
    /// <see cref="Answer"/> (the screen's <c>share</c>, <c>move</c> and <c>keepKey</c>).
    /// </summary>
    public (string Action, int Slot, InputSource Source, IReadOnlyList<string> Others)? Asking { get; private set; }

    public PageOutcome Outcome { get; private set; }

    /// <summary>The line under the page (what moved, or what was put back), or empty.</summary>
    public string Message { get; private set; } = "";

    /// <summary>The words the page shows for <paramref name="action"/> (the game's; <see cref="ControlsActions.Label"/>).</summary>
    public string Label(string action) => Listed.Label(action);

    /// <summary>
    /// Returns the actions listed, in the page's order: the game's main actions that the bindings have, then the rest in the bindings'
    /// order (<see cref="MainActions"/>), then the game's second group under its heading (<see cref="QuickSlotActions"/>).
    /// </summary>
    public IEnumerable<string> Actions() => MainActions().Concat(QuickSlotActions());

    /// <summary>Returns the actions of the first list (under Key Bindings): every listed action except the quick slots.</summary>
    public IEnumerable<string> MainActions()
    {
        foreach (var r in Listed.Main) if (Values.Bindings.ContainsKey(r.Action)) yield return r.Action;
        foreach (var a in Values.Bindings.Keys)
            if (!Listed.Lists(a) && !Listed.NotListed.Contains(a)) yield return a;
    }

    /// <summary>Returns the second group's actions that the bindings have, in the game's order (quick slot 1 first), under its heading.</summary>
    public IEnumerable<string> QuickSlotActions()
    {
        foreach (var r in Listed.Second) if (Values.Bindings.ContainsKey(r.Action)) yield return r.Action;
    }

    /// <summary>Handles one of the screen's actions; the page's outcome says whether it closed.</summary>
    public void Handle(UiAction a)
    {
        switch (a.Name)
        {
            case "cell":
                var dot = a.Argument.LastIndexOf('.');
                if (dot > 0 && int.TryParse(a.Argument[(dot + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) && slot is 0 or 1)
                    Wait(a.Argument[..dot], slot);
                break;
            case "changed":
                ReadBack();
                break;
            case "defaults":
                Waiting = null;
                Asking = null;
                Values = defaults.Copy();
                Options?.Defaults();
                Lost = null;
                Message = "The default controls are back; OK keeps them, Cancel keeps your own.";
                Refresh();
                break;
            case "cancel":
                Outcome = PageOutcome.Cancelled;
                break;
            case "share":       // the question's answers
                Answer(true);
                break;
            case "move":
                Answer(false);
                break;
            case "keepKey":
                Answer(null);
                break;
            case "ok":
                ReadBack();
                // Streamer Mode is the game's own setting, not a control: it is applied and saved when OK is pressed.
                if (Streamer != Vitomir.Platform.Presentation.StreamerMode.On) Vitomir.Platform.Presentation.StreamerMode.Set(Streamer);
                Outcome = PageOutcome.Accepted;
                break;
        }
    }

    /// <summary>Returns the key cell of <paramref name="action"/>'s <paramref name="slot"/> as the screen was last laid out, or null.</summary>
    public KeyCell? Cell(string action, int slot)
    {
        var arg = string.Create(CultureInfo.InvariantCulture, $"{action}.{slot}");
        foreach (var p in Screen.Root.Walk())
            if (p is KeyCell k && k.Scope.Fill(k.Argument) == arg) return k;
        return null;
    }

    /// <summary>Makes a cell wait for the next key, mouse button or wheel turn.</summary>
    public void Wait(string action, int slot)
    {
        if (!Values.Bindings.ContainsKey(action)) return;
        Asking = null;      // a new cell chosen drops an unanswered question
        Waiting = (action, slot);
        Refresh();
    }

    /// <summary>
    /// Binds the key, button or wheel turn the waiting cell was waiting for in that cell (the action's other cell keeps its own). When
    /// the key already triggers other actions, the page asks whether to share it, move it here (taking it off them, highlighted and
    /// named) or cancel (<see cref="Asking"/>, <see cref="Answer"/>). Cancel and the freed pointer's click share a key with one other
    /// action without asking.
    /// </summary>
    public void Press(InputSource source)
    {
        if (Waiting is not { } w) return;
        Waiting = null;
        var name = BindingNames.Name(source, keyName);
        var others = BindingTable.Takers(Values.Bindings, w.Action, source, keyCode);
        if (others.Count > 0)
        {
            Asking = (w.Action, w.Slot, source, others);
            Lost = null;
            Message = $"{name} works {Labels(others)}. Share it (both work it), move it to {Label(w.Action)}, or cancel?";
            Refresh();
            return;
        }
        string? sharer = null;
        foreach (var a in Actions())
            if (a != w.Action && Values.Bindings[a].Any(n => BindingNames.Parse(n, keyCode) == source)) { sharer = a; break; }
        Bind(w.Action, w.Slot, source, share: false);
        Lost = null;
        Message = sharer is not null ? $"{name} works {Label(w.Action)} as well as {Label(sharer)}." : $"{name} works {Label(w.Action)}.";
        Refresh();
    }

    /// <summary>
    /// Answers <see cref="Asking"/>: true shares the key (it triggers the cell's action and the others), false moves it (taking it off
    /// the others, the first one highlighted), and null cancels (nothing changes). Escape while asking cancels.
    /// </summary>
    public void Answer(bool? share)
    {
        if (Asking is not { } q) return;
        Asking = null;
        var name = BindingNames.Name(q.Source, keyName);
        if (share is null)
        {
            Lost = null;
            Message = $"{name} was left as it was: it works {Labels(q.Others)}.";
        }
        else if (share.Value)
        {
            Bind(q.Action, q.Slot, q.Source, share: true);
            Lost = null;
            Message = $"{name} now works {Labels([.. q.Others, q.Action])}.";
        }
        else
        {
            Bind(q.Action, q.Slot, q.Source, share: false);
            Lost = q.Others[0];
            Message = $"{name} was taken from {Labels(q.Others)} and now works {Label(q.Action)}.";
        }
        Refresh();
    }

    /// <summary>Puts <paramref name="source"/> in <paramref name="action"/>'s cell <paramref name="slot"/>, shared or moved.</summary>
    void Bind(string action, int slot, InputSource source, bool share)
    {
        var names = Names(action).Where(n => BindingNames.Parse(n, keyCode) is { } s && s != source).ToList();
        int at = Math.Min(slot, names.Count);
        if (at < names.Count) names[at] = BindingNames.Name(source, keyName);
        else names.Add(BindingNames.Name(source, keyName));
        BindingTable.Rebind(Values.Bindings, action, names, keyCode, keyName, share);
    }

    /// <summary>Returns actions' labels in words: "Crouch", "Crouch and Cancel", "Jump, Use and Dodge".</summary>
    string Labels(IReadOnlyList<string> actions) =>
        actions.Count <= 1 ? string.Join("", actions.Select(Label))
        : string.Join(", ", actions.Take(actions.Count - 1).Select(Label)) + " and " + Label(actions[^1]);

    /// <summary>Handles Escape while a cell waits: the cell is cleared (an action's second key moves up when its first is cleared).</summary>
    public void ClearWaiting()
    {
        if (Waiting is not { } w) return;
        Waiting = null;
        var names = Names(w.Action);
        if (w.Slot < names.Count)
        {
            var gone = names[w.Slot];
            names.RemoveAt(w.Slot);
            names.RemoveAll(n => BindingNames.Parse(n, keyCode) is null);
            BindingTable.Rebind(Values.Bindings, w.Action, names, keyCode, keyName);
            Message = $"{Shown(gone)} no longer works {Label(w.Action)}.";
        }
        Lost = null;
        Refresh();
    }

    /// <summary>Fills one list's rows (<paramref name="list"/>): each action's name and its two cells.</summary>
    void Rows(ScreenData d, string list, List<string> actions)
    {
        var rows = d.Items(list);
        if (rows.Count != actions.Count)
        {
            d.Clear(list);
            foreach (var _ in actions) d.Add(list);
        }
        for (int i = 0; i < actions.Count; i++)
        {
            var a = actions[i];
            var names = Names(a);
            var row = rows[i];
            row.Set("action", a).Set("label", Label(a))
               .Set("key0", names.Count > 0 ? Shown(names[0]) : "")
               .Set("key1", names.Count > 1 ? Shown(names[1]) + (names.Count > 2 ? $" (+{names.Count - 2})" : "") : "")
               .Set("state0", Waiting is { } w0 && w0.Action == a && w0.Slot == 0 ? "waiting" : "")
               .Set("state1", Waiting is { } w1 && w1.Action == a && w1.Slot == 1 ? "waiting" : "")
               .Set("rowFill", Lost == a ? "lost" : "");
        }
    }

    /// <summary>Returns a cell's words for a binding's name, as the platform names it (<c>Mouse2</c> shows as <c>Mouse Right</c>).</summary>
    string Shown(string name) => BindingNames.Parse(name, keyCode) is { } s ? BindingNames.Name(s, keyName) : name.Trim();

    List<string> Names(string action) =>
        Values.Bindings.TryGetValue(action, out var n) ? n.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList() : [];

    /// <summary>
    /// Streamer Mode as its toggle stands (<see cref="Vitomir.Platform.Presentation.StreamerMode"/>): the running game's own setting,
    /// shown on this page as the Classic game shows it on its Fixes page. It is read from the setting as the page opens, left alone by
    /// Defaults (it isn't a control), and applied and saved on OK.
    /// </summary>
    public bool Streamer { get; private set; } = Vitomir.Platform.Presentation.StreamerMode.On;

    /// <summary>Takes the slider's and the toggles' values from the screen's data: the page's own, then the game's options'.</summary>
    void ReadBack()
    {
        var d = Screen.Data;
        Streamer = d.Text("streamer") == "On";
        Values = Values with
        {
            MouseSensitivity = d.Number("sensitivity") is var s && s > 0f ? s : Values.MouseSensitivity,
            InvertY = d.Text("invert") == "On",
        };
        Options?.Read(d);
        Refresh();
    }

    /// <summary>Puts the values into the screen's data: a row for each action, the mouse's and the view's settings, the lines.</summary>
    void Refresh()
    {
        var d = Screen.Data;
        Rows(d, "actions", MainActions().ToList());
        var slots = QuickSlotActions().ToList();
        Rows(d, "slotActions", slots);
        d.Set("hasQuickSlots", slots.Count > 0);   // the group's heading, shown when the bindings have the slots
        d.Set("sensitivity", Values.MouseSensitivity);
        d.Set("sensitivityText", (Values.MouseSensitivity * 1000f).ToString("0.0", CultureInfo.InvariantCulture));
        d.Set("invert", Values.InvertY ? "On" : "Off");
        d.Set("streamer", Streamer ? "On" : "Off");
        Options?.Show(d);     // the game's own rows
        d.Set("asking", Asking is not null);
        d.Set("message", Message);
        d.Set("hint", Waiting is { } w
            ? $"Press the key, mouse button or wheel turn for {Label(w.Action)}. Escape clears this cell."
            : Asking is { } q
            ? $"Share: {Labels([.. q.Others, q.Action])} all work it. Move: {Label(q.Action)} alone. Cancel (or Escape): leave it as it was."
            : IdleHint);
    }
}
