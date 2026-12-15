// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The console's `framerate 1`: a line in the message box once a second, as 1.1 posts it.
using System.Globalization;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Ui;

/// <summary>
/// The frame-rate line (`framerate 1`). Every frame while it is on, 1.1 counts the frame until more than a second (1,000 ms
/// of the interface's clock) has passed since its last line; the frame that finds it so counts no frame of its own and posts
/// <c>FPS: %3.2f Srf: %d Sct: %d Thg: %d MshFaces: %d Par: %d</c> to the message box — the frames counted × 1000 over the
/// milliseconds since — and starts counting again. Off, nothing is counted and the clock is not read, so the first line after it is
/// turned on again counts what was counted before over the whole time since (as 1.1's does).
///
/// The counts after the rate are what the picture held. 1.1's are its own renderer's tallies of the last frame drawn (the
/// surfaces, the sectors, the things and the faces of their meshes it drew; the particles' tally is a word nothing in 1.1 ever
/// writes, so <c>Par</c> is always 0). <b>Vitomir's own</b> are what Vitomir's picture walked: the sectors the portal walk reached (every
/// sector when the eye is in none), their surfaces, the things with a model in reach of them and the faces of those models. They
/// are measures of the scene, not of 1.1's renderer's work, and need not equal 1.1's numbers for the same view.
/// </summary>
public sealed class FrameRateLine
{
    int frames;
    ulong lastMs;

    /// <summary>Whether the line is posted (the console's <c>framerate</c>: anything but 0 is on).</summary>
    public bool On { get; set; }

    /// <summary>The clock it measures from, at the game's start (1.1 sets it as the program starts).</summary>
    public void Start(ulong nowMs)
    {
        frames = 0;
        lastMs = nowMs;
    }

    /// <summary>
    /// One frame at <paramref name="nowMs"/> (the interface's clock): the line to post when a second has passed, else null (the
    /// frame counted). <paramref name="counts"/> is asked only for a line.
    /// </summary>
    public string? Frame(ulong nowMs, Func<(int Surfaces, int Sectors, int Things, int Faces)> counts)
    {
        if (!On) return null;
        ulong elapsed = nowMs - lastMs;
        if (elapsed <= 1000) { frames++; return null; }
        float fps = (float)(frames * 1000.0 / elapsed);
        frames = 0;
        lastMs = nowMs;
        var (surfaces, sectors, things, faces) = counts();
        return Line(fps, surfaces, sectors, things, faces);
    }

    /// <summary>The line as 1.1's format writes it (<c>%3.2f</c>: two places, at least three characters).</summary>
    public static string Line(float fps, int surfaces, int sectors, int things, int faces) =>
        string.Create(CultureInfo.InvariantCulture,
            $"FPS: {((double)fps).ToString("0.00", CultureInfo.InvariantCulture),3} Srf: {surfaces} Sct: {sectors} Thg: {things} MshFaces: {faces} Par: 0");

    /// <summary>What the picture held this frame (Vitomir's own; see the class): the walked sectors, their surfaces, the things with a model in reach, their faces.</summary>
    public static (int Surfaces, int Sectors, int Things, int Faces) Counts(Location place, WorldFrame frame)
    {
        var sectors = place.Level.Sectors;
        int surfaces = 0, walked = 0;
        if (frame.Walked is { } view)
            foreach (var (sector, _) in view.Visible) { walked++; surfaces += sectors[sector].Surfaces.Length; }
        else
            foreach (var sector in sectors) { walked++; surfaces += sector.Surfaces.Length; }
        int things = 0, faces = 0;
        foreach (var t in place.Things)
        {
            if (t.Model.Length == 0 || !frame.Reaches(t.Sector, t.Position, t.Radius)) continue;
            things++;
            if (place.Files is { } files && place.Mesh.Model(t.Model, files) is { } model) faces += model.NumFaces;
        }
        return (surfaces, walked, things, faces);
    }
}
