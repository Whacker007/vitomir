// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;

namespace Vitomir.Platform.Render.Modern;

/// <summary>
/// Far trees as pictures (Vitomir's own; a request of the levels'): an octahedral impostor's bake. A kind of tree
/// (<see cref="GltfImpostorKind"/>) is seen from <c>frames × frames</c> directions over the upper half of a sphere, laid out
/// hemi-octahedrally (<see cref="HemiOctDecode"/>), each an orthographic picture of the sphere it fits in. The pictures go
/// into three atlases, frame (i, j) at column i and row j: the colour and coverage (sRGB, its alpha a cut-out's), the normal
/// in the frame's own view (x along its right, y along its up; z, toward the eye, rebuilt as a two-channel normal map's), and
/// the depth along the view (red, 0.5 the sphere's middle), the roughness (green) and the metal (blue). Rays cast against the
/// kind's triangles (<see cref="ModernBvh"/>), a cut-out's or a blend's see-through texels passed through, a single-sided
/// back passed through. The shader (<c>ModernImpostor.hlsli</c>) blends the four frames round the eye's direction with the
/// same frames and the same bases, so both work from <see cref="FrameDirection"/> and <see cref="Basis"/>.
/// </summary>
internal static class ModernImpostorBake
{
    /// <summary>What every warning about far trees starts with, so the cook can say them.</summary>
    public const string Said = "impostors: ";
    /// <summary>Frames per side: 8 is 64 views over the upper half of the sphere.</summary>
    public const int DefaultFrames = 8, FewestFrames = 4, MostFrames = 16;
    /// <summary>Texels across one frame: 8 frames of 256 make a 2,048 atlas.</summary>
    public const int FrameTexels = 256;

    /// <summary>A direction on the upper half of the sphere (below the horizon taken as on it) to the square −1..1 (hemi-octahedral).</summary>
    public static Vector2 HemiOctEncode(Vector3 d)
    {
        d.Z = MathF.Max(d.Z, 0f);
        float s = MathF.Abs(d.X) + MathF.Abs(d.Y) + d.Z;
        if (s <= 0f) return Vector2.Zero;
        float x = d.X / s, y = d.Y / s;
        return new Vector2(x + y, x - y);
    }

    /// <summary>The square −1..1 back to a unit direction on the upper half of the sphere.</summary>
    public static Vector3 HemiOctDecode(Vector2 e)
    {
        float x = (e.X + e.Y) * 0.5f, y = (e.X - e.Y) * 0.5f;
        return Vector3.Normalize(new Vector3(x, y, 1f - MathF.Abs(x) - MathF.Abs(y)));
    }

    /// <summary>The direction frame (<paramref name="i"/>, <paramref name="j"/>) of <paramref name="frames"/> per side looks from (toward the tree is its opposite).</summary>
    public static Vector3 FrameDirection(int i, int j, int frames) =>
        HemiOctDecode(new Vector2(i / (frames - 1f) * 2f - 1f, j / (frames - 1f) * 2f - 1f));

    /// <summary>A frame's right and up, seen from <paramref name="d"/>: right across the up axis, up the rest; straight down, right along +X.</summary>
    public static (Vector3 Right, Vector3 Up) Basis(Vector3 d)
    {
        var right = MathF.Abs(d.Z) > 0.99999f ? Vector3.UnitX : Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, d));
        return (right, Vector3.Cross(d, right));
    }

    /// <summary>A kind's three atlases, <paramref name="Size"/> texels square, RGBA8 each, top row first.</summary>
    public sealed record Atlases(int Size, byte[] Colour, byte[] Normal, byte[] Data);

    /// <summary>
    /// The kind's pictures: <paramref name="frameTexels"/> across each frame, <paramref name="samples"/> × <paramref name="samples"/>
    /// rays a texel (its coverage their share that hit), each frame's empty texels then filled from the nearest it has (so the
    /// mips do not bleed black round the edges), on every CPU.
    /// </summary>
    public static Atlases Bake(GltfScene scene, GltfImpostorKind kind, int frameTexels = FrameTexels, int samples = 2)
    {
        int frames = kind.Frames, size = frames * frameTexels;
        var colour = new byte[size * size * 4];
        var normal = new byte[size * size * 4];
        var data = new byte[size * size * 4];
        var tracer = new Tracer(scene, kind);
        Parallel.For(0, frames * frames, f =>
        {
            int fi = f % frames, fj = f / frames;
            var dir = FrameDirection(fi, fj, frames);
            var (right, up) = Basis(dir);
            var cover = new float[frameTexels * frameTexels];
            for (int py = 0; py < frameTexels; py++)
                for (int px = 0; px < frameTexels; px++)
                {
                    var c = Vector3.Zero; var n = Vector3.Zero; float rough = 0f, metal = 0f, depth = 0f; int hits = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float u = (px + (sx + 0.5f) / samples) / frameTexels * 2f - 1f;
                            float v = 1f - (py + (sy + 0.5f) / samples) / frameTexels * 2f;
                            var on = kind.Centre + (right * u + up * v) * kind.Radius;
                            if (tracer.Trace(on + dir * (2f * kind.Radius), -dir, 4f * kind.Radius) is not { } hit) continue;
                            hits++;
                            c += hit.Colour; n += hit.Normal; rough += hit.Roughness; metal += hit.Metal;
                            depth += Vector3.Dot(hit.Point - kind.Centre, dir) / kind.Radius;
                        }
                    int at = ((fj * frameTexels + py) * size + fi * frameTexels + px) * 4;
                    cover[py * frameTexels + px] = hits;
                    if (hits == 0) continue;
                    c /= hits; rough /= hits; metal /= hits; depth /= hits;
                    n = n.LengthSquared() > 0f ? Vector3.Normalize(n) : dir;
                    colour[at] = Srgb8(c.X); colour[at + 1] = Srgb8(c.Y); colour[at + 2] = Srgb8(c.Z);
                    colour[at + 3] = Byte((float)hits / (samples * samples));
                    normal[at] = Byte(Vector3.Dot(n, right) * 0.5f + 0.5f); normal[at + 1] = Byte(Vector3.Dot(n, up) * 0.5f + 0.5f);
                    normal[at + 2] = Byte(MathF.Max(Vector3.Dot(n, dir), 0f)); normal[at + 3] = 255;
                    data[at] = Byte(depth * 0.5f + 0.5f); data[at + 1] = Byte(rough); data[at + 2] = Byte(metal); data[at + 3] = 255;
                }
            Fill(cover, frameTexels, size, fi * frameTexels, fj * frameTexels, colour, normal, data);
        });
        return new Atlases(size, colour, normal, data);
    }

    /// <summary>
    /// Each empty texel of a frame (none of its rays hit) takes the mean of its filled neighbours, a ring at a time, a few rings
    /// out: its colour, normal and data, never its coverage.
    /// </summary>
    static void Fill(float[] cover, int texels, int size, int x0, int y0, params byte[][] maps)
    {
        var filled = new bool[texels * texels];
        for (int i = 0; i < filled.Length; i++) filled[i] = cover[i] > 0f;
        var next = new List<(int, int, int[])>();
        for (int ring = 0; ring < 8; ring++)
        {
            next.Clear();
            for (int y = 0; y < texels; y++)
                for (int x = 0; x < texels; x++)
                {
                    if (filled[y * texels + x]) continue;
                    var sum = new int[maps.Length * 3]; int count = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= texels || ny >= texels || !filled[ny * texels + nx]) continue;
                            int at = ((y0 + ny) * size + x0 + nx) * 4;
                            for (int m = 0; m < maps.Length; m++) for (int ch = 0; ch < 3; ch++) sum[m * 3 + ch] += maps[m][at + ch];
                            count++;
                        }
                    if (count == 0) continue;
                    for (int k = 0; k < sum.Length; k++) sum[k] /= count;
                    next.Add((x, y, sum));
                }
            if (next.Count == 0) break;
            foreach (var (x, y, sum) in next)
            {
                int at = ((y0 + y) * size + x0 + x) * 4;
                for (int m = 0; m < maps.Length; m++) for (int ch = 0; ch < 3; ch++) maps[m][at + ch] = (byte)sum[m * 3 + ch];
                filled[y * texels + x] = true;
            }
        }
    }

    static byte Byte(float x) => (byte)Math.Clamp(MathF.Round(x * 255f), 0f, 255f);
    static byte Srgb8(float linear) => Byte(ModernMath.LinearToSrgb(Math.Clamp(linear, 0f, 1f)));

    /// <summary>
    /// The kind's pictures as a material of the scene's (its three atlases its base colour, normal and metal-roughness maps; a
    /// cut-out at a half, both sides, its factors 1), named <c>&lt;kind&gt;_impostor</c>, set as the kind's; its index.
    /// <paramref name="keep"/>, when given, turns each atlas into what its image keeps (the cook's PNG, decoded again when its
    /// map is cooked); otherwise the pixels are kept as they are.
    /// </summary>
    public static int AddMaterial(GltfScene scene, GltfImpostorKind kind, Atlases atlases, Func<byte[], int, int, Func<byte[]>>? keep = null)
    {
        int Texture(string what, byte[] pixels)
        {
            var image = new GltfImage { Name = $"{kind.Name}_impostor_{what}", MimeType = "image/png", Width = atlases.Size, Height = atlases.Size };
            if (keep is null) image.Rgba = pixels; else image.Encoded = keep(pixels, atlases.Size, atlases.Size);
            scene.Images.Add(image);
            scene.Textures.Add(new GltfTexture(scene.Images.Count - 1, RepeatU: false, RepeatV: false));
            return scene.Textures.Count - 1;
        }
        var m = new GltfMaterial
        {
            Name = $"{kind.Name}_impostor",
            BaseColorTexture = new GltfTextureSlot(Texture("colour", atlases.Colour), 0),
            NormalTexture = new GltfTextureSlot(Texture("normal", atlases.Normal), 0),
            MetallicRoughnessTexture = new GltfTextureSlot(Texture("data", atlases.Data), 0),
            AlphaMode = GltfAlphaMode.Mask, AlphaCutoff = 0.5f, DoubleSided = true,
            MetallicFactor = 1f, RoughnessFactor = 1f, ImpostorFrames = kind.Frames,
        };
        scene.Materials.Add(m);
        kind.Material = scene.Materials.Count - 1;
        return kind.Material;
    }

    /// <summary>What a ray met: the point, its colour in linear light, its normal (toward the ray), its roughness and metal.</summary>
    readonly record struct Met(Vector3 Point, Vector3 Colour, Vector3 Normal, float Roughness, float Metal);

    /// <summary>The kind's triangles and their materials' maps, for rays.</summary>
    sealed class Tracer
    {
        readonly GltfScene scene;
        readonly GltfImpostorKind kind;
        readonly ModernBvh bvh;
        readonly int[] primitiveOf, firstOf;
        readonly Dictionary<int, (byte[] Rgba, int Width, int Height)?> images = [];
        readonly float step;

        public Tracer(GltfScene scene, GltfImpostorKind kind)
        {
            this.scene = scene; this.kind = kind;
            var positions = new List<Vector3>(); var indices = new List<int>(); var prims = new List<int>(); var firsts = new List<int>();
            for (int p = 0; p < kind.Primitives.Count; p++)
            {
                var prim = kind.Primitives[p];
                int baseVertex = positions.Count;
                foreach (var v in prim.Vertices) positions.Add(v.Position);
                for (int t = 0; t + 2 < prim.Indices.Length; t += 3)
                {
                    indices.Add(baseVertex + (int)prim.Indices[t]); indices.Add(baseVertex + (int)prim.Indices[t + 1]); indices.Add(baseVertex + (int)prim.Indices[t + 2]);
                    prims.Add(p); firsts.Add(t);
                }
            }
            bvh = new ModernBvh([.. positions], [.. indices]);
            primitiveOf = [.. prims]; firstOf = [.. firsts];
            step = kind.Radius * 1e-5f + 1e-4f;
            // Every map the rays may read, decoded once before the frames start (the frames run on every CPU).
            foreach (var prim in kind.Primitives)
            {
                var m = Material(prim);
                Image(m.BaseColorTexture); Image(m.MetallicRoughnessTexture);
            }
        }

        GltfMaterial Material(GltfPrimitive prim) => prim.Material >= 0 && prim.Material < scene.Materials.Count ? scene.Materials[prim.Material] : GltfMaterial.Default();

        (byte[] Rgba, int Width, int Height)? Image(GltfTextureSlot slot)
        {
            if (!slot.Present || slot.Texture >= scene.Textures.Count) return null;
            int image = scene.Textures[slot.Texture].Image;
            if (images.TryGetValue(image, out var known)) return known;
            (byte[], int, int)? read = null;
            if (image >= 0 && image < scene.Images.Count && scene.Images[image].Decode() is { } rgba)
                read = (rgba, scene.Images[image].Width, scene.Images[image].Height);
            images[image] = read;
            return read;
        }

        /// <summary>A texel of a map, bilinear, wrapped as its texture says.</summary>
        Vector4 Sample(GltfTextureSlot slot, Vector2 uv)
        {
            if (!slot.Present || slot.Texture >= scene.Textures.Count) return Vector4.One;
            var t = scene.Textures[slot.Texture];
            if (!images.TryGetValue(t.Image, out var img) || img is not { } map) return Vector4.One;
            float x = Wrap(uv.X, t.RepeatU) * map.Width - 0.5f, y = Wrap(uv.Y, t.RepeatV) * map.Height - 0.5f;
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = x - x0, fy = y - y0;
            Vector4 Texel(int tx, int ty)
            {
                tx = t.RepeatU ? ((tx % map.Width) + map.Width) % map.Width : Math.Clamp(tx, 0, map.Width - 1);
                ty = t.RepeatV ? ((ty % map.Height) + map.Height) % map.Height : Math.Clamp(ty, 0, map.Height - 1);
                int at = (ty * map.Width + tx) * 4;
                return new Vector4(map.Rgba[at], map.Rgba[at + 1], map.Rgba[at + 2], map.Rgba[at + 3]) / 255f;
            }
            return Vector4.Lerp(Vector4.Lerp(Texel(x0, y0), Texel(x0 + 1, y0), fx), Vector4.Lerp(Texel(x0, y0 + 1), Texel(x0 + 1, y0 + 1), fx), fy);
        }

        static float Wrap(float x, bool repeat) => repeat ? x - MathF.Floor(x) : Math.Clamp(x, 0f, 1f);

        static Vector4 Unpack(uint c) => new(c & 0xff, (c >> 8) & 0xff, (c >> 16) & 0xff, c >> 24);

        /// <summary>The nearest surface the ray from <paramref name="origin"/> along <paramref name="dir"/> meets that it does not see through.</summary>
        public Met? Trace(Vector3 origin, Vector3 dir, float far)
        {
            float gone = 0f;
            for (int pass = 0; pass < 64; pass++)
            {
                if (bvh.Cast(origin, dir, far - gone) is not { } hit) return null;
                var point = origin + dir * hit.Distance;
                int p = primitiveOf[hit.Triangle], t = firstOf[hit.Triangle];
                var prim = kind.Primitives[p];
                var m = Material(prim);
                var a = prim.Vertices[prim.Indices[t]];
                var b = prim.Vertices[prim.Indices[t + 1]];
                var c = prim.Vertices[prim.Indices[t + 2]];
                var (wa, wb, wc) = Barycentric(point, a.Position, b.Position, c.Position);
                bool seen = !hit.Back || m.DoubleSided;
                var vc = (Unpack(a.Color) * wa + Unpack(b.Color) * wb + Unpack(c.Color) * wc) / 255f;
                Vector2 Uv(int set) => set > 0 ? a.Uv1 * wa + b.Uv1 * wb + c.Uv1 * wc : a.Uv0 * wa + b.Uv0 * wb + c.Uv0 * wc;
                var tex = Sample(m.BaseColorTexture, Uv(m.BaseColorTexture.TexCoord));
                float alpha = m.BaseColorFactor.W * tex.W * (m.Foliage ? 1f : vc.W);
                if (seen && m.AlphaMode == GltfAlphaMode.Mask) seen = alpha >= m.AlphaCutoff;
                if (seen && m.AlphaMode == GltfAlphaMode.Blend) seen = alpha >= 0.5f;
                if (!seen)
                {
                    gone += hit.Distance + step;
                    origin = point + dir * step;
                    continue;
                }
                float range = m.TintRange > 0f ? m.TintRange : 1f;
                var linear = new Vector3(ModernMath.SrgbToLinear(tex.X), ModernMath.SrgbToLinear(tex.Y), ModernMath.SrgbToLinear(tex.Z));
                var colour = linear * new Vector3(m.BaseColorFactor.X, m.BaseColorFactor.Y, m.BaseColorFactor.Z) * new Vector3(vc.X, vc.Y, vc.Z) * range;
                var n = a.Normal * wa + b.Normal * wb + c.Normal * wc;
                n = n.LengthSquared() > 0f ? Vector3.Normalize(n) : -dir;
                if (hit.Back) n = -n;
                var mr = Sample(m.MetallicRoughnessTexture, Uv(m.MetallicRoughnessTexture.TexCoord));
                return new Met(point, colour, n, Math.Clamp(m.RoughnessFactor * mr.Y, 0f, 1f), Math.Clamp(m.MetallicFactor * mr.Z, 0f, 1f));
            }
            return null;
        }

        static (float, float, float) Barycentric(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var v0 = b - a; var v1 = c - a; var v2 = p - a;
            float d00 = Vector3.Dot(v0, v0), d01 = Vector3.Dot(v0, v1), d11 = Vector3.Dot(v1, v1), d20 = Vector3.Dot(v2, v0), d21 = Vector3.Dot(v2, v1);
            float denom = d00 * d11 - d01 * d01;
            if (MathF.Abs(denom) < 1e-20f) return (1f, 0f, 0f);
            float v = (d11 * d20 - d01 * d21) / denom, w = (d00 * d21 - d01 * d20) / denom;
            return (1f - v - w, v, w);
        }
    }
}
