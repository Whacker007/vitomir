// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Interface;

/// <summary>A named way of setting words: the lettering, the size (an em in units), the color, and how the words are drawn.</summary>
public readonly record struct TextStyle(Lettering Lettering, float Em, Rgba Colour, TextLook Look, float LineHeight);

/// <summary>
/// Vitomir's own looks for its screens. <b>The game's</b> (<see cref="Game"/>, original but following roughly the same aesthetic
/// as 1.1's): dark, warm panels edged in bronze, names in the uncial in parchment and gold, values in the book face, and the
/// chosen item lit with a red glow (2a). <b>The developer's</b> (<see cref="Developer"/>; Q341: cold and clinical, as developer
/// tools are): charcoal panels, flat, one blue accent, Vitomir Text, smaller and denser, so a developer screen is never mistaken
/// for one of the game's. A screen names its look (<c>"theme": "developer"</c>); the colors and styles are read from the look in
/// effect while the screen is built and drawn (<see cref="Current"/>). Screens name these colors and styles; a name the look
/// doesn't have is reported once, and the plainest is used.
/// </summary>
public static class Theme
{
    static readonly Rgba Black = new(0f, 0f, 0f, 1f);

    /// <summary>The game's colors a screen may name instead of writing <c>#rrggbb</c>.</summary>
    static readonly IReadOnlyDictionary<string, Rgba> GameColours = new Dictionary<string, Rgba>(StringComparer.Ordinal)
    {
        ["veil"] = new(0.02f, 0.01f, 0.01f, 0.66f),
        ["panel"] = new(0.067f, 0.045f, 0.038f, 0.94f),
        ["panelEdge"] = new(0.40f, 0.29f, 0.18f, 1f),
        ["panelInner"] = new(0.22f, 0.15f, 0.10f, 1f),
        ["rule"] = new(0.30f, 0.21f, 0.14f, 1f),
        ["band"] = new(0.10f, 0.07f, 0.055f, 0.9f),
        ["bandAlt"] = new(0.085f, 0.058f, 0.048f, 0.9f),
        ["button"] = new(0.11f, 0.075f, 0.06f, 1f),
        ["buttonEdge"] = new(0.33f, 0.23f, 0.15f, 1f),
        ["chosen"] = new(0.20f, 0.07f, 0.05f, 1f),
        ["chosenEdge"] = new(0.72f, 0.20f, 0.14f, 1f),
        ["pressed"] = new(0.28f, 0.07f, 0.05f, 1f),
        ["cell"] = new(0.045f, 0.03f, 0.025f, 1f),
        ["cellEdge"] = new(0.26f, 0.18f, 0.12f, 1f),
        ["waiting"] = new(0.30f, 0.06f, 0.05f, 1f),
        ["waitingEdge"] = new(0.90f, 0.30f, 0.20f, 1f),
        ["lost"] = new(0.27f, 0.19f, 0.05f, 1f),
        ["lostEdge"] = new(0.88f, 0.66f, 0.25f, 1f),
        ["track"] = new(0.17f, 0.12f, 0.09f, 1f),
        ["trackFill"] = new(0.55f, 0.17f, 0.12f, 1f),
        ["knob"] = new(0.85f, 0.72f, 0.48f, 1f),
        ["gold"] = new(0.85f, 0.72f, 0.48f, 1f),
        ["parchment"] = new(0.86f, 0.81f, 0.71f, 1f),
        ["bright"] = new(0.98f, 0.92f, 0.80f, 1f),
        ["value"] = new(0.91f, 0.89f, 0.84f, 1f),
        ["muted"] = new(0.62f, 0.56f, 0.47f, 1f),
        ["amber"] = new(0.93f, 0.72f, 0.33f, 1f),
        ["none"] = new(0f, 0f, 0f, 0f),
        // The stand-in HUD: its plate, the vitals' bars, and the quick slots' looks by state.
        ["hudPlate"] = new(0.05f, 0.035f, 0.03f, 0.72f),
        ["health"] = new(0.70f, 0.17f, 0.11f, 1f),
        ["blood"] = new(0.44f, 0.03f, 0.12f, 1f),
        ["slotReady"] = new(0.10f, 0.07f, 0.055f, 0.86f),
        ["slotLive"] = new(0.27f, 0.07f, 0.05f, 0.90f),
        ["slotDim"] = new(0.045f, 0.03f, 0.025f, 0.62f),
        ["slotShort"] = new(0.16f, 0.05f, 0.08f, 0.86f),
        ["slotTime"] = new(0.90f, 0.30f, 0.20f, 1f),
    };

    static readonly TextLook Dark = new(Black.WithAlpha(0.8f), 0.05f, Black.WithAlpha(0.7f), new Vector2(0.05f, 0.06f), 0.10f, default, 0f);
    static readonly TextLook Soft = new(Black.WithAlpha(0.6f), 0.035f, Black.WithAlpha(0.5f), new Vector2(0.04f, 0.05f), 0.08f, default, 0f);

    /// <summary>The game's look for the chosen item's words: the dark rim and a red glow around them (2a).</summary>
    static readonly TextLook GameChosen = new(Black.WithAlpha(0.85f), 0.05f, Black.WithAlpha(0.6f), new Vector2(0.04f, 0.05f), 0.08f,
                                                 new Rgba(0.85f, 0.10f, 0.06f, 0.75f), 0.22f);

    /// <summary>The game's styles a screen's words may name.</summary>
    static readonly IReadOnlyDictionary<string, TextStyle> GameStyles = new Dictionary<string, TextStyle>(StringComparer.Ordinal)
    {
        // A page's title, and a section's heading.
        ["title"] = new(Lettering.Name, 84f, GameColours["gold"], Dark, 1.25f),
        ["heading"] = new(Lettering.Name, 46f, GameColours["gold"], Dark, 1.3f),
        // A button's words, an action's name, a setting's name.
        ["button"] = new(Lettering.Name, 42f, GameColours["parchment"], Soft, 1.3f),
        ["label"] = new(Lettering.Name, 34f, GameColours["parchment"], Soft, 1.3f),
        // A group's heading inside a list (Quick Slots on the Controls page).
        ["group"] = new(Lettering.Name, 36f, GameColours["gold"], Dark, 1.3f),
        // The heads of a table's columns.
        ["column"] = new(Lettering.Name, 27f, GameColours["muted"], Soft, 1.3f),
        // A key's name, a number: the book face.
        ["value"] = new(Lettering.Sentence, 27f, GameColours["value"], Soft, 1.3f),
        // A line of help, and a line saying what changed.
        ["hint"] = new(Lettering.Sentence, 25f, GameColours["muted"], Soft, 1.4f),
        ["message"] = new(Lettering.Sentence, 27f, GameColours["amber"], Soft, 1.4f),
        // The stand-in HUD: a slot's key and state in the book face, its power's name and the vitals' names in the
        // uncial, their numbers in the book face, the masquerade's mode.
        ["hudKey"] = new(Lettering.Sentence, 21f, GameColours["gold"], Dark, 1.2f),
        ["hudPower"] = new(Lettering.Name, 27f, GameColours["parchment"], Dark, 1.2f),
        ["hudState"] = new(Lettering.Sentence, 20f, GameColours["value"], Dark, 1.2f),
        ["hudName"] = new(Lettering.Name, 26f, GameColours["parchment"], Dark, 1.2f),
        ["hudValue"] = new(Lettering.Sentence, 22f, GameColours["value"], Dark, 1.2f),
        ["hudMode"] = new(Lettering.Name, 27f, GameColours["parchment"], Dark, 1.2f),
        // The launcher (vitomir-launcher.exe): a page's running words in the book face, a smaller
        // note, a warning, and a smaller button for a row's own.
        ["body"] = new(Lettering.Sentence, 30f, GameColours["value"], Soft, 1.4f),
        ["note"] = new(Lettering.Sentence, 26f, GameColours["muted"], Soft, 1.4f),
        ["warn"] = new(Lettering.Sentence, 30f, GameColours["amber"], Soft, 1.4f),
        ["buttonSmall"] = new(Lettering.Name, 32f, GameColours["parchment"], Soft, 1.3f),
        ["tab"] = new(Lettering.Name, 40f, GameColours["parchment"], Soft, 1.3f),
    };

    public const string DefaultStyle = "label";

    /// <summary>The game's look (every screen's unless it names another).</summary>
    public static readonly ThemeSet Game = new("game", GameColours, GameStyles, GameChosen, Ornate: true);

    // ---- the developer's look (Q341) -------------------------------------------------------------------------------------------

    static readonly Rgba Accent = new(0.30f, 0.60f, 0.95f, 1f);

    /// <summary>The developer's colors: the same names as the game's, so any piece can be drawn in either.</summary>
    static readonly IReadOnlyDictionary<string, Rgba> DeveloperColours = new Dictionary<string, Rgba>(StringComparer.Ordinal)
    {
        ["veil"] = new(0f, 0f, 0f, 0.12f),
        ["panel"] = new(0.105f, 0.11f, 0.12f, 0.88f),
        ["panelEdge"] = new(0.30f, 0.32f, 0.35f, 1f),
        ["panelInner"] = new(0.30f, 0.32f, 0.35f, 1f),
        ["rule"] = new(0.24f, 0.25f, 0.28f, 1f),
        ["band"] = new(0.14f, 0.145f, 0.16f, 0.9f),
        ["bandAlt"] = new(0.125f, 0.13f, 0.145f, 0.9f),
        ["button"] = new(0.17f, 0.18f, 0.20f, 1f),
        ["buttonEdge"] = new(0.28f, 0.30f, 0.33f, 1f),
        ["chosen"] = new(0.12f, 0.24f, 0.40f, 1f),
        ["chosenEdge"] = Accent,
        ["pressed"] = new(0.09f, 0.19f, 0.33f, 1f),
        ["cell"] = new(0.085f, 0.09f, 0.10f, 1f),
        ["cellEdge"] = new(0.26f, 0.28f, 0.31f, 1f),
        ["waiting"] = new(0.30f, 0.21f, 0.06f, 1f),
        ["waitingEdge"] = new(0.95f, 0.70f, 0.30f, 1f),
        ["lost"] = new(0.32f, 0.10f, 0.10f, 1f),
        ["lostEdge"] = new(0.92f, 0.35f, 0.32f, 1f),
        ["track"] = new(0.20f, 0.21f, 0.23f, 1f),
        ["trackFill"] = Accent,
        ["knob"] = new(0.86f, 0.88f, 0.91f, 1f),
        ["gold"] = Accent,
        ["parchment"] = new(0.84f, 0.86f, 0.89f, 1f),
        ["bright"] = new(0.97f, 0.98f, 1f, 1f),
        ["value"] = new(0.84f, 0.86f, 0.89f, 1f),
        ["muted"] = new(0.55f, 0.58f, 0.63f, 1f),
        ["amber"] = new(0.95f, 0.70f, 0.30f, 1f),
        ["none"] = new(0f, 0f, 0f, 0f),
        ["hudPlate"] = new(0.105f, 0.11f, 0.12f, 0.80f),
        ["health"] = new(0.85f, 0.30f, 0.28f, 1f),
        ["blood"] = new(0.60f, 0.12f, 0.22f, 1f),
        ["slotReady"] = new(0.17f, 0.18f, 0.20f, 0.86f),
        ["slotLive"] = new(0.12f, 0.24f, 0.40f, 0.90f),
        ["slotDim"] = new(0.085f, 0.09f, 0.10f, 0.62f),
        ["slotShort"] = new(0.30f, 0.12f, 0.16f, 0.86f),
        ["slotTime"] = Accent,
    };

    static TextStyle Dev(Lettering face, float em, string colour, float line = 1.3f) => new(face, em, DeveloperColours[colour], TextLook.Plain, line);

    /// <summary>The developer's styles: the game's names, in Vitomir Text and smaller (its figures all one width, so numbers line up).</summary>
    static readonly IReadOnlyDictionary<string, TextStyle> DeveloperStyles = new Dictionary<string, TextStyle>(StringComparer.Ordinal)
    {
        ["title"] = Dev(Lettering.TextSemiBold, 40f, "bright", 1.25f),
        ["heading"] = Dev(Lettering.TextSemiBold, 30f, "parchment"),
        ["button"] = Dev(Lettering.Text, 24f, "parchment"),
        ["label"] = Dev(Lettering.Text, 24f, "parchment"),
        ["group"] = Dev(Lettering.TextSemiBold, 24f, "muted"),
        ["column"] = Dev(Lettering.TextSemiBold, 20f, "muted"),
        ["value"] = Dev(Lettering.Text, 24f, "value"),
        ["hint"] = Dev(Lettering.Text, 21f, "muted", 1.4f),
        ["message"] = Dev(Lettering.Text, 22f, "amber", 1.4f),
        ["hudKey"] = Dev(Lettering.Text, 18f, "muted", 1.2f),
        ["hudPower"] = Dev(Lettering.Text, 22f, "parchment", 1.2f),
        ["hudState"] = Dev(Lettering.Text, 18f, "value", 1.2f),
        ["hudName"] = Dev(Lettering.Text, 22f, "parchment", 1.2f),
        ["hudValue"] = Dev(Lettering.Text, 20f, "value", 1.2f),
        ["hudMode"] = Dev(Lettering.Text, 22f, "parchment", 1.2f),
        ["body"] = Dev(Lettering.Text, 24f, "value", 1.4f),
        ["note"] = Dev(Lettering.Text, 21f, "muted", 1.4f),
        ["warn"] = Dev(Lettering.TextSemiBold, 24f, "amber", 1.4f),
        ["buttonSmall"] = Dev(Lettering.Text, 22f, "parchment"),
        ["tab"] = Dev(Lettering.Text, 26f, "parchment"),
    };

    /// <summary>The developer's look (Q341): charcoal, flat, one blue accent, Vitomir Text; no glow on the chosen item.</summary>
    public static readonly ThemeSet Developer = new("developer", DeveloperColours, DeveloperStyles, TextLook.Plain, Ornate: false);

    /// <summary>The looks a screen may name.</summary>
    public static readonly IReadOnlyList<ThemeSet> All = [Game, Developer];

    /// <summary>Returns the look named <paramref name="name"/> (any case), or null.</summary>
    public static ThemeSet? Named(string? name) =>
        name is null ? null : All.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

    [ThreadStatic] static ThemeSet? current;

    /// <summary>The look in effect on this thread: the look of the screen being built or drawn, or else the game's.</summary>
    public static ThemeSet Current => current ?? Game;

    /// <summary>The colors of the look in effect.</summary>
    public static IReadOnlyDictionary<string, Rgba> Colours => Current.Colours;

    /// <summary>The styles of the look in effect.</summary>
    public static IReadOnlyDictionary<string, TextStyle> Styles => Current.Styles;

    /// <summary>The look of the chosen item's words in the look in effect.</summary>
    public static TextLook Chosen => Current.Chosen;

    /// <summary>Puts <paramref name="set"/> in effect until the result is disposed, and then the previous look again.</summary>
    public static InForce Use(ThemeSet set)
    {
        var before = current;
        current = set;
        return new InForce(before);
    }

    /// <summary>A look put in effect by <see cref="Use"/>, until disposed.</summary>
    public readonly struct InForce(ThemeSet? before) : IDisposable
    {
        public void Dispose() => current = before;
    }
}

/// <summary>
/// One look for the screens: its colors and text styles by name, the chosen item's words, and whether its framed panels and chosen
/// buttons carry the game's ornaments (bronze edges, gold corners, arrow heads).
/// </summary>
public sealed record ThemeSet(string Name, IReadOnlyDictionary<string, Rgba> Colours, IReadOnlyDictionary<string, TextStyle> Styles,
                              TextLook Chosen, bool Ornate);
