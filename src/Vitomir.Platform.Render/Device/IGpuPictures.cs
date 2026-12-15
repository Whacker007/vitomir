// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Where a frame's picture comes from (the host's window, or a run's own target with none).
namespace Vitomir.Platform.Render;

/// <summary>Where the 1.1 look's pictures come from: the host's window (<see cref="Windowing.SdlHost"/>).</summary>
public interface IGpuPictures
{
    /// <summary>A frame's picture: a command buffer and the window's texture, when one can be had.</summary>
    GpuPicture Acquire();
    /// <summary>The picture done: the frame's commands sent and its picture shown.</summary>
    void Submit(in GpuPicture picture);
}
