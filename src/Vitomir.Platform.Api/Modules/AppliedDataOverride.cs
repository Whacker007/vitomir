// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Modules;

/// <summary>
/// A data override as the loader applied it: the asset, the pointer, the operation, the value before and
/// after (JSON text; null where there was none or is none), and the asset's SHA-256 before and after (of its bytes as read).
/// </summary>
/// <param name="Asset">The asset it changed.</param>
/// <param name="Pointer">Where in the asset (a JSON pointer).</param>
/// <param name="Op">The operation (add, replace, remove).</param>
/// <param name="Before">The value before, as JSON text; null where there was none.</param>
/// <param name="After">The value after, as JSON text; null where there is none.</param>
/// <param name="Sha256Before">The asset's SHA-256 before, of its bytes as read.</param>
/// <param name="Sha256After">The asset's SHA-256 after.</param>
public sealed record AppliedDataOverride(AssetId Asset, string Pointer, string Op, string? Before, string? After, string Sha256Before, string Sha256After)
{
    /// <summary>
    /// The override as the log reports it: the asset, the pointer, the operation, the values and the hashes before and after.
    /// </summary>
    public override string ToString() =>
        $"data override: {Asset} {Pointer}: {Op.ToLowerInvariant()} {Before ?? "(none)"} -> {After ?? "(none)"} (the asset's sha256 {Sha256Before[..12]} -> {Sha256After[..12]})";
}
