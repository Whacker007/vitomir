// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// A compound file (Microsoft's "structured storage", MS-CFB; a Windows Installer package is one): sectors chained by an allocation
/// table, a directory of named streams, and small streams kept in a mini stream of their own. Read-only, with every stream read whole.
/// Vitomir's own. [Q157]
/// </summary>
public sealed class CompoundFile
{
    static readonly byte[] Signature = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    const uint End = 0xFFFFFFFE;                          // a chain's end; above it, unused sectors

    readonly byte[] file;
    readonly int sectorSize, miniSectorSize, miniCutoff;
    readonly uint[] fat;
    readonly uint[] miniFat = [];
    readonly byte[] miniStream = [];

    /// <summary>The streams by their names (the directory's names as stored: a Windows Installer package's are encoded).</summary>
    public IReadOnlyDictionary<string, (uint Start, long Size)> Streams { get; }

    public static bool Is(ReadOnlySpan<byte> head) => head.StartsWith(Signature);

    public CompoundFile(byte[] file)
    {
        this.file = file;
        if (!Is(file)) throw new InvalidDataException("not a compound file");
        sectorSize = 1 << BitConverter.ToUInt16(file, 30);
        miniSectorSize = 1 << BitConverter.ToUInt16(file, 32);
        uint directoryStart = BitConverter.ToUInt32(file, 48);
        miniCutoff = (int)BitConverter.ToUInt32(file, 56);
        uint miniFatStart = BitConverter.ToUInt32(file, 60), difatStart = BitConverter.ToUInt32(file, 68);
        int fatSectors = (int)BitConverter.ToUInt32(file, 44), difatSectors = (int)BitConverter.ToUInt32(file, 72);

        var fatList = new List<uint>();
        for (int i = 0; i < 109 && fatList.Count < fatSectors; i++) fatList.Add(BitConverter.ToUInt32(file, 76 + i * 4));
        for (uint d = difatStart; difatSectors-- > 0 && d < End && fatList.Count < fatSectors;)
        {
            int at = Offset(d), per = sectorSize / 4 - 1;
            for (int i = 0; i < per && fatList.Count < fatSectors; i++) fatList.Add(BitConverter.ToUInt32(file, at + i * 4));
            d = BitConverter.ToUInt32(file, at + per * 4);
        }
        fat = new uint[fatList.Count * sectorSize / 4];
        for (int s = 0; s < fatList.Count; s++)
            Buffer.BlockCopy(file, Offset(fatList[s]), fat, s * sectorSize, sectorSize);

        var directory = Chain(directoryStart, long.MaxValue);
        var streams = new Dictionary<string, (uint, long)>(StringComparer.Ordinal);
        for (int at = 0; at + 128 <= directory.Length; at += 128)
        {
            int nameBytes = BitConverter.ToUInt16(directory, at + 64), type = directory[at + 66];
            if (type == 0 || nameBytes < 2) continue;
            var name = Encoding.Unicode.GetString(directory, at, Math.Min(nameBytes, 64) - 2);
            uint start = BitConverter.ToUInt32(directory, at + 116);
            long size = BitConverter.ToUInt32(directory, at + 120);
            if (type == 5) miniStream = Chain(start, size);                    // the root: its stream is the mini stream
            else if (type == 2) streams.TryAdd(name, (start, size));
        }
        if (miniFatStart < End)
        {
            var bytes = Chain(miniFatStart, long.MaxValue);
            miniFat = new uint[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, miniFat, 0, miniFat.Length * 4);
        }
        Streams = streams;
    }

    int Offset(uint sector)
    {
        long at = (long)(sector + 1) * sectorSize;
        if (at + sectorSize > file.Length) throw new InvalidDataException("a compound file's sector past its end");
        return (int)at;
    }

    byte[] Chain(uint start, long size)
    {
        var data = new MemoryStream();
        for (uint s = start, guard = 0; s < End && data.Length < size; s = fat[s])
        {
            if (++guard > fat.Length || s >= fat.Length) throw new InvalidDataException("a compound file's chain that loops or runs off");
            data.Write(file, Offset(s), sectorSize);
        }
        if (size != long.MaxValue) data.SetLength(Math.Min(size, data.Length));
        return data.ToArray();
    }

    /// <summary>Returns a stream's bytes by its stored name.</summary>
    public byte[] Read(string name)
    {
        var (start, size) = Streams[name];
        if (size >= miniCutoff) return Chain(start, size);
        var data = new MemoryStream();
        for (uint s = start, guard = 0; s < End && data.Length < size; s = miniFat[s])
        {
            if (++guard > miniFat.Length || s >= miniFat.Length) throw new InvalidDataException("a compound file's small-stream chain that loops or runs off");
            data.Write(miniStream, (int)(s * miniSectorSize), miniSectorSize);
        }
        data.SetLength(Math.Min(size, data.Length));
        return data.ToArray();
    }
}
