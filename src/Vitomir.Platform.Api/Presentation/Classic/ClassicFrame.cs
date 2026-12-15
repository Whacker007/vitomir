// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic snapshot: one frame of a 1.1 place as the old 3D renderer draws it.
using System.Numerics;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation.Classic;

/// <summary>
/// The world's picture laid out on its target (the engine's <c>FrameLayout</c>, <c>WorldFrame.Lay</c>): the size the world is drawn at
/// and its stretch, the rows it is drawn into from the top and how far down it continues, the columns a pane leaves it (none when
/// <see cref="ColumnsDrawn"/> is false), and its zoom, projection and view.
/// </summary>
[Preview]
public readonly record struct ClassicLayout(int TargetWidth, int TargetHeight, int Width, int Height, float Stretch,
                                            int Rows, int Drawn, bool ColumnsDrawn, float Magnify, int X0, int Cols,
                                            Matrix4x4 Projection, Matrix4x4 ViewProjection);

/// <summary>
/// The drawn camera: its view, its rotation-only view (which the sky uses), its position, and the sky's own projection (with the far
/// plane at <see cref="ClassicSky.FarPlane"/>).
/// </summary>
[Preview]
public readonly record struct ClassicCamera(Matrix4x4 View, Matrix4x4 RotationView, Vector3 Position, Matrix4x4 SkyViewProjection);

/// <summary>A sky model (a resource, sent when the place's sky changes): its unposed vertices, its triangles, and its groups' materials.</summary>
[Preview]
public sealed class ClassicSky
{
    /// <summary>The far clip plane the original sets while drawing the sky.</summary>
    public const float FarPlane = 100000f;
    /// <summary>Which sky, among those this producer has sent.</summary>
    public required int Id { get; init; }
    public required SceneVertex[] Vertices { get; init; }
    public required uint[] Indices { get; init; }
    public required (int Material, uint First, uint Count)[] Groups { get; init; }
}

/// <summary>One shadow piece: its picture (a material, or one of the frame's bitmaps), and its points in <see cref="ClassicShadows.Points"/>.</summary>
[Preview]
public readonly record struct ClassicShadowPiece(ShadowTexture Texture, int Bitmap, int First, int Count);

/// <summary>One point of a shadow piece, with its texture coordinates and shade (0–255).</summary>
[Preview]
public readonly record struct ClassicShadowPoint(Vector3 Position, Vector2 Uv, float Shade);

/// <summary>
/// A frame's shadows (the engine's <c>Shadows</c>): the pieces and their points, and the full shadows' bitmaps (<see cref="BitmapSize"/>
/// squared, one byte per texel), <see cref="BitmapCount"/> of them this frame.
/// </summary>
[Preview]
public sealed class ClassicShadows
{
    public const int BitmapSize = 128;
    /// <summary>Whether they were worked out this frame (a cell level's things cast the sun's own shadows instead).</summary>
    public bool Cast { get; set; }
    public List<ClassicShadowPiece> Pieces { get; } = [];
    public List<ClassicShadowPoint> Points { get; } = [];
    /// <summary>The bitmaps, reused from frame to frame; the first <see cref="BitmapCount"/> are this frame's.</summary>
    public List<byte[]> Bitmaps { get; } = [];
    public int BitmapCount { get; set; }
    /// <summary>
    /// The pictures the renderer draws itself: each is a caster's silhouette from its model's own triangles, as the world's vertices
    /// hold them this frame, instead of a bitmap worked out on the CPU (it takes that bitmap's number, and the bitmap is left
    /// unfilled). The frame's other pictures are bitmaps as before.
    /// </summary>
    public List<ClassicSilhouette> Silhouettes { get; } = [];
    /// <summary>The materials the blob and silhouette pieces are drawn with (−1 or −2 when the game lacks them).</summary>
    public int BlobMaterial { get; set; } = -2;
    public int SilhouetteMaterial { get; set; } = -2;
}

/// <summary>
/// A full shadow's picture for the renderer to draw (<see cref="ClassicShadows.Silhouettes"/>): the picture's number, the thing whose
/// triangles it is drawn from (its index in the frame's things: the thing batches with that index, minus the named shapes hidden on
/// it), and where a vertex of the world's buffer lands in the picture. <see cref="ToCell"/> takes a vertex (as a row vector times the
/// matrix) to the picture's own clip space, X across and Y up, with a texel row sampled at its center the way the CPU filler does. A
/// triangle facing away from the light is left out unless the batch or its material is two-sided.
/// </summary>
[Preview]
public readonly record struct ClassicSilhouette(int Bitmap, int Thing, Matrix4x4 ToCell);

/// <summary>A run of particles with one material (the engine's <c>ParticleBatch</c>, without the owner).</summary>
[Preview]
public readonly record struct ClassicParticleBatch(int Material, int First, int Count, ParticleRun Run);

/// <summary>A place's particles this frame, as the three lists the engine collects them in, and the runs over them.</summary>
[Preview]
public sealed class ClassicParticles
{
    public List<ParticleSprite> Sprites { get; } = [];
    public List<ParticleQuad> Quads { get; } = [];
    public List<ParticleStreak> Streaks { get; } = [];
    public List<ClassicParticleBatch> Batches { get; } = [];
}

/// <summary>
/// One dynamic light's blob on one surface (the engine's <c>LightBlob</c>, placed on its surface): the blob's material and the wall's
/// (−1 for none), whether the walk reached the surface's sector, its packed color, and the surface's points in
/// <see cref="ClassicFrame.BlobPoints"/> with the blob's coordinates and the wall's own.
/// </summary>
[Preview]
public readonly record struct ClassicBlob(int Blob, int Surface, bool Seen, uint Color, int First, int Count);

/// <summary>One decal (the engine's <c>Decal</c>): its material (−1 for none), its color (0–255), and its points in <see cref="ClassicFrame.DecalPoints"/>.</summary>
[Preview]
public readonly record struct ClassicDecal(int Material, Vector4 Color, int First, int Count);

/// <summary>One halo (the engine's <c>Halo</c>): its material, its thing's position, its size, the fluorescent bit, and its color (ARGB).</summary>
[Preview]
public readonly record struct ClassicHalo(int Material, Vector3 Position, float Size, bool Fluoro, uint Colour);

/// <summary>The halos and the twinkles of a frame (the engine's <c>Halos</c>, stepped by the frame's producer).</summary>
[Preview]
public sealed class ClassicHalos
{
    /// <summary>The twinkles' material (−1 for none), their color (ARGB), half their size, and each one's position.</summary>
    public int TwinkleMaterial { get; set; } = -1;
    public uint TwinkleColour { get; set; }
    public float TwinkleHalf { get; set; }
    public List<Vector3> Twinkles { get; } = [];
    public List<ClassicHalo> Halos { get; } = [];
}

/// <summary>The click-to-move ring this frame: whether it is shown, its color (0–255), and its four corners (position and texture coordinates).</summary>
[Preview]
public sealed class ClassicRing
{
    public bool Shown { get; set; }
    public Vector4 Colour { get; set; }
    public SceneVertex[] Corners { get; } = new SceneVertex[4];
}

/// <summary>The mirrors in view (the engine's <c>MirrorView</c>): their rectangle on the screen (−1..1, y up), the mirrored view and eye.</summary>
[Preview]
public sealed class ClassicMirror
{
    public bool Seen { get; set; }
    public float X0 { get; set; }
    public float Y0 { get; set; }
    public float X1 { get; set; }
    public float Y1 { get; set; }
    public Matrix4x4 View { get; set; }
    public Matrix4x4 ViewProjection { get; set; }
    /// <summary>The reflected eye.</summary>
    public Vector3 Eye { get; set; }
}

/// <summary>
/// What the reflection pass needs from the level, sent once (a resource): each level batch's sector (−1 when not built from one),
/// whether its group is a mirror (Reflect), and the Nodraw mirrors' glass as triangles.
/// </summary>
[Preview]
public sealed class ClassicLevel
{
    public required int[] BatchSector { get; init; }
    public required bool[] BatchReflective { get; init; }
    public required SceneVertex[] Glass { get; init; }
    /// <summary>A level batch's sector, −1 for a thing's or one built later.</summary>
    public int SectorOf(int batch) => (uint)batch < BatchSector.Length ? BatchSector[batch] : -1;
    public bool Reflective(int batch) => (uint)batch < BatchReflective.Length && BatchReflective[batch];
}

/// <summary>
/// The camera's full-screen fade and flash this frame (per-frame world state, like the sky window), which 1.1 draws over everything
/// after the interface: the fade's level (255 leaves the picture unchanged, 0 is black) and the flash's intensity (0..255) and color
/// (0xRRGGBB). The filter is not included: 1.1 draws it with no material (its material is never set), so none of it reaches the
/// screen.
/// </summary>
[Preview]
public readonly record struct ClassicScreen(float FadeLevel, float FlashIntensity, uint FlashColor)
{
    /// <summary>Nothing over the picture: no fade, no flash.</summary>
    public static ClassicScreen None => new(255f, 0f, 0);

    /// <summary>Whether the fade darkens the picture this frame.</summary>
    public bool Fades => FadeLevel < 255f;

    /// <summary>Whether the flash brightens it.</summary>
    public bool Flashes => FlashIntensity > 0f;
}

/// <summary>
/// One frame of a 1.1 place as the old 3D renderer draws it (the Classic snapshot): the picture's layout and camera, the clocks, the
/// scene (<see cref="ClassicScene"/>), the sky, the shadows (the world's and the mirror's), the particles, the light blobs, the
/// decals, the halos, the click ring, the mirror, the walk, and the screen's fade and flash (<see cref="ClassicScreen"/>). It is
/// plain data with no engine types: the engine fills it (<c>WorldSnapshot</c>) after the frame's game side (<c>WorldFrame.Frame</c>,
/// the poses), and the renderer reads it and nothing else of the game. The producer keeps two and fills them in turn
/// (<see cref="ClassicFrames"/>), reusing their lists.
/// </summary>
[Preview]
public sealed class ClassicFrame
{
    public ClassicLayout Layout { get; set; }
    public ClassicCamera Camera { get; set; }
    /// <summary>The simulation's clock, in seconds (the particles', the decals' and the passes' slides).</summary>
    public float Seconds { get; set; }
    /// <summary>The interface's clock this frame.</summary>
    public float InterfaceSeconds { get; set; }
    public ClassicScene Scene { get; } = new();
    /// <summary>The level's resource for the reflection pass, sent once.</summary>
    public ClassicLevel? Level { get; set; }

    /// <summary>The place's current sky (null for none), and this frame's posed positions of its vertices while it shows.</summary>
    public ClassicSky? Sky { get; set; }
    public Vector3[] SkyPositions { get; set; } = [];
    /// <summary>Whether the sky is on screen this frame, inside <see cref="SkyWindow"/> (pixels, y down, from the world's first column).</summary>
    public bool SkyOn { get; set; }
    public (int X, int Y, int W, int H) SkyWindow { get; set; }

    public ClassicShadows Shadows { get; } = new();
    /// <summary>The mirror's own shadows: its rule for which things cast shadows, seen from the reflected eye.</summary>
    public ClassicShadows MirrorShadows { get; } = new();
    public ClassicParticles Particles { get; } = new();
    public List<ClassicBlob> Blobs { get; } = [];
    public List<SceneVertex> BlobPoints { get; } = [];
    public List<ClassicDecal> Decals { get; } = [];
    public List<SceneVertex> DecalPoints { get; } = [];
    public ClassicHalos Halos { get; } = new();
    public ClassicRing Ring { get; } = new();
    public ClassicMirror Mirror { get; } = new();
    /// <summary>Whether reflections are on (the Reflect groups then belong to the reflection pass, not the world).</summary>
    public bool Reflections { get; set; }
    /// <summary>Whether the frame's portal walk ran (the eye was in a sector), and which sectors it reached.</summary>
    public bool Walked { get; set; }
    public bool[] SectorSeen { get; set; } = [];
    public bool Sees(int sector) => (uint)sector < SectorSeen.Length && SectorSeen[sector];
    /// <summary>The camera's fade and flash, drawn over the whole picture after the interface.</summary>
    public ClassicScreen Screen { get; set; } = ClassicScreen.None;
}

/// <summary>
/// The producer's two frames, filled in turn: <see cref="Next"/> returns the one not most recently published, to be filled, and
/// <see cref="Publish"/> makes it the one that is read. Their lists are kept and refilled, so a frame allocates nothing once they have
/// grown to fit the place.
/// </summary>
[Preview]
public sealed class ClassicFrames
{
    readonly ClassicFrame[] frames = [new(), new()];
    int front = 1;

    /// <summary>The frame last published (empty until the first).</summary>
    public ClassicFrame Front => frames[front];
    /// <summary>Returns the frame to fill next: the other one.</summary>
    public ClassicFrame Next() => frames[front ^ 1];
    /// <summary>Makes the frame just filled the <see cref="Front"/>.</summary>
    public ClassicFrame Publish() { front ^= 1; return frames[front]; }
}
