// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The natives no shipped script calls and the mods do (1.2.0): the walk of the world's things, a thing's
// type and the size of its body, what it rides, a character held and one told to pick something up, a
// projectile's own fields, and the floating text a script puts on the screen. Age of Redemption calls
// most of them; each is read from 1.1's own.
using Vitomir.Engine.Rpg;
using Vitomir.Engine.World;

namespace Vitomir.Scripting;

/// <summary>
/// A script's floating text (`Codex.DisplayFloatText`) as the native hands it on: the text already cut to 31 characters and
/// looked up in the string tables, and the script's seven numbers as it gave them (<see cref="Vitomir.Engine.Ui.Captions.Scripted"/>
/// says what 1.1 makes of them).
/// </summary>
public readonly record struct FloatTextCall(int Client, string Text, int FontSize, int X, int Y, int ExpireMs, int FadeInMs, int FadeOutMs,
                                            int ScrollSpeed);

public sealed partial class CodexScenes
{
    /// <summary>A script's floating text to put up (<see cref="FloatTextCall"/>); null shows none.</summary>
    public Action<FloatTextCall>? FloatText { get; set; }

    /// <summary>Every floating text taken down (`Codex.ClearAllFloatTexts`); null does nothing.</summary>
    public Action? ClearFloatTexts { get; set; }

    /// <summary>
    /// Where the last walk of a world's list stood (Vitomir's own, for speed): the place, the thing last answered and its index in
    /// <see cref="Location.Things"/>. A script's walk asks for each thing's next in turn, so the next answer is one step on
    /// rather than a search; and a thing the script removed as it walked (which 1.1 leaves linked until the frame ends) is
    /// still where the walk goes on from.
    /// </summary>
    (Location Place, WorldThing Thing, int Index)? walkAt;

    void RegisterModNatives()
    {
        // ---- the world's list ---------------------------------------------------------------------------------------------

        // `FirstInWorld()`: the head of the list of the world the thing is in (`thing+0x1c`, then `world+0xa0`),
        // which is its newest thing; 0 for a thing in no world (carried, on the cursor). `NextInWorld()` and
        // `PrevInWorld()`: the thing's links (`thing+8`, `thing+0xc`), older and newer, or 0 at either end.
        Engine.On("CodexThing.FirstInWorld", (self, _) =>
        {
            if (Of(self) is not { InWorld: true, Place: { } place } || place.Things.Count == 0) return CodexHost.Box(0);
            int head = place.Things.Count - 1;
            walkAt = (place, place.Things[head], head);
            return CodexHost.Box(place.Things[head].Guid);
        });
        // `CodexWorld.GetFirstThing()`: the same head, of the world the object names rather than a thing's:
        // `WORLD_CURRENT` (12345678) is the world the party is in, any other number a loaded world by its index; `world+0xa0`'s
        // GUID, or 0 for a world not loaded or with nothing in it. A pack's scripts walk the world from it (GitHub #23: the
        // DiabloPak's Fallen, shamans, Hidden and Scavengers each find the others this way, and found nothing while it was 0).
        Engine.On("CodexWorld.GetFirstThing", (self, _) =>
        {
            int world = runtime.GuidOf(self);
            if (location is not { } place || (world != WorldCurrent && world != (Chronicle?.Current ?? -1)) || place.Things.Count == 0)
                return CodexHost.Box(0);
            int head = place.Things.Count - 1;
            walkAt = (place, place.Things[head], head);
            return CodexHost.Box(place.Things[head].Guid);
        });
        Engine.On("CodexThing.NextInWorld", (self, _) => CodexHost.Box(Step(self, -1)));
        Engine.On("CodexThing.PrevInWorld", (self, _) => CodexHost.Box(Step(self, +1)));

        // `GetThingType()`: `thing+4`, the THING_TYPE; −1 for no thing.
        Engine.On("CodexThing.GetThingType", (self, _) => CodexHost.Box(Of(self) is { } t ? (int)t.Type : -1));

        // ---- the body's size --------------------------------------------------------------------------------------------------

        // `GetCollideRadius()` and `GetCollideHeight()`: `thing+0x100` and `thing+0x108`, or −1.0 for no
        // thing. `SetCollideRadius(r)` and `SetCollideHeight(h)`: a negative one is refused (−1.0, nothing
        // written), else the old one for the new.
        Engine.On("CodexThing.GetCollideRadius", (self, _) => CodexHost.Box(Of(self)?.Radius ?? -1f));
        Engine.On("CodexThing.GetCollideHeight", (self, _) => CodexHost.Box(Of(self)?.Height ?? -1f));
        Engine.On("CodexThing.SetCollideRadius", (self, a) =>
        {
            float to = CodexHost.Float(a, 0);
            if (Of(self) is not { } t || to < 0f) return CodexHost.Box(-1f);
            float was = t.Radius;
            t.Radius = to;
            t.BodySizeSet = true;                                       // kept by a save (WorldThing.BodySizeSet)
            return CodexHost.Box(was);
        });
        Engine.On("CodexThing.SetCollideHeight", (self, a) =>
        {
            float to = CodexHost.Float(a, 0);
            if (Of(self) is not { } t || to < 0f) return CodexHost.Box(-1f);
            float was = t.Height;
            t.Height = to;
            t.BodySizeSet = true;
            return CodexHost.Box(was);
        });

        // `GetAttachedToThing()`: what the thing rides (`thing+0x1e0`), its GUID or 0; −1 for no thing.
        Engine.On("CodexThing.GetAttachedToThing", (self, _) =>
            CodexHost.Box(Of(self) is { } t ? t.AttachedTo?.Guid ?? 0 : -1));

        // ---- a character held, a character told to take something ------------------------------------------------------------

        // `IsActorRestrained()`: a character's `THING_AF2_RESTRAINED` (bit 0x80 of its second flags), which the
        // IMMOBILIZE effect sets; false for anything else.
        Engine.On("CodexActor.IsActorRestrained", (self, _) =>
            CodexHost.Box(Character(self)?.Actor?.Has2(Actor.Flag2.Restrained) == true));
        // `ActorActionPickup(item, controlMod)`: a character, an item, weapon or armor, and the take order
        // (<see cref="Actions.Fetch"/>): walk over and pick it up; true only when the order was taken (`== 4`).
        Engine.On("CodexActor.ActorActionPickup", (self, a) =>
        {
            if (Character(self) is not { } t) return CodexHost.Box(false);
            if (location?.Thing(CodexHost.Int(a, 0)) is not { Type: ThingType.Item or ThingType.Weapon or ThingType.Armor } item)
                return CodexHost.Box(false);
            return CodexHost.Box(Actions.Fetch(t, item, Now, (InputModifier)CodexHost.Int(a, 1)) == OrderResult.Started);
        });

        // ---- a projectile's own fields ------------------------------------------------------------------------------------------

        // Each on a projectile only (`thing+4 == 4`). The flags (`thing+0x1f4`, the word an actor keeps its own flags in): get,
        // set (or'd in) and clear, the last two answering the flags as they were; 0 when it is no projectile. The damage (`+0x1fc`; set is <c>SetProjectileDamage</c>, with the powers): 0 for none.
        // The damage type (`+0x200`): get, set (only 0 to 9, the old answered), −1 for none or a
        // type out of range. The owner (`+0x208`, the GUID a fired projectile is given: <see cref="WorldThing.SpawnedBy"/>):
        // get and set (the old for the new, any number), 0 for none.
        Engine.On("CodexProjectile.GetProjectileFlags", (self, _) => CodexHost.Box(Projectile(self) is { } p ? (int)p.ProjectileFlags : 0));
        Engine.On("CodexProjectile.SetProjectileFlags", (self, a) => CodexHost.Box(ProjectileFlags(self, a, set: true)));
        Engine.On("CodexProjectile.ClearProjectileFlags", (self, a) => CodexHost.Box(ProjectileFlags(self, a, set: false)));
        Engine.On("CodexProjectile.GetProjectileDamage", (self, _) => CodexHost.Box(Projectile(self)?.ProjectileDamage ?? 0));
        Engine.On("CodexProjectile.GetProjectileDamageType", (self, _) =>
            CodexHost.Box(Projectile(self) is { } p ? (int)p.ProjectileDamageType : -1));
        Engine.On("CodexProjectile.SetProjectileDamageType", (self, a) =>
        {
            int to = CodexHost.Int(a, 0);
            if (Projectile(self) is not { } p || to < 0 || to >= 10) return CodexHost.Box(-1);
            int was = (int)p.ProjectileDamageType;
            p.ProjectileDamageType = (uint)to;
            return CodexHost.Box(was);
        });
        Engine.On("CodexProjectile.GetProjectileOwner", (self, _) => CodexHost.Box(Projectile(self)?.SpawnedBy ?? 0));
        Engine.On("CodexProjectile.SetProjectileOwner", (self, a) =>
        {
            if (Projectile(self) is not { } p) return CodexHost.Box(0);
            int was = p.SpawnedBy;
            p.SpawnedBy = CodexHost.Int(a, 0);
            return CodexHost.Box(was);
        });

        // ---- floating text --------------------------------------------------------------------------------------------------

        // `DisplayFloatText(client, text, fontSize, x, y, expireTime, fadeIn, fadeOut, scrollSpeed)`: the text cut to
        // 31 characters and looked up as a string table's key, itself when no table has it, then one of the engine's
        // floating texts — in single player whoever the client is; on a host, a player's own goes to that player's
        // machine (message 0x28, not built), the host's and anybody else's on the host. What 1.1 makes of the numbers is
        // <see cref="Vitomir.Engine.Ui.Captions.Scripted"/>.
        Engine.On("Codex.DisplayFloatText", (_, a) =>
        {
            string text = Name31(a, 1);
            if (text.Length > 0 && Nls?.Invoke(text) is { } found) text = found;
            FloatText?.Invoke(new FloatTextCall(CodexHost.Int(a, 0), text, CodexHost.Int(a, 2), CodexHost.Int(a, 3), CodexHost.Int(a, 4),
                                                CodexHost.Int(a, 5), CodexHost.Int(a, 6), CodexHost.Int(a, 7), CodexHost.Int(a, 8)));
        });
        // `ClearAllFloatTexts(client)`: every floating text on this machine taken down, whoever the
        // client is — the chapter title and the end text among them.
        Engine.On("Codex.ClearAllFloatTexts", (_, _) => ClearFloatTexts?.Invoke());
    }

    /// <summary>A CodexProjectile's thing when it is a projectile (`thing+4 == 4`), else null.</summary>
    WorldThing? Projectile(object? self) => Of(self) is { Type: ThingType.Projectile } p ? p : null;

    /// <summary>A projectile's flags or'd in or cleared, the flags as they were answered; 0 for no projectile.</summary>
    int ProjectileFlags(object? self, object[] a, bool set)
    {
        if (Projectile(self) is not { } p) return 0;
        uint was = p.ProjectileFlags, bits = (uint)CodexHost.Int(a, 0);
        p.ProjectileFlags = set ? was | bits : was & ~bits;
        return (int)was;
    }

    /// <summary>
    /// The thing one step along its world's list from <paramref name="self"/> — older (<paramref name="step"/> −1, the next) or newer
    /// (+1, the previous) — or 0 at the end, or for a thing in no world. <see cref="Location.Things"/> is the list
    /// oldest first (<see cref="Location.ListOrder"/>).
    /// </summary>
    int Step(object? self, int step)
    {
        if (Of(self) is not { Removed: false } t)
        {
            // A thing the script removed as it walked: 1.1's stays linked until the frame's end, so the walk goes on from where it
            // was. (The things after it moved down one, so the older one is where it was.) It is still found by its GUID until
            // its deletion, but it is out of the world's list.
            if (walkAt is { } gone && gone.Thing.Guid == runtime.GuidOf(self) && gone.Thing.Removed)
                return Answer(gone.Place, step < 0 ? gone.Index - 1 : gone.Index);
            return 0;
        }
        if (!t.InWorld || t.Place is not { } place) return 0;
        var things = place.Things;
        int at = walkAt is { } w && ReferenceEquals(w.Place, place) && w.Index < things.Count && ReferenceEquals(things[w.Index], t) ? w.Index : -1;
        if (at < 0)
            for (int i = things.Count - 1; i >= 0; i--)
                if (ReferenceEquals(things[i], t)) { at = i; break; }
        return at < 0 ? 0 : Answer(place, at + step);

        int Answer(Location where, int index)
        {
            if (index < 0 || index >= where.Things.Count) { walkAt = null; return 0; }
            var next = where.Things[index];
            walkAt = (where, next, index);
            return next.Guid;
        }
    }
}
