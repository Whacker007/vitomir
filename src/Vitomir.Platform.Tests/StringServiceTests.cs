// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Text;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The platform's strings: the languages and their fall-backs, the first-stated rule of <c>Add</c> (the original game's for
/// its own tables), the recorded replacements of <c>Override</c>, the placeholders, the modules' own tables read from their
/// folders and given at the services door, and the original game's tables put as tables of no language.
/// </summary>
public sealed class StringServiceTests
{
    static StringTable Table(string name, string? language, params (string Id, string Text)[] entries) =>
        new(name, "test", language, entries.ToDictionary(e => e.Id, e => e.Text, StringComparer.Ordinal));

    [Fact]
    public void An_id_is_looked_for_in_the_language_played_then_in_no_language_then_in_the_base_language_then_is_itself()
    {
        var s = new StringService(language: "de");
        s.Add(Table("en", "en", ("a", "A en"), ("b", "B en"), ("c", "C en")));
        s.Add(Table("any", null, ("b", "B any"), ("c", "C any")));
        s.Add(Table("de", "de", ("c", "C de")));
        Assert.Equal(("de", "en"), (s.Language, s.BaseLanguage));
        Assert.Equal("C de", s.Find("c"));
        Assert.Equal("B any", s.Find("b"));
        Assert.Equal("A en", s.Find("a"));
        Assert.Null(s.Find("d"));
        Assert.Equal("d", s["d"]);
    }

    /// <summary>
    /// A game's own tables taken away (Q277 (a): the Classic game's at a run's end): every id answered again by the tables
    /// left, as they were put and in their order, an override of theirs kept as an override; another owner's tables untouched.
    /// </summary>
    [Fact]
    public void An_owner_s_tables_taken_away_leave_the_rest_answering_as_they_were_put()
    {
        var s = new StringService();
        s.Add(new StringTable("strings/game.nls", "classic", null, new Dictionary<string, string> { ["HELLO"] = "Hello from the game", ["ONLY"] = "Only here" }));
        s.Add(Table("module", null, ("HELLO", "Hello from a module"), ("MINE", "Mine")));
        s.Override(Table("fix", null, ("MINE", "Mine, fixed")));
        Assert.Equal("Hello from the game", s.Find("HELLO"));
        s.Withdraw("classic");
        Assert.Equal("Hello from a module", s.Find("HELLO"));    // the next table that states it
        Assert.Null(s.Find("ONLY"));
        Assert.Equal("Mine, fixed", s.Find("MINE"));             // the override still over
        Assert.Equal(["module", "fix"], s.Tables.Select(t => t.Name));
        Assert.Single(s.Overrides);
        s.Add(new StringTable("strings/game.nls", "classic", null, new Dictionary<string, string> { ["HELLO"] = "Hello again" }));
        Assert.Equal("Hello from a module", s.Find("HELLO"));    // put after: the first to state it keeps it
        s.Withdraw("nobody");                                     // nothing of that owner: nothing changes
        Assert.Equal(3, s.Tables.Count);
    }

    [Fact]
    public void Add_keeps_the_first_table_s_text_and_Override_replaces_it_and_says_so()
    {
        var s = new StringService();
        s.Add(Table("first", "en", ("a", "first"), ("b", "first b")));
        s.Add(Table("second", "en", ("a", "second"), ("c", "second c")));
        Assert.Equal(("first", "second c"), (s["a"], s["c"]));
        Assert.Empty(s.Overrides);

        s.Override(Table("third", "en", ("a", "third"), ("b", "first b"), ("d", "third d")));
        Assert.Equal(("third", "first b", "third d"), (s["a"], s["b"], s["d"]));
        var o = Assert.Single(s.Overrides);   // b restated with the same text is no override
        Assert.Equal(new StringOverride("a", "en", "third", "first"), o);
        Assert.Equal("strings: third restates a (en) over first", o.ToString());
        Assert.Equal(["first", "second", "third"], s.Tables.Select(t => t.Name));
    }

    [Fact]
    public void A_text_s_placeholders_are_filled_by_name_and_a_missing_one_shows()
    {
        var s = new StringService();
        s.Add(Table("t", "en", ("hello", "Hello, {name}, from {place}. {{literal}} {unclosed")));
        IStrings strings = s;
        Assert.Equal("Hello, Erik, from {place}. {literal} {unclosed", strings.Format("hello", new Dictionary<string, string> { ["name"] = "Erik" }));
        Assert.Equal("missing.id", strings.Format("missing.id", new Dictionary<string, string> { ["x"] = "y" }));
        Assert.Equal("} and {}", StringFormat.Fill("}} and {}", new Dictionary<string, string>()));
    }

    [Fact]
    public void The_original_game_s_tables_are_tables_of_no_language_and_the_first_to_state_a_key_keeps_it()
    {
        var s = new StringService(language: "fr");
        s.Add(new StringTable("strings/game.nls", "classic", null, NlsFile.Parse("HELLO\tHello from the game\nONLY\tOnly here\n", "game.nls").Entries));   // as the game puts its own
        s.Add(new StringTable("strings/_mod.nls", "classic", null, NlsFile.Parse("HELLO\tHello from a mod\n", "_mod.nls").Entries));
        Assert.Equal("Hello from the game", s.Find("HELLO"));   // played in any language
        Assert.Equal("Only here", s.Find("ONLY"));
        Assert.All(s.Tables, t => Assert.Null(t.Language));
    }

    [Fact]
    public void The_loader_reads_every_module_s_own_tables_in_load_order_and_gives_them_at_the_services_door()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-strings-").FullName;
        try
        {
            static void Put(string path, string text) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text); }
            static string Manifest(string id) =>
                $$"""{ "id": "{{id}}", "name": "module {{id}}", "version": "1.0.0", "platform": "2.0.0", "kind": "content", "dependencies": {} }""";
            Put(Path.Combine(root, "Early", ModuleManifest.FileName), Manifest("early"));
            Put(Path.Combine(root, "Early", "Language", "en", "words.json"), """{ "greeting": "Hello", "farewell": "Goodbye", /* a comment */ }""");
            Put(Path.Combine(root, "Early", "Language", "de", "words.json"), """{ "greeting": "Hallo" }""");
            Put(Path.Combine(root, "Late", ModuleManifest.FileName), Manifest("late"));
            Put(Path.Combine(root, "Late", "Language", "en", "words.json"), """{ "farewell": "Farewell" }""");

            var said = new List<string>();
            var game = ModuleLoader.Load(new ModuleLoadOptions
            {
                ModuleFolders = [root],
                Game = new GameList("test", "the test game", ["early", "late"]),
                Language = "de",
                Say = said.Add,
            });
            var strings = game.Services.Get<IStrings>();
            Assert.Equal("de", strings.Language);
            Assert.Equal("Hallo", strings["greeting"]);
            Assert.Equal("Farewell", strings["farewell"]);   // English, the base, restated by the later module
            Assert.Contains("strings: late:en/words.json restates farewell (en) over early:en/words.json", said);
            Assert.Equal(["early:de/words.json", "early:en/words.json", "late:en/words.json"], strings.Tables.Select(t => t.Name));

            // A table that is not an object of texts is a problem of the load, named.
            Put(Path.Combine(root, "Late", "Language", "en", "broken.json"), """{ "count": 3 }""");
            var e = Assert.Throws<ModuleCheckException>(() => ModuleLoader.Load(new ModuleLoadOptions
            {
                ModuleFolders = [root],
                Game = new GameList("test", "the test game", ["early", "late"]),
            }));
            Assert.Contains("late:en/broken.json: count is not a text", e.Problems);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
