// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The platform's own mixer: every game in the platform's world plays its sound through it. It is written in C# and measured
// (AudioMixerMeasure): mixing 64 voices takes a small part of a core, so no native sound library is shipped.
using System.Buffers.Binary;
using System.Numerics;

namespace Vitomir.Platform.Audio;

/// <summary>
/// The platform's sound (<see cref="IAudio"/>) and the source its output pumps (<see cref="IAudioSource"/>): up to <see cref="MaxVoices"/>
/// voices mixed at <see cref="Rate"/> in stereo, each clip read at its own rate by linear interpolation, with its gains ramped across each
/// block so that nothing clicks. It is called from the main thread only, as the output is.
/// </summary>
public sealed class AudioMixer : IAudio, IAudioSource
{
    /// <summary>The output's rate, unless one is given.</summary>
    public const int DefaultRate = 48_000;

    /// <summary>The most voices mixed at once; a new sound beyond them takes over the quietest voice that isn't kept.</summary>
    public const int MaxVoices = 64;

    sealed class Voice(int id, PlayRequest request)
    {
        public readonly int Id = id;
        public readonly PlayRequest Request = request;
        public double At;
        public float Fade;          // the fade's gain now, 0 to 1
        public float FadeStep;      // per output frame
        public bool Stopping;
        public Vector3? Position = request.Position;
        public float LastLeft = float.NaN, LastRight;
        public long Started;
        public bool Done;
    }

    readonly List<Voice> voices = [];
    readonly float[] buses = [1f, 1f, 1f, 1f];
    float[] mix = [];
    int nextId;
    long started;
    Voice? music;
    Vector3 listener, ahead = Vector3.UnitY, upward = Vector3.UnitZ;

    public AudioMixer(int rate = DefaultRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rate, 8_000);
        Rate = rate;
    }

    public int Rate { get; }

    /// <summary>Stereo at <see cref="Rate"/>.</summary>
    public AudioFormat Format => new(Rate, 2);

    public float MasterVolume { get; set => field = Math.Clamp(value, 0f, 1f); } = 1f;

    public float Volume(AudioBus bus) => buses[(int)bus];

    public void SetVolume(AudioBus bus, float volume) => buses[(int)bus] = Math.Clamp(volume, 0f, 1f);

    public int Voices => voices.Count;

    public event Action<VoiceId>? Ended;

    public VoiceId Play(PlayRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (voices.Count >= MaxVoices)
        {
            var taken = voices.Where(v => !v.Request.Keep).OrderBy(Loudness).ThenBy(v => v.Started).FirstOrDefault();
            if (taken is null) return VoiceId.None;
            End(taken);
            voices.Remove(taken);
        }
        var voice = new Voice(++nextId, request) { Started = ++started };
        if (request.FadeIn > 0f) { voice.Fade = 0f; voice.FadeStep = 1f / (request.FadeIn * Rate); }
        else voice.Fade = 1f;
        voices.Add(voice);
        return new VoiceId(voice.Id);
    }

    public bool Playing(VoiceId voice) => Find(voice) is not null;

    public void Stop(VoiceId voice, float fadeSeconds = 0f)
    {
        if (Find(voice) is not { } v) return;
        if (fadeSeconds <= 0f) { End(v); voices.Remove(v); return; }
        v.Stopping = true;
        v.FadeStep = -1f / (fadeSeconds * Rate);
    }

    public void Move(VoiceId voice, Vector3 position)
    {
        if (Find(voice) is { } v && v.Position is not null) v.Position = position;
    }

    public void Listen(Vector3 position, Vector3 forward, Vector3 up)
    {
        listener = position;
        if (forward.LengthSquared() > 0f) ahead = Vector3.Normalize(forward);
        if (up.LengthSquared() > 0f) upward = Vector3.Normalize(up);
    }

    public void PlayMusic(AudioClip? clip, float crossfadeSeconds = 1f)
    {
        if (music is not null && voices.Contains(music)) Stop(new VoiceId(music.Id), crossfadeSeconds);
        music = null;
        if (clip is null) return;
        var id = Play(new PlayRequest(clip) { Bus = AudioBus.Music, Loop = true, FadeIn = Math.Max(crossfadeSeconds, 0f), Keep = true });
        music = Find(id);
    }

    public AudioClip Decode(string name, ReadOnlySpan<byte> file) => Wav.Read(name, file);

    /// <summary>Mixes the next <paramref name="frames"/> stereo frames: every voice, reporting their ends afterwards.</summary>
    public void Render(Span<short> into, int frames)
    {
        int samples = frames * 2;
        if (mix.Length < samples) mix = new float[samples];
        var acc = mix.AsSpan(0, samples);
        acc.Clear();
        var right = Vector3.Cross(ahead, upward);
        right = right.LengthSquared() > 0f ? Vector3.Normalize(right) : Vector3.UnitX;
        foreach (var v in voices) Mix(v, acc, frames, right);
        for (int i = 0; i < samples; i++)
            into[i] = (short)Math.Clamp(MathF.Round(acc[i] * MasterVolume), short.MinValue, short.MaxValue);
        for (int i = voices.Count - 1; i >= 0; i--)
            if (voices[i].Done) { var done = voices[i]; voices.RemoveAt(i); Ended?.Invoke(new VoiceId(done.Id)); }
    }

    void Mix(Voice v, Span<float> acc, int frames, Vector3 right)
    {
        var r = v.Request;
        var clip = r.Clip;
        var (left, rightGain) = Gains(v, right);
        float fromLeft = float.IsNaN(v.LastLeft) ? left : v.LastLeft, fromRight = float.IsNaN(v.LastLeft) ? rightGain : v.LastRight;
        v.LastLeft = left;
        v.LastRight = rightGain;
        double step = clip.Rate / (double)Rate * Math.Max(r.Pitch, 0.01f);
        int count = clip.Frames;
        var s = clip.Samples;
        bool stereo = clip.Channels == 2;
        for (int f = 0; f < frames; f++)
        {
            if (v.At >= count)
            {
                if (!r.Loop || count == 0) { v.Done = true; return; }
                v.At %= count;
            }
            int i = (int)v.At;
            float t = (float)(v.At - i);
            int j = i + 1;
            if (j >= count) j = r.Loop ? 0 : -1;
            float l, rr;
            if (stereo)
            {
                l = Lerp(s[i * 2], j < 0 ? 0 : s[j * 2], t);
                rr = Lerp(s[i * 2 + 1], j < 0 ? 0 : s[j * 2 + 1], t);
            }
            else l = rr = Lerp(s[i], j < 0 ? 0 : s[j], t);
            float ramp = frames > 1 ? f / (float)(frames - 1) : 1f;
            float gl = fromLeft + (left - fromLeft) * ramp, gr = fromRight + (rightGain - fromRight) * ramp;
            acc[f * 2] += l * gl * v.Fade;
            acc[f * 2 + 1] += rr * gr * v.Fade;
            if (v.FadeStep != 0f)
            {
                v.Fade = Math.Clamp(v.Fade + v.FadeStep, 0f, 1f);
                if (v.Fade <= 0f && v.Stopping) { v.Done = true; return; }
                if (v.Fade >= 1f && !v.Stopping) v.FadeStep = 0f;
            }
            v.At += step;
        }
    }

    /// <summary>Returns the voice's left and right gains now: its volume, its bus's, and its pan, flat or from where it is.</summary>
    (float Left, float Right) Gains(Voice v, Vector3 right)
    {
        var r = v.Request;
        float gain = Math.Clamp(r.Volume, 0f, 1f) * buses[(int)r.Bus];
        float pan = Math.Clamp(r.Pan, -1f, 1f);
        if (v.Position is { } p)
        {
            var toward = p - listener;
            float d = toward.Length();
            gain *= Falloff(d, r.MinDistance, r.MaxDistance);
            pan = d > 1e-4f ? Math.Clamp(Vector3.Dot(toward / d, right), -1f, 1f) : 0f;
        }
        return (gain * Math.Min(1f, 1f - pan), gain * Math.Min(1f, 1f + pan));
    }

    /// <summary>Returns a distance falloff: full within <paramref name="min"/>, silent beyond <paramref name="max"/>, and a straight fall between.</summary>
    public static float Falloff(float distance, float min, float max)
    {
        if (distance <= min) return 1f;
        if (distance >= max || max <= min) return 0f;
        return 1f - (distance - min) / (max - min);
    }

    float Loudness(Voice v)
    {
        var (l, r) = Gains(v, Vector3.UnitX);
        return Math.Max(l, r) * v.Fade;
    }

    static float Lerp(float a, float b, float t) => a + (b - a) * t;

    Voice? Find(VoiceId id) => id.IsNone ? null : voices.FirstOrDefault(v => v.Id == id.Value);

    void End(Voice v) => Ended?.Invoke(new VoiceId(v.Id));
}

/// <summary>Reads a WAV file's PCM (8-bit unsigned or 16-bit signed, mono or stereo) as a clip.</summary>
public static class Wav
{
    public static AudioClip Read(string name, ReadOnlySpan<byte> file)
    {
        if (file.Length < 12 || !file[..4].SequenceEqual("RIFF"u8) || !file[8..12].SequenceEqual("WAVE"u8))
            throw new InvalidDataException($"{name}: not a WAV file (no RIFF/WAVE header)");
        int at = 12, channels = 0, rate = 0, bits = 0;
        bool format = false;
        while (at + 8 <= file.Length)
        {
            var id = file.Slice(at, 4);
            int size = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(at + 4, 4));
            int body = at + 8;
            if (size < 0 || body + size > file.Length) size = file.Length - body;   // a data chunk cut short is read as far as it goes
            if (id.SequenceEqual("fmt "u8))
            {
                if (size < 16) throw new InvalidDataException($"{name}: its format chunk is {size} bytes");
                int tag = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body + 2, 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(body + 4, 4));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body + 14, 2));
                if (tag == 0xFFFE && size >= 26) tag = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body + 24, 2));   // extensible: its sub-format
                if (tag != 1) throw new InvalidDataException($"{name}: its samples are coded (format {tag}); only PCM is read");
                if (channels is not (1 or 2)) throw new InvalidDataException($"{name}: {channels} channels; mono or stereo is read");
                if (bits is not (8 or 16)) throw new InvalidDataException($"{name}: {bits}-bit samples; 8 or 16 bits are read");
                format = true;
            }
            else if (id.SequenceEqual("data"u8))
            {
                if (!format) throw new InvalidDataException($"{name}: its data comes before its format");
                var data = file.Slice(body, size);
                int frameBytes = channels * bits / 8;
                int count = data.Length / frameBytes * channels;
                var samples = new short[count];
                if (bits == 16)
                    for (int i = 0; i < count; i++) samples[i] = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(i * 2, 2));
                else
                    for (int i = 0; i < count; i++) samples[i] = (short)((data[i] - 128) << 8);
                return new AudioClip(name, rate, channels, samples);
            }
            at = body + size + (size & 1);
        }
        throw new InvalidDataException($"{name}: no {(format ? "data" : "format")} chunk");
    }
}
