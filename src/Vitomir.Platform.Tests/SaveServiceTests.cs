// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.IO.Compression;
using Vitomir.Platform.Modules;
using Vitomir.Formats.Saves;
using Vitomir.Platform.Saves;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The platform's saves: the container (one zip of readable parts, crash-safe, the previous version kept, the loose
/// folder), the manifest, the sections written and read back, and a load checked whole before any section is read: the game,
/// every module (a missing one refuses it unless its sections are optional, which are then kept and written back), every
/// section's version (an older one handed over for its module to bring forward, a newer one refused).
/// </summary>
public sealed class SaveServiceTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("vitomir-saves-").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    sealed class Section(string name, int version = 1, bool optional = false) : ISaveSection
    {
        public string Name => name;
        public int Version => version;
        public bool Optional => optional;
        public string State = "{}";
        public (string Json, int Version)? Loaded;
        public string Save() => State;
        public void Load(string json, int v) => Loaded = (json, v);
    }

    static SaveService Game(string game = "test", params (string Id, string Version)[] modules) =>
        new(game) { Modules = [.. modules.Select(m => new SaveModule(m.Id, m.Version, "h-" + m.Id))], TimeName = () => "Fixed" };

    [Fact]
    public void A_save_is_one_zip_of_readable_parts_and_saving_over_a_slot_keeps_its_previous_version()
    {
        var path = Path.Combine(root, "slot.vsave");
        SaveContainer.Write(path, [("save.jsonc", "{ \"a\": 1 }"), ("world/place.jsonc", "{}")]);
        SaveContainer.Write(path, [("save.jsonc", "{ \"a\": 2 }")]);
        Assert.Equal("{ \"a\": 2 }", SaveContainer.ReadPart(path, "SAVE.jsonc"));
        Assert.Equal("{ \"a\": 1 }", SaveContainer.Read(SaveContainer.PreviousOf(path))["save.jsonc"]);
        Assert.False(File.Exists(path + ".writing"));
        using (var zip = ZipFile.OpenRead(path)) Assert.Equal(["save.jsonc"], zip.Entries.Select(e => e.FullName));

        // A check that fails leaves the slot as it was.
        Assert.Throws<InvalidDataException>(() => SaveContainer.Write(path, [("save.jsonc", "{ \"a\": 3 }")], _ => throw new InvalidDataException("no")));
        Assert.Equal("{ \"a\": 2 }", SaveContainer.ReadPart(path, "save.jsonc"));

        var folder = Path.Combine(root, "plain");
        SaveContainer.WritePlain(folder, [("save.jsonc", "{}"), ("world/x.jsonc", "{ }")]);
        Assert.Equal(["save.jsonc", "world/x.jsonc"], SaveContainer.Read(folder).Keys.Order());
        Assert.Null(SaveContainer.ReadPart(folder, "missing.jsonc"));
    }

    [Fact]
    public void A_game_that_writes_its_own_file_begins_the_manifest_here_and_has_a_save_checked_without_reading_any_of_it()
    {
        // The Classic game's way: the manifest begun by the game's saves, its sections listed by the game itself.
        var game = Game("classic", ("classic", "0.1.0"));
        var manifest = game.NewManifest();
        Assert.Equal(("classic", PlatformApi.Version.ToString(), "Fixed"), (manifest.Game, manifest.Platform, manifest.Time));
        Assert.Equal([new SaveModule("classic", "0.1.0", "h-classic")], manifest.Modules);
        Assert.Empty(manifest.Sections);
        manifest.Sections = [new SaveSectionInfo("classic:save", "classic", 2, false), new SaveSectionInfo("classic:world:vienna", "classic", 2, false)];
        Assert.Equal("sections/classic/world/vienna.jsonc", SaveManifest.PartOf("classic:world:vienna"));
        var read = SaveManifest.Read(manifest.Write());
        Assert.Equal(manifest.Sections, read.Sections);
        Assert.Equal(manifest.Modules, read.Modules);

        string[] parts = ["platform.jsonc", "sections/classic/save.jsonc", "Sections/Classic/World/Vienna.jsonc"];
        var check = game.Check(read, new HashSet<string>(parts, StringComparer.OrdinalIgnoreCase));
        Assert.True(check.Loads);
        Assert.Empty(check.Notes);

        // Another game's, a module this game lacks, a part missing: every reason at once, and a newer module's version a note.
        read.Game = "reimagined";
        read.Modules = [new SaveModule("classic", "0.2.0", "h"), new SaveModule("reimagined", "0.1.0", "h")];
        read.Sections.Add(new SaveSectionInfo("reimagined:look", "reimagined", 1, false));
        check = game.Check(read, parts[..2]);
        Assert.False(check.Loads);
        Assert.Equal(["it is a save of the game reimagined, not classic", "it was played with the module reimagined 0.1.0, which this game does not have",
                      "its section classic:world:vienna is missing", "its section reimagined:look is missing"], check.Reasons);
        Assert.Equal(["the module classic was 0.2.0 when it was saved, 0.1.0 now"], check.Notes);
    }

    [Fact]
    public void The_sections_are_written_after_the_manifest_and_read_back_into_a_new_game()
    {
        var path = Path.Combine(root, "game.vsave");
        var saving = Game("test", ("alpha", "1.0.0"), ("beta", "2.1.0"));
        var a = new Section("alpha:state") { State = """{ "gold": 12 }""" };
        var b = new Section("beta:quests", version: 3) { State = """[ "find the relic" ]""" };
        saving.Register(a);
        saving.Register(b);
        saving.Write(path);

        var manifest = SaveService.ReadManifest(path);
        Assert.Equal(("test", PlatformApi.Version.ToString(), "Fixed"), (manifest.Game, manifest.Platform, manifest.Time));
        Assert.Equal(["alpha", "beta"], manifest.Modules.Select(m => m.Id));
        Assert.Equal(new SaveSectionInfo("beta:quests", "beta", 3, false), manifest.Sections[1]);
        Assert.Equal(["platform.jsonc", "sections/alpha/state.jsonc", "sections/beta/quests.jsonc"], SaveContainer.Read(path).Keys.Order());

        var loading = Game("test", ("alpha", "1.0.0"), ("beta", "2.2.0"));
        var a2 = new Section("alpha:state");
        var b2 = new Section("beta:quests", version: 4);
        loading.Register(a2);
        loading.Register(b2);
        var notes = loading.Read(path);
        Assert.Equal(("""{ "gold": 12 }""", 1), a2.Loaded);
        Assert.Equal(("""[ "find the relic" ]""", 3), b2.Loaded);      // an older version, handed over to be brought forward
        Assert.Equal(["the module beta was 2.1.0 when it was saved, 2.2.0 now"], notes);
    }

    /// <summary>
    /// A save written on a worker (Vitomir's own: the autosaves in play): its state is taken as it is asked for, so what changes after is not
    /// in it; its file is the one <see cref="SaveService.Write"/> writes; and saves asked for one after another are written in that order.
    /// </summary>
    [Fact]
    public async Task A_save_written_on_a_worker_holds_the_state_as_it_was_asked_for_and_saves_are_written_in_order()
    {
        var path = Path.Combine(root, "soon.vsave");
        var other = Path.Combine(root, "now.vsave");
        var saves = Game("test", ("alpha", "1.0.0"));
        var a = new Section("alpha:state") { State = """{ "gold": 1 }""" };
        saves.Register(a);
        var first = saves.WriteSoon(path);
        Assert.Equal(["alpha:state"], saves.LastStateTimes!.Keys);   // each section's time to give its state, for the save's line
        a.State = """{ "gold": 2 }""";                     // after the state was taken: not in the first save
        var second = saves.WriteSoon(path);
        a.State = """{ "gold": 3 }""";
        await Task.WhenAll(first, second);
        Assert.Equal("""{ "gold": 2 }""", SaveContainer.ReadPart(path, "sections/alpha/state.jsonc"));          // the later one last
        Assert.Equal("""{ "gold": 1 }""", SaveContainer.Read(SaveContainer.PreviousOf(path))["sections/alpha/state.jsonc"]);
        a.State = """{ "gold": 2 }""";
        saves.Write(other);
        Assert.Equal(SaveContainer.Read(other).Where(p => p.Key != "platform.jsonc").OrderBy(p => p.Key),
                     SaveContainer.Read(path).Where(p => p.Key != "platform.jsonc").OrderBy(p => p.Key));

        // A file that can't be written faults its task, and the next save is written all the same.
        var blocked = Path.Combine(root, "a-file");
        File.WriteAllText(blocked, "");
        var failed = saves.WriteSoon(Path.Combine(blocked, "inside.vsave"));
        var after = saves.WriteSoon(Path.Combine(root, "after.vsave"));
        await Assert.ThrowsAnyAsync<Exception>(() => failed);
        await after;
        Assert.True(File.Exists(Path.Combine(root, "after.vsave")));
    }

    [Fact]
    public void A_load_is_checked_whole_first_and_refused_with_every_reason_before_any_section_is_read()
    {
        var path = Path.Combine(root, "refused.vsave");
        var saving = Game("test", ("alpha", "1.0.0"), ("gone", "1.0.0"));
        saving.Register(new Section("alpha:state", version: 5));
        saving.Register(new Section("gone:data"));
        saving.Write(path);

        var loading = Game("other", ("alpha", "1.0.0"));
        var a = new Section("alpha:state", version: 4);
        loading.Register(a);
        var e = Assert.Throws<SaveRefusedException>(() => loading.Read(path));
        Assert.Equal(
        [
            "it is a save of the game test, not other",
            "it was played with the module gone 1.0.0, which this game does not have",
            "its section alpha:state is version 5; this build reads up to 4",
        ], e.Reasons);
        Assert.Null(a.Loaded);                                            // never a half-load
    }

    [Fact]
    public void A_missing_module_s_optional_sections_are_kept_and_written_back()
    {
        var first = Path.Combine(root, "first.vsave");
        var withMod = Game("test", ("alpha", "1.0.0"), ("extra", "1.0.0"));
        withMod.Register(new Section("alpha:state"));
        withMod.Register(new Section("extra:notes", optional: true) { State = """{ "kept": true }""" });
        withMod.Write(first);

        var without = Game("test", ("alpha", "1.0.0"));
        without.Register(new Section("alpha:state"));
        Assert.Equal(["the module extra is not in this game; its part of the save is kept as it was"], without.Read(first));
        var second = Path.Combine(root, "second.vsave");
        without.Write(second);
        Assert.Equal("""{ "kept": true }""", SaveContainer.ReadPart(second, "sections/extra/notes.jsonc"));
        Assert.Contains(SaveService.ReadManifest(second).Sections, s => s.Name == "extra:notes" && s.Optional);

        // Back with the module: its notes come back to it.
        var again = Game("test", ("alpha", "1.0.0"), ("extra", "1.0.0"));
        var notes = new Section("extra:notes", optional: true);
        again.Register(new Section("alpha:state"));
        again.Register(notes);
        again.Read(second);
        Assert.Equal("""{ "kept": true }""", notes.Loaded?.Json);
    }

    [Fact]
    public void A_section_is_named_module_colon_part_and_never_twice()
    {
        var s = Game();
        Assert.Throws<ArgumentException>(() => s.Register(new Section("nocolon")));
        Assert.Throws<ArgumentException>(() => s.Register(new Section("a:b/c")));
        s.Register(new Section("a:b"));
        Assert.Contains("two save sections named a:b", Assert.Throws<InvalidOperationException>(() => s.Register(new Section("a:b"))).Message);
    }

    [Fact]
    public void The_loader_offers_the_saves_at_the_door_with_the_game_s_modules()
    {
        Directory.CreateDirectory(Path.Combine(root, "Only"));
        File.WriteAllText(Path.Combine(root, "Only", ModuleManifest.FileName),
            """{ "id": "only", "name": "module only", "version": "1.2.3", "platform": "2.0.0", "kind": "content", "dependencies": {} }""");
        var game = ModuleLoader.Load(new ModuleLoadOptions { ModuleFolders = [root], Game = new GameList("test", "the test game", ["only"]) });
        var saves = Assert.IsType<SaveService>(game.Services.Get<ISaves>());
        Assert.Equal("test", saves.Game);
        var only = Assert.Single(saves.Modules);
        Assert.Equal(("only", "1.2.3"), (only.Id, only.Version));
        Assert.False(string.IsNullOrEmpty(only.Hash));
    }

    [Fact]
    public void The_program_s_own_section_is_put_in_the_place_of_the_last_world_s_where_a_module_s_second_is_refused()
    {
        var saves = Game();
        var first = new Section("platform:world") { State = "{ \"world\": 1 }" };
        saves.Register(first);
        Assert.Throws<InvalidOperationException>(() => saves.Register(new Section("platform:world")));
        saves.Replace(new Section("platform:world") { State = "{ \"world\": 2 }" });
        saves.Replace(new Section("platform:session"));
        Assert.Equal(["platform:world", "platform:session"], saves.Sections.Select(x => x.Name));
        Assert.Equal("{ \"world\": 2 }", saves.Sections[0].Save());
    }

    [Fact]
    public void A_world_kept_through_the_API_s_saves_is_written_and_read_back_whole_with_its_time_policy_named()
    {
        static Core.World Make()
        {
            var b = new WorldBuilder(7);
            return b.Build();
        }
        ISaves saves = Game();
        var world = Make();
        for (int i = 0; i < 30; i++) world.Step();
        saves.KeepWorld(world);
        saves.Replace(new Section("platform:session"));
        string path = Path.Combine(root, "kept.vsave");
        saves.Write(path);
        Assert.Equal(world.Time.Name, SaveService.ReadManifest(path).Time);
        Assert.Equal(["platform:world", "platform:session"], saves.Sections.Select(x => x.Name));

        ISaves again = Game();
        var fresh = Make();
        again.KeepWorld(fresh);
        again.Replace(new Section("platform:session"));
        Assert.Empty(again.Read(path));
        Assert.Equal((world.Tick, world.Digest()), (fresh.Tick, fresh.Digest()));

        var other = Make();
        again.KeepWorld(other);   // a world built again takes the last's place
        Assert.Equal(["platform:world", "platform:session"], again.Sections.Select(x => x.Name));
    }

    public struct Plain { public int Count; public float Far; }
    public struct Named { public string Name; public int Count; }
    public struct Hidden { int count; public void Bump() => count++; }

    /// <summary>
    /// A world's save written on a worker: its plain components copied as it is asked for and made into text with the file, so a world that
    /// goes on stepping and changing them doesn't change what the save holds; its file reads back to the world as it was, the same as one
    /// written at once. A component that doesn't read back from its public fields faults the writing, naming it, as it refuses a save
    /// written at once.
    /// </summary>
    [Fact]
    public async Task A_world_s_save_written_on_a_worker_holds_its_components_as_they_were_asked_for()
    {
        static Core.World Make() => new WorldBuilder(7).Component<Plain>().Component<Named>(digested: false).Build();
        var world = Make();
        var e = new List<Core.EntityId>();
        for (int i = 0; i < 40; i++)
        {
            var id = world.Create();
            e.Add(id);
            world.Set(id, new Plain { Count = i, Far = i * 0.25f });
            if (i % 3 == 0) world.Set(id, new Named { Name = $"n{i}", Count = -i });
        }
        for (int i = 0; i < 12; i++) world.Step();
        var saves = Game();
        saves.KeepWorld(world);
        string soon = Path.Combine(root, "world-soon.vsave"), now = Path.Combine(root, "world-now.vsave");
        saves.Write(now);
        var (tick, digest) = (world.Tick, world.Digest());
        var written = saves.WriteSoon(soon);
        foreach (var id in e) { world.Get<Plain>(id).Count += 1000; if (world.Has<Named>(id)) world.Get<Named>(id).Name = "changed"; }
        world.Remove<Plain>(e[5]);
        world.Step();
        await written;
        Assert.Equal(SaveContainer.ReadPart(now, "sections/platform/world.jsonc"), SaveContainer.ReadPart(soon, "sections/platform/world.jsonc"));
        var fresh = Make();
        var again = Game();
        again.KeepWorld(fresh);
        Assert.Empty(again.Read(soon));
        Assert.Equal((tick, digest), (fresh.Tick, fresh.Digest()));

        var hidden = new WorldBuilder(7).Component<Hidden>().Build();
        var h = hidden.Create();
        hidden.Set(h, default(Hidden)).Bump();
        var kept = Game();
        kept.KeepWorld(hidden);
        Assert.Contains(typeof(Hidden).FullName!, Assert.Throws<InvalidOperationException>(() => kept.Write(Path.Combine(root, "hidden-now.vsave"))).Message);
        var fault = await Assert.ThrowsAsync<InvalidOperationException>(() => kept.WriteSoon(Path.Combine(root, "hidden-soon.vsave")));
        Assert.Contains(typeof(Hidden).FullName!, fault.Message);
        Assert.False(File.Exists(Path.Combine(root, "hidden-soon.vsave")));
    }

    [System.Runtime.CompilerServices.InlineArray(3)]
    struct Three { int first; }

    struct WithRun { public Three Run; public float Far; }

    [Fact]
    public void A_value_with_a_fixed_run_of_values_is_kept_as_a_list_and_reads_back_to_the_same_bytes()
    {
        var v = new WithRun { Far = float.PositiveInfinity };
        v.Run[0] = 4; v.Run[1] = -1; v.Run[2] = 9;
        var node = KeptJson.Node(v);
        Assert.Equal("[4,-1,9]", node["Run"]!.ToJsonString());
        var back = KeptJson.Value<WithRun>(node);
        Assert.Equal([4, -1, 9], new[] { back.Run[0], back.Run[1], back.Run[2] });
        Assert.True(float.IsPositiveInfinity(back.Far));
        Assert.Throws<System.Text.Json.JsonException>(() => KeptJson.Value<WithRun>(System.Text.Json.Nodes.JsonNode.Parse("{ \"Run\": [1, 2, 3, 4] }")));
    }

    struct Odd { public float A, B, C, D, E; public double F, G; public System.Numerics.Vector2 V; }

    [Fact]
    public void A_not_a_number_is_kept_with_its_own_bits_and_the_infinities_and_a_negative_zero_by_their_own()
    {
        // A NaN's sign turned by a negation or a mirroring (its bits not .NET's own) is part of the world's digest: kept exactly.
        float turned = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(float.NaN) ^ int.MinValue);   // the sign turned
        Assert.NotEqual(BitConverter.SingleToInt32Bits(float.NaN), BitConverter.SingleToInt32Bits(turned));
        var v = new Odd { A = float.NaN, B = turned, C = float.NegativeInfinity, D = -0f, E = 0.1f, F = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(double.NaN) ^ long.MinValue), G = double.NaN, V = new(turned, 2.5f) };
        var node = KeptJson.Node(v);
        Assert.Equal("\"NaN\"", node["A"]!.ToJsonString());
        Assert.StartsWith("\"NaN:", node["B"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal("\"-Infinity\"", node["C"]!.ToJsonString());
        var back = KeptJson.Value<Odd>(node);
        Assert.True(System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<Odd>(in back))
            .SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<Odd>(in v))));
        // A save written before reads as it did: a NaN by name, the infinities by name.
        var old = KeptJson.Value<Odd>(System.Text.Json.Nodes.JsonNode.Parse("{ \"A\": \"NaN\", \"C\": \"Infinity\", \"E\": 1.5 }"));
        Assert.True(float.IsNaN(old.A) && float.IsPositiveInfinity(old.C) && old.E == 1.5f);
    }
}
