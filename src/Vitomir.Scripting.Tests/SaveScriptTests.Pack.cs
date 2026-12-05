// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Engine.Save;
using Vitomir.Engine.World;

namespace Vitomir.Scripting.Tests;

/// <summary>
/// **A pack item's script keeps its words across a load.** 1.1 makes every thing's Codex object as its load reads the thing,
/// an item in a pack among them, and gives it back what it saved; Vitomir makes a pack item's script on demand, so a load
/// never made it and its words were dropped. Found by the story sweep's save check over Age of Redemption: an archer's bow,
/// whose `AoRAmmoOverhaulWeapon` keeps the arrows it shoots and how many, came back with none. The item here carries a
/// script of the test's own (<see cref="PackProbe"/>) that keeps one word, set when it was made in the world.
/// </summary>
public partial class SaveScriptTests
{
    [Fact]
    public void A_pack_items_script_keeps_what_it_saved_across_a_load()
    {
        PackProbe.Ready(s);
        SaveGame first;
        string id;
        using (var g = Begin())
        {
            var christof = g.Place.Player!.Thing;
            var item = g.Place.Place("potionHealth", christof.Position + new Vector3(30, 0, 0), Vector3.Zero, christof.Sector)!;
            typeof(WorldThing).GetProperty(nameof(WorldThing.Script))!.SetValue(item, PackProbe.Class);
            g.Scenes.Created(item);                                            // made in the world: its `created` keeps 42
            Assert.True(Place.Bln(Place.Call(s, "CodexActor.AddToActorInventory", s.Runtime!.NewThingRef("CodexActor", christof.Guid), item.Guid)));
            Assert.Contains(christof.Actor!.Inventory.Items, i => ReferenceEquals(i.Thing, item));
            id = ThingIds.Of(g.Place, item)!;
            first = SaveCapture.Take(g.Place, g.Session);
        }
        Assert.Equal(42, Kept(first, id));

        // The load builds the item from its template, and the template is what names its script (Age of Redemption's bow's
        // `longBow` names `AoRAmmoOverhaulWeapon`); this one's is named again as the template would, before the scripts start.
        var read = SaveArchive.Read(Write(first));
        using var back = Begin(read, built: place =>
        {
            var item = place.Player!.Thing.Actor!.Inventory.Items.Select(i => i.Thing).Single(t => t is not null && ThingIds.Of(place, t) == id)!;
            typeof(WorldThing).GetProperty(nameof(WorldThing.Script))!.SetValue(item, PackProbe.Class);
        });
        var second = SaveCapture.Take(back.Place, back.Session);
        Assert.Equal(42, Kept(second, id));
    }

    /// <summary>The probe's one word in a save's record of the item, wherever the item is (a party member's pack here).</summary>
    static int? Kept(SaveGame save, string id)
    {
        IEnumerable<(string Id, ThingSave Thing)> All(string at, ThingSave t) =>
            [(at, t), .. (t.Actor?.Inventory ?? []).SelectMany(kv => All(kv.Key, kv.Value))];
        return save.World.Values.SelectMany(w => w.Things).Concat(save.Party.Members.Select(m => KeyValuePair.Create("party", m)))
                   .SelectMany(kv => All(kv.Key, kv.Value))
                   .Where(r => r.Id == id).Select(r => r.Thing.Script).OfType<ScriptSave>()
                   .FirstOrDefault(sc => sc.Class == PackProbe.Class)?.Values.FirstOrDefault()?.Int;
    }
}

/// <summary>A test-only item script (as <see cref="ChronicleProbe"/>): `created` sets its one word, `save` and `restore` keep it.</summary>
static class PackProbe
{
    public const string Class = "VitomirPackProbe";

    const string Source = """
        public class VitomirPackProbe extends Codex
        {
            int kept = 0;

            public VitomirPackProbe() { }

            public void created(int thing) { kept = 42; }
            public void save(int flags) { CodexSequence.SaveInt(kept); }
            public void restore(int flags) { kept = CodexSequence.RestoreInt(); }
        }
        """;

    static java.lang.Class? cls;

    public static void Ready(Scripts s) => cls ??= TestScriptClass.Load(s, Class, Source);
}
