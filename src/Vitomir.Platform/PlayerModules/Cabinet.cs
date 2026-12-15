// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// Reads a cabinet (Microsoft's <c>.cab</c>) without running anything: its folders, each a run of data blocks compressed together, and
/// its files, each a stretch of one folder. Stored and MSZIP folders are read (<see cref="Inflate"/>); LZX and Quantum are refused by
/// name. Vitomir's own: a Windows Installer package keeps its files in cabinets. [Q157]
/// </summary>
public static class Cabinet
{
    /// <summary>Returns whether bytes begin the way a cabinet does.</summary>
    public static bool Is(ReadOnlySpan<byte> head) => head.StartsWith("MSCF"u8);

    /// <summary>Returns every file of a cabinet, by the name it carries (in a Windows Installer package, the file's key), with its bytes.</summary>
    public static IEnumerable<(string Name, byte[] Data)> Read(byte[] cab, string what = "a cabinet")
    {
        if (!Is(cab)) throw new InvalidDataException($"{what} is not a cabinet");
        int U16(int at) => cab[at] | cab[at + 1] << 8;
        int I32(int at) => BitConverter.ToInt32(cab, at);
        int files = I32(16), folders = U16(26), fileCount = U16(28), flags = U16(30);
        int at = 36, folderExtra = 0, dataExtra = 0;
        if ((flags & 4) != 0) { int header = U16(36); folderExtra = cab[38]; dataExtra = cab[39]; at = 40 + header; }
        if ((flags & 1) != 0) at = Skip(cab, Skip(cab, at));                // a previous cabinet's name and disk
        if ((flags & 2) != 0) at = Skip(cab, Skip(cab, at));                // the next one's
        if ((flags & 3) != 0) throw new InvalidDataException($"{what} is one of a set of cabinets: Vitomir reads a cabinet whole only");
        var unpacked = new List<byte>[folders];
        var folderAt = new (int Data, int Blocks, int Method)[folders];
        for (int f = 0; f < folders; f++, at += 8 + folderExtra) folderAt[f] = (I32(at), U16(at + 4), U16(at + 6));
        at = files;
        for (int i = 0; i < fileCount; i++)
        {
            int size = I32(at), offset = I32(at + 4), folder = U16(at + 8);
            int end = Array.IndexOf(cab, (byte)0, at + 16);
            var name = Encoding.Latin1.GetString(cab, at + 16, end - at - 16).Replace('\\', '/');
            at = end + 1;
            if (folder >= folders) throw new InvalidDataException($"{what}: {name} is in a folder it does not have (continued from another cabinet)");
            var data = unpacked[folder] ??= Unpack(cab, folderAt[folder], dataExtra, what);
            if (offset + size > data.Count) throw new InvalidDataException($"{what}: {name} runs past its folder's end");
            yield return (name, data.GetRange(offset, size).ToArray());
        }
    }

    static int Skip(byte[] cab, int at) => Array.IndexOf(cab, (byte)0, at) + 1;

    static List<byte> Unpack(byte[] cab, (int Data, int Blocks, int Method) folder, int dataExtra, string what)
    {
        int method = folder.Method & 0x0f;
        if (method is 2 or 3)
            throw new InvalidDataException($"{what} is compressed with {(method == 2 ? "Quantum" : "LZX")}, which cannot be read yet");
        if (method is not (0 or 1)) throw new InvalidDataException($"{what} is compressed in a way that is no cabinet's ({method})");
        var output = new List<byte>();
        var inflate = new Inflate(output);
        int at = folder.Data;
        for (int b = 0; b < folder.Blocks; b++)
        {
            int packed = cab[at + 4] | cab[at + 5] << 8;
            int start = at + 8 + dataExtra;
            if (start + packed > cab.Length) throw new InvalidDataException($"{what} ends inside a block");
            if (method == 0) output.AddRange(cab.AsSpan(start, packed).ToArray());
            else
            {
                if (cab[start] != 'C' || cab[start + 1] != 'K') throw new InvalidDataException($"{what}: an MSZIP block without its mark");
                var block = cab.AsSpan(start + 2, packed - 2).ToArray();
                inflate.Block(block, 0);
            }
            at = start + packed;
        }
        return output;
    }
}
