// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The developer's capture and note pins (2.0, the levels' first ask for the developer window, Q338; Vitomir's own): a picture with a
// note of where it was taken, in the user folder's Notes.
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitomir.Engine.Diagnostics;
using Vitomir.Engine.World;
using Vitomir.Platform.Hosting;

namespace Vitomir.Classic;

unsafe sealed partial class ClassicGame
{
    /// <summary>
    /// A capture waiting (Vitomir's own): asked by the Developer Capture key (Shift+F12), the developer window's Capture button or the
    /// console's <c>note</c>, and taken at the start of the first frame the console is not up, so that its picture shows the world
    /// and not the console the note was typed in. The note's line, or null for a capture without one.
    /// </summary>
    (bool Due, string? Note) capture;

    /// <summary>How many captures this run has written (the Map Level page's Captures row).</summary>
    int captures;

    /// <summary>
    /// The Notes folder in the user folder (Q338): each capture's picture (<c>yyyyMMdd-HHmmss.png</c>) and its sidecar beside it
    /// (the same name, <c>.json</c>), and <c>notes.md</c>, a line a capture, the note's own line when it has one.
    /// </summary>
    public static string NotesFolder => Path.Combine(Diag.UserDataFolder, "Notes");

    static bool DeveloperMode => Vitomir.Engine.PlatformDoor.Services?.Find<IDeveloperPages>() is not null;

    /// <summary>A capture asked for, with its note or none: false outside developer mode, where nothing is taken.</summary>
    bool AskCapture(string? note)
    {
        if (!DeveloperMode) return false;
        capture = (true, note);
        return true;
    }

    /// <summary>The capture waiting, taken now unless the console is up.</summary>
    void CaptureIfDue()
    {
        if (!capture.Due || menus.DevConsole?.IsOpen == true) return;
        var note = capture.Note;
        capture = default;
        int w, h;
        host.PictureSize(&w, &h);
        if (w <= 0 || h <= 0) (w, h) = (width, height);   // a run with no window: the run's own size
        try
        {
            var name = Capture(NotesFolder, w, h, note, DateTimeOffset.Now);
            captures++;
            session.Messages.Add($"Captured {name}");
            Console.WriteLine($"  capture: {Path.Combine(NotesFolder, name)}.png{(note is null ? "" : $", noted \"{note}\"")}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"  capture: none written ({e.Message})");
        }
    }

    /// <summary>
    /// Writes a capture into <paramref name="folder"/> and answers its name (the picture's, without <c>.png</c>): the picture as the
    /// screen has it, its sidecar (<see cref="Sidecar"/>), and its line at the end of <c>notes.md</c> (<see cref="NoteLine"/>). A name
    /// already taken in the same second gets <c>-2</c>, <c>-3</c> and so on.
    /// </summary>
    string Capture(string folder, int w, int h, string? note, DateTimeOffset when)
    {
        Directory.CreateDirectory(folder);
        string stem = when.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), name = stem;
        for (int n = 2; File.Exists(Path.Combine(folder, name + ".png")) || File.Exists(Path.Combine(folder, name + ".json")); n++)
            name = string.Create(CultureInfo.InvariantCulture, $"{stem}-{n}");
        Vitomir.Formats.Png.PngFile.Write(Path.Combine(folder, name + ".png"), w, h, Screenshots.Rgba(Still(frame, w, h), gpu.ColourIsBgra));
        var sidecar = Sidecar(name + ".png", w, h, note, when);
        File.WriteAllText(Path.Combine(folder, name + ".json"), sidecar.ToJsonString(Indented) + "\n");
        File.AppendAllText(Path.Combine(folder, "notes.md"), NoteLine(sidecar) + "\n");
        return name;
    }

    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>
    /// A capture's sidecar (Vitomir's own): when it was taken, the note, the picture and its size, the game and the build, the level, the
    /// camera (its mode, the eye, its yaw, pitch and roll) and the switches that put a still's free camera there again
    /// (<c>again</c>: <c>--level</c>, <c>--pos</c>, <c>--yaw</c>, <c>--pitch</c>), the steered character and the thing the pointer is on
    /// (template, index, guid, where, sector), the draw distance and the fog. Numbers to two places.
    /// </summary>
    JsonObject Sidecar(string picture, int w, int h, string? note, DateTimeOffset when)
    {
        var ci = CultureInfo.InvariantCulture;
        var o = new JsonObject { ["taken"] = when.ToString("yyyy-MM-ddTHH:mm:sszzz", ci) };
        if (note is not null) o["note"] = note;
        o["picture"] = picture;
        o["size"] = new JsonArray(w, h);
        o["game"] = "classic";
        o["build"] = Vitomir.Engine.PlatformDoor.Release?.Line("Vitomir") ?? "Vitomir";
        o["level"] = location.Name;
        o["camera"] = new JsonObject
        {
            ["mode"] = worldCam.Mode.ToString(),
            ["eye"] = At(cam.Position),
            ["yaw"] = Two(cam.Yaw),
            ["pitch"] = Two(cam.Pitch),
            ["roll"] = Two(cam.Roll),
        };
        o["again"] = string.Create(ci, $"--level {location.Name} --pos {Two(cam.Position.X)},{Two(cam.Position.Y)},{Two(cam.Position.Z)} --yaw {Two(cam.Yaw)} --pitch {Two(cam.Pitch)}");
        if (location.Steered is { } steered) o["steered"] = Thing(steered);
        if (hovering is { } pointed) o["pointer"] = Thing(pointed);
        o["drawDistance"] = Two(Vitomir.Engine.PlatformDoor.DrawDistance);
        o["fog"] = frame.Fog.Type == 0 ? "none" : string.Create(ci, $"{Two(frame.Fog.Start)} to {Two(frame.Fog.End)}");
        return o;

        static JsonObject Thing(WorldThing t) => new()
        {
            ["template"] = t.Template,
            ["index"] = t.Index,
            ["guid"] = t.Guid,
            ["at"] = At(t.Position),
            ["sector"] = t.Sector,
        };
    }

    static float Two(float v) => MathF.Round(v, 2);

    static JsonArray At(Vector3 v) => new(Two(v.X), Two(v.Y), Two(v.Z));

    /// <summary>
    /// A capture's line in <c>notes.md</c>: <c>- 2026-12-12 11:30:05, P1_OTDY, Christof at 3465, 1176, -128: the note
    /// ([20261212-113005.png](20261212-113005.png))</c>; <c>(a capture)</c> in place of a note it has none of.
    /// </summary>
    static string NoteLine(JsonObject sidecar)
    {
        var ci = CultureInfo.InvariantCulture;
        string taken = DateTimeOffset.Parse((string)sidecar["taken"]!, ci).ToString("yyyy-MM-dd HH:mm:ss", ci);
        string where = sidecar["steered"] is JsonObject s
            ? string.Create(ci, $", {(string)s["template"]!} at {Join(s["at"]!.AsArray())}")
            : string.Create(ci, $", the eye at {Join(sidecar["camera"]!["eye"]!.AsArray())}");
        string note = sidecar["note"] is { } n ? (string)n! : "(a capture)";
        string picture = (string)sidecar["picture"]!;
        return $"- {taken}, {(string)sidecar["level"]!}{where}: {note} ([{picture}]({picture}))";

        static string Join(JsonArray a) => string.Join(", ", a.Select(v => v!.GetValue<float>().ToString("0", CultureInfo.InvariantCulture)));
    }
}
