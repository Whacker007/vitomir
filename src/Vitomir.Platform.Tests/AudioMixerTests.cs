// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Diagnostics;
using System.Numerics;
using Vitomir.Platform.Audio;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The platform's mixer (<see cref="AudioMixer"/>): a clip played at the output's rate whatever its own, the buses and the
/// master, flat pans and placed sounds heard from the listener, loops, fades, the music's crossfade, the voices taken when
/// all are in use, the ends told, WAV read, and the same calls giving the same samples. Its cost is measured on request.
/// </summary>
public sealed class AudioMixerTests
{
    /// <summary>A sine of <paramref name="hz"/> at <paramref name="rate"/>, full scale times <paramref name="level"/>.</summary>
    static AudioClip Tone(double hz, double seconds, int rate = 22_050, double level = 0.5, int channels = 1)
    {
        int frames = (int)(seconds * rate);
        var s = new short[frames * channels];
        for (int i = 0; i < frames; i++)
            for (int c = 0; c < channels; c++) s[i * channels + c] = (short)(Math.Sin(2 * Math.PI * hz * i / rate) * short.MaxValue * level);
        return new AudioClip($"tone{hz}", rate, channels, s);
    }

    static short[] Render(AudioMixer m, int frames)
    {
        var out_ = new short[frames * 2];
        m.Render(out_, frames);
        return out_;
    }

    static double Rms(short[] stereo, int channel)
    {
        double sum = 0;
        int n = stereo.Length / 2;
        for (int i = 0; i < n; i++) sum += (double)stereo[i * 2 + channel] * stereo[i * 2 + channel];
        return Math.Sqrt(sum / n);
    }

    static int Crossings(short[] stereo, int channel)
    {
        int n = 0;
        for (int i = 1; i < stereo.Length / 2; i++)
            if ((stereo[(i - 1) * 2 + channel] < 0) != (stereo[i * 2 + channel] < 0)) n++;
        return n;
    }

    [Fact]
    public void A_clip_of_any_rate_plays_at_its_own_pitch_at_the_output_s_rate()
    {
        var m = new AudioMixer();
        m.Play(new PlayRequest(Tone(440, 2)));
        var out_ = Render(m, 48_000);   // one second
        Assert.InRange(Crossings(out_, 0), 870, 890);   // 440 Hz: 880 crossings a second
        Assert.InRange(Rms(out_, 0), 0.5 * short.MaxValue / Math.Sqrt(2) * 0.97, 0.5 * short.MaxValue / Math.Sqrt(2) * 1.03);

        var up = new AudioMixer();
        up.Play(new PlayRequest(Tone(440, 2)) { Pitch = 2f });
        Assert.InRange(Crossings(Render(up, 24_000), 0), 870, 890);   // an octave up: as many in half a second
    }

    [Fact]
    public void The_bus_the_master_and_the_volume_multiply()
    {
        var m = new AudioMixer();
        m.Play(new PlayRequest(Tone(300, 1)) { Bus = AudioBus.Voices, Volume = 0.5f });
        m.SetVolume(AudioBus.Voices, 0.5f);
        m.MasterVolume = 0.5f;
        Assert.Equal(0.5f, m.Volume(AudioBus.Voices));
        double expected = 0.5 * short.MaxValue / Math.Sqrt(2) * 0.125;
        Assert.InRange(Rms(Render(m, 24_000), 1), expected * 0.97, expected * 1.03);
        m.SetVolume(AudioBus.Voices, 3f);
        Assert.Equal(1f, m.Volume(AudioBus.Voices));   // clamped
    }

    [Fact]
    public void A_flat_sound_pans_and_a_placed_one_is_heard_from_where_it_is()
    {
        var left = new AudioMixer();
        left.Play(new PlayRequest(Tone(300, 1)) { Pan = -1f });
        var l = Render(left, 4_800);
        Assert.True(Rms(l, 0) > 1000 && Rms(l, 1) < 1);

        var placed = new AudioMixer();
        placed.Listen(Vector3.Zero, forward: Vector3.UnitY, up: Vector3.UnitZ);
        var near = placed.Play(new PlayRequest(Tone(300, 1)) { Position = new Vector3(2, 0, 0), MinDistance = 1, MaxDistance = 11 });
        var r = Render(placed, 4_800);
        Assert.True(Rms(r, 1) > 1000 && Rms(r, 0) < 1, "a sound to the listener's right is heard on the right");
        double atTwo = Rms(r, 1);
        placed.Move(near, new Vector3(6, 0, 0));
        Render(placed, 4_800);   // the gains ramp over a block
        double atSix = Rms(Render(placed, 4_800), 1);
        Assert.InRange(atSix / atTwo, 0.5 / 0.9 * 0.97, 0.5 / 0.9 * 1.03);   // falloff 0.9 at 2, 0.5 at 6
        placed.Move(near, new Vector3(20, 0, 0));
        Render(placed, 4_800);
        Assert.True(Rms(Render(placed, 4_800), 1) < 1, "beyond its farthest it is silent");
        Assert.Equal(1f, AudioMixer.Falloff(0.5f, 1, 11));
        Assert.Equal(0f, AudioMixer.Falloff(11f, 1, 11));
    }

    [Fact]
    public void A_sound_ends_and_says_so_a_loop_goes_on_and_a_stop_fades_out()
    {
        var m = new AudioMixer();
        var ended = new List<VoiceId>();
        m.Ended += ended.Add;
        var once = m.Play(new PlayRequest(Tone(300, 0.1)));
        var loop = m.Play(new PlayRequest(Tone(300, 0.1)) { Loop = true });
        Render(m, 24_000);
        Assert.Equal([once], ended);
        Assert.False(m.Playing(once));
        Assert.True(m.Playing(loop));
        m.Stop(loop, fadeSeconds: 0.25f);
        var fading = Render(m, 6_000);   // the first eighth of a second: louder at its start than at its end
        Assert.True(Rms(fading[..2_400], 0) > Rms(fading[^2_400..], 0) * 1.3, "the stop fades out");
        Assert.True(m.Playing(loop));
        Render(m, 12_000);
        Assert.False(m.Playing(loop));
        Assert.Equal([once, loop], ended);
        Assert.Equal(0, m.Voices);
    }

    [Fact]
    public void The_music_crossfades_and_a_full_mixer_takes_the_quietest_voice_not_kept()
    {
        var m = new AudioMixer();
        m.PlayMusic(Tone(200, 1), crossfadeSeconds: 0.5f);
        Render(m, 48_000);
        m.PlayMusic(Tone(400, 1), crossfadeSeconds: 0.5f);
        Assert.Equal(2, m.Voices);       // both while they cross
        Render(m, 48_000);
        Assert.Equal(1, m.Voices);       // the old one faded out
        Assert.InRange(Crossings(Render(m, 48_000), 0), 790, 810);   // the new music, looping

        var full = new AudioMixer();
        var quiet = full.Play(new PlayRequest(Tone(300, 5)) { Volume = 0.1f });
        for (int i = 1; i < AudioMixer.MaxVoices; i++) full.Play(new PlayRequest(Tone(300, 5)) { Volume = 0.5f });
        var more = full.Play(new PlayRequest(Tone(300, 5)));
        Assert.False(more.IsNone);
        Assert.False(full.Playing(quiet));
        Assert.Equal(AudioMixer.MaxVoices, full.Voices);

        var kept = new AudioMixer();
        for (int i = 0; i < AudioMixer.MaxVoices; i++) kept.Play(new PlayRequest(Tone(300, 5)) { Keep = true });
        Assert.True(kept.Play(new PlayRequest(Tone(300, 5))).IsNone);
    }

    [Fact]
    public void The_same_calls_give_the_same_samples()
    {
        static short[] Run()
        {
            var m = new AudioMixer();
            m.Listen(new Vector3(1, 2, 0), Vector3.UnitY, Vector3.UnitZ);
            m.Play(new PlayRequest(Tone(330, 1, channels: 2)) { Position = new Vector3(4, 4, 0), Pitch = 1.1f });
            m.PlayMusic(Tone(110, 0.5));
            m.Play(new PlayRequest(Tone(550, 0.3)) { Pan = 0.3f, FadeIn = 0.1f, Bus = AudioBus.Interface });
            return [.. Render(m, 7_000), .. Render(m, 13_000)];
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void A_WAV_is_read_in_8_or_16_bits_mono_or_stereo_and_anything_else_is_refused_by_name()
    {
        static byte[] Wav(short tag, short channels, int rate, short bits, byte[] data)
        {
            var b = new List<byte>();
            b.AddRange("RIFF"u8.ToArray()); b.AddRange(BitConverter.GetBytes(36 + data.Length)); b.AddRange("WAVE"u8.ToArray());
            b.AddRange("fmt "u8.ToArray()); b.AddRange(BitConverter.GetBytes(16)); b.AddRange(BitConverter.GetBytes(tag)); b.AddRange(BitConverter.GetBytes(channels));
            b.AddRange(BitConverter.GetBytes(rate)); b.AddRange(BitConverter.GetBytes(rate * channels * bits / 8)); b.AddRange(BitConverter.GetBytes((short)(channels * bits / 8)));
            b.AddRange(BitConverter.GetBytes(bits));
            b.AddRange("data"u8.ToArray()); b.AddRange(BitConverter.GetBytes(data.Length)); b.AddRange(data);
            return [.. b];
        }
        var m = new AudioMixer();
        var stereo16 = m.Decode("a.wav", Wav(1, 2, 44_100, 16, [0x00, 0x80, 0xFF, 0x7F, 0x01, 0x00, 0x02, 0x00]));
        Assert.Equal((44_100, 2, 2), (stereo16.Rate, stereo16.Channels, stereo16.Frames));
        Assert.Equal([short.MinValue, short.MaxValue, 1, 2], stereo16.Samples);
        var mono8 = m.Decode("b.wav", Wav(1, 1, 11_025, 8, [0, 128, 255]));
        Assert.Equal([short.MinValue, 0, 127 << 8], mono8.Samples);
        Assert.Contains("only PCM", Assert.Throws<InvalidDataException>(() => m.Decode("c.wav", Wav(2, 1, 8_000, 4, [0]))).Message);
        Assert.Contains("c.wav: not a WAV", Assert.Throws<InvalidDataException>(() => m.Decode("c.wav", "OggS0000000000"u8)).Message);
        Assert.Contains("24-bit", Assert.Throws<InvalidDataException>(() => m.Decode("d.wav", Wav(1, 1, 8_000, 24, [0, 0, 0]))).Message);
    }

    [Fact]
    public void The_loader_offers_the_mixer_at_the_services_door()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-audio-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "Only"));
            File.WriteAllText(Path.Combine(root, "Only", ModuleManifest.FileName),
                """{ "id": "only", "name": "module only", "version": "1.0.0", "platform": "2.0.0", "kind": "content", "dependencies": {} }""");
            var game = ModuleLoader.Load(new ModuleLoadOptions { ModuleFolders = [root], Game = new GameList("test", "the test game", ["only"]) });
            var audio = Assert.IsType<AudioMixer>(game.Services.Get<IAudio>());
            Assert.Equal(AudioMixer.DefaultRate, audio.Rate);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    /// <summary>
    /// What the mixer costs (the step's measurement; run with <c>VITOMIR_AUDIO_MEASURE</c> set to a file): ten seconds of
    /// output with 16, 32 and 64 voices, half placed and half flat, clips at 22,050 Hz, written as the milliseconds per second of
    /// sound and the share of one core that is.
    /// </summary>
    [Fact, Trait("Category", "Tool")]
    public void Its_cost_is_measured_when_asked()
    {
        var file = Environment.GetEnvironmentVariable("VITOMIR_AUDIO_MEASURE");
        Assert.SkipWhen(string.IsNullOrEmpty(file), "set VITOMIR_AUDIO_MEASURE to a file to measure the mixer");
        var lines = new List<string> { $"mixer at {AudioMixer.DefaultRate} Hz stereo, clips at 22,050 Hz, blocks of 1/60 s; {Environment.ProcessorCount} cores, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}" };
        foreach (int count in new[] { 64, 16, 32, 64 })   // 64 first and again: the first pass warms the code they share
        {
            var m = new AudioMixer();
            m.Listen(Vector3.Zero, Vector3.UnitY, Vector3.UnitZ);
            for (int i = 0; i < count; i++)
                m.Play(new PlayRequest(Tone(200 + i * 13, 3)) { Loop = true, Volume = 0.05f, Position = i % 2 == 0 ? new Vector3(i, 3, 0) : null, Pan = (i % 5 - 2) / 2f });
            var block = new short[800 * 2];
            for (int i = 0; i < 1_200; i++) m.Render(block, 800);   // warm: twenty seconds, past the compiler's tiers
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 600; i++) m.Render(block, 800);
            double msPerSecond = clock.Elapsed.TotalMilliseconds / 10;
            lines.Add($"{count} voices: {msPerSecond:F2} ms per second of sound ({msPerSecond / 10:F2}% of one core)");
        }
        File.WriteAllLines(file!, lines);
    }
}
