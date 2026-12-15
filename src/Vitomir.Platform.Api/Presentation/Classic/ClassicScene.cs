// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The Classic snapshot's scene: a mesh of things and a level as the 1.1 look draws it.
using System.Numerics;
using System.Runtime.InteropServices;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation.Classic;

/// <summary>A picture in the form the graphics card takes: RGBA, bottom row first.</summary>
[Preview]
public sealed record ClassicPicture(int Width, int Height, byte[] Rgba);

/// <summary>
/// A material as the 1.1 look draws it: a resource, sent once, identified by its number in the place's material cache (its id).
/// It holds everything that doesn't change while it is loaded; what does change (the frame showing, the passes switched off) is
/// per frame (<see cref="ClassicMaterialFrame"/>). Its pictures are sent with it, once (<see cref="ClassicScene.NewPictures"/>).
/// </summary>
[Preview]
public sealed class ClassicMaterial
{
    public required string Name { get; init; }
    public BlendKind Blend { get; init; }
    public MaterialTraits Traits { get; init; }
    /// <summary>The <c>pass</c> lines in file order; empty for the ordinary single-texture material.</summary>
    public MaterialPass[] Passes { get; init; } = [];
    /// <summary>How many images it has (the texture frames first, then the pass textures).</summary>
    public int Images { get; init; }
    /// <summary>The <c>glow</c> map's image, or −1.</summary>
    public int GlowImage { get; init; } = -1;
    /// <summary>The <c>detail</c> texture's image, or −1.</summary>
    public int DetailImage { get; init; } = -1;
    public float DetailScale { get; init; } = 1f;
    /// <summary>The NAM's <c>2sided</c>.</summary>
    public bool TwoSided { get; init; }
    /// <summary>The NAM's <c>fullylit</c>.</summary>
    public bool FullyLit { get; init; }
    /// <summary>The light style the glow map follows (the NAM's <c>glowramp</c>, 0 without one).</summary>
    public int GlowRamp { get; init; }
    /// <summary>Its layer-0 slide (<c>slide 0</c>), in texture coordinates per second; zero when it has none.</summary>
    public Vector2 Slide0 { get; init; }
}

/// <summary>What a material shows this frame: the image its frame draws, and whether its passes are drawn.</summary>
[Preview]
public readonly record struct ClassicMaterialFrame(int CurrentImage, bool DrawPasses);

/// <summary>
/// The scene's geometry at one revision: a resource, sent when the mesh grows (a thing walks in after the place has loaded) and
/// never changed afterward. Its vertices are as the mesh held them when it was sent (lit); a frame's posed and relit vertices are
/// written over their slices (<see cref="ClassicScene.Posed"/>, <see cref="ClassicScene.Relit"/>).
/// </summary>
[Preview]
public sealed class ClassicMesh
{
    public required int Revision { get; init; }
    public required SceneVertex[] Vertices { get; init; }
    public required uint[] Indices { get; init; }
    /// <summary>The draw calls; a batch's <see cref="DrawBatch.Thing"/> indexes <see cref="ClassicScene.Things"/>.</summary>
    public required DrawBatch[] Batches { get; init; }

    /// <summary>
    /// The animating things' vertices in the form the GPU poses and lights (<see cref="ClassicScene.Skinned"/>), each region's run
    /// starting at its <see cref="ClassicSkinRegion.SkinFirst"/>; empty when the producer poses them itself.
    /// </summary>
    public ClassicSkinVertex[] Skin { get; init; } = [];
}

/// <summary>
/// An animating model's vertex, as the GPU poses and lights it: its position and normal in the model's rest pose, the bone it
/// follows (and that bone's parent, which it blends toward by <see cref="Weight"/>), and the color it was baked with. Laid out as
/// the shader reads it (48 bytes).
/// </summary>
[Preview]
[StructLayout(LayoutKind.Sequential)]
public struct ClassicSkinVertex
{
    /// <summary>Where it is in the model's rest pose.</summary>
    public Vector3 Rest;
    /// <summary>Its bone (the low 16 bits) and the parent it blends toward (the high 16; <see cref="NoBone"/> for none), in its region's palette.</summary>
    public uint Bones;
    /// <summary>Its normal in the rest pose.</summary>
    public Vector3 Normal;
    /// <summary>Its own bone's weight; the parent gets the rest.</summary>
    public float Weight;
    /// <summary>The color it was baked with, as stored in the model file (B, G, R, A), when <see cref="Prelit"/>.</summary>
    public uint Baked;
    /// <summary><see cref="Lit"/> and <see cref="Prelit"/>.</summary>
    public uint Flags;
    uint pad0, pad1;

    /// <summary>A bone index meaning none: no parent to blend toward, or (as its own bone) the rest pose under the placement alone.</summary>
    public const uint NoBone = 0xffff;
    /// <summary>The frame's lights apply to it (it has a normal in its model's lit run).</summary>
    public const uint Lit = 1;
    /// <summary>Its lighting starts from <see cref="Baked"/>, and with no light on it, it is exactly that color.</summary>
    public const uint Prelit = 2;
}

/// <summary>
/// One animating model posed and lit by the GPU this frame: a character's body or something it carries. Its vertices
/// (<see cref="Count"/> starting at <see cref="FirstVertex"/> in the mesh, their skin starting at <see cref="SkinFirst"/>) are posed by
/// its bones (<see cref="ClassicScene.Palette"/> starting at <see cref="PaletteFirst"/>: each the bone's skin matrix combined with
/// <see cref="World"/>, the placement the mesh was built with) and lit by its lights in that same frame
/// (<see cref="ClassicScene.VertexLights"/>). Laid out as the shader reads it (112 bytes).
/// </summary>
[Preview]
[StructLayout(LayoutKind.Sequential)]
public struct ClassicSkinRegion
{
    /// <summary>The placement the mesh was built with: it places a rest-pose vertex, and its rotation turns the normals when <see cref="RestNormals"/> is set.</summary>
    public Matrix4x4 World;
    /// <summary>The model's base light (from the sector and the hover glow), added to the lights' sum, 0–255 per channel.</summary>
    public Vector3 Base;
    /// <summary><see cref="RestNormals"/>, <see cref="PutAway"/>.</summary>
    public uint Flags;
    public uint FirstVertex;
    public int Count;
    public int SkinFirst;
    public int PaletteFirst;
    public int LightFirst;
    /// <summary>How many lights apply to it; −1 when the frame doesn't light it (its colors are left as they are).</summary>
    public int LightCount;
    int pad0, pad1;

    /// <summary>The normals are the rest pose's, turned by <see cref="World"/> alone (a carried model when no animation plays).</summary>
    public const uint RestNormals = 1;
    /// <summary>A model that is put away: every vertex at <see cref="World"/>'s origin, so it draws nothing.</summary>
    public const uint PutAway = 2;
}

/// <summary>A light on a model the GPU lights (<see cref="ClassicSkinRegion"/>), in the frame the model was built in; laid out as the shader reads it (64 bytes).</summary>
[Preview]
[StructLayout(LayoutKind.Sequential)]
public struct ClassicVertexLight
{
    /// <summary>0–255 per channel.</summary>
    public Vector3 Color;
    /// <summary>0 point, 1 spot, 2 sun, 3 box.</summary>
    public uint Type;
    public Vector3 Position;
    public float Falloff;
    public Vector3 Direction;
    /// <summary>This frame's intensity.</summary>
    public float Now;
    public float CosPenumbra;
    float pad0, pad1, pad2;
}

/// <summary>
/// One thing as this frame draws it: where its batches go (from where the scene built them to where the thing is now), how
/// see-through it is, whether it is there at all, its shell and its hover glow. The producer fills this from the thing's own state;
/// the renderer reads nothing else about it.
/// </summary>
[Preview]
public struct ClassicThing
{
    /// <summary>The transform from where the scene built the thing's geometry to where it is now, including its own scale; used only when <see cref="Placed"/> is set.</summary>
    public Matrix4x4 Placement;
    /// <summary>Whether it has moved or is scaled, so its batches are drawn with <see cref="Placement"/>; otherwise they use the camera's matrix alone.</summary>
    public bool Placed;
    /// <summary><c>SetAlpha</c>, MODELALPHA: decides the translucent stage.</summary>
    public float ModelAlpha;
    /// <summary>The stealth fade, 1 when there is none; multiplied in when drawn, and 0 leaves the thing out.</summary>
    public float Fade;
    /// <summary>Whether it is still in the world (a thing that left keeps its geometry in the mesh but is not drawn).</summary>
    public bool InWorld;
    /// <summary>Whether its render flags leave its model out (DON'T RENDER, REFLECTION ONLY).</summary>
    public bool ModelHidden;
    /// <summary>Whether the mirror can show it: neither REFLECTION ONLY's bit 2 nor NO REFLECTION is set.</summary>
    public bool Reflected;
    /// <summary>Whether it was not posed this frame because the view can't show it (<c>ScenePoses</c>), so it isn't drawn.</summary>
    public bool Passed;
    /// <summary>Its shell material's number, or −1 for none (or one that doesn't load).</summary>
    public int Shell;
    /// <summary>Its shell pass as the shell material alone defines it (the model's own slide comes from the batch's material and is added when drawn).</summary>
    public ShellDraw? ShellDraw;
    /// <summary>The shell's bit 0x80: when set, the model's own pass is left out.</summary>
    public bool HidesModel;
    /// <summary>Whether the hover glow's tint (<see cref="Glow"/>) is applied to it.</summary>
    public bool Glowing;
    public Vector3 Glow;
    /// <summary>The first entry in the list for the same thing (when a scene asked for it; otherwise its own number), which <c>Only</c> compares.</summary>
    public int Identity;
}

/// <summary>
/// One level surface drawn see-through this frame because it is in the camera's way: the batch it is in, which of the batch's
/// <see cref="DrawBatch.Runs"/> it is, how far it is faded (0 is solid, 1 is as clear as it gets), and the opacity it is drawn at.
/// </summary>
[Preview]
public readonly record struct ClassicFaded(int Batch, int Run, float Level, float Opacity);

/// <summary>
/// One soft window in which the faded surfaces are drawn clear (the engine's <c>SeeThrough.Hole</c>): the unit line from the eye to a
/// subject, the cosines of the angles from it at which the surface is clear and solid again, and how far along the line it reaches.
/// </summary>
[Preview]
public readonly record struct ClassicHole(Vector3 Axis, float CosInner, float CosOuter, float Far);

/// <summary>A run of vertices written over the mesh's: from <see cref="Offset"/> in <see cref="ClassicScene.Vertices"/> to the mesh's vertex <see cref="First"/>.</summary>
[Preview]
public readonly record struct ClassicSpan(uint First, int Offset, int Count);

/// <summary>The 32 light styles' values this frame, read the way the engine's <c>LightStyles</c> reads them.</summary>
[Preview]
public sealed class ClassicStyles
{
    public const int Count = 32;
    public float[] Values { get; } = new float[Count];
    /// <summary>Returns a style's value; 1 for an index past the 32.</summary>
    public float Value(int style) => (uint)style < Count ? Values[style] : 1f;
    /// <summary>Returns a style's brightness, 0–255.</summary>
    public byte Brightness(int style) => (byte)(int)(Value(style) * 255f);
}

/// <summary>
/// The scene half of a Classic snapshot: a mesh of a level and things, its materials, and this frame's state of each. This replaces
/// what the old world renderer read directly from the engine's <c>SceneMesh</c>, <c>MaterialCache</c>, <c>LightStyles</c>,
/// <c>ScenePoses</c> and the things. The resources (the mesh, the materials and their pictures) are sent once by id; everything else
/// is per frame. The engine fills it (<c>SceneSnapshot</c>) and the renderer reads it.
/// <para><b>Every fill must be read.</b> A fill carries only the resources new since the previous one (<see cref="NewPictures"/>,
/// <see cref="Repainted"/>), so whatever reads a scene reads each of its fills, in order.</para>
/// </summary>
[Preview]
public sealed class ClassicScene
{
    /// <summary>The mesh at its current revision (the same object until it grows).</summary>
    public ClassicMesh Mesh { get; set; } = new() { Revision = -1, Vertices = [], Indices = [], Batches = [] };
    /// <summary>Every material sent so far, by id (shared by both of the producer's buffers; it only ever grows).</summary>
    public IReadOnlyList<ClassicMaterial> Materials { get; set; } = [];
    /// <summary>How many of <see cref="Materials"/> have their pictures sent (and so can be drawn) by this fill.</summary>
    public int Drawable { get; set; }
    /// <summary>The pictures of the materials made drawable by this fill (one per slot, null for a missing picture).</summary>
    public List<(int Material, ClassicPicture?[] Pictures)> NewPictures { get; } = [];
    /// <summary>The pictures a material film painted since the last fill (1.1's <c>bHWUpdate</c>).</summary>
    public List<(int Material, int Image, ClassicPicture Picture)> Repainted { get; } = [];

    /// <summary>Each material's frame and passes now, by id (the first <see cref="Materials"/>.Count of them).</summary>
    public ClassicMaterialFrame[] MaterialFrames { get; set; } = [];
    public ClassicStyles Styles { get; } = new();
    /// <summary>The scene's fog (the sky turns it off).</summary>
    public FogSettings Fog { get; set; }
    /// <summary>What the materials' sliding textures run on, in seconds.</summary>
    public float Seconds { get; set; }

    /// <summary>The things the batches refer to, <see cref="ThingCount"/> of them.</summary>
    public ClassicThing[] Things { get; set; } = [];
    public int ThingCount { get; set; }
    /// <summary>By batch: whether a thing's batch is a named shape hidden on its instance (the arrow taken off the bow).</summary>
    public bool[] BatchHidden { get; set; } = [];
    /// <summary>
    /// The level surfaces drawn see-through this frame (the engine's <c>SeeThrough</c>), by batch and run, with the batches in order.
    /// Empty when see-through is off, and the level is then drawn exactly as it would be without see-through. A thing faded the same way has its
    /// <see cref="ClassicThing.ModelAlpha"/> lowered instead, which moves it to the translucent stage.
    /// </summary>
    public List<ClassicFaded> Faded { get; } = [];
    /// <summary>
    /// The soft windows in which the <see cref="Faded"/> surfaces are clear, seen from <see cref="HoleEye"/>: each faded surface is drawn
    /// solid outside them and clear inside, using the engine's formula (<c>SeeThrough.ClearnessOf</c>). Empty under the developer's
    /// x-ray, whose faded surfaces are drawn entirely at their <see cref="ClassicFaded.Opacity"/>, outlined.
    /// </summary>
    public List<ClassicHole> Holes { get; } = [];
    /// <summary>The eye the <see cref="Holes"/> are seen from.</summary>
    public Vector3 HoleEye { get; set; }
    /// <summary>Whether the faded surfaces are drawn through the <see cref="Holes"/> (the players' window) rather than whole (the x-ray).</summary>
    public bool Windowed { get; set; }
    /// <summary>Whether a stealth fade is active (<see cref="ClassicThing.Fade"/>).</summary>
    public bool Fades { get; set; }
    /// <summary>Whether any thing has been given a shell material (the shell draw runs only then).</summary>
    public bool AnyShells { get; set; }
    /// <summary>Whether a hover glow is active and some thing is tinted by it.</summary>
    public bool GlowOn { get; set; }
    public bool GlowAny { get; set; }

    /// <summary>The models the GPU poses and lights this frame (<see cref="ClassicMesh.Skin"/>); none when the producer posed them (<see cref="Posed"/>).</summary>
    public List<ClassicSkinRegion> Skinned { get; } = [];
    /// <summary>Their bones, <see cref="PaletteCount"/> of them (<see cref="ClassicSkinRegion.PaletteFirst"/>).</summary>
    public Matrix4x4[] Palette { get; set; } = [];
    public int PaletteCount { get; set; }
    /// <summary>Their lights, <see cref="VertexLightCount"/> of them (<see cref="ClassicSkinRegion.LightFirst"/>).</summary>
    public ClassicVertexLight[] VertexLights { get; set; } = [];
    public int VertexLightCount { get; set; }

    /// <summary>This frame's posed and relit vertices, <see cref="VertexCount"/> of them, placed by <see cref="Posed"/> and <see cref="Relit"/>.</summary>
    public SceneVertex[] Vertices { get; set; } = [];
    public int VertexCount { get; set; }
    /// <summary>The animating things posed this frame, and what they carry, each as a slice of the mesh.</summary>
    public List<ClassicSpan> Posed { get; } = [];
    /// <summary>The still things relit this frame.</summary>
    public List<ClassicSpan> Relit { get; } = [];
    /// <summary>How many animating things were posed, and how many were skipped (for the diagnostics).</summary>
    public (int Posed, int Passed) Animated { get; set; }

    /// <summary>Returns whether a material with these pictures is drawn by its <c>pass</c> lines this frame.</summary>
    public bool HasPasses(int material) => MaterialFrames[material].DrawPasses && Materials[material].Passes.Length > 0;

    /// <summary>Returns the image a material's current frame draws.</summary>
    public int CurrentImage(int material) => MaterialFrames[material].CurrentImage;

    /// <summary>Returns whether the passes start with a blended draw (the surface is then drawn with the translucent ones).</summary>
    public bool PassesAreTranslucent(int material) =>
        HasPasses(material) && (RenderKinds.State(Materials[material].Passes[0].Kind)?.BlendEnable ?? false);
}
