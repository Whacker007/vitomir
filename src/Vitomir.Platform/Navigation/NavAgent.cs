// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats.L2;

namespace Vitomir.Platform.Navigation;

/// <summary>The agent a level's navigation was baked for (<see cref="NavAgent"/>, the API's), read from the format.</summary>
public static class NavAgents
{
    /// <summary>Returns the agent a cell's <c>NAVM</c> chunk records.</summary>
    public static NavAgent Of(L2NavMesh chunk) =>
        new(chunk.AgentRadius, chunk.AgentHeight, chunk.AgentClimb, chunk.MaxSlope, chunk.CellSize, chunk.CellHeight);
}
