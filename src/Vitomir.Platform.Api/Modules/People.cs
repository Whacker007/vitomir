// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Modules;

/// <summary>The role of a person the program creates: the one the player controls, or one of the townsfolk.</summary>
public enum PersonRole
{
    /// <summary>The person the player controls.</summary>
    Player,
    /// <summary>One of the townsfolk.</summary>
    Townsperson,
}

/// <summary>
/// The extension point modules use to dress the people the program creates. The program creates a body (the player at a start,
/// the townsfolk around them) and reports it here; each module that registered a handler gives it what its rules need (the
/// Reimagined module adds an actor sheet). That way the program needs to know none of the modules' types. Handlers run immediately,
/// in the order the modules registered them (the game's load order), so the world comes out the same, digest for digest, as when
/// the program added the sheets itself. Every <see cref="WorldBuilder"/> registers one (<see cref="WorldBuilder.People"/>), and
/// it is a service of the world it builds.
/// </summary>
public sealed class PeopleHooks
{
    readonly List<Action<EntityId, PersonRole, string?>> handlers = [];

    /// <summary>Adds a handler that runs for every person created from now on.</summary>
    public void OnMade(Action<EntityId, PersonRole> handler) => handlers.Add((e, role, _) => handler(e, role));

    /// <summary>
    /// Adds a handler that is also given the character the person is drawn as: an original-game catalog or template name
    /// (<c>Christof</c>, <c>rudolfGuard</c>, <c>KnightOfStJohn_torch</c>), or null when the program has none. The Reimagined module
    /// uses it to pick a fighter's sheet.
    /// </summary>
    public void OnMade(Action<EntityId, PersonRole, string?> handler) => handlers.Add(handler);

    /// <summary>Reports that <paramref name="person"/> was created as <paramref name="role"/>, drawn as <paramref name="character"/> (null for none). Every handler runs, in order.</summary>
    public void Made(EntityId person, PersonRole role, string? character = null)
    {
        for (int i = 0; i < handlers.Count; i++) handlers[i](person, role, character);
    }
}
