// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Formats.L2;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render.Characters;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The people's textures block-compressed and kept on disk (Vitomir's own; <see cref="PeopleTextureStore"/>): the BC5 encoder, the store's
/// names and files, an image that lets its pixels go and reads them again, and on the GPU a person drawn from RGBA8 first, then from the
/// compressed copy the workers made (a quarter of the memory, the picture all but the same, the pixels let go of), then by a second
/// renderer from the store alone, never reading the pixels again.
/// </summary>
public sealed class PeopleTextureStoreTests
{
    [Fact]
    public void Bc5_keeps_each_channel_within_a_step_of_its_block()
    {
        const int n = 16;
        var rgba = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = (y * n + x) * 4;
                rgba[i] = (byte)(x * 16); rgba[i + 1] = (byte)(255 - y * 9); rgba[i + 2] = 255; rgba[i + 3] = 255;
            }
        var blocks = Bc5.Encode(rgba, n, n);
        Assert.Equal(Ktx2.LevelBytes(Ktx2Format.Bc5Unorm, n, n, 0), blocks.Length);
        Span<byte> red = stackalloc byte[16], green = stackalloc byte[16];
        int worst = 0;
        for (int by = 0; by < n / 4; by++)
            for (int bx = 0; bx < n / 4; bx++)
            {
                var block = blocks.AsSpan((by * (n / 4) + bx) * 16, 16);
                Bc5.DecodeBc4(block[..8], red);
                Bc5.DecodeBc4(block[8..], green);
                for (int p = 0; p < 16; p++)
                {
                    int i = ((by * 4 + (p >> 2)) * n + bx * 4 + (p & 3)) * 4;
                    worst = Math.Max(worst, Math.Max(Math.Abs(red[p] - rgba[i]), Math.Abs(green[p] - rgba[i + 1])));
                }
            }
        Assert.True(worst <= 5, $"a BC5 texel {worst} off its value (a block's range here is 48 and 27: a step at most 7)");

        // A block of one value keeps it.
        Span<byte> same = stackalloc byte[16], back = stackalloc byte[16], one = stackalloc byte[8];
        same.Fill(77);
        Bc5.Bc4Block(same, one);
        Bc5.DecodeBc4(one, back);
        Assert.True(back.SequenceEqual(same));
    }

    [Fact]
    public void A_stores_file_is_named_by_its_image_kind_limit_and_cutoff_and_read_back_as_written()
    {
        string a = PeopleTextureStore.Name("png 1", PeopleTextureKind.Colour, 2048, 0f);
        Assert.Equal(a, PeopleTextureStore.Name("png 1", PeopleTextureKind.Colour, 2048, 0f));
        Assert.Equal(5, new[]
        {
            a, PeopleTextureStore.Name("png 2", PeopleTextureKind.Colour, 2048, 0f), PeopleTextureStore.Name("png 1", PeopleTextureKind.Data, 2048, 0f),
            PeopleTextureStore.Name("png 1", PeopleTextureKind.Colour, 1024, 0f), PeopleTextureStore.Name("png 1", PeopleTextureKind.CutColour, 2048, 0.5f),
        }.Distinct().Count());

        var image = Gradient("people:test/gradient", 32, 16);
        foreach (var kind in Enum.GetValues<PeopleTextureKind>())
        {
            var k = PeopleTextureStore.Compress(image, kind, kind == PeopleTextureKind.CutColour ? 0.5f : 0f);
            Assert.Equal(PeopleTextureStore.FormatOf(kind), k.Format);
            Assert.Equal(Ktx2.FullChain(32, 16), k.Levels.Count);
            for (int l = 0; l < k.Levels.Count; l++) Assert.Equal(Ktx2.LevelBytes(k.Format, 32, 16, l), k.Levels[l].Length);
        }

        string folder = Path.Combine(Path.GetTempPath(), "vitomir-people-textures-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PeopleTextureStore(folder);
            Assert.Null(store.TryRead(a, 32, 16, PeopleTextureKind.Colour));
            var made = PeopleTextureStore.Compress(image, PeopleTextureKind.Colour, 0f);
            Assert.True(store.Write(a, made, out var why), why);
            var read = store.TryRead(a, 32, 16, PeopleTextureKind.Colour);
            Assert.NotNull(read);
            Assert.Equal(made.Levels.SelectMany(l => l), read!.Levels.SelectMany(l => l));
            Assert.Null(store.TryRead(a, 64, 16, PeopleTextureKind.Colour));       // another size: made again
            Assert.Null(store.TryRead(a, 32, 16, PeopleTextureKind.Normal));       // another format: made again
            File.WriteAllBytes(Path.Combine(folder, a), [1, 2, 3]);
            Assert.Null(store.TryRead(a, 32, 16, PeopleTextureKind.Colour));       // a broken file: made again
            Assert.Empty(Directory.GetFiles(folder, "*.part"));
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
    }

    [Fact]
    public void An_image_that_can_read_its_pixels_again_lets_them_go_and_one_that_cant_keeps_them()
    {
        var plain = Gradient("plain", 4, 4);
        plain.ReleasePixels();
        Assert.True(plain.PixelsHeld);
        Assert.Equal(64, plain.Rgba.Length);

        int reads = 0;
        var pixels = Gradient("x", 4, 4).Rgba;
        var kept = new TextureImage("people:test/x", 4, 4, pixels) { Key = "png x", Reload = () => { reads++; return pixels; } };
        var copy = kept with { Name = "people:test/y" };
        Assert.Equal("png x", copy.Key);
        Assert.Same(pixels, kept.Pixels());
        Assert.Equal(0, reads);
        kept.ReleasePixels();
        Assert.False(kept.PixelsHeld);
        Assert.Empty(kept.Rgba);
        Assert.Same(pixels, kept.Pixels());
        Assert.Equal(1, reads);
        Assert.True(copy.PixelsHeld);   // a copy made before keeps its own hold
    }

    /// <summary>
    /// A board of three quads (a base color, a normal map, an occlusion-roughness-metal map, each 64 × 64 with a key) drawn by a renderer
    /// with a store: RGBA8 first, then the compressed copies once the workers are done; then by a second renderer reading the store.
    /// </summary>
    [Fact]
    public void A_persons_textures_are_drawn_compressed_once_made_and_from_the_store_alone_after()
    {
        var level = Stills.Level();
        var (w, h) = Stills.Size(320, 200);
        var (start, yaw) = Stills.FirstStart(level);
        var ahead = new Vector3(MathF.Cos(yaw), MathF.Sin(yaw), 0);
        var board = start + ahead * 2.6f;
        var eye = board - ahead * 2.0f + new Vector3(0, 0, 0.85f);
        var frame = new FrameView { View = new ViewPoint(eye, yaw, -2f * MathF.PI / 180f, 50f), ShowReticle = false };
        var place = Matrix4x4.CreateRotationZ(yaw + MathF.PI / 2) * Matrix4x4.CreateTranslation(board);
        var person = TestPeople.Board(
            new TestPeople.Quad(TestPeople.Plain("colour", "people:test/c")),
            new TestPeople.Quad(TestPeople.Plain("normal", TestPeople.White) with { Normal = "people:test/n" }),
            new TestPeople.Quad(TestPeople.Plain("orm", TestPeople.Grey) with { Orm = "people:test/o" }));

        int reads = 0;
        TextureImage Keyed(TextureImage image)
        {
            var pixels = image.Rgba;
            return image with { Key = "png " + image.Name, Reload = () => { Interlocked.Increment(ref reads); return pixels; } };
        }
        var images = new Dictionary<string, TextureImage>
        {
            ["people:test/c"] = Keyed(Gradient("people:test/c", 64, 64)),
            ["people:test/n"] = Keyed(Bumps("people:test/n", 64)),
            ["people:test/o"] = Keyed(Orm("people:test/o", 64)),
        };
        TextureImage? Texture(string name) => images.TryGetValue(name, out var t) ? t : TestPeople.Texture(name);

        string folder = Path.Combine(Path.GetTempPath(), "vitomir-people-textures-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var r = Stills.Headless(w, h, "low");
            r.LoadLevel(level);
            r.CharacterTextureStore = folder;
            r.CharacterTextures = Texture;
            Stills.Still(r, frame);
            var bare = r.Pixels(out _, out _);
            frame.Characters.Add(new DrawnCharacter { Model = person, World = place, Skin = [Matrix4x4.Identity], Entity = 1 });
            Stills.Still(r, frame);
            var rgba = r.Pixels(out _, out _);
            long rgbaBytes = r.CharacterTextureBytes;
            Assert.Equal(0, r.CharacterTextureCounts.FromStore);
            for (int i = 0; i < 400 && r.CharacterTextureCounts.Pending > 0; i++) Thread.Sleep(25);
            Stills.Still(r, frame);   // the compressed copies drawn in place of the RGBA8 ones
            var counts = r.CharacterTextureCounts;
            Assert.True(counts is { Pending: 0, Compressed: 3, LastFailure: null }, $"{counts}");
            var bc = r.Pixels(out _, out _);
            Assert.True(r.CharacterTextureBytes < rgbaBytes - images.Count * CharacterTextureSize.GpuBytes(64, 64) / 2,
                        $"{r.CharacterTextureBytes} bytes on the GPU after, {rgbaBytes} before");
            Assert.All(images.Values, t => Assert.False(t.PixelsHeld));   // the processor's copies let go of
            Assert.Equal(3, Directory.GetFiles(folder, "*.ktx2").Length);
            Assert.Contains("3 compressed this run", r.CharacterTexturesLine);

            // The picture all but the same: the board's quads, where they differ, only by the blocks' small errors.
            float apart = Apart(rgba, bc);
            Assert.True(apart < 3f, $"the RGBA8 and compressed pictures {apart:0.00} levels apart on the mean, where they differ");
            Assert.True(Stills.Differing(rgba, bare) > 0.02f, "the board is in the picture");

            // A second renderer: every texture from the store, the pixels never read again.
            using var again = Stills.Headless(w, h, "low");
            again.LoadLevel(level);
            again.CharacterTextureStore = folder;
            again.CharacterTextures = Texture;
            Stills.Still(again, frame);
            Assert.True(again.CharacterTextureCounts is { FromStore: 3, Compressed: 0, Pending: 0 }, $"{again.CharacterTextureCounts}");
            Assert.Equal(0, reads);
            Assert.True(Apart(bc, again.Pixels(out _, out _)) < 0.5f, "drawn from the store as the first drew its compressed copies");
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
    }

    /// <summary>
    /// A person's textures whose pixels are not held (read when first drawn, Vitomir's own): a worker reads each once, the plain stand-ins
    /// drawn meanwhile, then its RGBA8 copy and its compressed one; the picture at the end that of the same textures held from the start.
    /// </summary>
    [Fact]
    public void A_persons_textures_not_held_are_read_once_by_a_worker_and_drawn_as_the_held_ones_are()
    {
        var level = Stills.Level();
        var (w, h) = Stills.Size(320, 200);
        var (start, yaw) = Stills.FirstStart(level);
        var ahead = new Vector3(MathF.Cos(yaw), MathF.Sin(yaw), 0);
        var board = start + ahead * 2.6f;
        var eye = board - ahead * 2.0f + new Vector3(0, 0, 0.85f);
        var place = Matrix4x4.CreateRotationZ(yaw + MathF.PI / 2) * Matrix4x4.CreateTranslation(board);
        var person = TestPeople.Board(
            new TestPeople.Quad(TestPeople.Plain("colour", "people:test/c")),
            new TestPeople.Quad(TestPeople.Plain("normal", TestPeople.White) with { Normal = "people:test/n" }),
            new TestPeople.Quad(TestPeople.Plain("orm", TestPeople.Grey) with { Orm = "people:test/o" }));
        var made = new[] { Gradient("people:test/c", 64, 64), Bumps("people:test/n", 64), Orm("people:test/o", 64) };
        int reads = 0;
        var held = made.ToDictionary(t => t.Name, t => t with { Key = "png " + t.Name, Reload = () => t.Rgba });
        var unheld = made.ToDictionary(t => t.Name, t => new TextureImage(t.Name, t.Width, t.Height, [])
        {
            Key = "png " + t.Name, Reload = () => { Interlocked.Increment(ref reads); return t.Rgba; },
        });
        FrameView Frame() => new()
        {
            View = new ViewPoint(eye, yaw, -2f * MathF.PI / 180f, 50f), ShowReticle = false,
            Characters = { new DrawnCharacter { Model = person, World = place, Skin = [Matrix4x4.Identity], Entity = 1 } },
        };
        byte[] Drawn(Dictionary<string, TextureImage> images, string folder, out byte[] first)
        {
            using var r = Stills.Headless(w, h, "low");
            r.LoadLevel(level);
            r.CharacterTextureStore = folder;
            r.CharacterTextures = name => images.TryGetValue(name, out var t) ? t : TestPeople.Texture(name);
            Stills.Still(r, Frame());
            first = r.Pixels(out _, out _);
            for (int i = 0; i < 400 && r.CharacterTextureCounts.Pending > 0; i++) { Thread.Sleep(25); Stills.Still(r, Frame()); }
            Stills.Still(r, Frame());
            Assert.True(r.CharacterTextureCounts is { Pending: 0, Compressed: 3, LastFailure: null }, $"{r.CharacterTextureCounts}");
            return r.Pixels(out _, out _);
        }
        string a = Path.Combine(Path.GetTempPath(), "vitomir-people-textures-" + Guid.NewGuid().ToString("N"));
        string b = Path.Combine(Path.GetTempPath(), "vitomir-people-textures-" + Guid.NewGuid().ToString("N"));
        try
        {
            var fromHeld = Drawn(held, a, out _);
            var fromUnheld = Drawn(unheld, b, out var standIns);
            Assert.Equal(3, reads);                                                  // each read once, on a worker
            Assert.True(Stills.Differing(standIns, fromUnheld) > 0.005f, "the first picture's stand-ins differ from the textures");
            Assert.True(Apart(fromHeld, fromUnheld) < 0.5f, "drawn at the end as the held textures are");
            Assert.All(unheld.Values, t => Assert.False(t.PixelsHeld));
            Assert.Equal(3, Directory.GetFiles(b, "*.ktx2").Length);
        }
        finally
        {
            foreach (var f in new[] { a, b }) try { Directory.Delete(f, true); } catch (IOException) { }
        }
    }

    /// <summary>The mean of the channels' difference over the texels that differ at all (0 when none do).</summary>
    static float Apart(byte[] a, byte[] b)
    {
        long sum = 0, n = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            int d = Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);
            if (d > 0) { sum += d; n += 3; }
        }
        return n == 0 ? 0f : sum / (float)n;
    }

    static TextureImage Gradient(string name, int w, int h)
    {
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(x * 255 / Math.Max(1, w - 1)), (byte)(y * 255 / Math.Max(1, h - 1)), 160, 255);
            }
        return new TextureImage(name, w, h, rgba);
    }

    static TextureImage Bumps(string name, int n)
    {
        var rgba = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float nx = 0.5f * MathF.Sin(x * 0.4f), ny = 0.5f * MathF.Cos(y * 0.3f), nz = MathF.Sqrt(MathF.Max(0f, 1f - nx * nx - ny * ny));
                int i = (y * n + x) * 4;
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(nx * 127.5f + 127.5f), (byte)(ny * 127.5f + 127.5f), (byte)(nz * 127.5f + 127.5f), 255);
            }
        return new TextureImage(name, n, n, rgba);
    }

    static TextureImage Orm(string name, int n)
    {
        var rgba = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = (y * n + x) * 4;
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (255, (byte)(60 + x * 2), (byte)(y % 16 < 8 ? 255 : 0), 255);
            }
        return new TextureImage(name, n, n, rgba);
    }
}
