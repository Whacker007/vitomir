// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The platform's sound output.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Audio;

/// <summary>The format of the samples a source produces and a device accepts: interleaved signed 16-bit, <see cref="Channels"/> per frame.</summary>
[Preview]
public readonly record struct AudioFormat(int Rate, int Channels)
{
    /// <summary>The frames in a tenth of a second: the minimum an output keeps queued (<see cref="AudioOutput.Ahead"/>).</summary>
    public int Tenth => Rate / 10;
}

/// <summary>
/// A module's sound, as the platform pulls it: PCM produced on request, on the main thread, at the source's own rate. The Classic
/// module's source is 1.1's mixer (22,050 Hz, stereo); what it mixes and how is up to the module.
/// </summary>
[Preview]
public interface IAudioSource
{
    /// <summary>The rate and channels it produces.</summary>
    AudioFormat Format { get; }

    /// <summary>Produces the next <paramref name="frames"/> frames into <paramref name="into"/> (frames × channels samples).</summary>
    void Render(Span<short> into, int frames);
}

/// <summary>
/// Where the sound goes: the host's device (SDL's, opened at the source's format), a queue the speakers drain on their own. The
/// platform never refers to SDL directly; a test supplies one that counts.
/// </summary>
[Preview]
public interface IAudioDevice : IDisposable
{
    /// <summary>The format it was opened at.</summary>
    AudioFormat Format { get; }

    /// <summary>The queued frames the speakers haven't played yet.</summary>
    int Queued { get; }

    /// <summary>The host's clock, in nanoseconds: how long since the last pump.</summary>
    ulong NowNs { get; }

    /// <summary>Queues <paramref name="samples"/> (whole frames) after what is already there.</summary>
    void Queue(ReadOnlySpan<short> samples);
}

/// <summary>
/// The platform's audio output. Once a frame, on the main thread, it tops up the device's queue from a module's source (at least
/// <see cref="Ahead"/>, more after a long frame: <see cref="OutputQueue"/>) and reports how much it mixed.
/// <para>The amount hook (<c>amount</c> on <see cref="Pump"/>) is given the frames the device wants (0 with no device) and returns how
/// many to mix. A recording writes the number down, and a replay returns the recorded number whatever this machine's device played,
/// because a channel ending affects the game (a document's voice ending, 1.1's <c>ReadPane</c>) and the mixer ends its channels as it
/// mixes them. With no device (a muted or headless run) only the hook's frames are mixed, then dropped; with neither, nothing is
/// mixed, as a muted run of 1.1's mixer always did.</para>
/// </summary>
[Preview]
public sealed class AudioOutput(IAudioDevice? device = null) : IDisposable
{
    short[] buffer = [];
    ulong lastPump;

    /// <summary>The device, or null when there is no output (headless, muted, or no device would open).</summary>
    public IAudioDevice? Device => device;

    /// <summary>Whether the sound goes anywhere.</summary>
    public bool Live => device is not null;

    /// <summary>The minimum kept queued ahead of the speakers, in frames: a tenth of a second unless set.</summary>
    public int Ahead { get => ahead ?? device?.Format.Tenth ?? 0; set => ahead = value; }
    int? ahead;

    /// <summary>Receives a copy of everything sent to the device (for <c>--record-sound</c>'s file), but not what a pump with no device mixed and dropped.</summary>
    public Action<ReadOnlySpan<short>>? Tap { get; set; }

    /// <summary>
    /// The player's master volume for everything this output plays, 0 to 1 (the platform's <c>SoundOutputs.MasterVolume</c>). It is
    /// applied only to what the device receives, so a recording tap and the samples a source mixed are unchanged. At 1 (the default)
    /// nothing is touched.
    /// </summary>
    public float Gain { get; set => field = Math.Clamp(value, 0f, 1f); } = 1f;

    /// <summary>The frames mixed by the last <see cref="Pump"/>.</summary>
    public int LastFrames { get; private set; }

    /// <summary>All the frames mixed since the output was created.</summary>
    public long Frames { get; private set; }

    /// <summary>
    /// Tops up one frame's worth from <paramref name="source"/>: mixes and queues the frames the device wants (its queue up to
    /// <see cref="Ahead"/>, or to one and a half times the gap since the last pump), or what <paramref name="amount"/> returns for
    /// that. Returns the frames mixed. A source in a different format from the device's is refused.
    /// </summary>
    public int Pump(IAudioSource source, Func<int, int>? amount = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var format = source.Format;
        int wanted;
        if (device is not null)
        {
            if (device.Format != format) throw new InvalidOperationException($"a {format} source into a device opened at {device.Format}");
            int queued = device.Queued;
            ulong now = device.NowNs;
            int least = Ahead;
            int keep = lastPump == 0 ? least : OutputQueue.Frames(least, (now - lastPump) / 1e9, format.Rate);
            lastPump = now;
            wanted = keep - queued;
            if (amount is not null) wanted = amount(Math.Max(wanted, 0));
        }
        else wanted = amount?.Invoke(0) ?? 0;
        LastFrames = 0;
        if (wanted <= 0) return 0;
        int samples = wanted * format.Channels;
        if (buffer.Length < samples) buffer = new short[samples];
        var mixed = buffer.AsSpan(0, samples);
        source.Render(mixed, wanted);
        if (device is not null)
        {
            Tap?.Invoke(mixed);
            if (Gain < 1f)
                for (int i = 0; i < mixed.Length; i++) mixed[i] = (short)MathF.Round(mixed[i] * Gain);
            device.Queue(mixed);
        }
        LastFrames = wanted;
        Frames += wanted;
        return wanted;
    }

    public void Dispose() => device?.Dispose();
}
