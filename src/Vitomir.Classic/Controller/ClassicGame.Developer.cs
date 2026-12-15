// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's pages of the program's developer window (2.0, Q329 to Q333; Vitomir's own): in developer mode only.
using System.Globalization;
using Vitomir.Engine.Ui;
using Vitomir.Engine.World;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Classic;

unsafe sealed partial class ClassicGame
{
    /// <summary>
    /// The Classic game's pages in the developer window, when the program offers one (developer mode): <c>World</c> (1.1's
    /// pause, the fog, the sky, the party's heads, the message log's FPS debug line; the far clip and the fog's start and end shown) and
    /// <c>Map Level</c>, listed as Level (the map's name, its objects, where the steered character stands, the camera; a screenshot as F12
    /// takes one), and <c>Overlays</c> (the walk map, the lights' reach, the things' bodies, the ground the steered character can reach, the regions and triggers and the characters' labels drawn in the
    /// world, ClassicGame.DebugViews). Each row reads and sets the game's own state, as the console's commands do (<c>fog</c>, <c>sky</c>,
    /// <c>showheads</c>, <c>framerate</c>), and reads it again from the level in force, so a chapter's swap needs nothing. The
    /// words are: Map Level, Map Name, Objects, Position, Screenshot, Cheese!, Message Log FPS Debug
    /// </summary>
    void AddDeveloperPages()
    {
        if (Vitomir.Engine.PlatformDoor.Services?.Find<IDeveloperPages>() is not { } pages) return;
        pages.GameBindsKey = true;   // its key is the Developer Window binding (F10 by default), remappable on the key page
        pages.GameKeyNames = () => [.. KeyBindings.Current[KeyCommand.DeveloperWindow].Select(k => k.ToString())];   // named as the key page names it
        var ci = CultureInfo.InvariantCulture;
        pages.Add(new DeveloperPage("World",
        [
            new DeveloperButton("Pause", "Pause / Resume", DeveloperPause, "1.1's pause key: the game's clock stops or starts again (the game camera, single player)."),
            new DeveloperValue("Paused", () => menus.Paused ? "Yes" : "No"),
            DeveloperChoice.Toggle("Fog", () => frame.Fog.Type != 0, on => frame.Fog = on ? location.Fog : FogSettings.None, "The level's distance fog (the console's fog)."),
            DeveloperChoice.Toggle("Sky", () => !gpu.SkyOff, on => gpu.SkyOff = !on, "The sky model (the console's sky)."),
            DeveloperChoice.Toggle("Party Heads", () => headsPass.ShowHeads, on => headsPass.ShowHeads = on, "The party's heads on the status bar (the console's showheads)."),
            DeveloperChoice.Toggle("Message Log FPS Debug", () => frameRate.On, on => frameRate.On = on, "1.1's frame rate line in the message log once a second (the console's framerate)."),
            new DeveloperValue("Far Clip", () => string.Create(ci, $"{cam.Far:0} (drawn at {Vitomir.Engine.World.DrawDistanceRow.Far(cam.Far, Vitomir.Engine.PlatformDoor.DrawDistance):0})")),
            new DeveloperValue("Fog Start and End", () => frame.Fog.Type == 0 ? "None" : string.Create(ci, $"{frame.Fog.Start:0} to {frame.Fog.End:0}")),
        ]));
        pages.Add(new DeveloperPage("Map Level",
        [
            new DeveloperValue("Map Name", () => location.Name),
            new DeveloperValue("Objects", () => location.Things.Count.ToString(ci)),
            new DeveloperValue("Position", () => location.Steered is { } s ? string.Create(ci, $"{s.Template} at {s.Position.X:0}, {s.Position.Y:0}, {s.Position.Z:0}") : "None"),
            new DeveloperValue("Camera", () => worldCam.Mode.ToString()),
            new DeveloperButton("Screenshot", "Cheese!", TakeScreenshot, "A screenshot, as F12 takes one, in the player's folder."),
            new DeveloperButton("Capture", "Capture", () => AskCapture(null), "A picture with a note of where it was taken (the level, the camera, the one steered, what the pointer is on), in the user folder's Modules\\classic\\Notes: as the Developer Capture key (Shift+F12). The console's note command adds a typed line."),
            new DeveloperValue("Captures", () => captures == 0 ? "None this run" : captures.ToString(ci) + " this run"),
        ], listName: "Level"));
        pages.Add(InspectorPage());
        pages.Add(CheatsPage());
        pages.Add(new DeveloperPage("Overlays",
        [
            DeveloperChoice.Toggle("Navigation Mesh", () => (debugViews & ClassicDebugViews.Navigation) != 0, on => SetDebugView(ClassicDebugViews.Navigation, on),
                                   "1.1's walk map near the camera: each piece of ground's outline, its walls in orange (--debug-view navigation)."),
            DeveloperChoice.Toggle("Light Ranges", () => (debugViews & ClassicDebugViews.Lights) != 0, on => SetDebugView(ClassicDebugViews.Lights, on),
                                   "The level's lights near the camera: where each stands, in its colour, and how far it reaches (--debug-view lights)."),
            DeveloperChoice.Toggle("Collision Bodies", () => (debugViews & ClassicDebugViews.Bodies) != 0, on => SetDebugView(ClassicDebugViews.Bodies, on),
                                   "The things' bodies near the camera: sphere, standing cylinder or the model's box, as each collides (--debug-view bodies)."),
            DeveloperChoice.Toggle("Reachable Ground", () => (debugViews & ClassicDebugViews.Reach) != 0, on => SetDebugView(ClassicDebugViews.Reach, on),
                                   "1.1's walk map near the camera, green where the one steered can walk to it from where he stands, red where he cannot (--debug-view reach)."),
            DeveloperChoice.Toggle("Regions and Triggers", () => (debugViews & ClassicDebugViews.Regions) != 0, on => SetDebugView(ClassicDebugViews.Regions, on),
                                   "The scripts' regions near the camera by their outlines, named, yellow while the one steered is inside; the proximity triggers by the reach a touch is heard within (--debug-view regions)."),
            DeveloperChoice.Toggle("Character Labels", () => watch.Enabled, on => watch.Enabled = on,
                                   "Each character's label and the corner report (Ctrl+F2, --watch, --debug-view labels)."),
            new DeveloperValue("Lines Drawn", () => debugLayer.List is null ? "None"
                : debugLayer.Last.Dropped > 0 ? string.Create(ci, $"{debugLayer.Last.Drawn} ({debugLayer.Last.Dropped} over the most)")
                : debugLayer.Last.Drawn.ToString(ci)),
        ]));
    }

    void DeveloperPause()
    {
        if (worldCam.Mode == CameraMode.Game && !vaultPass.Enabled && menus.PauseKey() is { } pauseLine)
            session.Messages.Add(strings[pauseLine]);
        else throw new InvalidOperationException($"not here (the {worldCam.Mode} camera{(vaultPass.Enabled ? ", the vault up" : "")}{(menus.SinglePlayer ? "" : ", a network game")})");
    }

    /// <summary>1.1's F12: a screenshot in the player's folder (Screenshots).</summary>
    void TakeScreenshot()
    {
        int shotW, shotH;
        host.PictureSize(&shotW, &shotH);
        var shot = Screenshots.Take(shotW, shotH, Screenshots.Rgba(Still(frame, shotW, shotH), gpu.ColourIsBgra));
        Console.WriteLine(shot is not null ? $"  screenshot: {shot}" : "  screenshot: none written");
    }
}
