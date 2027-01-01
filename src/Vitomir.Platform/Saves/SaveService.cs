// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Text;
using Vitomir.Formats.Saves;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Saves;

/// <summary>
/// The platform's saves (<see cref="ISaves"/>): the sections modules registered, written into the container after the manifest
/// (<c>platform.jsonc</c>, then <c>sections/&lt;module&gt;/&lt;part&gt;.jsonc</c>), and read back only once the whole save has been checked
/// against the game: its game, every module it was played with (a module the game lacks refuses the load, unless all its sections are
/// optional, in which case they are kept untouched and written back), and every section's version (one newer than this build writes refuses
/// it). A section the save lacks is left as the game started it.
/// </summary>
public sealed class SaveService : ISaves
{
    /// <summary>The manifest's part name.</summary>
    public const string ManifestPart = SaveManifest.Part;

    /// <summary>The folder for the sections' parts.</summary>
    public const string SectionsFolder = SaveManifest.SectionsFolder;

    readonly List<ISaveSection> sections = [];
    readonly Dictionary<string, (SaveSectionInfo Info, string Text)> kept = new(StringComparer.Ordinal);

    public SaveService(string game) => Game = game;

    /// <summary>The game's id, which a save must have been played in.</summary>
    public string Game { get; }

    /// <summary>The game's modules, as a save records them (the loader sets them once the modules are loaded).</summary>
    public IReadOnlyList<SaveModule> Modules { get; set; } = [];

    /// <summary>The time policy's name, for the manifest.</summary>
    public Func<string> TimeName { get; set; } = () => "";

    public IReadOnlyList<ISaveSection> Sections => sections;

    public void Register(ISaveSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        int colon = section.Name.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0 || colon == section.Name.Length - 1 || section.Name.IndexOfAny(['/', '\\']) >= 0)
            throw new ArgumentException($"a save section is named <module>:<part>, not {section.Name}", nameof(section));
        if (sections.FirstOrDefault(s => s.Name == section.Name) is { } other)
            throw new InvalidOperationException($"two save sections named {section.Name} ({other.GetType().Name} and {section.GetType().Name})");
        sections.Add(section);
    }

    /// <summary>
    /// Adds <paramref name="section"/>, or puts it in place of the section with the same name: for the program's own sections, made again with
    /// each world it builds from the same loaded game (the arena's next bout), where a module's would be refused.
    /// </summary>
    public void Replace(ISaveSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        int at = sections.FindIndex(s => s.Name == section.Name);
        if (at < 0) Register(section);
        else sections[at] = section;
    }

    public void KeepWorld(Core.World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        Replace(new WorldSection(world));
        TimeName = () => world.Time.Name;
    }

    static string Owner(string name) => name[..name.IndexOf(':', StringComparison.Ordinal)];

    static string PartOf(string name) => SaveManifest.PartOf(name);

    /// <summary>Returns the manifest and every section, as the container's parts: what <see cref="Write"/> writes.</summary>
    public List<(string Name, string Text)> Parts() => Made(Taken(textNow: true));

    /// <summary>
    /// The manifest and every section's state, taken now: each a function giving its text. With <paramref name="textNow"/> false, the
    /// world's own section is only copied (<see cref="WorldSection.Taken"/>) and made into text when its function is called, on any
    /// thread; every other section gives its text at once. Each section's time to give its state is kept (<see cref="LastStateTimes"/>).
    /// </summary>
    List<(string Name, Func<string> Text)> Taken(bool textNow)
    {
        var manifest = NewManifest();
        var parts = new List<(string, Func<string>)>();
        var times = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var s in sections)
        {
            manifest.Sections.Add(new SaveSectionInfo(s.Name, Owner(s.Name), s.Version, s.Optional));
            long begun = System.Diagnostics.Stopwatch.GetTimestamp();
            parts.Add((PartOf(s.Name), s is WorldSection w && !textNow ? w.Taken() : Now(s.Save())));
            times[s.Name] = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
        }
        LastStateTimes = times;
        foreach (var (name, (info, text)) in kept.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            manifest.Sections.Add(info);
            parts.Add((PartOf(name), Now(text)));
            if (!manifest.Modules.Any(m => m.Id == info.Owner)) manifest.Modules.Add(new SaveModule(info.Owner, "", ""));
        }
        parts.Insert(0, (ManifestPart, Now(manifest.Write())));
        return parts;
    }

    static Func<string> Now(string text) => () => text;

    static List<(string Name, string Text)> Made(List<(string Name, Func<string> Text)> taken) => [.. taken.Select(p => (p.Name, p.Text()))];

    public SaveManifest NewManifest() => new()
    {
        Game = Game,
        Platform = PlatformApi.Version.ToString(),
        Time = TimeName(),
        Saved = DateTime.Now.ToString("s", CultureInfo.InvariantCulture),
        Modules = [.. Modules],
    };

    public SaveCheck Check(SaveManifest manifest, IReadOnlyCollection<string> parts)
    {
        var (reasons, notes, _) = Checked(manifest, parts);
        return new SaveCheck(reasons, notes);
    }

    (List<string> Reasons, List<string> Notes, List<SaveSectionInfo> Keep) Checked(SaveManifest manifest, IReadOnlyCollection<string> parts)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(parts);
        var reasons = new List<string>();
        var notes = new List<string>();
        if (manifest.Game != Game) reasons.Add($"it is a save of the game {manifest.Game}, not {Game}");
        var keep = new List<SaveSectionInfo>();
        foreach (var module in manifest.Modules)
        {
            var mine = Modules.FirstOrDefault(x => x.Id == module.Id);
            if (mine is not null)
            {
                if (mine.Version != module.Version) notes.Add($"the module {module.Id} was {module.Version} when it was saved, {mine.Version} now");
                continue;
            }
            var its = manifest.Sections.Where(s => s.Owner == module.Id).ToList();
            if (its.All(s => s.Optional))
            {
                keep.AddRange(its);
                if (its.Count > 0) notes.Add($"the module {module.Id} is not in this game; its part of the save is kept as it was");
            }
            else reasons.Add($"it was played with the module {module.Id} {module.Version}, which this game does not have");
        }
        foreach (var info in manifest.Sections)
        {
            if (!parts.Contains(PartOf(info.Name))) { reasons.Add($"its section {info.Name} is missing"); continue; }
            if (sections.FirstOrDefault(s => s.Name == info.Name) is { } s && info.Version > s.Version)
                reasons.Add($"its section {info.Name} is version {info.Version}; this build reads up to {s.Version}");
        }
        return (reasons, notes, keep);
    }

    /// <summary>Writes the save, crash-safe (<see cref="SaveContainer.Write"/>).</summary>
    public void Write(string path) => SaveContainer.Write(path, Parts());

    readonly object writing = new();
    Task lastWrite = Task.CompletedTask;

    /// <summary>How long each section took to give its state at the last save (<see cref="Parts"/>), ms by section.</summary>
    public IReadOnlyDictionary<string, double>? LastStateTimes { get; private set; }

    public Task WriteSoon(string path)
    {
        // The state, now, between the world's steps: every section's text but the world's, which is copied and made into text on the
        // worker with the file.
        var taken = Taken(textNow: false);
        lock (writing)
            return lastWrite = lastWrite.ContinueWith(_ => SaveContainer.Write(path, Made(taken)), CancellationToken.None,
                                                      TaskContinuationOptions.DenyChildAttach, TaskScheduler.Default);
    }

    /// <summary>Reads a save's manifest alone.</summary>
    public static SaveManifest ReadManifest(string path) =>
        SaveContainer.ReadPart(path, ManifestPart) is { } text ? SaveManifest.Read(text)
            : throw new InvalidDataException($"{path} has no {ManifestPart}: not a save of the platform's");

    /// <summary>
    /// Checks a save against the game and, only if nothing refuses it, reads every section back. Returns the notes a player may want (a module
    /// of another version, or an optional section kept for a module this game lacks).
    /// </summary>
    public IReadOnlyList<string> Read(string path) => Read(SaveContainer.Read(path));

    /// <summary>
    /// The same, from a save's parts held in memory (<see cref="Parts"/>, such as a network game's state from its host): checked against the
    /// whole game, then every section read back.
    /// </summary>
    public IReadOnlyList<string> Read(IReadOnlyDictionary<string, string> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var manifest = parts.TryGetValue(ManifestPart, out var m) ? SaveManifest.Read(m)
            : throw new SaveRefusedException([$"it has no {ManifestPart}: not a save of the platform's"]);
        var (reasons, notes, keep) = Checked(manifest, new HashSet<string>(parts.Keys, StringComparer.OrdinalIgnoreCase));
        if (reasons.Count > 0) throw new SaveRefusedException(reasons);

        kept.Clear();
        foreach (var info in keep) kept[info.Name] = (info, parts[PartOf(info.Name)]);
        foreach (var s in sections)
            if (manifest.Sections.FirstOrDefault(i => i.Name == s.Name) is { } info) s.Load(parts[PartOf(s.Name)], info.Version);
        return notes;
    }
}
