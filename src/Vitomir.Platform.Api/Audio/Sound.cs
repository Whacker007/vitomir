// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Audio;

/// <summary>The bus a sound is mixed on, each with its own volume under the master volume; the player's settings turn them up and down.</summary>
[Preview]
public enum AudioBus
{
    Effects,
    Music,
    Voices,
    Interface,
}

/// <summary>A decoded sound: interleaved signed 16-bit samples, <see cref="Channels"/> (1 or 2) per frame, at <see cref="Rate"/>.</summary>
[Preview]
public sealed class AudioClip
{
    public AudioClip(string name, int rate, int channels, short[] samples)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentOutOfRangeException.ThrowIfLessThan(rate, 1);
        if (channels is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(channels), channels, "a clip is mono or stereo");
        if (samples.Length % channels != 0) throw new ArgumentException($"{samples.Length} samples are not whole frames of {channels}", nameof(samples));
        Name = name;
        Rate = rate;
        Channels = channels;
        Samples = samples;
    }

    public string Name { get; }
    public int Rate { get; }
    public int Channels { get; }
    public short[] Samples { get; }

    /// <summary>The number of frames.</summary>
    public int Frames => Samples.Length / Channels;

    /// <summary>Its length in seconds.</summary>
    public double Seconds => Frames / (double)Rate;
}

/// <summary>A playing sound (<see cref="IAudio.Play"/>); 0 means none.</summary>
[Preview]
public readonly record struct VoiceId(int Value)
{
    public static VoiceId None => default;

    public bool IsNone => Value == 0;
}

/// <summary>
/// What to play and how. Without a <see cref="Position"/> the sound is flat, panned by <see cref="Pan"/> (−1 left to 1 right). With
/// one it is placed in the world and heard from the listener: full volume within <see cref="MinDistance"/>, silent beyond
/// <see cref="MaxDistance"/>, fading in between, and panned by its position.
/// </summary>
[Preview]
public sealed record PlayRequest(AudioClip Clip)
{
    public AudioBus Bus { get; init; } = AudioBus.Effects;

    /// <summary>0 to 1.</summary>
    public float Volume { get; init; } = 1f;

    /// <summary>−1 (left) to 1 (right), for a flat sound.</summary>
    public float Pan { get; init; }

    /// <summary>The playback rate factor: 1 is as recorded, 2 is an octave up.</summary>
    public float Pitch { get; init; } = 1f;

    public bool Loop { get; init; }

    /// <summary>Seconds to fade in from silence.</summary>
    public float FadeIn { get; init; }

    public Vector3? Position { get; init; }

    public float MinDistance { get; init; } = 1f;

    public float MaxDistance { get; init; } = 30f;

    /// <summary>Whether the voice is kept: when every voice is in use, an unkept voice can be taken for a new sound, a kept one never is.</summary>
    public bool Keep { get; init; }
}

/// <summary>
/// The platform's sound (a service, requested at the services door): sounds played on buses, flat or placed in the world and heard
/// from a listener, music that crossfades, and each bus's volume under a master volume. Sound is presentation: what a game does
/// never depends on when a sound ends, so <see cref="Ended"/> is for presentation only. A game with its own mixer (like the Classic
/// game, with the original's rules for its channels) brings it, and the platform plays that mixer's output instead.
/// </summary>
[Preview]
public interface IAudio
{
    /// <summary>The output's rate: every clip is played at this rate, whatever its own.</summary>
    int Rate { get; }

    /// <summary>The master volume, 0 to 1, over every bus.</summary>
    float MasterVolume { get; set; }

    /// <summary>Returns a bus's volume, 0 to 1.</summary>
    float Volume(AudioBus bus);

    void SetVolume(AudioBus bus, float volume);

    /// <summary>Starts a sound; returns its voice, or <see cref="VoiceId.None"/> when every voice is kept.</summary>
    VoiceId Play(PlayRequest request);

    /// <summary>Returns whether the voice is still playing.</summary>
    bool Playing(VoiceId voice);

    /// <summary>Stops a voice, immediately or by fading out over <paramref name="fadeSeconds"/>.</summary>
    void Stop(VoiceId voice, float fadeSeconds = 0f);

    /// <summary>Moves a placed voice.</summary>
    void Move(VoiceId voice, Vector3 position);

    /// <summary>Where the sounds are heard from, and which way is ahead and up.</summary>
    void Listen(Vector3 position, Vector3 forward, Vector3 up);

    /// <summary>Sets the music: <paramref name="clip"/> loops on the music bus, fading in as the previous music fades out; null stops it.</summary>
    void PlayMusic(AudioClip? clip, float crossfadeSeconds = 1f);

    /// <summary>The voices playing now, including the music's.</summary>
    int Voices { get; }

    /// <summary>Raised when a voice ends (its sound finished, or it was stopped), as the output is mixed.</summary>
    event Action<VoiceId>? Ended;

    /// <summary>Loads a sound file (WAV, 8- or 16-bit PCM, mono or stereo) as a clip; a file it can't read is refused with the reason.</summary>
    AudioClip Decode(string name, ReadOnlySpan<byte> file);
}
