// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Assets;
using Vitomir.Platform.Control;
using Vitomir.Platform.Hosting;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render;
using Vitomir.Platform.Render.Characters;

namespace Vitomir.Platform.Host;

/// <summary>
/// The program's pictures without a window, for a game's own tools (<see cref="IPictures"/>; Vitomir's own): the platform renderer
/// made headless at the picture's size with the player's driver and quality preset (where the game names none), no VSync, and the
/// advanced graphics rows with this run's switches, as the program made its own stills; plus the player's bindings and the keys'
/// names, the interface's scale, and character skinning measured as the renderer does it.
/// </summary>
internal sealed class ProgramPictures(Cli cli, PlatformSettings settings) : IPictures
{
    public IPictureLook OpenModern(int width, int height, ModernLookAsk ask)
    {
        var renderer = PlatformRenderer.CreateHeadless(width, height, PlatformRenderer.OptionsFor(
            ask with { Driver = ask.Driver ?? cli.Arg("--gpu"), Quality = ask.Quality ?? cli.Arg("--quality"), VSync = false }));
        renderer.Graphics = settings.GraphicsFor(cli);   // the advanced graphics page's rows over the quality preset
        return new Look(renderer);
    }

    public BindingTable Bindings => SdlKeys.Table(settings.Bindings);

    public string KeyName(int scancode) => SdlKeys.Name(scancode);

    public float InterfaceScale => settings.InterfaceScale;

    public ISkinningMeasure MeasureSkinning(PeopleSkinningAsk skinning) => new Measure(skinning);

    static PeopleSkinning Of(PeopleSkinningAsk s) =>
        PlatformRenderer.OptionsFor(new ModernLookAsk(Skinning: s)).PeopleSkinning ?? new PeopleSkinning();

    /// <summary>The renderer as a picture's look.</summary>
    sealed class Look(PlatformRenderer renderer) : IPictureLook
    {
        public string Driver => renderer.Driver;
        public (int Width, int Height) PixelSize => renderer.PixelSize;
        public (int X, int Y, int Width, int Height) PictureRect => renderer.PictureRect;
        public int StillFrames => renderer.StillFrames;
        public Func<string, TextureImage?>? CharacterTextures { get => renderer.CharacterTextures; set => renderer.CharacterTextures = value; }
        public Func<CursorId, TextureImage?>? CursorArt { get => renderer.CursorArt; set => renderer.CursorArt = value; }
        public void LoadLevel(string packageFolder) => renderer.LoadLevel(packageFolder);
        public void Draw(FrameView frame, Interface.DrawList? screen = null) => renderer.Draw(frame, screen);
        public void SaveScreenshot(string pngPath) => renderer.SaveScreenshot(pngPath);
        public long CharacterTextureBytes => renderer.CharacterTextureBytes;
        public int CharacterTextureLimit => renderer.CharacterTextureLimit;
        public void MeasureFrame(Action<string> report) => renderer.MeasureFrame(report);
        public void Dispose() => renderer.Dispose();
    }

    /// <summary>The renderer's skinning measure.</summary>
    sealed class Measure(PeopleSkinningAsk skinning) : ISkinningMeasure
    {
        readonly CharacterSkinningMeasure measure = new() { Skinning = Of(skinning) };
        PeopleSkinningAsk asked = skinning;

        public PeopleSkinningAsk Skinning
        {
            get => asked;
            set { asked = value; measure.Skinning = Of(value); }
        }

        public SkinningCost Frame(IReadOnlyList<DrawnCharacter> characters, ViewPoint view, float aspect)
        {
            var c = measure.Frame(characters, view, aspect);
            return new SkinningCost(c.SkinMilliseconds, c.Vertices, c.Skinned, c.Reused, c.Culled);
        }

        public bool? HelpersFaster => measure.HelpersFaster;

        public void Dispose() => measure.Dispose();
    }
}
