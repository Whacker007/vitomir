// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Course-keeping tiling (ours; a request of the levels'), for a coursed stuff (ashlar, brick, coursed rubble, boards) whose
// tile holds a whole number of courses along its v, all of one height: each course of the surface reads a course of the
// tile picked at random and slid along its row by a random amount, so a front shows no repeat while every course stays
// straight (hex tiling, ModernHex.hlsli, shuffles in cells and breaks the courses). The material's constants: Tiling.x the
// courses to the tile, negative (positive is hex's cells); Tiling.y where the tile's first joint lies, as a fraction of a
// course above v = 0; Tiling.z the coordinate set. The maps on that set are read with the set's own gradients
// (SampleGrad), so the jump at a joint picks no coarser mip and shows no seam.

#ifndef MODERN_COURSES_HLSLI
#define MODERN_COURSES_HLSLI

// A course's random numbers (a PCG-style integer hash of its row, salted): the same course the same, frame to frame.
float CourseRandom(int row, uint salt)
{
    uint h = (uint)row * 747796405u + salt * 2891336453u + 1u;
    h = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
    h = (h >> 22u) ^ h;
    return (h & 0xffffffu) / 16777216.0;
}

// The shift, in the tile's texture coordinates, of the course `uv` lies in: from the tile's own course there to one picked
// at random (a whole number of courses along v), and along the row by a random fraction of the tile.
float2 CourseShift(float2 uv, float courses, float phase)
{
    float rowF = floor(uv.y * courses - phase);
    int row = (int)rowF;
    float inTile = rowF - courses * floor(rowF / courses);
    float pick = floor(CourseRandom(row, 1u) * courses);
    return float2(CourseRandom(row, 2u), (pick - inTile) / courses);
}

// Courses of their own heights (ours; a request of the levels': Prague's small-block masonry, 12 to 28 cm): `j0`..`j3` the joints'
// places along the tile's v, ascending, four to a float4, 2 past the last of `courses`. The course `uv` lies in keeps its own row
// (another course is of another height) and is slid along it by a random fraction of the tile, which breaks the repeat along a
// wall, the one the eye catches. Below the tile's first joint is the tile below's last course.
float2 CourseShiftJoints(float2 uv, float courses, float4 j0, float4 j1, float4 j2, float4 j3)
{
    float t = floor(uv.y), f = uv.y - t;
    float js[16] = { j0.x, j0.y, j0.z, j0.w, j1.x, j1.y, j1.z, j1.w, j2.x, j2.y, j2.z, j2.w, j3.x, j3.y, j3.z, j3.w };
    int n = (int)courses, k = -1;
    [unroll] for (int i = 0; i < 16; i++) if (i < n && js[i] <= f) k = i;
    return float2(CourseRandom((int)t * n + k, 2u), 0.0);
}

#endif
