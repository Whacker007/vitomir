// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The animating models posed and lit by the GPU (ours, 2.0): each vertex of a region (a character's body, or what it
// carries) posed by its bone and the parent it blends towards (the engine's Skeleton.SkinPosition, with the placement the
// mesh was built with in each bone's matrix), its normal turned by its own bone (ThingAnimation.PoseNormals), and its light
// summed from the region's lights and packed (ModelLight.Vertex and Pack, the shipped renderer's vertex light) — written over
// its position and colour in the world's vertex buffer, which the world's draws, its mirrors and the shadows' pictures read.
// One group of 64 a region's vertices in x, a region in y. The matrices are as the engine lays them (a row vector times the
// matrix), read column-major, so each is applied as mul(matrix, column).

struct SkinVertex
{
    float3 Rest;
    uint Bones;         // own bone (low 16), the parent it blends towards (high 16); 0xffff none
    float3 Normal;
    float Weight;
    uint Baked;         // B, G, R, A as the model file has it
    uint Flags;         // 1 lit, 2 prelit
    uint Pad0;
    uint Pad1;
};

struct Region
{
    float4x4 World;
    float3 Base;
    uint Flags;         // 1 rest normals, 2 put away
    uint FirstVertex;
    int Count;
    int SkinFirst;
    int PaletteFirst;
    int LightFirst;
    int LightCount;     // -1: the frame does not light it
    int Pad0;
    int Pad1;
};

struct Light
{
    float3 Color;
    uint Type;          // 0 point, 1 spot, 2 sun, 3 box
    float3 Position;
    float Falloff;
    float3 Direction;
    float Now;
    float CosPenumbra;
    float Pad0;
    float Pad1;
    float Pad2;
};

StructuredBuffer<SkinVertex> Skin : register(t0, space0);
StructuredBuffer<Region> Regions : register(t1, space0);
StructuredBuffer<float4x4> Palette : register(t2, space0);
StructuredBuffer<Light> Lights : register(t3, space0);
RWByteAddressBuffer Vertices : register(u0, space1);

#define NO_BONE 0xffff
#define SCENE_VERTEX 32     // a SceneVertex's bytes: position (12), two coordinate pairs (16), colour (4)
#define SCALE (1.0 / 392.0)

// The engine's inverse square root (ModelLight.InverseRoot): the bit trick and one Newton step.
float InverseRoot(precise float x)
{
    precise float y = asfloat(0x5f3759df - (asint(x) >> 1));
    return 1.5 * y - x * 0.5 * y * y * y;
}

// A channel as the renderer makes a byte of it: round half to even, the low eight bits.
uint Byte(float x) { return ((uint)(int)round(x)) & 0xff; }

[numthreads(64, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    Region r = Regions[id.y];
    if ((int)id.x >= r.Count) return;
    uint at = (r.FirstVertex + id.x) * SCENE_VERTEX;
    if ((r.Flags & 2) != 0)
    {
        // Put away: every corner on the placement's origin, rasterising nothing.
        Vertices.Store3(at, asuint(float3(r.World._m03, r.World._m13, r.World._m23)));
        return;
    }
    SkinVertex v = Skin[r.SkinFirst + id.x];
    uint own = v.Bones & 0xffff, parent = v.Bones >> 16;
    float4 rest = float4(v.Rest, 1.0);
    float4x4 m = own == NO_BONE ? r.World : Palette[r.PaletteFirst + own];
    precise float3 p = mul(m, rest).xyz;
    if (parent != NO_BONE && v.Weight < 1.0)
    {
        precise float3 q = mul(Palette[r.PaletteFirst + parent], rest).xyz;
        p = (p - q) * v.Weight + q;
    }
    Vertices.Store3(at, asuint(p));
    if (r.LightCount < 0 || (v.Flags & 1) == 0) return;

    float3x3 turn = (r.Flags & 1) != 0 || own == NO_BONE ? (float3x3)r.World : (float3x3)m;
    float3 n = mul(turn, v.Normal);
    float len = length(n);
    if (len > 0.0) n /= len;

    uint colour;
    bool prelit = (v.Flags & 2) != 0;
    if (prelit && r.LightCount == 0)
    {
        // A prelit model with no light on it keeps its baked colour exactly (SceneVertex.FromBgra).
        uint b = v.Baked;
        colour = ((b >> 16) & 0xff) | (b & 0xff00) | ((b & 0xff) << 16) | (b & 0xff000000);
    }
    else
    {
        precise float3 acc = prelit ? float3((v.Baked >> 16) & 0xff, (v.Baked >> 8) & 0xff, v.Baked & 0xff) : float3(0, 0, 0);
        for (int k = 0; k < r.LightCount; k++)
        {
            Light l = Lights[r.LightFirst + k];
            if (l.Type == 2)
            {
                precise float ndl = -dot(l.Direction, n);
                if (ndl > 0.0) acc += l.Color * (ndl * l.Now * SCALE);
                continue;
            }
            precise float3 to = l.Position - p;
            precise float ndl = dot(to, n);
            if (!(ndl > 0.0)) continue;
            precise float d2 = dot(to, to);
            precise float inv = InverseRoot(d2);
            if (l.Type == 0)
            {
                precise float f = l.Now - inv * d2 * l.Falloff;
                if (f > 0.0) acc += l.Color * (inv * ndl * f * SCALE);
            }
            else if (l.Type == 1)
            {
                if (!(dot(to * inv, l.Direction) <= -l.CosPenumbra)) continue;
                precise float f = l.Now - inv * d2 * l.Falloff;
                if (f > 0.0) acc += l.Color * (f * inv * ndl * SCALE);
            }
            else if (l.Type == 3)
            {
                precise float c = dot(to * inv, l.Direction);
                if (!(c <= 0.0)) continue;
                precise float w = l.Falloff * inv * ndl * inv * inv * l.Now * c * -SCALE;
                if (w > 0.0) acc += l.Color * w;
            }
        }
        // The pack: the base added; past 255 all three scaled so the brightest is 255 (the hue kept).
        precise float3 c = acc + r.Base;
        float top = max(c.x, max(c.y, c.z));
        if (top > 255.0) c *= 255.0 / top;
        colour = Byte(c.x) | (Byte(c.y) << 8) | (Byte(c.z) << 16) | 0xff000000;
    }
    Vertices.Store(at + 28, colour);
}
