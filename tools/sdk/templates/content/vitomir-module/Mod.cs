using Vitomir.Classic.Sdk;

namespace MyModule;

/// <summary>The module's code: Vitomir makes one and calls <see cref="Load"/> once, when the game starts.</summary>
public sealed class Mod : IClassicMod
{
    public void Load(IClassicSdk sdk)
    {
        sdk.Log($"loaded on the module SDK {sdk.Version}");

        // The game's events: here, a line in the message box each time a level is entered.
        sdk.Events.LevelLoaded += game => game.Message($"{sdk.ModuleId}: {game.Level}");

        // A command for the developer console (start the game with --developer and press ~): "my-module-hello" (a command's
        // name is 3 to 30 lower-case letters, digits and '-').
        sdk.Commands.Register("my-module-hello", "says hello", (game, words) => $"hello from {sdk.ModuleId}, in {game.Level}");
    }
}
