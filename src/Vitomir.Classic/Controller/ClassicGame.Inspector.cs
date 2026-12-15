// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The developer window's inspector (2.0, Q330's second page, the levels' ask; Vitomir's own): the thing under the pointer, or one held,
// read as the engine holds it.
using System.Globalization;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.World;
using Vitomir.Platform.Hosting;

namespace Vitomir.Classic;

unsafe sealed partial class ClassicGame
{
    /// <summary>The thing the inspector holds (its Hold button), or null to follow the pointer.</summary>
    WorldThing? inspectHeld;

    /// <summary>What the inspector reads: the thing held while it is in the world, else the one under the pointer, else the steered character.</summary>
    WorldThing? Inspected => inspectHeld is { InWorld: true } held ? held : hovering ?? location.Steered;

    /// <summary>
    /// The Inspector page (Vitomir's own): the thing under the pointer — or the one held, or with neither the steered character — by name,
    /// template, index and guid, type, place, body, render flags and script, and for a character its health, blood, mind and
    /// action. Hold keeps the page on the thing it shows while the pointer moves on; Write to Log writes the page's lines into
    /// the log (as <c>--debug-log inspector</c> does at a run's end).
    /// </summary>
    DeveloperPage InspectorPage() => new("Inspector",
    [
        new DeveloperValue("Inspecting", () => inspectHeld is { InWorld: true } ? "Held"
                                              : hovering is not null ? "Under the pointer"
                                              : location.Steered is not null ? "The one steered" : "Nothing"),
        new DeveloperButton("Hold", "Hold / Follow", () => inspectHeld = inspectHeld is { InWorld: true } ? null : Inspected,
                            "Holds the page on the thing it shows, or lets it follow the pointer again."),
        .. InspectorRows().Select(r => new DeveloperValue(r.Label, () => Inspected is { } t ? r.Read(t) : "-")),
        new DeveloperButton("Log", "Write to Log", LogInspected, "The page's lines, into the game's log."),
    ]);

    /// <summary>The inspector's rows: each a label and how it reads a thing.</summary>
    static IEnumerable<(string Label, Func<WorldThing, string> Read)> InspectorRows()
    {
        var ci = CultureInfo.InvariantCulture;
        yield return ("Name", Watch.Name);
        yield return ("Template", t => t.Template);
        yield return ("Index and Guid", t => string.Create(ci, $"{t.Index}, guid {t.Guid}"));
        yield return ("Type", t => t.Type.ToString());
        yield return ("Position", t => string.Create(ci, $"{t.Position.X:0}, {t.Position.Y:0}, {t.Position.Z:0}, sector {t.Sector}"));
        yield return ("Body", t => string.Create(ci, $"{t.Collide}, radius {t.Radius:0}, height {t.Height:0}"));
        yield return ("Render Flags", t => RenderFlagNames(t.RenderFlags));
        yield return ("Script", t => t.Script.Length > 0 ? t.Script : "None");
        yield return ("Health", t => t.Actor is not { } a ? "Not a character" : a.Dead ? "Dead" : string.Create(ci, $"{a.Health:0} of {a.MaxHealth:0}"));
        yield return ("Blood", t => t.Actor is { } a && a.Stat[(int)ActorStat.BloodPool] > 0f
                                        ? string.Create(ci, $"{a.Stat[(int)ActorStat.Blood]:0} of {a.Stat[(int)ActorStat.BloodPool]:0}")
                                        : "None");
        yield return ("Mind", t => t.Mind is not { } m ? "None"
                                    : m.Mode.ToString() + (m.Target is { } target ? " -> " + Watch.Name(target) : ""));
        yield return ("Action and Stance", t => t.Actor is { } a ? $"{a.Action}, {a.Stance}" : "-");
    }

    /// <summary>A thing's render flags by 1.1's names (<see cref="WorldThing.RenderFlags"/>), and the number.</summary>
    static string RenderFlagNames(uint flags)
    {
        string[] names = ["Halo", "Don't Render", "Drop Shadow", "Full Shadow", "Fluoro Halo", "Twinkle", "Sort Render", "Reflection Only", "Recreate"];
        var on = new List<string>();
        for (int i = 0; i < names.Length; i++) if ((flags & (1u << i)) != 0) on.Add(names[i]);
        string hex = "0x" + flags.ToString("x", CultureInfo.InvariantCulture);
        return on.Count == 0 ? $"None ({hex})" : $"{string.Join(", ", on)} ({hex})";
    }

    /// <summary>The inspector's lines as the log has them: <c>inspector: Name: Christof</c>, a line a row.</summary>
    IEnumerable<string> InspectorLines()
    {
        if (Inspected is not { } t) { yield return "inspector: nothing to inspect"; yield break; }
        foreach (var (label, read) in InspectorRows()) yield return $"inspector: {label}: {read(t)}";
    }

    void LogInspected()
    {
        foreach (var line in InspectorLines()) Console.WriteLine("  " + line);
    }
}
