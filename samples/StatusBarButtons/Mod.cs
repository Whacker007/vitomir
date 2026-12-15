using Vitomir.Classic.Sdk;

namespace StatusBarButtons;

/// <summary>
/// Two buttons on the status bar: one opens the advancement screen for the character you control, the other the vault. Both are
/// Vitomir's own interface actions, so the code only places the buttons; their pictures are the module's own (Data\ui\Materials).
/// The single-player bar has room down its left edge; a network game's bar has its portrait there, so its two sit below it,
/// either side of the Storyteller's button.
/// </summary>
public sealed class Mod : IClassicMod
{
    public void Load(IClassicSdk sdk)
    {
        Add(sdk, "sbxAdvance", "open-advancement", "Advancement", (2, 44), (8, 2));
        Add(sdk, "sbxVault", "open-vault", "Vault", (2, 10), (66, 2));
        sdk.Log("two buttons on the status bar: the advancement screen and the vault");
    }

    static void Add(IClassicSdk sdk, string name, string action, string hint, (int X, int Y) single, (int X, int Y) network)
    {
        foreach (var (layout, (x, y)) in new[] { (StatusBarLayout.SinglePlayer, single), (StatusBarLayout.Network, network) })
            sdk.Interface.AddStatusBarButton(new StatusBarButton(name, action, layout, x, y, 22, 28, name + ".tga")
            {
                Pressed = name + "Down.tga",
                Hint = hint,
            });
    }
}
