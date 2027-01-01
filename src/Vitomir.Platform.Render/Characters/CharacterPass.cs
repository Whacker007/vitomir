// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Modeled on the old program's CellThingPass.cs (Classic's cell world, removed in 2.0: its materials and its use of
// the modern renderer's extra geometry); the skinning is the platform's own.
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Vitomir.Platform.Assets;
using Vitomir.Platform.Presentation;
using Vitomir.Platform.Render.Modern;

namespace Vitomir.Platform.Render.Characters;

/// <summary>
/// The frame's characters, skinned on the CPU into world space and handed to the modern renderer as its
/// extra geometry (<see cref="ModernExtra"/>):
/// so they are drawn by the same shader as the world, into the sun's shadow cascades (they cast their
/// shadows on the street and on themselves), the depth-and-normal prepass (ambient occlusion at their feet)
/// and the surfaces (the sun through the shadow maps, the sky's and the probes' ambient light, the torches,
/// the haze), then the same tone mapping.
/// <para>
/// Skinning: a vertex is <c>Σ wᵢ · (v × Skin[bᵢ])</c> in model space (row vectors; <see cref="DrawnCharacter.Skin"/>
/// is inverse bind × posed bone), then × <see cref="DrawnCharacter.World"/> (meters), then into the renderer's
/// units. Normals go through the same matrices' rotations and are normalized.
/// </para>
/// <para>
/// Materials (the old program's, chosen by eye): the part's texture is the base color, read as sRGB; every
/// surface a dielectric of roughness 0.7 and the renderer's default reflectance; a part with
/// <see cref="ModelPart.AlphaTest"/> drops texels whose alpha is under 1/255, as 1.1's masked batches do. Parts
/// are drawn two-sided, so a model's winding does not matter. A UV of (0, 0) is the image's first row (its
/// top, as <see cref="TextureImage"/> stores it and as glTF has it).
/// </para>
/// <para>
/// The models repository's people (parts with a <see cref="PartMaterial"/>) are drawn by their materials
/// (<see cref="CharacterBatch"/>): glTF's metallic-roughness with the occlusion-roughness-metal map and the normal map, the
/// base color × its factor × the vertex color, cut-outs, each part one- or two-sided as its material says, the cornea not at
/// all. A texture is uploaded once in the color space of the slot that names it (base color sRGB, the maps linear), the same
/// pixels once whatever names them, and no larger than <see cref="TextureLimit"/> (halved by a box filter until it fits).
/// </para>
/// </summary>
internal sealed class CharacterPass : ICharacterTextures, IDisposable
{
    /// <summary>The roughness of a character's surfaces (the old program's <c>CellThingPass.Roughness</c>, chosen by eye).</summary>
    public const float Roughness = 0.7f;
    /// <summary>The reflectance factor (<c>KHR_materials_specular</c>'s, over the 4% of a dielectric; the old program's <c>CellThingPass.Specular</c>).</summary>
    public const float Specular = 0.5f;
    /// <summary>Below this alpha a cut-out part's texel is dropped (1.1's masked batches; the old program's <c>WorldRenderer.AlphaTestThreshold</c>).</summary>
    public const float AlphaCutoff = 1f / 255f;

    readonly Dictionary<string, int> colourTextures = new(StringComparer.OrdinalIgnoreCase), dataTextures = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<byte[], int> colourPixels = new(ReferenceEqualityComparer.Instance), dataPixels = new(ReferenceEqualityComparer.Instance);
    // Cut-out base colors by name and cut-off, and by pixels and cut-off (their mips depend on the cut-off).
    readonly Dictionary<(string, float), int> cutTextures = [];
    readonly Dictionary<(byte[], float), int> cutPixels = [];
    readonly CharacterBatch batch;

    public ModernExtra Extra { get; }

    /// <summary>A character part's texture by its name (the program's asset registry); null draws the part white.</summary>
    public Func<string, TextureImage?>? Textures { get; set; }

    /// <summary>
    /// The largest a character's texture is uploaded, in texels a side (<see cref="CharacterTextureSize.Limit"/>:
    /// 1024, 2048 or 4096, the player's <c>characterTextureLimit</c>); a larger one is halved by a box filter until it fits. Read
    /// when a texture is first uploaded.
    /// </summary>
    public int TextureLimit { get; set; } = CharacterTextureSize.DefaultLimit;

    /// <summary>Whether a person's cut-outs get coverage-keeping mips (else the GPU's own, as 1.1's); a comparison aid for the stills.</summary>
    internal bool KeepCoverage { get; set; } = true;

    /// <summary><see cref="CharacterBatch.FirstPersonCut"/> (a tuning aid for the stills).</summary>
    internal float FirstPersonCut { get => batch.FirstPersonCut; set => batch.FirstPersonCut = value; }

    /// <summary>The GPU memory the characters' textures take, bytes (RGBA8 or block-compressed, with their mips).</summary>
    public long TextureBytes { get; private set; }

    /// <summary>
    /// Where the models repository's people's textures are kept block-compressed between runs (Vitomir's own; <see cref="PeopleTextureStore"/>),
    /// or null to draw them as RGBA8 (the default: a still or a test is drawn the same every run). Set before the first texture is asked for.
    /// An image without a <see cref="TextureImage.Key"/> (1.1's characters) is always RGBA8.
    /// </summary>
    public string? TextureStore
    {
        get => store?.Folder;
        set => store = value is { Length: > 0 } && Environment.GetEnvironmentVariable(RgbaSwitch) is not ("rgba" or "0" or "off")
                       && TextureStreamer.Supported(gpu) ? new PeopleTextureStore(value) : null;
    }

    /// <summary>The environment's switch back to RGBA8 for the people's textures: <c>VITOMIR_PEOPLE_TEXTURES=rgba</c>.</summary>
    public const string RgbaSwitch = "VITOMIR_PEOPLE_TEXTURES";

    PeopleTextureStore? store;
    // The people's textures by their file's name (the same image in the same slot once), and the compressing still to do or done.
    readonly Dictionary<string, int> stored = new(StringComparer.Ordinal);
    readonly System.Collections.Concurrent.ConcurrentQueue<Compression> toCompress = new();
    // The workers' results in the order they came: a read texture's RGBA8 copy first, then its compressed one (or why it failed).
    readonly System.Collections.Concurrent.ConcurrentQueue<(Compression Job, bool Read)> compressed = new();
    // The slots whose image is being read by a worker (its pixels not held): drawn with a stand-in meanwhile.
    readonly HashSet<string> reading = new(StringComparer.Ordinal);
    int compressing, workers;
    bool disposed;

    /// <summary>
    /// One texture to compress: its index (−1 until its RGBA8 copy is up, for one whose pixels a worker reads first), its fitted pixels (null
    /// until read), its kind and cut-off, its file's name, the image it came from, its slot, and its RGBA8 copy's bytes.
    /// </summary>
    sealed class Compression(int index, TextureImage? fitted, PeopleTextureKind kind, float cutoff, string file, TextureImage image, long rgbaBytes)
    {
        public int Index { get; set; } = index;
        public TextureImage? Fitted { get; set; } = fitted;
        public PeopleTextureKind Kind { get; } = kind;
        public float Cutoff { get; } = cutoff;
        public string File { get; } = file;
        public TextureImage Image { get; } = image;
        public long RgbaBytes { get; set; } = rgbaBytes;
        /// <summary>For one read by a worker: its slot, its color space, the texture limit it is fitted to, and a cut-out's coverage-keeping mips.</summary>
        public string? Slot { get; init; }
        public bool Srgb { get; init; }
        public int Limit { get; init; }
        public byte[][]? Levels { get; set; }
        /// <summary>The index drawn while it is read, and for good when it can't be (<see cref="ModernExtra.Clear"/> for a cut-out, else −1).</summary>
        public int StandIn { get; init; } = -1;
        public Vitomir.Formats.L2.Ktx2? Made { get; set; }
        public string? Failed { get; set; }
    }

    /// <summary>Whether no person's texture is being read by a worker (one whose pixels were not held: a stand-in is drawn until it is up).</summary>
    public bool TexturesUp => reading.Count == 0;

    /// <summary>The people's textures so far: read from the store, compressed this run, being compressed, and what couldn't be kept.</summary>
    public (int FromStore, int Compressed, int Pending, string? LastFailure) TextureCounts =>
        (fromStore, compressedCount, Volatile.Read(ref compressing), lastFailure);
    int fromStore, compressedCount;
    string? lastFailure;

    public CharacterPass(Gpu gpu)
    {
        Extra = new ModernExtra(gpu);
        // The people seen in the third person draw from their models' own indices on the GPU (VITOMIR_PEOPLE_INDICES=0: the frame's, as before).
        batch = new CharacterBatch(this, Extra.Draws) { OwnIndices = Environment.GetEnvironmentVariable("VITOMIR_PEOPLE_INDICES") != "0" };
        // The people skinned by the GPU (Vitomir's own), on unless VITOMIR_GPU_SKINNING=0: measured on a real machine, it takes the
        // characters' processor time (skinning and upload, 3.6 to 8 ms a frame on the road) to a tenth of a millisecond.
        GpuSkinning = GpuSkinningFromEnvironment();
        this.gpu = gpu;
    }

    readonly Gpu gpu;
    PeopleGpuSkinning? gpuSkin;

    /// <summary>Whether the people seen in the third person draw from their models' own indices on the GPU (<see cref="CharacterBatch.OwnIndices"/>; on unless <c>VITOMIR_PEOPLE_INDICES=0</c>).</summary>
    internal bool OwnIndices { get => batch.OwnIndices; set => batch.OwnIndices = value; }

    /// <summary>The environment's switch for <see cref="GpuSkinning"/>.</summary>
    public const string GpuSkinningSwitch = "VITOMIR_GPU_SKINNING";

    /// <summary>Whether <see cref="GpuSkinning"/> starts on: yes, unless <c>VITOMIR_GPU_SKINNING</c> is 0, off or false.</summary>
    public static bool GpuSkinningFromEnvironment() => Environment.GetEnvironmentVariable(GpuSkinningSwitch) is not ("0" or "off" or "false");

    /// <summary>
    /// Whether the models repository's people are skinned by the GPU (<see cref="PeopleGpuSkinning"/>; but the viewer's own body in first
    /// person, and 1.1's characters, which stay the CPU's): their skinning and the upload of their vertices spared the processor.
    /// </summary>
    public bool GpuSkinning
    {
        get => batch.GpuSkinning;
        set { batch.GpuSkinning = value; if (value) Extra.ComputeWritten = true; }
    }

    /// <summary>Skins and uploads <paramref name="characters"/> on <paramref name="cmd"/>, before the frame's render passes.</summary>
    public unsafe void Prepare(SDL_GPUCommandBuffer* cmd, IReadOnlyList<DrawnCharacter> characters) => Prepare(cmd, characters, default);

    /// <summary>
    /// Skins and uploads <paramref name="characters"/> for <paramref name="view"/> (the people in it, the distant less often:
    /// <see cref="Skinning"/>), timing the work (<see cref="LastCost"/>).
    /// </summary>
    internal unsafe void Prepare(SDL_GPUCommandBuffer* cmd, IReadOnlyList<DrawnCharacter> characters, in SkinView view)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        SwapCompressed();
        batch.Build(characters, view);
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        int sent = batch.Vertices.Length;
        if (batch.Draws.Count > 0)
        {
            bool gpuPeople = batch.GpuSkinning && batch.GpuPeople.Count > 0;
            bool wrote = Extra.Upload(cmd, batch.Vertices, batch.Indices, batch.GpuSkinning ? batch.CpuRanges : null, batch.Extent);
            var held = gpuSkin ??= new PeopleGpuSkinning(gpu);
            if (gpuPeople) held.Dispatch(cmd, batch.GpuPeople, batch.Palette, Extra.Vertices, cycle: !wrote);
            // The draws that read their models' own indices, kept on the GPU with them (made before the frame's passes begin).
            var draws = Extra.Draws;
            for (int i = 0; i < draws.Count; i++)
                if (draws[i].IndexSource is PeopleMesh mesh) draws[i] = draws[i] with { IndexBuffer = held.IndicesOf(mesh) };
            if (batch.GpuSkinning) { sent = 0; foreach (var (_, n) in batch.CpuRanges) sent += n; }
        }
        gpuSkin?.EndFrame();
        long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
        var (skinned, reused, culled) = batch.LastPeople;
        LastCost = new CharacterCost(System.Diagnostics.Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds, System.Diagnostics.Stopwatch.GetElapsedTime(t1, t2).TotalMilliseconds,
                                     batch.Extent, skinned, reused, culled)
        {
            OnGpu = batch.GpuSkinning ? batch.GpuPeople.Count : 0, Sent = sent,
        };
    }

    /// <summary>How the people are skinned when there are several (<see cref="PeopleSkinning"/>).</summary>
    public PeopleSkinning Skinning { get => batch.Skinning; set => batch.Skinning = value; }

    /// <summary>The last frame's characters' cost on the CPU (<see cref="CharacterCost"/>).</summary>
    public CharacterCost LastCost { get; private set; }

    /// <summary>
    /// The last frame's characters in a line, for a developer's measure: the people skinned, drawn again and out of view, the vertices and
    /// their bytes, the skinning's and the upload's milliseconds, and the threads the skinning runs on (the helpers' trial).
    /// </summary>
    internal string Line() => Line(LastCost, batch.Trial, batch.HelpersFaster, System.Runtime.CompilerServices.Unsafe.SizeOf<ModernVertex>());

    internal static string Line(CharacterCost c, (int Helpers, double? WithNs, double? AloneNs) trial, bool? helpersFaster, int vertexBytes)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string threads = trial.Helpers == 0 ? "on the frame's thread (no helpers on this machine, or no person large enough yet)"
            : helpersFaster switch
            {
                true => $"on the frame's thread and {trial.Helpers} helpers",
                false => $"on the frame's thread alone (its {trial.Helpers} helpers judged the slower)",
                null => $"on the frame's thread and {trial.Helpers} helpers in turn (the trial still running)",
            };
        string per = trial is { WithNs: { } w, AloneNs: { } a } ? string.Create(ci, $"; the trial: {w:0.0} ns a vertex with the helpers, {a:0.0} alone") : "";
        string gpu = c.OnGpu > 0 ? string.Create(ci, $" ({c.OnGpu} of them by the GPU; {c.Sent ?? c.Vertices:N0} vertices sent, {(c.Sent ?? c.Vertices) * (double)vertexBytes / 1048576.0:0.0} MB)") : "";
        return string.Create(ci, $"frame characters: {c.Skinned} people skinned{gpu}, {c.Reused} drawn again, {c.Culled} out of view; {c.Vertices:N0} vertices "
                               + $"({c.Vertices * (double)vertexBytes / 1048576.0:0.0} MB); skinned in {c.SkinMilliseconds:0.00} ms {threads}, uploaded in "
                               + $"{c.UploadMilliseconds:0.00} ms{per}");
    }

    /// <summary>
    /// Returns whether the triangle <paramref name="a"/>, <paramref name="b"/>, <paramref name="c"/> of <paramref name="v"/> is
    /// wound counter-clockwise seen from the side its vertices' normals point to (the renderer's front face): its winding's
    /// normal and their sum agree. A model's own winding is not relied on (1.1's parts are drawn two-sided).
    /// </summary>
    internal static bool Outward(ReadOnlySpan<ModernVertex> v, uint a, uint b, uint c)
    {
        if (a >= v.Length || b >= v.Length || c >= v.Length) return true;
        var face = Vector3.Cross(v[(int)b].Position - v[(int)a].Position, v[(int)c].Position - v[(int)a].Position);
        return Vector3.Dot(face, v[(int)a].Normal + v[(int)b].Normal + v[(int)c].Normal) >= 0f;
    }

    /// <summary>
    /// One character's vertices skinned into <paramref name="into"/> in the renderer's units, and the box
    /// round them. A bone index past the skin's matrices counts as the identity. (1.1's models; the models repository's people
    /// are skinned by <see cref="CharacterBatch.SkinPerson"/>.)
    /// </summary>
    internal static (Vector3 Min, Vector3 Max) Skin(SkinnedModel model, Matrix4x4[] skin, Matrix4x4 world, Span<ModernVertex> into)
    {
        var place = world * Matrix4x4.CreateScale(ModernMath.UnitsPerMetre);
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        var source = model.Vertices;
        for (int i = 0; i < source.Length; i++)
        {
            ref readonly var v = ref source[i];
            Vector3 p = default, n = default;
            float weights = 0f;
            for (int k = 0; k < 4; k++)
            {
                float w = v.Weights[k];
                if (w == 0f) continue;
                int b = v.Bone(k);
                if (b < skin.Length)
                {
                    p += Vector3.Transform(v.Position, skin[b]) * w;
                    n += Vector3.TransformNormal(v.Normal, skin[b]) * w;
                }
                else { p += v.Position * w; n += v.Normal * w; }
                weights += w;
            }
            if (weights == 0f) { p = v.Position; n = v.Normal; }
            var at = Vector3.Transform(p, place);
            n = Vector3.TransformNormal(n, world);
            float len = n.Length();
            into[i] = new ModernVertex
            {
                Position = at, Normal = len > 1e-6f ? n / len : Vector3.UnitZ, Tangent = new Vector4(1, 0, 0, 1),
                Uv0 = v.Uv, Uv1 = v.Uv, Color = 0xffffffff,
            };
            min = Vector3.Min(min, at);
            max = Vector3.Max(max, at);
        }
        return (min, max);
    }

    /// <summary>
    /// The texture named, uploaded the first time it is asked for in the color space of the slot asking (base color sRGB,
    /// a normal or occlusion-roughness-metal map linear), no larger than <see cref="TextureLimit"/>; the same pixels
    /// (one <see cref="TextureImage.Rgba"/>) under another name are not uploaded again. A texture the registry does not have
    /// yet is asked for again next frame (it may be loading).
    /// </summary>
    public int Texture(string? name, bool srgb, float cutout = 0f) => Texture(name, srgb, cutout, normal: false);

    /// <inheritdoc cref="Texture(string?, bool, float)"/>
    /// <param name="normal">Whether the slot is a normal map (compressed, it is kept as X and Y alone).</param>
    public int Texture(string? name, bool srgb, float cutout, bool normal)
    {
        if (string.IsNullOrEmpty(name)) return -1;
        if (store is not null && StoredTexture(name, srgb, cutout, normal) is { } kept) return kept;
        if (cutout > 0f && KeepCoverage) return CutTexture(name, srgb, cutout);
        var byName = srgb ? colourTextures : dataTextures;
        if (byName.TryGetValue(name, out int have)) return have;
        if (Textures?.Invoke(name) is not { Width: > 0, Height: > 0 } image) return -1;
        // An image read when drawn (its pixels not held) is read here, with no store to keep it compressed, and its pixels not kept.
        bool held = image.PixelsHeld;
        var pixels = image.Pixels();
        if (pixels.Length < image.Width * image.Height * 4) return -1;
        var byPixels = srgb ? colourPixels : dataPixels;
        if (!held || !byPixels.TryGetValue(pixels, out int made))
        {
            var fitted = CharacterTextureSize.Fit(new TextureImage(image.Name, image.Width, image.Height, pixels), TextureLimit, srgb);
            made = Extra.AddTexture(fitted.Width, fitted.Height, fitted.Rgba, srgb);
            TextureBytes += CharacterTextureSize.GpuBytes(fitted.Width, fitted.Height);
            if (held) byPixels[pixels] = made;
        }
        byName[name] = made;
        return made;
    }

    /// <summary>
    /// A person's cut-out base color (hair, beard, lashes), uploaded once for its cut-off with mips that keep its
    /// coverage (<see cref="CharacterTextureSize.CoverageMips"/>), so it does not thin as it is seen smaller.
    /// </summary>
    int CutTexture(string name, bool srgb, float cutout)
    {
        if (cutTextures.TryGetValue((name, cutout), out int have)) return have;
        if (Textures?.Invoke(name) is not { Width: > 0, Height: > 0 } image) return -1;
        bool held = image.PixelsHeld;
        var pixels = image.Pixels();
        if (pixels.Length < image.Width * image.Height * 4) return -1;
        if (!held || !cutPixels.TryGetValue((pixels, cutout), out int made))
        {
            var fitted = CharacterTextureSize.Fit(new TextureImage(image.Name, image.Width, image.Height, pixels), TextureLimit, srgb);
            made = Extra.AddTextureLevels(fitted.Width, fitted.Height, CharacterTextureSize.CoverageMips(fitted, cutout, srgb), srgb);
            TextureBytes += CharacterTextureSize.GpuBytes(fitted.Width, fitted.Height);
            if (held) cutPixels[(pixels, cutout)] = made;
        }
        cutTextures[(name, cutout)] = made;
        return made;
    }

    /// <summary>
    /// A models repository's person's texture (its image has a <see cref="TextureImage.Key"/>) by its compressed file: read from the store and
    /// uploaded as it is, the image's pixels then let go of; or, when the store has none yet, uploaded as RGBA8 now and compressed by a worker,
    /// the compressed one drawn in its place once made (<see cref="SwapCompressed"/>) and kept for later runs. An image whose pixels are not
    /// held (read when first drawn) is read by a worker first, a stand-in drawn until its RGBA8 copy is up. Null for an image without a key
    /// (the RGBA8 path takes it); −1 when the image isn't there yet or its pixels can't be read.
    /// </summary>
    int? StoredTexture(string name, bool srgb, float cutout, bool normal)
    {
        var kind = !srgb ? (normal ? PeopleTextureKind.Normal : PeopleTextureKind.Data)
                 : cutout > 0f && KeepCoverage ? PeopleTextureKind.CutColour : PeopleTextureKind.Colour;
        string slot = $"{name}|{kind}|{(kind == PeopleTextureKind.CutColour ? cutout : 0f)}";
        if (stored.TryGetValue(slot, out int have)) return have;
        if (Textures?.Invoke(name) is not { Width: > 0, Height: > 0, Key: { } key } image) return null;
        float cut = kind == PeopleTextureKind.CutColour ? cutout : 0f;
        int w = image.Width, h = image.Height;
        while (w > TextureLimit || h > TextureLimit) { w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); }
        string file = PeopleTextureStore.Name(key, kind, TextureLimit, cut);
        int made;
        if (store!.TryRead(file, w, h, kind) is { } ktx)
        {
            made = Extra.AddCompressed(ktx);
            TextureBytes += PeopleTextureStore.GpuBytes(ktx);
            fromStore++;
            image.ReleasePixels();
        }
        else if (!image.PixelsHeld && image.Reload is not null)
        {
            // Its pixels are not held (read when first drawn, Vitomir's own): a worker reads them, its RGBA8 copy is drawn once they are
            // (SwapCompressed), then its compressed one. Meanwhile a cut-out draws nothing and the rest the plain stand-in.
            int standIn = cutout > 0f ? ModernExtra.Clear : -1;
            if (reading.Add(slot))
                Compress(new Compression(-1, null, kind, cut, file, image, 0) { Slot = slot, Srgb = srgb, Limit = TextureLimit, StandIn = standIn });
            return standIn;
        }
        else
        {
            var pixels = image.Pixels();
            if (pixels.Length < image.Width * image.Height * 4) return -1;
            var fitted = CharacterTextureSize.Fit(new TextureImage(image.Name, image.Width, image.Height, pixels), TextureLimit, srgb);
            made = kind == PeopleTextureKind.CutColour
                ? Extra.AddTextureLevels(fitted.Width, fitted.Height, CharacterTextureSize.CoverageMips(fitted, cutout, srgb), srgb)
                : Extra.AddTexture(fitted.Width, fitted.Height, fitted.Rgba, srgb);
            long bytes = CharacterTextureSize.GpuBytes(fitted.Width, fitted.Height);
            TextureBytes += bytes;
            Compress(new Compression(made, fitted, kind, cut, file, image, bytes));
        }
        stored[slot] = made;
        return made;
    }

    /// <summary>Queues a texture for the workers (as many as the cores less two, at least one; below normal priority, so the frame comes first).</summary>
    void Compress(Compression job)
    {
        Interlocked.Increment(ref compressing);
        toCompress.Enqueue(job);
        StartWorker();
    }

    static int MostWorkers => Math.Max(1, Environment.ProcessorCount - 2);

    /// <summary>A worker started when there is work queued and room for one more.</summary>
    void StartWorker()
    {
        while (true)
        {
            int w = Volatile.Read(ref workers);
            if (w >= MostWorkers || toCompress.IsEmpty) return;
            if (Interlocked.CompareExchange(ref workers, w + 1, w) != w) continue;
            new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "people's textures" }.Start();
            return;
        }
    }

    void Work()
    {
        while (toCompress.TryDequeue(out var job))
        {
            try
            {
                if (job.Fitted is null)
                {
                    var image = job.Image;
                    var pixels = image.Pixels();
                    if (pixels.Length < image.Width * image.Height * 4) throw new InvalidDataException($"{image.Name}: its pixels could not be read again");
                    var fitted = CharacterTextureSize.Fit(new TextureImage(image.Name, image.Width, image.Height, pixels), job.Limit, job.Srgb);
                    if (job.Kind == PeopleTextureKind.CutColour) job.Levels = CharacterTextureSize.CoverageMips(fitted, job.Cutoff, job.Srgb);
                    job.Fitted = fitted;
                    compressed.Enqueue((job, true));   // its RGBA8 copy drawn from the next frame
                }
                job.Made = PeopleTextureStore.Compress(job.Fitted, job.Kind, job.Cutoff);
                if (!store!.Write(job.File, job.Made, out var why)) job.Failed = why;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { job.Failed = e.Message; }
            compressed.Enqueue((job, false));
        }
        Interlocked.Decrement(ref workers);
        StartWorker();   // one queued as this worker found the queue empty, with every worker running then, is taken up
    }

    /// <summary>The textures the workers have compressed drawn in place of their RGBA8 copies (between frames), and their images' pixels let go of.</summary>
    void SwapCompressed()
    {
        long begun = System.Diagnostics.Stopwatch.GetTimestamp(), bytesBefore = TextureBytes;
        int swapped = 0;
        try { Swap(ref swapped); }
        finally
        {
            // A frame that put many maps on the GPU at once (the first frames' people) is said, the first few times: what it cost.
            double ms = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
            if (ms >= SwapSaidMs && swapsSaid < 3)
            {
                swapsSaid++;
                Console.Error.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"characters: {swapped} of the people's maps put on the GPU in one frame, {ms:N0} ms ({(TextureBytes - bytesBefore) / 1048576.0:0.0} MB more on it)"));
            }
        }
    }

    /// <summary>A frame's maps put on the GPU that is said, milliseconds (the first few such frames).</summary>
    const double SwapSaidMs = 20;
    int swapsSaid;

    void Swap(ref int swapped)
    {
        while (compressed.TryDequeue(out var result))
        {
            swapped++;
            var job = result.Job;
            if (result.Read)
            {
                // A read texture's RGBA8 copy, drawn until its compressed one is made.
                if (disposed || job.Fitted is not { } fitted) continue;
                job.Index = job.Levels is { } levels ? Extra.AddTextureLevels(fitted.Width, fitted.Height, levels, job.Srgb)
                                                     : Extra.AddTexture(fitted.Width, fitted.Height, fitted.Rgba, job.Srgb);
                job.RgbaBytes = CharacterTextureSize.GpuBytes(fitted.Width, fitted.Height);
                TextureBytes += job.RgbaBytes;
                stored[job.Slot!] = job.Index;
                reading.Remove(job.Slot!);
                job.Levels = null;
                continue;
            }
            Interlocked.Decrement(ref compressing);
            if (disposed) continue;
            if (job.Made is { } ktx)
            {
                if (job.Index >= 0)
                {
                    Extra.Replace(job.Index, ktx);
                    TextureBytes += PeopleTextureStore.GpuBytes(ktx) - job.RgbaBytes;
                }
                else if (job.Slot is { } slot)
                {
                    stored[slot] = Extra.AddCompressed(ktx);   // read and compressed with no copy drawn between (it failed to be read: never)
                    TextureBytes += PeopleTextureStore.GpuBytes(ktx);
                    reading.Remove(slot);
                }
                compressedCount++;
                job.Image.ReleasePixels();
            }
            else if (job.Index < 0 && job.Slot is { } unread)
            {
                stored[unread] = job.StandIn;   // its pixels could not be read: the stand-in, not asked for again
                reading.Remove(unread);
            }
            job.Fitted = null;
            if (job.Failed is { } why) lastFailure = why;
        }
    }

    /// <summary>The characters' textures in a line, for a developer's measure: their GPU memory, and the people's compressed ones' counts.</summary>
    internal string TexturesLine()
    {
        var (kept, made, pending, failed) = TextureCounts;
        string people = store is null ? "the people's as RGBA8 (no store)"
            : $"the people's block-compressed: {kept} read from the store, {made} compressed this run, {pending} being compressed"
              + (failed is not null ? $"; one could not be kept: {failed}" : "");
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"frame characters' textures: {TextureBytes / 1048576.0:0.0} MB on the GPU; {people}");
    }

    /// <summary>
    /// The people's prepared meshes in a line, for a developer's measure: how many, how many have let go of the processor's copy while
    /// the GPU skins them, how often one was read again, and what the processor holds of them and of the frame's vertices.
    /// </summary>
    internal string MeshesLine()
    {
        var (all, letGo, again, held) = batch.Copies;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"frame characters' meshes: {letGo} of {all} let go of on the processor (the GPU holds them; {again} read again, in {batch.ReadAgainMs:0.0} ms); {held / 1048576.0:0.0} MB of them and {batch.FrameVertexBytes / 1048576.0:0.0} MB of the frame's vertices held");
    }

    public void Dispose()
    {
        disposed = true;
        batch.Dispose();
        gpuSkin?.Dispose();
        gpuSkin = null;
        Extra.Dispose();
    }
}
