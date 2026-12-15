// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Audio;

/// <summary>
/// Every game's route to the speakers: the program's device is opened through here, for the platform's mixer (<see cref="ForPlatform"/>,
/// for a game in the platform's world) or for a game's own mixer at its own format (<see cref="ForGame"/>, for the Classic game's channels,
/// whose output is played as it is mixed, at its own rate, not resampled), each under the player's master volume and mute. One per
/// program run.
/// </summary>
public sealed class SoundOutputs
{
    readonly Func<AudioFormat, IAudioDevice?> open;

    /// <param name="open">Opens the program's device at a format, or returns null (none available; logging the reason is up to the opener).</param>
    /// <param name="mixer">The platform's mixer the game was given at the services door, if any.</param>
    public SoundOutputs(Func<AudioFormat, IAudioDevice?> open, AudioMixer? mixer = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        this.open = open;
        Mixer = mixer;
    }

    /// <summary>The platform's mixer, or null when the game was given none.</summary>
    public AudioMixer? Mixer { get; }

    /// <summary>The player's master volume over every output opened after it is set, 0 to 1.</summary>
    public float MasterVolume { get; set => field = Math.Clamp(value, 0f, 1f); } = 1f;

    /// <summary>Whether no device is opened: every output then mixes only what a recording's amount hook asks for, as a muted run does.</summary>
    public bool Muted { get; set; }

    /// <summary>Returns an output for a game's own mixer, at its own format.</summary>
    public AudioOutput ForGame(AudioFormat format) => new(Muted ? null : open(format)) { Gain = MasterVolume };

    /// <summary>Returns an output for the platform's mixer (<see cref="Mixer"/>), at its format; none without a mixer.</summary>
    public AudioOutput ForPlatform() => Mixer is { } m ? ForGame(m.Format) : new AudioOutput();
}
