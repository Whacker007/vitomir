// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;

namespace Vitomir.Formats.L2;

/// <summary>
/// An L2 level package (Vitomir's own): a folder <c>&lt;Name&gt;.l2/</c> holding
/// <c>level.json</c> (<see cref="L2Manifest"/>) and <c>cells/&lt;id&gt;.cell</c> (<see cref="L2Cell"/>).
/// Cells are read when asked for, not with the manifest.
/// </summary>
public sealed class L2Package
{
    public const string Extension = ".l2", ManifestFile = "level.json", CellsFolder = "cells";

    public string Folder { get; }
    public L2Manifest Manifest { get; }

    L2Package(string folder, L2Manifest manifest) { Folder = folder; Manifest = manifest; }

    /// <summary>The package folder for <paramref name="level"/> under <paramref name="root"/>: <c>root/LEVEL.l2</c>.</summary>
    public static string PathFor(string root, string level) => Path.Combine(root, level + Extension);

    public static L2Package Open(string folder)
    {
        var path = Path.Combine(folder, ManifestFile);
        var manifest = L2Manifest.Read(File.ReadAllText(path), path);
        // The movers' parts' poses and collision, kept beside the manifest (Vitomir's own): read into the parts the manifest lists.
        if (manifest.MoverData is { } data && manifest.MoverParts is { Count: > 0 } parts)
        {
            var file = Path.Combine(folder, data);
            L2MoverPartsChunk.Decode(L2Cell.Read(File.ReadAllBytes(file), file).Need(L2MoverPartsChunk.Tag, file), parts, file);
        }
        return new L2Package(folder, manifest);
    }

    /// <summary>
    /// Writes <paramref name="manifest"/> as <c>level.json</c> into <paramref name="folder"/> (Vitomir's own), its movers' parts' poses
    /// and collision into <see cref="L2MoverPartsChunk.File"/> beside it when it has any, so the manifest stays small to read. The
    /// manifest given is left as it was.
    /// </summary>
    public static void WriteManifest(string folder, L2Manifest manifest)
    {
        var parts = manifest.MoverParts;
        string? data = manifest.MoverData;
        if (parts is { Count: > 0 } && parts.Any(p => p.Poses.Count > 0 || p.Collision.Length > 0))
        {
            var cell = new L2Cell { Chunks = [L2MoverPartsChunk.Encode(parts)] };
            File.WriteAllBytes(Path.Combine(folder, L2MoverPartsChunk.File), cell.Write());
            manifest.MoverParts = [.. parts.Select(p => new L2MoverPart { Mover = p.Mover, Node = p.Node, Material = p.Material })];
            manifest.MoverData = L2MoverPartsChunk.File;
        }
        else if (parts is null or { Count: 0 }) manifest.MoverData = null;
        try { File.WriteAllText(Path.Combine(folder, ManifestFile), manifest.Write(), new UTF8Encoding(false)); }
        finally { (manifest.MoverParts, manifest.MoverData) = (parts, data); }
    }

    public L2Cell ReadCell(L2CellEntry entry)
    {
        var path = Path.Combine(Folder, entry.File);
        return L2Cell.Read(File.ReadAllBytes(path), path);
    }

    /// <summary>Writes the manifest and the cells (keyed by their manifest entry's id) into <paramref name="folder"/>.</summary>
    public static void Write(string folder, L2Manifest manifest, IReadOnlyDictionary<string, L2Cell> cells)
    {
        Directory.CreateDirectory(Path.Combine(folder, CellsFolder));
        foreach (var entry in manifest.Cells)
            File.WriteAllBytes(Path.Combine(folder, entry.File), cells[entry.Id].Write());
        WriteManifest(folder, manifest);
    }
}

/// <summary>
/// The <c>MOVP</c> chunk (Vitomir's own, version 1), the one chunk of <see cref="File"/> beside a level's manifest: each of the
/// manifest's <c>moverParts</c>, in its order, with its poses and collision (<see cref="L2MoverPart.Poses"/>,
/// <see cref="L2MoverPart.Collision"/>). An i32 count of parts; per part an i32 count of its clips' poses, each an i32 count of f32
/// and the f32s; then an i32 count of its collision's f32 and the f32s. A level's moving parts carry tens of thousands of
/// collision triangles, which as the manifest's text made it seventeen megabytes, read and parsed at every opening.
/// </summary>
public static class L2MoverPartsChunk
{
    public const string Tag = "MOVP", File = "movers.cell";
    public const uint Version1 = 1;

    public static L2Chunk Encode(IReadOnlyList<L2MoverPart> parts)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(parts.Count);
            foreach (var p in parts)
            {
                w.Write(p.Poses.Count);
                foreach (var pose in p.Poses) Floats(w, pose);
                Floats(w, p.Collision);
            }
        }
        return new L2Chunk(Tag, Version1, ms.ToArray());

        static void Floats(BinaryWriter w, float[] values)
        {
            w.Write(values.Length);
            w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(values.AsSpan()));
        }
    }

    /// <summary>Fills <paramref name="parts"/> (the manifest's, in its order) with the chunk's poses and collision.</summary>
    public static void Decode(L2Chunk chunk, IReadOnlyList<L2MoverPart> parts, string name)
    {
        if (chunk.Version != Version1) throw new NodFormatException($"{name}: {Tag} version {chunk.Version}, this build reads {Version1}");
        var r = new BinaryReader(new MemoryStream(chunk.Payload));
        int count = r.ReadInt32();
        if (count != parts.Count) throw new NodFormatException($"{name}: {count} moving parts, the manifest lists {parts.Count}");
        foreach (var p in parts)
        {
            int clips = r.ReadInt32();
            if (clips < 0 || clips > 1024) throw new NodFormatException($"{name}: {p.Node}: {clips} clips");
            p.Poses = new List<float[]>(clips);
            for (int c = 0; c < clips; c++) p.Poses.Add(Floats(r, name));
            p.Collision = Floats(r, name);
        }

        static float[] Floats(BinaryReader r, string name)
        {
            int n = r.ReadInt32();
            if (n < 0 || (long)n * 4 > r.BaseStream.Length - r.BaseStream.Position) throw new NodFormatException($"{name}: a run of {n} numbers past its end");
            var values = new float[n];
            r.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(values.AsSpan()));
            return values;
        }
    }
}

/// <summary>
/// The <c>ANCH</c> chunk (Vitomir's own, version 1): the anchors that live in a cell, the same records the
/// manifest lists. Per anchor: id, kind, scene, name, template, script as u16-length UTF-8 strings;
/// i32 index; i32 GUID (<see cref="int.MinValue"/> for none); i64 sector (−1 for none); position and
/// rotation as 3 f32 each (meters, degrees); u32 group (0xffffffff for none); u32 n and n u32 sectors.
/// </summary>
public static class L2AnchorChunk
{
    public const string Tag = "ANCH";
    public const uint Version1 = 1;

    public static L2Chunk Encode(IReadOnlyList<L2Anchor> anchors)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(anchors.Count);
            foreach (var a in anchors)
            {
                foreach (var s in new[] { a.Id, a.Kind, a.Scene, a.Name, a.Template ?? "", a.Script ?? "" })
                {
                    var b = Encoding.UTF8.GetBytes(s);
                    w.Write(checked((ushort)b.Length)); w.Write(b);
                }
                w.Write(a.Index); w.Write(a.Guid ?? int.MinValue); w.Write(a.Sector ?? -1L);
                foreach (var f in a.Position.Concat(a.Rotation)) w.Write(f);
                w.Write(a.Group ?? uint.MaxValue);
                w.Write(a.Sectors?.Length ?? 0);
                foreach (var s in a.Sectors ?? []) w.Write(s);
            }
        }
        return new L2Chunk(Tag, Version1, ms.ToArray());
    }

    public static List<L2Anchor> Decode(L2Chunk chunk, string cell)
    {
        var r = new BinReader(chunk.Payload, Tag);
        var list = new List<L2Anchor>();
        int n = r.Count32(10_000_000);
        for (int i = 0; i < n; i++)
        {
            string S() => Encoding.UTF8.GetString(r.Bytes(r.U16()));
            string id = S(), kind = S(), scene = S(), name = S(), template = S(), script = S();
            int index = r.I32(), guid = r.I32(); long sector = BitConverter.ToInt64(r.Bytes(8));
            var pos = r.Floats(3); var rot = r.Floats(3); uint group = r.U32();
            var sectors = r.U32s(r.Count32(1_000_000));
            list.Add(new L2Anchor
            {
                Id = id, Kind = kind, Scene = scene, Name = name, Template = template.Length > 0 ? template : null,
                Script = script.Length > 0 ? script : null, Index = index, Guid = guid == int.MinValue ? null : guid,
                Sector = sector < 0 ? null : sector, Position = pos, Rotation = rot,
                Group = group == uint.MaxValue ? null : group, Sectors = sectors.Length > 0 ? sectors : null, Cell = cell,
            });
        }
        r.ExpectEof();
        return list;
    }
}
