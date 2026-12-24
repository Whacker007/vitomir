// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using System.Text.Json;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Text;

namespace Vitomir.Platform.Interface;

/// <summary>
/// The screens of a game's modules (the API's <see cref="IScreens"/>, which the program offers at the services door,
/// <see cref="Offer"/>): every module's <c>Interface/screens/*.json</c>, read through the game's assets, so a screen another module
/// overrides is read from the overriding module's file. The modules open screens, keep their data and receive their actions. The
/// program draws the open screens bottom to top (<see cref="Draw"/>) and gives the pointer and the keys to the one that takes them
/// (<see cref="Input"/>): the top modal screen, or else the top screen. The order is by layer (<see cref="ScreenLayer"/>), then the
/// order they were opened in. Fired actions are passed to <see cref="Acted"/> when the program calls <see cref="Dispatch"/> (after
/// the frame's input, before the world's ticks).
/// </summary>
public sealed class ScreenService : IScreensOver
{
    /// <summary>The folder of a module's asset ids that holds its screens (<c>Interface/screens/</c>).</summary>
    public const string Folder = "screens";

    readonly AssetRegistry assets;
    readonly ScreenLoader loader;
    readonly List<Shown> opened = [];
    readonly IStrings? strings;

    public ScreenService(AssetRegistry assets, IStrings? strings = null, Action<string>? say = null)
    {
        this.assets = assets;
        this.strings = strings;
        loader = new ScreenLoader(say) { Words = strings is null ? null : strings.Find };
    }

    /// <summary>The id of one of the program's own screens (<c>platform:screens/pause</c>), which a module may override.</summary>
    public static AssetId Platform(string name) => AssetId.Of(ModuleChecker.PlatformNamespace, Folder + "/" + name);

    /// <summary>
    /// Returns a loader for the program's own screens (its pause menu and Controls page). A screen a module overrides is read from the
    /// overriding module's file (<c>Overrides/platform/screens/&lt;name&gt;.json</c>), and the rest are the program's. Words come from
    /// the strings, and a game's rows are set in (as a part) from its module's screen files.
    /// </summary>
    public ScreenLoader Loader(Action<string>? say = null) => new(say)
    {
        Words = strings is null ? null : strings.Find,
        Replacement = name => Replaced(name) is { } source ? (Encoding.UTF8.GetString(assets.Read(source.Id)), $"{source.Id} from module {source.Module}") : null,
        ModuleScreen = id => id.Module != ModuleChecker.PlatformNamespace && Has(id) ? Text(id) : null,   // a game's rows set into the program's page
    };

    /// <summary>Returns where a module's override of the program's own screen <paramref name="name"/> is, or null when none overrides it.</summary>
    AssetSource? Replaced(string name) =>
        assets.TryResolve(Platform(name), out var source) && source.File is not null ? source : null;

    /// <summary>
    /// Returns the hook the program gives the module loader (<see cref="ModuleLoadOptions.MoreServices"/>): it reads and checks the
    /// screens, takes their words from the strings at the services door, and offers them as <see cref="IScreens"/>.
    /// </summary>
    public static Action<ServiceSet, AssetRegistry, List<string>> Offer(Action<string>? say = null) => (set, assets, problems) =>
    {
        var screens = new ScreenService(assets, set.Find<IStrings>(), say);
        screens.Check(problems);
        set.Add<IScreens>(screens).Add<IScreensOver>(screens);
    };

    /// <summary>The program's own screens (<c>platform:screens/...</c>), then every module's, in load order and then by id.</summary>
    public IReadOnlyList<AssetId> Ids =>
        [.. ScreenLoader.EmbeddedNames.Select(Platform), .. assets.Modules.SelectMany(m => assets.List(m.Id, Folder)).Where(IsScreenFile)];

    /// <summary>The problems reported in the files read: unknown pieces and fields, and missing words (reported, not refused).</summary>
    public IReadOnlyList<string> Problems => loader.Problems;

    /// <summary>
    /// Reads every screen once. A file that isn't a JSON object is a problem that refuses the game (added to
    /// <paramref name="problems"/>); anything wrong inside one (an unknown piece, a misspelled field, words not found) is only reported.
    /// </summary>
    /// <summary>
    /// The pieces of the program's screens that a restyled screen may leave out: buttons added after modules restyled the screens,
    /// which the program uses only when they are there (the pause menu's Graphics button, added in 2.0, and its Display button, in 2.0.1).
    /// </summary>
    static readonly Dictionary<string, string[]> Optional = new(StringComparer.Ordinal) { ["pause"] = ["graphics", "display"] };

    public void Check(List<string> problems)
    {
        // A module's override of one of the program's own screens: of one that exists, keeping every piece the program names, since the
        // program's code finds those pieces by name (the Controls page's key cells).
        foreach (var o in assets.Overrides.Where(o => o.Id.Module == ModuleChecker.PlatformNamespace))
        {
            string name = o.Id.Path.StartsWith(Folder + "/", StringComparison.Ordinal) ? o.Id.Path[(Folder.Length + 1)..] : "";
            if (!ScreenLoader.EmbeddedNames.Contains(name))
            {
                problems.Add($"module {o.By} overrides {o.Id}, which the program does not have (its screens: {string.Join(", ", ScreenLoader.EmbeddedNames.Select(Platform))})");
                continue;
            }
            if (!o.File.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) { problems.Add($"module {o.By} overrides {o.Id} with {o.File}, which is not a screen's file (.json)"); continue; }
            string text = Encoding.UTF8.GetString(assets.Read(o.Id));
            if (!IsObject(text, out var why)) { problems.Add($"module {o.By}'s override of {o.Id}: {why}"); continue; }
            var mine = new ScreenLoader().Parse(ScreenLoader.EmbeddedText(name), name);
            var theirs = loader.Parse(text, $"{o.Id} from module {o.By}");
            var kept = theirs.Root.Walk().Select(p => p.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var lost = mine.Root.Walk().Select(p => p.Id).OfType<string>().Distinct()
                           .Where(id => !kept.Contains(id) && !(Optional.TryGetValue(name, out var may) && may.Contains(id))).ToList();
            if (lost.Count > 0)
                problems.Add($"module {o.By}'s override of {o.Id} lacks pieces the program reaches by name: {string.Join(", ", lost)}");
        }
        foreach (var id in Ids)
        {
            if (id.Module == ModuleChecker.PlatformNamespace) continue;    // the program's own, checked by its tests
            string text = Text(id);
            if (!IsObject(text, out var why)) { problems.Add($"screen {id}: {why}"); continue; }
            loader.Parse(text, id.ToString());
        }
    }

    static bool IsObject(string text, out string why)
    {
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            why = doc.RootElement.ValueKind == JsonValueKind.Object ? "" : "a screen's file is an object";
            return why.Length == 0;
        }
        catch (JsonException e)
        {
            why = $"not JSON ({e.Message})";
            return false;
        }
    }

    public bool Has(AssetId id) =>
        id.Module == ModuleChecker.PlatformNamespace ? id.IsIn(Folder) && ScreenLoader.EmbeddedNames.Contains(id.Path[(Folder.Length + 1)..])
                                                     : id.IsIn(Folder) && IsScreenFile(id);

    public IScreen Open(AssetId id)
    {
        if (!Has(id)) throw new ArgumentException($"no screen {id} (a module's Interface/{Folder}/<name>.json)", nameof(id));
        var screen = loader.Parse(Text(id), id.ToString());
        var o = new Shown(this, id, screen);
        opened.Add(o);
        orderStale = true;
        return o;
    }

    public IReadOnlyList<IScreen> Opened => Ordered;

    /// <summary>The screens open in the order they are drawn: by layer (<see cref="ScreenLayer"/>), then as opened.</summary>
    List<Shown> Ordered => [.. opened.OrderBy(o => o.Screen.Layer)];   // a stable sort: the order opened kept within a layer

    public event Action<ScreenAction>? Acted;

    /// <summary>The open screens, bottom to top (for the program and the tests).</summary>
    public IReadOnlyList<Screen> Stack => [.. Ordered.Select(o => o.Screen)];

    /// <summary>Whether an open screen takes the pointer and the keys (the program releases the pointer while one does).</summary>
    public bool Modal => opened.Any(o => o.Screen.Modal);

    /// <summary>Whether an open screen pauses the world (the program holds its time while one does).</summary>
    public bool Pauses => opened.Any(o => o.Screen.Pauses);

    /// <summary>
    /// The player's interface scale, for a game loop that draws the screens itself (the Classic game's), set by the program from its
    /// settings. The program's own drawing passes its scale with each call (<see cref="Draw"/>).
    /// </summary>
    public float Scale { get; set; } = 1f;

    /// <summary>
    /// The screen the pointer and the keys go to: the top modal screen, or else the top screen the pointer has anything to operate on
    /// (<see cref="Screen.TakesPointer"/>; the HUD and a screen that only displays are passed over). Null when there is none.
    /// </summary>
    public Screen? Input
    {
        get
        {
            var ordered = Ordered;
            for (int i = ordered.Count - 1; i >= 0; i--) if (ordered[i].Screen.Modal) return ordered[i].Screen;
            for (int i = ordered.Count - 1; i >= 0; i--) if (ordered[i].Screen.TakesPointer) return ordered[i].Screen;
            return null;
        }
    }

    /// <summary>
    /// Lays out the open screens for <paramref name="metrics"/> and draws them, one list each, bottom to top. A screen is laid out
    /// and drawn again only when something it shows may have changed: its data (<see cref="ScreenData.Changes"/>), the input it took
    /// (<see cref="Screen.Touches"/>), its look or focus marks, or the picture's size and scale. Otherwise its previous list is
    /// returned again, so a frame in which nothing shown has changed draws nothing new and allocates nothing. The returned list
    /// belongs to the service and stays valid until the next call.
    /// </summary>
    public IReadOnlyList<DrawList> Draw(UiMetrics metrics)
    {
        if (orderStale)
        {
            order.Clear();
            foreach (var layer in Layers)
                foreach (var o in opened)
                    if (o.Screen.Layer == layer) order.Add(o);
            orderStale = false;
        }
        drawn.Clear();
        foreach (var o in order)
        {
            var screen = o.Screen;
            if (!o.Drawn || o.LaidFor != metrics || o.ChangesSeen != screen.Data.Changes || o.TouchesSeen != screen.Touches
                || !ReferenceEquals(o.SkinSeen, screen.Skin) || o.FocusShownSeen != screen.FocusShown)
            {
                screen.Layout(metrics);
                screen.Draw(o.List);
                o.Drawn = true;
                o.LaidFor = metrics;
                o.ChangesSeen = screen.Data.Changes;
                o.TouchesSeen = screen.Touches;
                o.SkinSeen = screen.Skin;
                o.FocusShownSeen = screen.FocusShown;
                Redraws++;
            }
            drawn.Add(o.List);
        }
        return drawn;
    }

    /// <summary>How many times a screen has been laid out and drawn (for the tests: it happens only when what the screen shows may have changed).</summary>
    public int Redraws { get; private set; }

    static readonly ScreenLayer[] Layers = Enum.GetValues<ScreenLayer>();
    readonly List<Shown> order = [];
    readonly List<DrawList> drawn = [];
    bool orderStale = true;

    /// <summary>
    /// The actions every screen open has fired since the last call, handed to <see cref="Acted"/> bottom screen first and each
    /// screen's in the order fired. The program calls it once a frame, after the input and before the world's ticks.
    /// </summary>
    /// <inheritdoc/>
    public bool Typing => Input?.Typing is not null;

    public bool Hear(in LoopInput e, bool pointerFree)
    {
        if (LoopScreenEvents.Target(this, pointerFree, e) is not { } screen) return false;
        LoopScreenEvents.Take(screen, e);
        return screen.Modal || e.Kind != LoopInputKind.PointerMove;
    }

    public void Dispatch()
    {
        foreach (var o in Ordered)
            foreach (var a in o.Screen.TakeActions())
                Acted?.Invoke(new ScreenAction(o.Id, a.Name, a.Argument));
    }

    void Close(Shown o)
    {
        opened.Remove(o);
        orderStale = true;
    }

    bool IsScreenFile(AssetId id) =>
        assets.TryResolve(id, out var source) && source.File is { } file && file.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

    string Text(AssetId id) =>
        id.Module == ModuleChecker.PlatformNamespace && Replaced(id.Path[(Folder.Length + 1)..]) is null
            ? ScreenLoader.EmbeddedText(id.Path[(Folder.Length + 1)..])
            : Encoding.UTF8.GetString(assets.Read(id));

    sealed class Shown(ScreenService service, AssetId id, Screen screen) : IScreen
    {
        public AssetId Id { get; } = id;
        public Screen Screen { get; } = screen;
        public DrawList List { get; } = new();
        public IScreenData Data => Screen.Data;
        // What it was last drawn for, so Draw can skip it when nothing changed.
        public bool Drawn;
        public UiMetrics LaidFor;
        public int ChangesSeen, TouchesSeen;
        public ISkin? SkinSeen;
        public bool FocusShownSeen;
        public bool IsOpen => service.opened.Contains(this);
        public void Close() => service.Close(this);
    }
}
