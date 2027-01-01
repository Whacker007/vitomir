// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: the runtime's multicore JIT for the program's start.
using System.Runtime;

namespace Vitomir.Platform.Host;

/// <summary>
/// The runtime's multicore JIT (<see cref="ProfileOptimization"/>) for a game's start: the runtime writes down which methods a start
/// compiled, and at the next start of the same game compiles them ahead on spare cores while the program goes on, so less of the start
/// waits for the compiler. Each game keeps its own profile (<c>Cache\Jit\&lt;game&gt;.jitprofile</c> under the user folder); a method
/// a new build no longer has is passed over. It changes nothing on a machine of one core, and nothing the game does.
/// </summary>
public static class StartupJit
{
    static int started;

    /// <summary>The file a game's profile is kept in, under <paramref name="userFolder"/>.</summary>
    public static string ProfileOf(string userFolder, string game) => Path.Combine(userFolder, "Cache", "Jit", game + ".jitprofile");

    /// <summary>
    /// Starts the profile for <paramref name="game"/> once a process (a later call does nothing): returns the file, or null when it was
    /// started already or its folder can't be made (the start then compiles as before).
    /// </summary>
    public static string? Start(string userFolder, string game)
    {
        if (Interlocked.Exchange(ref started, 1) != 0) return null;
        string file = ProfileOf(userFolder, game);
        try
        {
            string folder = Path.GetDirectoryName(file)!;
            Directory.CreateDirectory(folder);
            ProfileOptimization.SetProfileRoot(folder);
            ProfileOptimization.StartProfile(Path.GetFileName(file));
            return file;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }
}
