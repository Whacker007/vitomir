// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Pictures without a window, which a game's own tools ask the program for (stills, a fight's pictures, a recording's dump).
using Vitomir.Platform.Control;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Presentation;

namespace Vitomir.Platform.Hosting;

/// <summary>
/// The program's pictures without a window, for a game's own tools (<see cref="GameEntryContext.Pictures"/>): the modern look drawing into
/// a picture of a given size (a still's), made as the program makes its own (with the player's GPU driver and quality preset and the
/// advanced graphics rows, plus the run's switches); the player's bindings and the keys' names, for an interface drawn in a picture; the
/// player's interface scale; and character skinning measured as the look does it (a developer's measurement).
/// </summary>
[Preview]
public interface IPictures
{
    /// <summary>
    /// Opens a modern look drawing into a picture of <paramref name="width"/> by <paramref name="height"/>, with no window: the program's driver
    /// and quality where <paramref name="ask"/> names none, no VSync, and the game's own requests (the time of day, the characters' texture limit,
    /// the skins' posing) as it gives them. Dispose of it when done.
    /// </summary>
    IPictureLook OpenModern(int width, int height, ModernLookAsk ask);

    /// <summary>The player's bindings, as the Controls page keeps them.</summary>
    BindingTable Bindings { get; }

    /// <summary>Returns a key's name as the player's system names it.</summary>
    string KeyName(int scancode);

    /// <summary>The player's interface scale.</summary>
    float InterfaceScale { get; }

    /// <summary>Returns a measure of character skinning, done on the processor as the modern look does it, for measuring its cost (<c>--frame-cost</c>).</summary>
    ISkinningMeasure MeasureSkinning(PeopleSkinningAsk skinning);
}

/// <summary>A modern look drawing into a picture with no window (<see cref="IPictures.OpenModern"/>), with the GPU memory its characters' textures take.</summary>
[Preview]
public interface IPictureLook : IModernLook, IDisposable
{
    /// <summary>The bytes the characters' textures take on the GPU.</summary>
    long CharacterTextureBytes { get; }

    /// <summary>The largest side at which a character texture is uploaded.</summary>
    int CharacterTextureLimit { get; }

    /// <summary>
    /// The next drawn frame's stages measured on the GPU one by one and said in one line to <paramref name="report"/> (a developer's
    /// measure, as the window's <c>--measure-frame</c>: the GPU's and the processor's time by stage, the draws in view, the lights and the
    /// sun's casters by cascade). A look that cannot measure says nothing.
    /// </summary>
    void MeasureFrame(Action<string> report) { }
}

/// <summary>Character skinning as the modern look does it, measured one frame at a time (<see cref="IPictures.MeasureSkinning"/>).</summary>
[Preview]
public interface ISkinningMeasure : IDisposable
{
    /// <summary>How the characters' skins are posed from now on.</summary>
    PeopleSkinningAsk Skinning { get; set; }

    /// <summary>Skins a frame's characters for <paramref name="view"/> and returns what it took.</summary>
    SkinningCost Frame(IReadOnlyList<DrawnCharacter> characters, ViewPoint view, float aspect);

    /// <summary>Whether the helper threads were found to be faster (null while untried).</summary>
    bool? HelpersFaster { get; }
}

/// <summary>A frame's skinning (<see cref="ISkinningMeasure.Frame"/>): its time, the vertices made, and the characters skinned, drawn again, and left out of view.</summary>
[Preview]
public readonly record struct SkinningCost(double SkinMilliseconds, int Vertices, int Skinned, int Reused, int Culled);
