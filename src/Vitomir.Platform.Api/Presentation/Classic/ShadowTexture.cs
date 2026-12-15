// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Which picture a shadow piece is drawn with (data of the Classic snapshot; formerly in Engine/World/Shadows.cs).
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Presentation.Classic;

/// <summary>Which picture a shadow polygon is drawn with.</summary>
[Preview]
public enum ShadowTexture
{
    /// <summary><c>shadowblob</c> (<c>pDropShadowMat</c>).</summary>
    Blob,
    /// <summary><c>silshadow</c> (<c>pSilhouetteMat</c>).</summary>
    Silhouette,
    /// <summary>The full-shadow picture (<c>pFullShadowBmp</c>), one per caster here.</summary>
    Bitmap,
}
