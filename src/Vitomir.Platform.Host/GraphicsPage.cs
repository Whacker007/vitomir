// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Interface;
using Vitomir.Platform.Render;

namespace Vitomir.Platform.Host;

/// <summary>
/// The Advanced Graphical Settings page (since 2.0; Vitomir's own): the program's graphics rows, each a drop-down list of its values,
/// with the look's own value marked "(Default)" (the 1.1 look's as 1.1 drew it, or the modern look's quality preset:
/// <paramref name="defaults"/>). Choosing the "(Default)" value keeps the row at the look's own (null), as the Defaults button does for
/// every row. The page works on a copy of the player's rows and shows each change at once behind it (<paramref name="preview"/>, with
/// the page translucent over the picture); OK keeps them, and Cancel (or Escape) restores what was drawn when it opened.
/// </summary>
public sealed class GraphicsPage
{
    readonly GraphicsChoice opened;
    readonly Action<GraphicsChoice> preview;

    /// <summary>Each row's values and the words the page shows for them (the look's own value among them is marked "(Default)": <see cref="Labelled"/>).</summary>
    public static readonly (string Shown, int? Value)[] Anisotropies = [("Off", 1), ("2x", 2), ("4x", 4), ("8x", 8), ("16x", 16)];
    public static readonly (string Shown, string? Value)[] Occlusions = [("Off", "off"), ("Half", "half"), ("Full", "full")];
    public static readonly (string Shown, string? Value)[] AntiAliasings = [("Off", "off"), ("FXAA", "fxaa"), ("Temporal", "temporal")];

    /// <summary>The 1.1 look's anti-aliasing list: it has no temporal pass, so it offers only what it draws.</summary>
    public static readonly (string Shown, string? Value)[] AntiAliasingsOneOne = [("Off", "off"), ("FXAA", "fxaa")];

    /// <summary>Returns the anti-aliasing list for a look: the modern look's three, or the 1.1 look's two.</summary>
    public static (string Shown, string? Value)[] AntiAliasingsFor(bool modernLook) => modernLook ? AntiAliasings : AntiAliasingsOneOne;

    /// <summary>
    /// Returns an anti-aliasing value as a look draws it: the 1.1 look draws FXAA for "temporal" (a value kept from an older setting, or
    /// set with the modern look), so its list shows FXAA for it.
    /// </summary>
    public static string? AntiAliasingAsDrawn(string? value, bool modernLook) => !modernLook && value == "temporal" ? "fxaa" : value;
    public static readonly (string Shown, int? Value)[] Multisamples = [("Off", 1), ("2x", 2), ("4x", 4), ("8x", 8)];
    public static readonly (string Shown, int? Value)[] DrawDistances =
        [("100%", 100), ("125%", 125), ("150%", 150), ("200%", 200), ("250%", 250), ("300%", 300), ("400%", 400)];
    public static readonly (string Shown, int? Value)[] Blooms = [("Off", 0), ("25%", 25), ("50%", 50), ("75%", 75), ("100%", 100)];
    public static readonly (string Shown, int? Value)[] RenderScales = [("Auto", Render.GraphicsChoice.AutoRenderScale), ("50%", 50), ("75%", 75), ("100%", 100), ("125%", 125), ("150%", 150), ("200%", 200)];
    public static readonly (string Shown, int? Value)[] Sharpenings = [("Off", 0), ("25%", 25), ("50%", 50), ("75%", 75), ("100%", 100)];

    /// <summary>What marks the look's own value in a row's list.</summary>
    public const string DefaultMark = " (Default)";

    /// <summary>
    /// Returns a row's values as the page lists them: <paramref name="steps"/>, with the one equal to <paramref name="lookOwn"/> marked
    /// <see cref="DefaultMark"/> and standing for null (the look's own). A look's own value that isn't one of the steps comes first, as
    /// "Default".
    /// </summary>
    public static (string Shown, T Value)[] Labelled<T>((string Shown, T Value)[] steps, T lookOwn)
    {
        var eq = EqualityComparer<T>.Default;
        if (lookOwn is null || !steps.Any(s => eq.Equals(s.Value, lookOwn))) return [("Default", default!), .. steps];
        return [.. steps.Select(s => eq.Equals(s.Value, lookOwn) ? (s.Shown + DefaultMark, default(T)!) : s)];
    }

    /// <summary>The look's own rows the page marks (<see cref="GraphicsChoice.OneOneLook"/> unless the page was given another).</summary>
    public GraphicsChoice Defaults { get; }

    (string Shown, int? Value)[] af = [], ms = [], dd = [], bl = [], rs = [], sh = [];
    (string Shown, string? Value)[] ao = [], aa = [];

    const string Hint = "Changes take effect immediately. OK keeps them; Cancel or Escape restores your previous settings.";

    /// <summary>The modern look's hint: it doesn't draw two of the rows (each game's page says only what applies to it).</summary>
    const string HintModern = Hint + " Multisampling and Draw Distance have no effect in this game.";

    readonly bool modernLook;

    /// <summary>Makes the page, loaded by <paramref name="loader"/> (the program's menus draw it).</summary>
    public GraphicsPage(ScreenLoader loader, GraphicsChoice current, Action<GraphicsChoice> preview, GraphicsChoice? defaults = null,
                        bool modernLook = false)
        : this(current, preview, loader.LoadEmbedded("graphics"), defaults, modernLook: modernLook) { }

    /// <summary>Makes the page on a screen opened elsewhere (<paramref name="data"/>: its data; the screens over a game's interface draw it).</summary>
    public GraphicsPage(GraphicsChoice current, Action<GraphicsChoice> preview, IScreenData data, GraphicsChoice? defaults = null,
                        bool modernLook = false)
        : this(current, preview, (Screen?)null, defaults, data, modernLook) { }

    GraphicsPage(GraphicsChoice current, Action<GraphicsChoice> preview, Screen? screen, GraphicsChoice? defaults = null, IScreenData? data = null,
                 bool modernLook = false)
    {
        this.modernLook = modernLook;
        Defaults = defaults ?? GraphicsChoice.OneOneLook;
        var d0 = Defaults;
        (af, ao, aa, ms) = (Labelled(Anisotropies, d0.Anisotropy), Labelled(Occlusions, d0.AmbientOcclusion), Labelled(AntiAliasingsFor(modernLook), AntiAliasingAsDrawn(d0.AntiAliasing, modernLook)),
                            Labelled(Multisamples, d0.Multisample));
        (dd, bl, rs, sh) = (Labelled(DrawDistances, d0.DrawDistancePercent), Labelled(Blooms, d0.BloomPercent), Labelled(RenderScales, d0.RenderScalePercent),
                            Labelled(Sharpenings, d0.SharpenPercent));
        opened = current;
        Values = current;
        this.preview = preview;
        Screen = screen;
        Data = data ?? screen!.Data;
        Message = "";
        Show();
    }

    /// <summary>The page's screen when it loaded its own (null when the page is on a screen opened elsewhere).</summary>
    public Screen? Screen { get; }

    /// <summary>What the page shows and reads.</summary>
    public IScreenData Data { get; }

    /// <summary>The rows as the page has them now (they become the player's own only after OK).</summary>
    public GraphicsChoice Values { get; private set; }

    /// <summary>How the page ended, once it has.</summary>
    public PageOutcome Outcome { get; private set; } = PageOutcome.Open;

    /// <summary>The line over the buttons.</summary>
    public string Message { get; private set; }

    /// <summary>Handles one of the page's actions.</summary>
    public void Handle(UiAction a) => Handle(a.Name);

    /// <summary>Handles one of the page's actions, by its name.</summary>
    public void Handle(string action)
    {
        switch (action)
        {
            case "changed":
                Values = Read(Data);
                Message = "";
                preview(Values);
                break;
            case "defaults":
                Values = new GraphicsChoice();
                Message = "Defaults restored; OK to keep the changes, Cancel to revert.";
                preview(Values);
                break;
            case "cancel":
                Values = opened;
                preview(opened);
                Outcome = PageOutcome.Cancelled;
                break;
            case "ok":
                Values = Read(Data);
                Outcome = PageOutcome.Accepted;
                break;
        }
        Show();
    }

    /// <summary>Called when the page is closed from outside (the pause menu went away): the same as Cancel.</summary>
    public void Abandon()
    {
        if (Outcome != PageOutcome.Open) return;
        Values = opened;
        preview(opened);
        Outcome = PageOutcome.Cancelled;
    }

    /// <summary>Returns the rows the page's data shows (a "(Default)" one is null, the look's own).</summary>
    public GraphicsChoice Read(IScreenData d) => new GraphicsChoice
    {
        Anisotropy = Pick(af, d.Text("anisotropy")),
        AmbientOcclusion = Pick(ao, d.Text("ambientOcclusion")),
        AntiAliasing = Pick(aa, d.Text("antiAliasing")),
        BloomPercent = Pick(bl, d.Text("bloom")),
        SharpenPercent = Pick(sh, d.Text("sharpen")),
        RenderScalePercent = Pick(rs, d.Text("renderScale")),
        Multisample = Pick(ms, d.Text("multisample")),
        DrawDistancePercent = Pick(dd, d.Text("drawDistance")),
    }.Checked();

    void Show()
    {
        var d = Data;
        Row(d, "anisotropy", af, Values.Anisotropy, Defaults.Anisotropy);
        Row(d, "ambientOcclusion", ao, Values.AmbientOcclusion, Defaults.AmbientOcclusion);
        Row(d, "antiAliasing", aa, AntiAliasingAsDrawn(Values.AntiAliasing, modernLook), AntiAliasingAsDrawn(Defaults.AntiAliasing, modernLook));
        Row(d, "bloom", bl, Values.BloomPercent, Defaults.BloomPercent);
        Row(d, "sharpen", sh, Values.SharpenPercent, Defaults.SharpenPercent);
        Row(d, "multisample", ms, Values.Multisample, Defaults.Multisample);
        Row(d, "drawDistance", dd, Values.DrawDistancePercent, Defaults.DrawDistancePercent);
        Row(d, "renderScale", rs, Values.RenderScalePercent, Defaults.RenderScalePercent);
        d.Set("message", Message);
        d.Set("hint", modernLook ? HintModern : Hint);
    }

    /// <summary>Sets a row's list (<c>&lt;name&gt;Options</c>, the words separated by <c>|</c>) and the words of its value.</summary>
    static void Row<T>(IScreenData d, string name, (string Shown, T Value)[] rows, T value, T lookOwn)
    {
        d.Set(name + "Options", string.Join("|", rows.Select(r => r.Shown)));
        d.Set(name, Shown(rows, value, lookOwn));
    }

    static T Pick<T>((string Shown, T Value)[] rows, string shown)
    {
        foreach (var (words, value) in rows) if (words == shown) return value;
        return default!;
    }

    /// <summary>
    /// Returns the words for <paramref name="value"/> in a row's list: the "(Default)" one for null or the look's own value; otherwise its
    /// own, or, for a value kept in the settings that isn't one of the steps, the nearest step's (the value is kept as it is until changed).
    /// </summary>
    public static string Shown<T>((string Shown, T Value)[] rows, T value, T lookOwn)
    {
        var eq = EqualityComparer<T>.Default;
        if (value is null || eq.Equals(value, lookOwn))
            foreach (var (words, v) in rows) if (v is null) return words;
        foreach (var (words, v) in rows) if (v is not null && eq.Equals(v, value)) return words;
        if (value is int n)
        {
            var nearest = rows.Where(r => r.Value is int).MinBy(r => Math.Abs((int)(object)r.Value! - n));
            var own = lookOwn is int o ? Math.Abs(o - n) : int.MaxValue;
            if (nearest.Shown is { } words && Math.Abs((int)(object)nearest.Value! - n) <= own) return words;
            foreach (var (w, v) in rows) if (v is null) return w;
        }
        return rows[0].Shown;
    }


}
