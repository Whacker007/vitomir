// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// Part of the world's own state that a save keeps (the platform's world section, <c>WorldSection</c>): the time policies, the
/// random streams, the lasting ids, the places and their timers, and any game service in the world's digest
/// (<see cref="IDigestedService"/>) that saves its state with the world's, under its type's full name (the Reimagined game's pointer,
/// perception and mover). A service in the digest saves its state either this way or in its own save section
/// (<c>ISaveSection</c>); a module's own state goes in its save section. Public since the Reimagined game's library left the
/// platform.
/// </summary>
public interface IKeptState
{
    /// <summary>Returns the state for the save.</summary>
    JsonNode Keep();

    /// <summary>Restores the state from what <see cref="Keep"/> returned.</summary>
    void Restore(JsonNode state);
}
