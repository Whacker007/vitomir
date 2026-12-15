// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The developer window's Cheats page (2.0, Q330's third page, Q337; Vitomir's own): 1.1's own console cheats as rows, and spawning and
// removing by the inspector's thing.
using Vitomir.Engine.Ai;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.Rpg;
using Vitomir.Engine.World;
using Vitomir.Platform.Hosting;

namespace Vitomir.Classic;

unsafe sealed partial class ClassicGame
{
    /// <summary>
    /// The Cheats page (Vitomir's own; Q337: the cheats in developer mode, a save made then marked): 1.1's console cheats as rows, each
    /// run through the console's own command so it does exactly what typing it does — God Mode (<c>god</c>, the party's first
    /// member), AI (<c>ai</c>), Free Casting (<c>freecasting</c>), Free Ammo (<c>freeammo</c>), No Item Stat Checks
    /// (<c>noitemstatchecks</c>), Combat Messages (<c>combatmessages</c>), Revive (<c>revive</c>) — and two of Vitomir's on the
    /// Inspector page's thing: Spawn Another (its template where the steered character stands, as <c>addthing</c> spawns) and Remove
    /// (taken out of the world without its debris; never the steered character). The console's <c>addthing &lt;template&gt;</c> spawns by name.
    /// </summary>
    DeveloperPage CheatsPage() => new("Cheats",
    [
        DeveloperChoice.Toggle("God Mode", () => location.PartyMembers().FirstOrDefault()?.Actor?.Has(Actor.Flag.Invulnerable) == true,
                               on => Cheat("god", on ? "1" : "0"), "The party's first member cannot be hurt (the console's god 1 and god 0)."),
        DeveloperChoice.Toggle("AI", () => location.Minds is { } m && (m.MainFlags & AiMainFlag.Paused) == 0,
                               on => Cheat("ai", on ? "on" : "off"), "Every mind thinks, or none does (the console's ai on and ai off)."),
        DeveloperChoice.Toggle("Free Casting", () => (Cast.FreeCasting & (Cast.FreeBlood | Cast.FreeChecks)) != 0,
                               on => Cheat("freecasting", on ? "on" : "off"), "Disciplines cost no blood and need no stats (the console's freecasting)."),
        DeveloperChoice.Toggle("Free Ammo", () => Weapon.FreeAmmo, on => Cheat("freeammo", on ? "on" : "off"), "Shots spend no ammunition (the console's freeammo)."),
        DeveloperChoice.Toggle("No Item Stat Checks", () => Equipment.NoStatChecks, on => Cheat("noitemstatchecks", on ? "on" : "off"),
                               "Any item can be used whatever the stats (the console's noitemstatchecks)."),
        DeveloperChoice.Toggle("Combat Messages", () => CombatMessages.On, on => Cheat("combatmessages", on ? "on" : "off"),
                               "Every blow's numbers in the message log (the console's combatmessages)."),
        new DeveloperButton("Revive", "Revive", () => Cheat("revive"), "The one steered brought back (the console's revive)."),
        new DeveloperButton("Spawn Another", "Spawn", SpawnAnother, "Another of the Inspector page's thing, where the one steered stands (as the console's addthing does)."),
        new DeveloperButton("Remove", "Remove", RemoveInspected, "The Inspector page's thing taken out of the world, leaving no debris; never the one steered."),
    ]);

    /// <summary>A console command run as if typed (its handler, without the console's history), its answer in the message log.</summary>
    void Cheat(string command, params string[] args)
    {
        if (menus.DevConsole?.Commands.GetValueOrDefault(command) is not { } run) throw new InvalidOperationException($"no console command {command}");
        if (run(args) is { Length: > 0 } said) session.Messages.Add(said);
        Console.WriteLine($"  developer: {command}{(args.Length > 0 ? " " + string.Join(' ', args) : "")}");
    }

    void SpawnAnother()
    {
        if (Inspected is not { } t || location.Steered is not { } me) throw new InvalidOperationException("nothing to spawn, or no one steered");
        if (location.Spawn(t.Template, me) is not { } made) throw new InvalidOperationException($"{t.Template} could not be spawned here");
        session.Messages.Add($"{t.Template} added at current player's position.");
        Console.WriteLine($"  developer: spawned {made.Template} (index {made.Index}, guid {made.Guid})");
    }

    void RemoveInspected()
    {
        if (Inspected is not { } t) throw new InvalidOperationException("nothing to remove");
        if (ReferenceEquals(t, location.Steered)) throw new InvalidOperationException("not the one steered");
        if (!location.Remove(t, drop: false)) throw new InvalidOperationException($"{Watch.Name(t)} is gone already");
        if (ReferenceEquals(t, inspectHeld)) inspectHeld = null;
        Console.WriteLine($"  developer: removed {Watch.Name(t)} (index {t.Index}, guid {t.Guid})");
    }
}
