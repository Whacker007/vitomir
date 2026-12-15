// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Part of vitomir-tools.
// The frame controller's host in vitomir-tools (the old program's, moved). Its window, GPU, events, clock and
// pointer are the platform's (`Vitomir.Platform.Render/Windowing/SdlHost.cs`), which vitomir-platform's Classic host is too;
// the harness's scripted input is the platform's host's too, and what is this program's own is the sound device.
using Vitomir.Platform.Audio;
using Vitomir.Platform.Render.Windowing;
using Vitomir.Render;

namespace Vitomir;

/// <summary>
/// The frame controller's host in <c>vitomir-tools</c> (<see cref="IClassicHost"/>): the platform's SDL host
/// (<see cref="SdlHost"/>: the window and every one of its modes, the GPU and the host's renderer for 1.1's frames, the events,
/// the clock, the pointer and the focus, and the harness's scripted input, <see cref="ScriptedInput"/>:
/// <c>--ui-click</c>, <c>--ui-type</c>, <c>--menu-steps</c> pushed into SDL's queue), with this program's sound device
/// (<see cref="SdlSpeakers"/>).
/// </summary>
sealed class SdlClassicHost : SdlHost
{
    public override AudioOutput Speakers(AudioFormat format) => SdlSpeakers.Output(format);
}
