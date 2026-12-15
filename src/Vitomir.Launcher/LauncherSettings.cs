// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The launcher's own settings, kept in the user folder.
using System.Text.Json;

namespace Vitomir.Launcher;

/// <summary>
/// The launcher's settings (<c>&lt;user folder&gt;\Launcher\settings.json</c>): what the player set on its pages and expects it to
/// remember. Read at the launcher's start (the defaults when the file is missing or can't be read), and written at each change through
/// a temporary file.
/// </summary>
public sealed record LauncherSettings
{
    /// <summary>The file's folder in the user folder, and its name.</summary>
    public const string FolderName = "Launcher", FileName = "settings.json";

    /// <summary>
    /// Close Launcher When Game Starts (the Play page's checkbox; off by default): Play starts the game and the launcher exits, instead of
    /// hiding while the game runs and coming back when it ends.
    /// </summary>
    public bool CloseOnStart { get; init; }

    /// <summary>
    /// Developer mode (the About page's checkbox, at the bottom so it isn't found by chance; off by default): the game is started with
    /// <c>--developer</c>, as a command line can start it, which turns on the developer window (F10), its overlays, inspector and cheats,
    /// and the capture key. A save made in developer mode is marked as one. [Q354]
    /// </summary>
    public bool DeveloperMode { get; init; }

    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    /// <summary>Returns the settings file's path under <paramref name="userData"/>.</summary>
    public static string PathIn(string userData) => Path.Combine(userData, FolderName, FileName);

    /// <summary>Reads the settings kept under <paramref name="userData"/>, or returns the defaults.</summary>
    public static LauncherSettings Read(string userData)
    {
        try
        {
            string path = PathIn(userData);
            return File.Exists(path) ? JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(path), Json) ?? new() : new();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException) { return new(); }
    }

    /// <summary>Writes the settings under <paramref name="userData"/>; returns the reason it couldn't, or null.</summary>
    public string? Write(string userData)
    {
        try
        {
            string path = PathIn(userData), temp = path + ".writing";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
            File.Move(temp, path, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
    }
}
