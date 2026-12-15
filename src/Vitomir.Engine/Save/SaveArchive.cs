// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The file on disk. Decided: **one file, which is a zip of readable parts** — exactly
// what a `.nob` already is — so the player sees one save and anyone can open it with any zip tool:
//
//   platform.jsonc                           the platform's manifest (2.0): the game, its modules, the sections
//   sections/classic/save.jsonc              what the load list shows, and what the game was played under
//   sections/classic/chronicle.jsonc         where the story is
//   sections/classic/session.jsonc           the purse, the quests, the shops
//   sections/classic/party.jsonc             who travels with the player
//   sections/classic/world/<location>.jsonc  every place the game still remembers, one each
//   sections/classic/modules/<id>.jsonc      a player module's own block (1.2.0, the module SDK), when its code keeps one
//
// Since 2.0 the game's parts are its section of a platform save (Q278 (a)), as every module's: each part a section of the
// Classic module's (`classic:save`, `classic:world:<location>` …), listed in the manifest, and the save checked against the game's
// modules before it is read. 1.0 to 1.2 wrote the same parts at the top of the file, with no manifest; those still read as they were.
//
// `WritePlain` writes the same parts as a loose folder, for development and for anyone who would
// rather edit files than an archive; `Read` takes either.
//
// The file itself (the zip, written crash-safe, the previous version kept, the loose folder) is the platform's save
// container (`Vitomir.Formats.Saves.SaveContainer`); what is in it is the Classic game's, as here.
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Vitomir.Engine.World;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Engine.Save;

public static class SaveArchive
{
    /// <summary>
    /// This format's version. Every version ever written stays readable. 2: one GUID counter
    /// for the whole game (`SessionSave.ThingCounter`) and every thing's GUID unique across places;
    /// a format-1 save is converted as it is read (<see cref="SaveGuids.Convert"/>).
    /// </summary>
    public const int FormatVersion = 2;

    /// <summary>A save file's extension.</summary>
    public const string Extension = ".vsave";

    public const string HeaderPart = "save.jsonc", ChroniclePart = "chronicle.jsonc", SessionPart = "session.jsonc",
                        PartyPart = "party.jsonc", WorldFolder = "world/", ModulesFolder = "modules/";

    /// <summary>The Classic module's id: the owner of the save's sections.</summary>
    public const string Owner = "classic";

    /// <summary>The folder of the game's parts in a save of 2.0's layout: its section's.</summary>
    public const string SectionFolder = SaveManifest.SectionsFolder + Owner + "/";

    /// <summary>The name the Classic game's time goes by in a manifest it writes itself: 1.1's, each frame stepped by its wall time.</summary>
    public const string TimeName = "frame";

    /// <summary>
    /// The section a part is: <c>classic:</c> and the part's name without <c>.jsonc</c>, a <c>:</c> for each folder
    /// (<c>world/vienna.jsonc</c> is <c>classic:world:vienna</c>).
    /// </summary>
    public static string SectionOf(string part) => Owner + ":" + part[..^".jsonc".Length].Replace('/', ':');

    /// <summary>Where a part is in the file: its section's part (<c>sections/classic/world/vienna.jsonc</c>).</summary>
    public static string InFile(string part) => SaveManifest.PartOf(SectionOf(part));

    // ---- writing -------------------------------------------------------------------------------

    /// <summary>
    /// Returns every part's name and text, in the order they go into the archive; without comments when
    /// <paramref name="strict"/> (or `--save-strict-json`, <see cref="Jsonc.Strict"/>) says so.
    /// </summary>
    public static List<(string Name, string Text)> Parts(SaveGame game, bool? strict = null)
    {
        var parts = new List<(string, string)>
        {
            (HeaderPart, Jsonc.Write(game.Header,
                "Vitomir save. One zip of readable parts; this one is what the load list shows.\n" +
                "'profile', 'rules' and 'mods' say what the game was played under: 'rules' names the switches that change the\n" +
                "game's rules and were on. 'notes' is yours: the game keeps it word for word.\n" +
                "Comments in these files are written by the game and rewritten every save.", strict: strict)),
        };
        if (game.Chronicle is { } c)
            parts.Add((ChroniclePart, Jsonc.Write(c,
                "The chronicle: where the story is. 'flags' are the chronicle flags that are set, by number;\n" +
                "'locations' is every location with its scene and its exits as the story has left them;\n" +
                "an exit with no 'to' leads nowhere.", strict: strict)));
        parts.Add((SessionPart, Jsonc.Write(game.Session,
            "What belongs to no one place: the party's gold, the quest log, the shops.\n" +
            "A shop does not keep its .nbs file name - 1.1 does not either - so the first visit after a load restocks it.", strict: strict)));
        parts.Add((PartyPart, Jsonc.Write(game.Party,
            "The party, leader first. Each member carries everything it has on it.", ThingNote, strict)));
        foreach (var (name, place) in game.World.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
            parts.Add((WorldFolder + name + ".jsonc", Jsonc.Write(place,
                $"{name}: the level {place.Level}" + (place.Scene.Length > 0 ? $" with the scene {place.Scene}" : "") + ", as it was left.\n" +
                "A thing is filed under the scene and index that placed it (SCENE#12) or, if it was made while the game ran,\n" +
                "the place and the count (PLACE~3). A placed thing that is neither here nor in anybody's pack is gone.",
                ThingNote, strict)));
        foreach (var (id, block) in game.Modules.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            parts.Add((ModulesFolder + id + ".jsonc", Jsonc.Write(block,
                $"The player module {id}'s own block: what its code keeps in a save ('version' is its own format's, 'module' its version then).\n" +
                "The game keeps it as the module wrote it, and gives it back to the module's code when this save is loaded.", strict: strict)));
        return parts;
    }

    /// <summary>
    /// The file's parts: the platform's manifest first (the game, its modules with their versions and hashes, the time, and a
    /// section for each of the game's parts, at this format's version), then each part as its section. The manifest is begun by the
    /// game's saves (<see cref="PlatformDoor.Saves"/>); a tool's run or a test's has none, and writes the Classic game's own. Its
    /// moment is the header's.
    /// </summary>
    public static List<(string Name, string Text)> Packed(SaveGame game, bool? strict = null)
    {
        var parts = Parts(game, strict);
        var manifest = PlatformDoor.Saves?.NewManifest() ?? new SaveManifest { Game = Owner, Platform = PlatformApi.Version.ToString() };
        if (manifest.Time.Length == 0) manifest.Time = TimeName;
        manifest.Saved = game.Header.Saved;
        manifest.Sections = [.. parts.Select(p => new SaveSectionInfo(SectionOf(p.Name), Owner, FormatVersion, Optional: false))];
        var packed = new List<(string, string)>(parts.Count + 1) { (SaveManifest.Part, manifest.Write()) };
        packed.AddRange(parts.Select(p => (InFile(p.Name), p.Text)));
        return packed;
    }

    /// <summary>The previous version of a slot, kept beside it when it is saved over (<see cref="Write"/>).</summary>
    public static string PreviousOf(string path) => path + ".previous";

    /// <summary>
    /// Writes a save as one zip, <b>crash-safe</b> (Vitomir's own): the new file is written beside the
    /// slot, forced to the disk and read back whole before anything is replaced, so a crash or a power
    /// cut part-way leaves the slot as it was; and the version it replaces is kept as
    /// <see cref="PreviousOf"/> — one bad save (a party saved dead, a save over the wrong slot) never
    /// costs a play-through. The load list does not show the previous versions; renaming one to the
    /// slot's own name brings it back.
    /// </summary>
    public static void Write(SaveGame game, string path) =>
        Vitomir.Formats.Saves.SaveContainer.Write(path, Packed(game), check: written => Read(written));   // the platform's container: the slot replaced only once it reads back whole

    /// <summary>Writes the parts as a loose folder — the development form (<c>--save-plain</c>).</summary>
    public static void WritePlain(SaveGame game, string folder) => Vitomir.Formats.Saves.SaveContainer.WritePlain(folder, Packed(game));

    // ---- reading -------------------------------------------------------------------------------

    /// <summary>Reads a save, a zip or a loose folder, leniently: comments and trailing commas are fine.</summary>
    public static SaveGame Read(string path) => FromFile(Vitomir.Formats.Saves.SaveContainer.Read(path));

    /// <summary>
    /// A save from its file's parts. 2.0's layout (a manifest) is <b>checked against the game first</b>, as every platform save is
    /// (the game, its modules, its sections; <see cref="ISaves.Check"/>), and refused with every reason, as a save the game cannot
    /// read is (an <see cref="InvalidDataException"/>, the platform's <see cref="SaveRefusedException"/> inside it), then read from
    /// its section; a tool's run or a test's has no game's saves and checks nothing. 1.0 to 1.2's layout (the parts at the top, no
    /// manifest) reads as it did.
    /// </summary>
    public static SaveGame FromFile(IReadOnlyDictionary<string, string> texts) => FromFile(texts, PlatformDoor.Saves);

    /// <summary>A save from its file's parts, checked against <paramref name="saves"/> (none: nothing checked).</summary>
    public static SaveGame FromFile(IReadOnlyDictionary<string, string> texts, ISaves? saves)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (!texts.TryGetValue(SaveManifest.Part, out var m))
            return FromParts(n => texts.GetValueOrDefault(n), texts.Keys);
        var manifest = SaveManifest.Read(m);
        if (saves?.Check(manifest, new HashSet<string>(texts.Keys, StringComparer.OrdinalIgnoreCase)) is { Loads: false } check)
        {
            var refused = new SaveRefusedException(check.Reasons);
            throw new InvalidDataException(refused.Message, refused);
        }
        var own = texts.Where(kv => kv.Key.StartsWith(SectionFolder, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Key[SectionFolder.Length..], kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        return FromParts(n => own.GetValueOrDefault(n), own.Keys);
    }

    /// <summary>Just the header — what a load list needs, without reading the world — in either layout.</summary>
    public static SaveHeader ReadHeader(string path) =>
        Jsonc.Read<SaveHeader>(Vitomir.Formats.Saves.SaveContainer.ReadPart(path, InFile(HeaderPart))
                               ?? Vitomir.Formats.Saves.SaveContainer.ReadPart(path, HeaderPart)
                               ?? throw new InvalidDataException($"{path} has no {HeaderPart}"));

    static SaveGame FromParts(Func<string, string?> part, IEnumerable<string> names)
    {
        var header = part(HeaderPart) is { } h ? Jsonc.Read<SaveHeader>(h)
            : throw new InvalidDataException($"a save needs a {HeaderPart}");
        if (header.Format > FormatVersion)
            throw new InvalidDataException($"this save is format {header.Format}; this build reads up to {FormatVersion}");
        var game = new SaveGame
        {
            Header = header,
            Chronicle = part(ChroniclePart) is { } c ? Jsonc.Read<ChronicleSave>(c) : null,
            Session = part(SessionPart) is { } s ? Jsonc.Read<SessionSave>(s) : new(),
            Party = part(PartyPart) is { } p ? Jsonc.Read<PartySave>(p) : new(),
        };
        foreach (var name in names)
        {
            if (!name.StartsWith(WorldFolder, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".jsonc", StringComparison.OrdinalIgnoreCase)) continue;
            string location = name[WorldFolder.Length..^".jsonc".Length];
            if (part(name) is { } w) game.World[location] = Jsonc.Read<LocationSave>(w);
        }
        foreach (var name in names)
        {
            if (!name.StartsWith(ModulesFolder, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".jsonc", StringComparison.OrdinalIgnoreCase)) continue;
            string id = name[ModulesFolder.Length..^".jsonc".Length];
            if (part(name) is { } m) game.Modules[id] = Jsonc.Read<ModuleSave>(m);
        }
        SaveGuids.Convert(game);                                        // a format-1 save's per-place GUIDs
        return game;
    }

    // ---- the comments --------------------------------------------------------------------------

    /// <summary>
    /// A line above each thing saying what it is, and the names of the bits beside a flags word —
    /// which is where a hand edit is most likely to go wrong.
    /// </summary>
    static Jsonc.Note ThingNote(string path, JsonNode? node)
    {
        string[] segs = path.Split('/');
        string last = segs[^1];
        // A thing's own record: under "things", "inventory" or the party's "members".
        if (node is JsonObject obj && segs.Length >= 2 && segs[^2] is "things" or "inventory" or "members")
            return new Jsonc.Note(Above: Describe(obj));
        if (node is JsonValue v && v.TryGetValue(out uint bits) && bits != 0)
        {
            string parent = segs.Length >= 2 ? segs[^2] : "";
            if (last == "flags" && parent == "actor") return new Jsonc.Note(Beside: Names(ActorFlags, bits));
            if (last == "flags2" && parent == "actor") return new Jsonc.Note(Beside: Names(ActorFlags2, bits));
            if (last == "flags" && parent is not "item" and not "actor" && segs.Length >= 3 && segs[^3] is "things" or "inventory" or "members")
                return new Jsonc.Note(Beside: Names(ThingFlags, bits));
            if (last == "renderFlags") return new Jsonc.Note(Beside: Names(RenderFlags, bits));
        }
        return Jsonc.Note.None;
    }

    static string Describe(JsonObject t)
    {
        string template = t["template"]?.GetValue<string>() ?? "?";
        if (t["actor"] is JsonObject a)
        {
            string name = a["name"]?.GetValue<string>() ?? "";
            float hp = a["health"]?.GetValue<float>() ?? 0f, of = a["maxHealth"]?.GetValue<float>() ?? 0f;
            return $"{template}{(name.Length > 0 && !name.Equals(template, StringComparison.OrdinalIgnoreCase) ? $" \"{name}\"" : "")}, {hp:0.#}/{of:0.#} health";
        }
        if (t["item"] is JsonObject i)
        {
            int amount = i["amount"]?.GetValue<int>() ?? 0;
            return amount > 1 ? $"{template} x{amount}" : template;
        }
        return template;
    }

    static readonly (string Name, uint Bit)[] ThingFlags = Bits(typeof(WorldThing.Flag));
    static readonly (string Name, uint Bit)[] ActorFlags = Bits(typeof(Actor.Flag));
    static readonly (string Name, uint Bit)[] ActorFlags2 = Bits(typeof(Actor.Flag2));
    static readonly (string Name, uint Bit)[] RenderFlags =
        [("HALO", 0x1), ("DONTRENDER", 0x2), ("DROPSHADOW", 0x4), ("FULLSHADOW", 0x8), ("FLUOROHALO", 0x10),
         ("TWINKLE", 0x20), ("SORTRENDER", 0x40), ("REFLECTIONONLY", 0x80), ("RECREATE", 0x100)];

    static (string, uint)[] Bits(Type holder) =>
        [.. holder.GetFields(BindingFlags.Public | BindingFlags.Static)
                  .Where(f => f.IsLiteral && f.FieldType == typeof(uint))
                  .Select(f => (f.Name.ToUpperInvariant(), (uint)f.GetRawConstantValue()!))
                  .Where(p => p.Item2 != 0 && (p.Item2 & (p.Item2 - 1)) == 0)];

    static string Names((string Name, uint Bit)[] table, uint bits)
    {
        var names = new List<string>();
        uint rest = bits;
        foreach (var (name, bit) in table)
            if ((bits & bit) != 0 && (rest & bit) != 0) { names.Add(name); rest &= ~bit; }
        if (rest != 0) names.Add($"0x{rest:x}");
        return string.Join(" | ", names);
    }
}
