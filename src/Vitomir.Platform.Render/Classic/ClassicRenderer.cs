// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The 1.1 look on a GPU: what draws the frames a module says (the module never draws).
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Platform.Render.Classic;

/// <summary>
/// The 1.1 look on <paramref name="gpu"/> (<see cref="IClassicLook"/>): a place's drawer made when the module shows a place,
/// the drawers of what goes over a frame made when first drawn (<see cref="Drawers"/>), and each frame drawn from what the module
/// hands it into the picture it handed out, from <paramref name="pictures"/> (the host's window; none for a renderer that only
/// makes stills).
/// </summary>
public sealed unsafe class ClassicRenderer(Gpu gpu, IGpuPictures? pictures = null) : IClassicLook
{
    GpuPicture picture;
    long number;

    public Gpu Gpu => gpu;

    /// <summary>The drawers of what goes over a frame, the look's own.</summary>
    public OverDrawers Drawers { get; } = new(gpu);

    public string Driver => gpu.Driver;
    public string ShaderFormatName => gpu.ShaderFormatName;
    public bool ColourIsBgra => gpu.ColourIsBgra;
    public bool SkyOff { get => SkyRenderer.Off; set => SkyRenderer.Off = value; }

    public LookPicture Acquire()
    {
        picture = (pictures ?? throw new InvalidOperationException("this renderer makes stills only: it has no window to draw into")).Acquire();
        return new LookPicture(picture.Width, picture.Height, picture.Acquired, ++number);
    }

    public void Submit(in LookPicture shown) => pictures!.Submit(Picture(shown));

    /// <summary>The host's picture behind <paramref name="shown"/>, the one handed out last.</summary>
    public GpuPicture Picture(in LookPicture shown) =>
        shown.Number == number ? picture : throw new InvalidOperationException($"picture {shown.Number} is not the one handed out last ({number})");

    public ClassicFrameRenderer Place(IReadOnlyList<ClassicPicture> lightmaps, ClassicSky? sky) => new(gpu, lightmaps, sky) { Look = this };

    ILookPlace IClassicLook.Place(IReadOnlyList<ClassicPicture> lightmaps, ClassicSky? sky) => Place(lightmaps, sky);

    /// <summary>The screen with no world (black, and what goes over it).</summary>
    public ClassicScreenRenderer Screen { get; } = new(gpu);

    public void Show(in LookPicture shown, ClassicOver? over)
    {
        var p = Picture(shown);
        Screen.Draw(p.Commands, p.Target, p.Width, p.Height, over, Drawers);
    }

    public byte[] Still(int width, int height, ClassicOver? over) => Screen.Still(width, height, over, Drawers);

    public void MakeInsert(int scene) => Drawers.Interface.MakeInsert(scene);

    public void EndRun() => Drawers.Dispose();
}
