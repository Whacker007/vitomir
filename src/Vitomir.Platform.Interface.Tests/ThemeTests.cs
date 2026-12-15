// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Interface.Tests;

/// <summary>
/// A screen's look (Q341): a screen naming the developer's is built in it, its list's copies too whenever its data changes, while
/// a screen naming none is the game's as before; an unknown look is said and the game's used; the look is in force only while the
/// screen is built or drawn.
/// </summary>
public sealed class ThemeTests
{
    const string File = """
        { "theme": "THEME", "root": { "type": "column", "children": [
            { "type": "text", "id": "words", "text": "Words", "style": "label" },
            { "type": "list", "id": "rows", "items": "rows", "template": { "type": "button", "text": "{name}" } }
        ] } }
        """;

    static Screen Load(string theme, ScreenLoader loader, ScreenData data) =>
        loader.Parse(theme.Length == 0 ? File.Replace("\"theme\": \"THEME\", ", "") : File.Replace("THEME", theme), "themed", data);

    [Fact]
    public void A_screen_naming_the_developer_s_look_is_built_and_drawn_in_it_and_one_naming_none_is_the_game_s()
    {
        var data = new ScreenData();
        data.Add("rows").Set("name", "One");
        var developer = Load("developer", new ScreenLoader(), data);
        Assert.Same(Theme.Developer, developer.Look);
        Assert.Equal(Lettering.Text, ((TextPiece)developer.Find("words")!).Style.Lettering);
        developer.Layout(new UiMetrics(1920, 1080));                       // the list's copies are built from its data now
        var copy = Assert.IsType<Button>(Assert.Single(((ListPiece)developer.Find("rows")!).Children));
        Assert.Equal(Theme.Developer.Styles["button"], copy.Style);
        Assert.Same(Theme.Game, Theme.Current);                            // in force only while it was built

        var game = Load("", new ScreenLoader(), new ScreenData());
        Assert.Same(Theme.Game, game.Look);
        Assert.Equal(Theme.Game.Styles["label"], ((TextPiece)game.Find("words")!).Style);

        var loader = new ScreenLoader();
        var unknown = Load("sepia", loader, new ScreenData());
        Assert.Same(Theme.Game, unknown.Look);
        Assert.Contains(loader.Problems, p => p.Contains("no theme \"sepia\"", StringComparison.Ordinal));
        Assert.Same(Theme.Developer, Theme.Named("Developer"));
        Assert.False(Theme.Developer.Ornate);
        // Every color and style the game's look names, the developer's names too, so any piece draws in either.
        Assert.Empty(Theme.Game.Colours.Keys.Except(Theme.Developer.Colours.Keys));
        Assert.Empty(Theme.Game.Styles.Keys.Except(Theme.Developer.Styles.Keys));
    }
}
