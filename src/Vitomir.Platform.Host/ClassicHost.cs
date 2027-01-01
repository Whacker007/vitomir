// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic game's host in the platform's program: the platform's SDL host (the window in every mode the original program had, its
// GPU, its events, the clock, the pointer), with the sound device, for 1.1's frame controller.
using SDL;
using Vitomir.Platform.Audio;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Render;
using Vitomir.Platform.Render.Classic;
using Vitomir.Platform.Render.Windowing;
using static SDL.SDL3;

namespace Vitomir.Platform.Host;

/// <summary>
/// The Classic game's host in <c>vitomir-platform</c> (<see cref="IClassicHost"/>): what 1.1's frame controller asks of the program it
/// runs in. It is the platform's SDL host (<see cref="SdlHost"/>), the same window code as <c>vitomir-tools</c>' host: the window and
/// every one of its modes (a window with or without its title bar, borderless full screen at the world's own size with bars around the
/// picture, exclusive full screen with the Surround desktop's rules, the window's place remembered, the grip, always on top,
/// Alt+Enter, the window's lines in the log, a replay's plain or shrunk window), the GPU, the events made neutral
/// (<see cref="SdlEvents"/>), the clock, the pointer and the focus, and the clipboard. This program's own parts are the sound device
/// (<see cref="ClassicSpeakers"/>, logging into the program's log), the test harness's scripted input as <c>vitomir-tools</c> runs it
/// (the platform's SDL host's <c>--ui-click</c>, <c>--ui-type</c> and <c>--menu-steps</c>: switches the program takes only with
/// <c>--developer</c>), and where the window keeps its keys: the platform's, per game
/// (<see cref="Vitomir.Platform.Windowing.GameWindowSettings"/>), not the module's <c>vitomir.ini</c>.
/// </summary>
internal sealed class ClassicHost : SdlHost
{
    readonly Action<string> say;
    readonly Vitomir.Platform.Windowing.IWindowSettings? window;

    /// <param name="say">The program's log.</param>
    /// <param name="window">Where the game's window keeps its keys (the platform's, per game, <c>Games\&lt;id&gt;\window.json</c>).</param>
    /// <param name="windowless">Whether to make the frames with no window (<c>--headless --frames</c>; <see cref="SdlHost.Windowless"/>).</param>
    /// <param name="sound">The program's route to the speakers (its device and the player's master volume); without it, the device is
    /// opened here as before.</param>
    public ClassicHost(Action<string> say, Vitomir.Platform.Windowing.IWindowSettings? window = null, bool windowless = false, SoundOutputs? sound = null)
    {
        this.say = say;
        this.window = window;
        this.sound = sound;
        Windowless = windowless;
    }

    SoundOutputs? sound;

    /// <summary>Sets the program's route to the speakers for the game now running (a game restarted in the same window has its own mixer).</summary>
    internal void UseSound(SoundOutputs outputs) => sound = outputs;

    /// <summary>The platform's window settings for the game, not the module's <c>vitomir.ini</c>.</summary>
    public override Vitomir.Platform.Windowing.IWindowSettings? WindowSettings => window;

    /// <summary>
    /// Returns the Classic game's own mixer, played through the program's sound at its own format (1.1's rate, not resampled); the device
    /// opened ahead by the loading screen (<see cref="WarmSpeakers"/>) is let go once the game's own is open on it.
    /// </summary>
    public override AudioOutput Speakers(AudioFormat format)
    {
        var output = sound?.ForGame(format) ?? new(ClassicSpeakers.Open(format, say));
        ClassicSpeakers.Cool(warm);
        warm = 0;
        return output;
    }

    SDL_AudioDeviceID warm;

    /// <summary>
    /// Opens the speakers ahead of the game's own output (Vitomir's own; the loading screen, while the game is built): the default
    /// playback device held open, so the game's first picture, which opens its own output on it, doesn't wait for the device.
    /// </summary>
    internal void WarmSpeakers()
    {
        if (warm == 0) warm = ClassicSpeakers.Warm();
    }

    /// <summary>Writes what was done with the console into the program's log (and its console, the log's own).</summary>
    protected override void SayConsole(string line) => say(line);
}

/// <summary>
/// The speakers for the Classic game (with their warnings written to the program's log): SDL's default playback device behind the
/// platform's audio output, at the source's format.
/// </summary>
internal sealed unsafe class ClassicSpeakers : IAudioDevice
{
    SDL_AudioStream* stream;

    ClassicSpeakers(SDL_AudioStream* stream, AudioFormat format) { this.stream = stream; Format = format; }

    /// <summary>Opens the device at the source's format; returns null when SDL's audio wouldn't start or there is no device (which is logged).</summary>
    public static ClassicSpeakers? Open(AudioFormat format, Action<string> say)
    {
        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO))
        {
            say($"no sound: SDL audio would not start ({SDL_GetError()})");
            return null;
        }
        var spec = new SDL_AudioSpec { format = SDL_AudioFormat.SDL_AUDIO_S16LE, channels = format.Channels, freq = format.Rate };
        var stream = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, null, IntPtr.Zero);
        if (stream == null)
        {
            say($"no sound: no output device ({SDL_GetError()})");
            return null;
        }
        SDL_ResumeAudioStreamDevice(stream);
        return new ClassicSpeakers(stream, format);
    }

    /// <summary>
    /// SDL's default playback device opened at its own format with nothing playing on it (0 when there is none): held open, it lets a
    /// stream opened on it after start at once. What can't be opened is said when the game's own output is opened (<see cref="Open"/>).
    /// </summary>
    public static SDL_AudioDeviceID Warm() =>
        SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO) ? SDL_OpenAudioDevice(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, null) : 0;

    /// <summary>Lets go of a device <see cref="Warm"/> opened (none for 0).</summary>
    public static void Cool(SDL_AudioDeviceID device)
    {
        if (device != 0) SDL_CloseAudioDevice(device);
    }

    public AudioFormat Format { get; }

    public int Queued => stream == null ? 0 : SDL_GetAudioStreamQueued(stream) / (2 * Format.Channels);

    public ulong NowNs => SDL_GetTicksNS();

    public void Queue(ReadOnlySpan<short> samples)
    {
        if (stream == null || samples.IsEmpty) return;
        fixed (short* p = samples) SDL_PutAudioStreamData(stream, (IntPtr)p, samples.Length * 2);
    }

    public void Dispose()
    {
        if (stream == null) return;
        SDL_DestroyAudioStream(stream);
        stream = null;
    }
}
