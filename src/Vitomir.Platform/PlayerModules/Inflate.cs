// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// **A raw Deflate decoder (RFC 1951) writing into one growing output**, so a block may reach back into what earlier blocks wrote.
/// A cabinet's MSZIP compression is Deflate in blocks of 32 KB of output each, every block a Deflate stream of its own whose
/// back-references may reach into the blocks before it (the window carries over); .NET's <c>DeflateStream</c> cannot be given
/// that window, so the cabinet reader decodes its blocks with this. Ours (2026-12-02).
/// </summary>
sealed class Inflate
{
    readonly List<byte> output;
    byte[] input = [];
    int position, bitBuffer, bitCount;

    public Inflate(List<byte> output) => this.output = output;

    /// <summary>Decodes one complete Deflate stream from <paramref name="data"/>, appending to the output.</summary>
    public void Block(byte[] data, int offset)
    {
        input = data; position = offset; bitBuffer = 0; bitCount = 0;
        bool last;
        do
        {
            last = Bits(1) == 1;
            switch (Bits(2))
            {
                case 0: Stored(); break;
                case 1: Codes(FixedLengths, FixedDistances); break;
                case 2: Dynamic(); break;
                default: throw new InvalidDataException("a Deflate block of the reserved kind");
            }
        } while (!last);
    }

    int Bits(int need)
    {
        while (bitCount < need)
        {
            if (position >= input.Length) throw new InvalidDataException("a Deflate stream ends early");
            bitBuffer |= input[position++] << bitCount;
            bitCount += 8;
        }
        int value = bitBuffer & ((1 << need) - 1);
        bitBuffer >>= need; bitCount -= need;
        return value;
    }

    void Stored()
    {
        bitBuffer = 0; bitCount = 0;                                         // to the byte
        if (position + 4 > input.Length) throw new InvalidDataException("a Deflate stream ends early");
        int length = input[position] | input[position + 1] << 8, check = input[position + 2] | input[position + 3] << 8;
        position += 4;
        if ((length ^ 0xffff) != check) throw new InvalidDataException("a stored Deflate block's length does not check");
        if (position + length > input.Length) throw new InvalidDataException("a Deflate stream ends early");
        for (int i = 0; i < length; i++) output.Add(input[position++]);
    }

    /// <summary>A canonical Huffman code: how many codes of each length, and the symbols in code order.</summary>
    sealed class Huffman
    {
        public readonly short[] Counts = new short[16];
        public readonly short[] Symbols;

        public Huffman(ReadOnlySpan<byte> lengths)
        {
            Symbols = new short[lengths.Length];
            foreach (var l in lengths) Counts[l]++;
            Counts[0] = 0;
            var offsets = new short[16];
            for (int i = 1; i < 15; i++) offsets[i + 1] = (short)(offsets[i] + Counts[i]);
            for (short s = 0; s < lengths.Length; s++)
                if (lengths[s] != 0) Symbols[offsets[lengths[s]]++] = s;
        }
    }

    int Decode(Huffman h)
    {
        int code = 0, first = 0, index = 0;
        for (int length = 1; length < 16; length++)
        {
            code |= Bits(1);
            int count = h.Counts[length];
            if (code - count < first) return h.Symbols[index + (code - first)];
            index += count; first += count; first <<= 1; code <<= 1;
        }
        throw new InvalidDataException("a Deflate code that is no code");
    }

    static readonly short[] LengthBase = [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];
    static readonly short[] LengthExtra = [0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0];
    static readonly short[] DistanceBase = [1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577];
    static readonly short[] DistanceExtra = [0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13];

    static readonly Huffman FixedLengths = new([.. Enumerable.Range(0, 288).Select(i => (byte)(i < 144 ? 8 : i < 256 ? 9 : i < 280 ? 7 : 8))]);
    static readonly Huffman FixedDistances = new([.. Enumerable.Repeat((byte)5, 30)]);

    void Codes(Huffman lengths, Huffman distances)
    {
        while (true)
        {
            int symbol = Decode(lengths);
            if (symbol < 256) { output.Add((byte)symbol); continue; }
            if (symbol == 256) return;
            symbol -= 257;
            if (symbol >= 29) throw new InvalidDataException("a Deflate length that is no length");
            int length = LengthBase[symbol] + Bits(LengthExtra[symbol]);
            int d = Decode(distances);
            if (d >= 30) throw new InvalidDataException("a Deflate distance that is no distance");
            int distance = DistanceBase[d] + Bits(DistanceExtra[d]);
            int from = output.Count - distance;
            if (from < 0) throw new InvalidDataException("a Deflate distance before the start");
            for (int i = 0; i < length; i++) output.Add(output[from + i]);
        }
    }

    static readonly byte[] Order = [16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15];

    void Dynamic()
    {
        int literals = Bits(5) + 257, distances = Bits(5) + 1, codeLengths = Bits(4) + 4;
        if (literals > 286 || distances > 30) throw new InvalidDataException("a Deflate block with too many codes");
        var lengths = new byte[320];
        for (int i = 0; i < codeLengths; i++) lengths[Order[i]] = (byte)Bits(3);
        var lengthCode = new Huffman(lengths.AsSpan(0, 19));
        Array.Clear(lengths);
        for (int i = 0; i < literals + distances;)
        {
            int symbol = Decode(lengthCode);
            if (symbol < 16) { lengths[i++] = (byte)symbol; continue; }
            byte repeat = 0;
            int times;
            if (symbol == 16)
            {
                if (i == 0) throw new InvalidDataException("a Deflate repeat with nothing before it");
                repeat = lengths[i - 1]; times = 3 + Bits(2);
            }
            else times = symbol == 17 ? 3 + Bits(3) : 11 + Bits(7);
            if (i + times > literals + distances) throw new InvalidDataException("a Deflate repeat past the codes");
            while (times-- > 0) lengths[i++] = repeat;
        }
        Codes(new Huffman(lengths.AsSpan(0, literals)), new Huffman(lengths.AsSpan(literals, distances)));
    }
}
