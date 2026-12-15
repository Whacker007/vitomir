// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

namespace Vitomir.Platform.Core;

/// <summary>
/// One stream of random numbers: xoshiro256** (Blackman and Vigna, 2018), seeded through SplitMix64. It uses exact integer
/// arithmetic, so a stream gives the same numbers on every machine.
/// </summary>
public sealed class Rng
{
    ulong s0, s1, s2, s3;

    internal JsonNode Keep() => new JsonArray(s0.ToString(CultureInfo.InvariantCulture), s1.ToString(CultureInfo.InvariantCulture),
        s2.ToString(CultureInfo.InvariantCulture), s3.ToString(CultureInfo.InvariantCulture), Draws);

    internal void Restore(JsonNode state)
    {
        var a = state.AsArray();
        s0 = ulong.Parse(a[0]!.GetValue<string>(), CultureInfo.InvariantCulture);
        s1 = ulong.Parse(a[1]!.GetValue<string>(), CultureInfo.InvariantCulture);
        s2 = ulong.Parse(a[2]!.GetValue<string>(), CultureInfo.InvariantCulture);
        s3 = ulong.Parse(a[3]!.GetValue<string>(), CultureInfo.InvariantCulture);
        Draws = a[4]!.GetValue<long>();
    }

    /// <summary>Creates a stream seeded from <paramref name="seed"/> (its four words produced by SplitMix64).</summary>
    public Rng(ulong seed)
    {
        ulong x = seed;
        s0 = SplitMix(ref x); s1 = SplitMix(ref x); s2 = SplitMix(ref x); s3 = SplitMix(ref x);
    }

    static ulong SplitMix(ref ulong x)
    {
        ulong z = x += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>How many numbers this stream has given (for traces).</summary>
    public long Draws { get; private set; }

    /// <summary>Returns the stream's next 64 bits (xoshiro256**).</summary>
    public ulong NextULong()
    {
        Draws++;
        ulong result = BitOperations.RotateLeft(s1 * 5, 7) * 9;
        ulong t = s1 << 17;
        s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3;
        s2 ^= t;
        s3 = BitOperations.RotateLeft(s3, 45);
        return result;
    }

    /// <summary>Returns a whole number from 0 up to but not including <paramref name="bound"/>, without bias (Lemire's method).</summary>
    public int NextInt(int bound)
    {
        if (bound <= 0) throw new ArgumentOutOfRangeException(nameof(bound));
        ulong b = (ulong)bound;
        while (true)
        {
            ulong x = NextULong();
            UInt128 m = (UInt128)x * b;
            ulong low = (ulong)m;
            if (low >= b || low >= unchecked(0UL - b) % b) return (int)(ulong)(m >> 64);
        }
    }

    /// <summary>Returns a number in [0, 1) with 24 random bits, exact in single precision.</summary>
    public float NextFloat() => (NextULong() >> 40) * (1f / (1 << 24));

    /// <summary>Returns a number in [<paramref name="lo"/>, <paramref name="hi"/>).</summary>
    public float NextFloat(float lo, float hi) => lo + (hi - lo) * NextFloat();

    /// <summary>Rolls a ten-sided die, 1 to 10 (the rules package's d10).</summary>
    public int NextD10() => NextInt(10) + 1;
}

/// <summary>
/// The world's random streams, one per purpose. A stream is keyed by the world's seed and its purpose's name, so a draw added for
/// one purpose never shifts another's. Streams are created the first time a purpose asks and last as long as the world.
/// </summary>
public sealed class RandomStreams : IKeptState
{
    readonly Dictionary<string, Rng> streams = new(StringComparer.Ordinal);

    JsonNode IKeptState.Keep()
    {
        var o = new JsonObject();
        foreach (var (purpose, rng) in streams.OrderBy(kv => kv.Key, StringComparer.Ordinal)) o[purpose] = rng.Keep();
        return o;
    }

    void IKeptState.Restore(JsonNode state)
    {
        streams.Clear();
        foreach (var (purpose, rng) in state.AsObject()) For(purpose).Restore(rng!);
    }

    /// <summary>Creates the world's streams, each seeded from <paramref name="worldSeed"/>.</summary>
    public RandomStreams(ulong worldSeed) { WorldSeed = worldSeed; }

    /// <summary>The world's seed, from which every stream's seed is derived.</summary>
    public ulong WorldSeed { get; }

    /// <summary>
    /// Returns the stream for a named purpose, created the first time it is asked for and seeded from the world's seed and the
    /// purpose's hash. The same purpose always returns the same stream.
    /// </summary>
    public Rng For(string purpose)
    {
        if (!streams.TryGetValue(purpose, out var rng))
            streams[purpose] = rng = new Rng(WorldSeed ^ Fnv1a64.Of(purpose));
        return rng;
    }
}
