// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json;
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Saves;

/// <summary>A module a save was played with: its id, its version and the hash of its rules (what must match to load it as it was saved).</summary>
/// <param name="Id">The module's id.</param>
/// <param name="Version">Its version.</param>
/// <param name="Hash">The hash of its rules.</param>
public sealed record SaveModule(string Id, string Version, string Hash);

/// <summary>
/// Where a game in the platform's world was played and for how long (the save's optional <c>platform:played</c> section): the
/// level's name, the ticks and the seconds played, so a list of saves can show them without reading the game.
/// </summary>
[Preview]
public sealed record SavePlayed(string Place, long Ticks, double Seconds)
{
    /// <summary>The section's name.</summary>
    public const string SectionName = "platform:played";
}

/// <summary>A section in a save: its name (<c>&lt;module&gt;:&lt;part&gt;</c>), its owner, its format version, and whether the game can load without it.</summary>
/// <param name="Name">Its name, <c>&lt;module&gt;:&lt;part&gt;</c>.</param>
/// <param name="Owner">The module that owns it.</param>
/// <param name="Version">Its format version.</param>
/// <param name="Optional">Whether the game can load without it.</param>
public sealed record SaveSectionInfo(string Name, string Owner, int Version, bool Optional);

/// <summary>
/// A save's description of itself (its <c>platform.jsonc</c>): the game, the platform that wrote it, the modules it was played
/// with, the time policy, and every section it holds. Loading reads this first and checks it against the game before reading
/// any section.
/// </summary>
public sealed class SaveManifest
{
    /// <summary>The format of this header.</summary>
    public int Format { get; set; } = 1;

    /// <summary>The game's id (as in the game list).</summary>
    public string Game { get; set; } = "";

    /// <summary>The version of the platform API that wrote it.</summary>
    public string Platform { get; set; } = "";

    /// <summary>The time policy's name (<see cref="Core.ITimePolicy.Name"/>).</summary>
    public string Time { get; set; } = "";

    /// <summary>When it was written, in the machine's local time (ISO 8601).</summary>
    public string Saved { get; set; } = "";

    /// <summary>The modules the save was played with, each with its version and its hash (<see cref="SaveModule"/>), in load order.</summary>
    public List<SaveModule> Modules { get; set; } = [];

    /// <summary>The save's sections, each with its owner and version.</summary>
    public List<SaveSectionInfo> Sections { get; set; } = [];

    /// <summary>The manifest's part in a save, written first.</summary>
    public const string Part = "platform.jsonc";

    /// <summary>The folder that holds every section's part.</summary>
    public const string SectionsFolder = "sections/";

    /// <summary>
    /// Returns the part a section is stored in: <c>sections/&lt;module&gt;/&lt;part&gt;.jsonc</c>, with each further <c>:</c> in its
    /// name becoming a folder (<c>classic:world:vienna</c> is <c>sections/classic/world/vienna.jsonc</c>).
    /// </summary>
    public static string PartOf(string section) => SectionsFolder + section.Replace(':', '/') + ".jsonc";

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Returns the manifest as its part's text.</summary>
    public string Write() => JsonSerializer.Serialize(this, Json);

    /// <summary>Reads a manifest from its part's text.</summary>
    public static SaveManifest Read(string text) =>
        JsonSerializer.Deserialize<SaveManifest>(text, Json) ?? throw new InvalidDataException($"{Part} is empty");
}

/// <summary>The result of checking a save: the reasons it is refused (none means it loads) and notes a player may want.</summary>
/// <param name="Reasons">The reasons the save is refused; none means it loads.</param>
/// <param name="Notes">Notes a player may want (for example, a module at a different version).</param>
public sealed record SaveCheck(IReadOnlyList<string> Reasons, IReadOnlyList<string> Notes)
{
    /// <summary>Whether the save loads.</summary>
    public bool Loads => Reasons.Count == 0;
}

/// <summary>
/// A module's part of a save: its own name (<c>&lt;module id&gt;:&lt;part&gt;</c>, never shared with another module), its format
/// <see cref="Version"/>, and the pair of methods that write its state as JSON and read it back. A save from an older version is
/// passed to <see cref="Load"/> with its version so the module can upgrade it; a save from a newer version is refused.
/// </summary>
public interface ISaveSection
{
    /// <summary><c>&lt;module id&gt;:&lt;part&gt;</c>.</summary>
    string Name { get; }

    /// <summary>The format this build writes.</summary>
    int Version { get; }

    /// <summary>Whether a game without this section's module can still load the save (the section is then kept unchanged and written back).</summary>
    bool Optional { get; }

    /// <summary>Returns the section's state as JSON.</summary>
    string Save();

    /// <summary>Reads back what <see cref="Save"/> wrote, at <paramref name="version"/> (this build's or older).</summary>
    void Load(string json, int version);
}

/// <summary>
/// The platform's saves (a service, requested at the services door): modules register their sections, and the program writes and
/// reads the container (one file, a zip of readable parts: the manifest, then each section). Loading first checks the save's
/// modules and sections against the game's, and refuses with the reasons rather than load half a game.
/// </summary>
public interface ISaves
{
    /// <summary>Adds a section; a second section with the same name is refused, naming both owners.</summary>
    void Register(ISaveSection section);

    /// <summary>The sections registered, in order.</summary>
    IReadOnlyList<ISaveSection> Sections { get; }

    /// <summary>
    /// Returns the manifest this game would write now: the game, the platform's version, the time policy, the time and the game's
    /// modules, with the sections left for the writer to list (for a game that writes its own save file, like the Classic game).
    /// </summary>
    SaveManifest NewManifest();

    /// <summary>
    /// Checks a save against this game before any of it is read, as every save is: the game, every module it was played with (a
    /// module the game lacks refuses it unless all that module's sections are optional), and every section's part present with a
    /// version no newer than the section this game has registered under that name. <paramref name="parts"/> are the save's part names.
    /// </summary>
    SaveCheck Check(SaveManifest manifest, IReadOnlyCollection<string> parts);

    /// <summary>
    /// Adds <paramref name="section"/>, or replaces the section with the same name. This is for a game's own sections, recreated with
    /// each world it builds from the same loaded game (the arena's next bout), where <see cref="Register"/> would refuse a second.
    /// </summary>
    [Preview]
    void Replace(ISaveSection section);

    /// <summary>
    /// Sets the world that every save holds from now on: its own section (<c>platform:world</c>: its tick, its entities, its random
    /// streams, its time policy's state, every store, the platform's own services), replacing the previous world's, and its time
    /// policy's name in the manifest. Loaded into a world rebuilt the same way by its modules, it continues as the saved one would have.
    /// </summary>
    [Preview]
    void KeepWorld(World world);

    /// <summary>
    /// Writes the whole save to <paramref name="path"/>, crash-safe: the manifest, then every section. Call between a world's steps.
    /// A world holding state that no save covers is refused (<see cref="InvalidOperationException"/>, naming it).
    /// </summary>
    [Preview]
    void Write(string path);

    /// <summary>
    /// Writes the whole save to <paramref name="path"/> as <see cref="Write"/> does, its state taken now (call between a world's steps)
    /// and its file written on a worker (Vitomir's own): returns once the state is taken, with the writing's task, which holds the
    /// file's fault, if any. Saves written so are written one after another, in the order asked. A world holding state that no save
    /// covers is refused at once, as by <see cref="Write"/>, but for a component that doesn't read back from its public fields: the world's
    /// own state may be copied now and made into text on the worker, so that fault can be the task's (an <see cref="InvalidOperationException"/>,
    /// naming it). Unless a set of saves writes on a worker, the file is written before it returns.
    /// </summary>
    [Preview]
    Task WriteSoon(string path)
    {
        Write(path);
        return Task.CompletedTask;
    }

    /// <summary>
    /// How long each section took to give its state at the last save (Vitomir's own, for the save's line), in milliseconds by section; null
    /// when the saves keep no such account.
    /// </summary>
    [Preview]
    IReadOnlyDictionary<string, double>? LastStateTimes => null;

    /// <summary>
    /// Reads a save back: the one at <paramref name="path"/> is checked against this game in full (<see cref="Check"/>) and, only if
    /// nothing refuses it (<see cref="SaveRefusedException"/>, with every reason), every section is read back. Returns the notes a
    /// player may want (a module at a different version, an optional section kept for a module this game lacks).
    /// </summary>
    [Preview]
    IReadOnlyList<string> Read(string path);
}

/// <summary>A save the game can't load as it is, with every reason why.</summary>
[Preview]
public sealed class SaveRefusedException(IReadOnlyList<string> reasons)
    : Exception("this save cannot be loaded: " + string.Join("; ", reasons))
{
    public IReadOnlyList<string> Reasons { get; } = reasons;
}
