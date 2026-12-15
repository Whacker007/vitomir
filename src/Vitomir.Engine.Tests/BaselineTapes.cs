// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.

namespace Vitomir.Engine.Tests;

/// <summary>
/// Each recorded run its own test class (Vitomir's own): the baselines of <see cref="ReplayBaselineTests"/> (what each one plays is
/// told there), each replayed to the same simulation every frame by <see cref="ReplayBaselineTests.Replays"/>. A test class's
/// tests run one after another and different classes side by side, so one class a tape lets the tapes replay together, where
/// one test over every tape played them in a row (over five minutes on the development PC). A new baseline is a line here.
/// </summary>
public abstract class BaselineTape(string name)
{
    /// <summary>The tape, in <c>Replays/</c>.</summary>
    public string Name { get; } = name;

    [Fact]
    public void A_recorded_run_replays_to_the_same_simulation_every_frame() => ReplayBaselineTests.Replays(Name);
}

public sealed class Replay_Mon1Opening() : BaselineTape("mon1-opening.tape");
public sealed class Replay_Arc3Fight() : BaselineTape("arc3-fight.tape");
public sealed class Replay_NewGame() : BaselineTape("new-game.tape");
public sealed class Replay_NetHost() : BaselineTape("net-host.tape");
public sealed class Replay_NetPlayer() : BaselineTape("net-player.tape");
public sealed class Replay_ViennaParty() : BaselineTape("vienna-party.tape");
public sealed class Replay_LondonGuns() : BaselineTape("london-guns.tape");
public sealed class Replay_NewyorkWarehouse() : BaselineTape("newyork-warehouse.tape");
public sealed class Replay_ChantryDisciplines() : BaselineTape("chantry-disciplines.tape");
public sealed class Replay_Arc3HammerFixes() : BaselineTape("arc3-hammer-fixes.tape");
public sealed class Replay_MonasteryBow() : BaselineTape("monastery-bow.tape");
public sealed class Replay_ClubFeed() : BaselineTape("club-feed.tape");
public sealed class Replay_SmithyShopTravel() : BaselineTape("smithy-shop-travel.tape");
public sealed class Replay_ConventMorning() : BaselineTape("convent-morning.tape");
public sealed class Replay_InnInventory() : BaselineTape("inn-inventory.tape");
public sealed class Replay_GunrangeFixes() : BaselineTape("gunrange-fixes.tape");
public sealed class Replay_TitleNewGame() : BaselineTape("title-new-game.tape");   // begun at the title screen, as a player's are
public sealed class Replay_MenuWalk() : BaselineTape("menu-walk.tape");            // the menus as Vitomir has them (2.0)

/// <summary>Every tape in <c>Replays/</c> is replayed by a class of its own, but the save-and-load baseline, which its own tests play.</summary>
public class BaselineTapeListTests
{
    [Fact]
    public void Every_baseline_but_the_save_and_load_one_has_a_class_of_its_own()
    {
        var classes = typeof(BaselineTape).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(BaselineTape)) && !t.IsAbstract)
            .Select(t => ((BaselineTape)Activator.CreateInstance(t)!).Name).ToList();
        Assert.Equal(classes.Count, classes.Distinct().Count());
        var tapes = Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Replays"), "*.tape")
            .Select(p => Path.GetFileName(p)).Where(n => n != "save-load.tape").Order();
        Assert.Equal(tapes, classes.Order());
    }
}
