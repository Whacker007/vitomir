// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

namespace Vitomir.Engine.World;

/// <summary>
/// The kinds of the Classic game's triggers: the moments the original game's scripts are told of, raised as the story's
/// triggers (<see cref="Vitomir.Platform.Core.Story"/>) in the game's platform world (<see cref="PlatformWorld.Raise"/>). Each
/// names its place, its subject (the thing told of it first) and the other thing it involves; the Classic game's own handler
/// hands it to the scripts of its place (<see cref="IScriptObjects.Heard"/>), which tell the scripts as before, and carries
/// their answer back to the caller (<see cref="PlatformWorld.Raise"/>).
/// </summary>
public static class ClassicTriggers
{
    /// <summary>A thing walked into a region: the region, then the thing (`entered`).</summary>
    public const string Entered = "classic:entered";

    /// <summary>A thing walked out of a region: the region, then the thing (`exited`).</summary>
    public const string Exited = "classic:exited";

    /// <summary>A character came within a proximity trigger's radius: the trigger, then the character (`touched`).</summary>
    public const string Touched = "classic:touched";

    /// <summary>A thing clicked: the thing, then who clicked it (`clicked`); answered whether a script heard.</summary>
    public const string Clicked = "classic:clicked";

    /// <summary>A thing killed: the thing, then its killer or none (`killed`); answered whether a script heard.</summary>
    public const string Killed = "classic:killed";

    /// <summary>An item about to be picked up: the item, then who picks it up (`pickup`); answered whether none refused.</summary>
    public const string Pickup = "classic:pickup";

    /// <summary>An item asked whether it can be used: the item, then the user (`canuse`); answered whether none refused.</summary>
    public const string CanUse = "classic:canuse";

    /// <summary>An item put on: the item, then the wearer (`worn`).</summary>
    public const string Worn = "classic:worn";

    /// <summary>An item about to be taken off: the item, then the wearer (`unworn`); answered whether none refused.</summary>
    public const string Unworn = "classic:unworn";

    /// <summary>An item used: the item, then its owner (`used`); answered whether none refused.</summary>
    public const string Used = "classic:used";

    /// <summary>A thing's script made as it entered the world after its scene began: the thing (`created`).</summary>
    public const string Created = "classic:created";

    /// <summary>A walker or a track mover reached where it was going: the thing; the first number the frame (`arrived`).</summary>
    public const string Arrived = "classic:arrived";

    /// <summary>A mind woke to a foe: the thing, then the foe (`awaken`).</summary>
    public const string Awaken = "classic:awaken";

    /// <summary>A blow landed: the wielder, then the one struck; the first number the damage (`hit`, told the weapon's scripts).</summary>
    public const string Hit = "classic:hit";

    /// <summary>
    /// A thing about to take damage: the thing, then who deals it or none; the first number the damage, the second its type
    /// (`damaged`; the scripts' answer is the damage from then on, handed back to the game through the raise).
    /// </summary>
    public const string Damaged = "classic:damaged";

    /// <summary>A thing being deleted from the world: the thing (`destroyed`, told its own script and its holders).</summary>
    public const string Destroyed = "classic:destroyed";

    /// <summary>The weather changed: no thing, the place (`weatherchanged`, told every thing's script, then the chronicle's).</summary>
    public const string WeatherChanged = "classic:weatherchanged";

    /// <summary>
    /// The place's chapter begins for a player: the player's character, or none (`beginscene`, told the scene's things, then
    /// what the party carries, then the chronicle's scripts); the first number 1 when a network player has just joined.
    /// </summary>
    public const string BeginScene = "classic:beginscene";

    /// <summary>
    /// The place's chapter ends for the party, or for a network player's character leaving it (the character, or none):
    /// `endscene`, told the scene's things, then what the party carries, then the chronicle's; the first number the exit.
    /// </summary>
    public const string EndScene = "classic:endscene";

    /// <summary>An exit opened or shut: no thing; the first number the exit, the second 1 when shut (`exitstatechanged`).</summary>
    public const string ExitStateChanged = "classic:exitstatechanged";

    /// <summary>Every kind the Classic game raises and hands to its scripts.</summary>
    public static IReadOnlyList<string> Kinds { get; } =
        [Entered, Exited, Touched, Clicked, Killed, Pickup, CanUse, Worn, Unworn, Used, Created, Arrived, Awaken, Hit,
         Damaged, Destroyed, WeatherChanged, BeginScene, EndScene, ExitStateChanged];
}
