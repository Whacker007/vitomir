// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: the developer window's lines in the world (IDebugDraw) on the modern look.
using System.Numerics;
using SDL;
using Vitomir.Platform.Presentation;

namespace Vitomir.Platform.Render.Overlay;

/// <summary>
/// The developer window's lines in the world (<see cref="FrameView.DebugLines"/>, meters) drawn as thin strips turned to the eye,
/// <b>against the scene's depth</b> (a line behind a wall is hidden by it, unlike the 1.1 look's overlay, which has no depth to test),
/// as wide on screen near or far. Presentation only.
/// </summary>
internal sealed unsafe class DebugLinePass : IDisposable
{
    readonly ReachPass lines;
    readonly List<ReachPass.Vertex> vertices = [];

    public DebugLinePass(Gpu gpu) { lines = new ReachPass(gpu, overAll: false); }

    /// <summary>Draws <paramref name="frame"/>'s lines into <paramref name="target"/>; nothing when there are none.</summary>
    public void Draw(SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target, SDL_GPUTexture* depth, int w, int h, FrameView frame)
    {
        if (frame.DebugLines.Count == 0) return;
        Build(frame.DebugLines, frame.View.Eye, vertices);
        lines.Draw(cmd, target, depth, w, h, frame.View, vertices);
    }

    /// <summary>The triangles of <paramref name="from"/>'s lines seen from <paramref name="eye"/>: half a reach mark's width.</summary>
    internal static void Build(IReadOnlyList<Hosting.DebugLine> from, Vector3 eye, List<ReachPass.Vertex> into)
    {
        into.Clear();
        foreach (var line in from)
        {
            float distance = Vector3.Distance((line.From + line.To) * 0.5f, eye);
            ReachPass.Ribbon(line.From, line.To, eye, ReachPass.HalfWidth(distance) * 0.5f, line.Colour, into);
        }
    }

    public void Dispose() => lines.Dispose();
}
