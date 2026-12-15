// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What draws what goes over a 1.1 frame (the look's own drawers; the module hands only the data, ClassicOver).
using SDL;
using Vitomir.Platform.Presentation.Classic;

namespace Vitomir.Platform.Render.Classic;

/// <summary>
/// The drawers of what goes over a frame (<see cref="ClassicOver"/>): the interface's 2D backend with its model inserts, the
/// modules' screens', the camera's fade and flash, the developer overlay. Each is made when first drawn (or asked for) and let
/// go with <see cref="Dispose"/>, a run's end, after which the next frames make their own. A test may set its own backend.
/// </summary>
public sealed unsafe class OverDrawers(Gpu gpu) : IDisposable
{
    UiRenderer? ui;
    ClassicScreens? screens;
    ScreenEffectsPass? effects;
    DeveloperOverlay? overlay;

    /// <summary>The interface's 2D backend (the draw lists) with its model inserts (the heads, the portrait).</summary>
    public UiRenderer Interface
    {
        get => ui ??= new UiRenderer(gpu) { Models = new SceneInserts(gpu) };
        set => ui = value;
    }

    /// <summary>The modules' screens' drawer.</summary>
    public ClassicScreens Screens => screens ??= new ClassicScreens(gpu);

    /// <summary>The camera's fade and flash.</summary>
    public ScreenEffectsPass Effects => effects ??= new ScreenEffectsPass(gpu);

    /// <summary>The developer overlay's drawer.</summary>
    public DeveloperOverlay Overlay => overlay ??= new DeveloperOverlay(gpu);

    /// <summary><paramref name="over"/> drawn onto <paramref name="target"/>, in order; the fade and flash only over a frame with a world.</summary>
    public void Draw(ClassicOver over, SDL_GPUCommandBuffer* cmd, SDL_GPUTexture* target, int width, int height, ClassicFrame? frame)
    {
        foreach (var item in over.Items)
            switch (item.Kind)
            {
                case ClassicOverKind.List:
                    Interface.DrawTo(cmd, target, item.List!, item.From, item.To);
                    break;
                case ClassicOverKind.Screens:
                    Screens.Draw(cmd, target, width, height, item.List!);
                    break;
                case ClassicOverKind.Screen:
                    if (frame is not null) Effects.Draw(cmd, target, width, height, frame.Screen);
                    break;
                case ClassicOverKind.Overlay:
                    Overlay.Draw(cmd, target, item.Quads!);
                    break;
            }
    }

    /// <summary>The drawers let go (the run's end): the overlay, the model inserts, the fade and flash, the screens', the backend.</summary>
    public void Dispose()
    {
        overlay?.Dispose();
        ui?.DisposeInserts();
        effects?.Dispose();
        screens?.Dispose();
        ui?.Dispose();
        overlay = null; effects = null; screens = null; ui = null;
    }
}
