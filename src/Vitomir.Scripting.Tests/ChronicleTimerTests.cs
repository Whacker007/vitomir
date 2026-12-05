// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Save;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// **A chronicle script's timers**, as 1.1 runs them: the chronicle's objects have a GUID of their own, a timer one sets
/// fires wherever the party is, goes with the party from place to place, and is kept in a save. No shipped chronicle
/// script sets a timer; Age of Redemption's <c>AoRSystemChronicle</c> does (its <c>advance</c> puts the party right over
/// timers), so these tests compile a chronicle script of their own — <see cref="ChronicleProbe"/> — that sets one when the
/// first scene begins, and run it beside Prague's.
/// </summary>
[Collection("scripts")]
public class ChronicleTimerTests(Scripts s)
{
    const int Id = 7;

    Place Enter()
    {
        ChronicleProbe.Ready(s);
        var m = Place.Enter(s, "P1_MON1", chronicleScript: ChronicleProbe.Class);
        return m;
    }

    static int Begun() => int.Parse(ChronicleProbe.Heard().Single(h => h.EndsWith(" begun", StringComparison.Ordinal)).Split(' ')[0]);

    [Fact]
    public void A_chronicle_scripts_timer_fires_under_its_own_guid()
    {
        using var m = Enter();
        int guid = Begun();
        Assert.True(guid >= CodexScenes.ChronicleGuidBase, $"the chronicle script's GUID is {guid}");
        m.Run(0.5f);
        Assert.DoesNotContain($"{guid} timer {Id}", ChronicleProbe.Heard());
        m.Run(0.7f);
        Assert.Contains($"{guid} timer {Id}", ChronicleProbe.Heard());
    }

    [Fact]
    public void A_chronicle_scripts_timer_goes_with_the_party_to_the_next_place()
    {
        using var m = Enter();
        int guid = Begun();
        m.Run(0.3f);
        m.Scenes.Leave();
        // Carried, with what it had left, and named by its class in a save made between the places.
        var carried = Assert.Single(m.Scenes.SaveChronicleTimers());
        Assert.Equal(ChronicleProbe.Class, carried.Script);
        Assert.Equal(Id, carried.Id);
        Assert.InRange(carried.InMs, 600, 760);
        m.Scenes.Enter(m.Where);
        m.Run(0.5f);
        Assert.DoesNotContain($"{guid} timer {Id}", ChronicleProbe.Heard());
        m.Run(0.4f);
        Assert.Contains($"{guid} timer {Id}", ChronicleProbe.Heard());
    }

    [Fact]
    public void A_chronicle_scripts_timer_comes_back_from_a_save()
    {
        using var m = Enter();
        int guid = Begun();
        m.Run(0.3f);
        List<TimerSave> saved = m.Scenes.SaveChronicleTimers();
        Assert.Equal(ChronicleProbe.Class, Assert.Single(saved).Script);

        // What a load does: every script forgotten, the save's handed back, the place entered again.
        m.Scenes.Reset();
        ChronicleProbe.Clear();
        m.Scenes.ArmChronicleTimers(saved);
        m.Scenes.Enter(m.Where);
        Assert.DoesNotContain(ChronicleProbe.Heard(), h => h.EndsWith(" begun", StringComparison.Ordinal));   // set once, by the first scene
        m.Run(0.5f);
        Assert.DoesNotContain($"{guid} timer {Id}", ChronicleProbe.Heard());
        m.Run(0.4f);
        Assert.Equal([$"{guid} timer {Id}"], ChronicleProbe.Heard());          // the same GUID, and once
    }
}

/// <summary>
/// The test-only chronicle script these tests compile into the scripts' build (never shipped, never in the game's tree, and
/// its class file deleted again the moment it is loaded): at the first <c>beginscene</c> it hears it sets timer 7 for a
/// second, and it writes each call into a static log as "guid what".
/// </summary>
static class ChronicleProbe
{
    public const string Class = "VitomirChronicleProbe";

    const string Source = """
        public class VitomirChronicleProbe extends Codex
        {
            public static String heard = "";
            public static boolean armed = false;

            public VitomirChronicleProbe() { }

            public void beginscene(int player, int client)
            {
                if (armed) return;
                armed = true;
                heard = heard + GetGUID() + " begun;";
                SetTimer(1.0f, 7);
            }

            public void timer(int id, float a, float b, float c, float d) { heard = heard + GetGUID() + " timer " + id + ";"; }
        }
        """;

    static java.lang.Class? cls;

    /// <summary>Compiles the class into the build the runtime loads from, once a run; and clears its log and its arming.</summary>
    public static void Ready(Scripts s)
    {
        cls ??= TestScriptClass.Load(s, Class, Source);
        cls.getField("armed").setBoolean(null, false);
        Clear();
    }

    public static List<string> Heard() =>
        [.. ((string)cls!.getField("heard").get(null)).Split(';', StringSplitOptions.RemoveEmptyEntries)];

    public static void Clear() => cls!.getField("heard").set(null, "");
}

/// <summary>
/// A script class of a test's own, compiled into the scripts' build and loaded, its class file deleted again the moment it is
/// loaded (never shipped, never in the game's tree; the build is counted class for source, and other runs share the folder) —
/// as <see cref="ModProbe"/> does it.
/// </summary>
static class TestScriptClass
{
    static readonly Lock gate = new();

    public static java.lang.Class Load(Scripts s, string name, string source)
    {
        s.Ready();
        lock (gate)
        {
            var dir = Path.Combine(Path.GetTempPath(), $"vitomir-test-class-{name}-{Environment.ProcessId}");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, name + ".java");
            var built = Path.Combine(s.Runtime!.Build.OutputDir, name + ".class");
            File.WriteAllText(file, source);
            try
            {
                s.Compiler!.Recompile(file);
                return ikvm.runtime.Util.getClassFromObject(s.Runtime.Instantiate(name));
            }
            finally
            {
                File.Delete(built);
                Directory.Delete(dir, true);
            }
        }
    }
}
