// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Buffers.Binary;
using System.Text;

namespace Vitomir.Platform.Core;

/// <summary>
/// FNV-1a, 64 bits: the platform's hash for digests (comparing two runs tick by tick) and for keying random streams by purpose.
/// Not for security. Every multi-byte value is added little-endian, so the hash is the same on any machine.
/// </summary>
public struct Fnv1a64
{
    /// <summary>FNV-1a's 64-bit offset basis (the hash of nothing) and prime.</summary>
    public const ulong OffsetBasis = 14695981039346656037UL, Prime = 1099511628211UL;

    /// <summary>The hash of everything added so far.</summary>
    public ulong Value;

    /// <summary>Creates a hash with nothing added yet.</summary>
    public Fnv1a64() { Value = OffsetBasis; }

    /// <summary>Adds bytes, in order.</summary>
    public void Add(ReadOnlySpan<byte> bytes)
    {
        ulong h = Value;
        foreach (byte b in bytes) { h ^= b; h *= Prime; }
        Value = h;
    }

    /// <summary>Adds a number as its eight bytes, least significant first.</summary>
    public void Add(ulong v)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(b, v);
        Add(b);
    }

    /// <summary>Adds a number as its eight bytes, least significant first.</summary>
    public void Add(long v) => Add(unchecked((ulong)v));
    /// <summary>Adds a number as eight bytes (its 32 bits widened, unsigned), least significant first.</summary>
    public void Add(int v) => Add(unchecked((ulong)(uint)v));
    /// <summary>Adds a number's exact bits as eight bytes (its 32 bits widened), least significant first.</summary>
    public void Add(float v) => Add(unchecked((ulong)(uint)BitConverter.SingleToInt32Bits(v)));

    /// <summary>Adds text as its UTF-8 bytes.</summary>
    public void Add(string s) => Add(Encoding.UTF8.GetBytes(s));

    /// <summary>Returns the hash of a text's UTF-8 bytes on their own.</summary>
    public static ulong Of(string s)
    {
        var h = new Fnv1a64();
        h.Add(s);
        return h.Value;
    }
}
