// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The packs whose files the import recognizes by their hashes (Vitomir's own), split from InterfaceActions.cs when the actions moved
// into the platform's API.
namespace Vitomir.Platform.PlayerModules;

/// <summary>A file of a pack made for a patched 1.1 program that Vitomir recognizes by its SHA-256, and the bindings it writes for it on import.</summary>
public sealed record RecognisedFile(string Pack, string Path, string Sha256, IReadOnlyDictionary<string, string> Actions);

/// <summary>
/// The recognized packs' files: a small table, by each file's SHA-256, of interface layouts made for a patched 1.1 program whose buttons
/// name actions that 1.1 itself doesn't have. A bare pack imported with one of them gets its bindings written into the
/// <c>module.json</c> Vitomir makes for it. Only the names and the hashes are here, never any of a pack's files.
/// </summary>
public static class RecognisedPacks
{
    public static readonly RecognisedFile[] All =
    [
        // VTMR Crimson Edition's status bar: a level-up button (the advancement screen) and a vault button, which its patched game program
        // handles.
        new("Crimson Edition", "ui/StatusBarSP.nui", "00c0326d0477a75c241143ff00e1af108a2c31bf20ac5c4eac9eb11c4acd6507",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["sbLvlUp"] = "open-advancement", ["sbVault"] = "open-vault" }),
    ];
}
