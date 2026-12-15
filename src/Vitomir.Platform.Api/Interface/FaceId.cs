// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Interface;

/// <summary>
/// Vitomir's faces: the book face for sentences and values, and the uncial and its capitals for names (drawn by tools/ui/font);
/// and the faces delivered as TrueType files (assets/fonts/), whose kerned atlases tools/ui/font builds: Vitomir Text (Regular and
/// SemiBold), Vitomir Wedge SemiBold, and the launcher's Vitomir Knife.
/// </summary>
[Preview]
public enum FaceId : byte
{
    Book = 0,
    Uncial = 1,
    Capitals = 2,
    Text = 3,
    TextSemiBold = 4,
    WedgeSemiBold = 5,
    Knife = 6,
}
