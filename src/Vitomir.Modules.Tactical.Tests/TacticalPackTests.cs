// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Platform.Core;
using Vitomir.Platform.Interface;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Saves;

namespace Vitomir.Modules.Tactical.Tests;

/// <summary>
/// The tactical module's packs (the platform's <see cref="Inventories"/> under the module's <see cref="TacticalModule.PackRules"/>):
/// every token put on the board carries its side's kit in a pack of one grid, each item where the rules find it room; the rules' weight
/// limit and the platform's own checks refuse what does not fit; the board's screen shows the first token's pack as a grid and as a
/// list, switched while playing, and a drag on the grid asks to move an item (an order, applied on the next tick); a game saved with
/// its packs loads into another with them as they were, to the same digest.
/// </summary>
public sealed class TacticalPackTests
{
    static (World World, TacticalModule Module) Game(IServices? services = null, ulong seed = 7)
    {
        var module = new TacticalModule();
        module.Configure(new ModuleConfigContext { Assets = TacticalModuleTests.Files, Services = services ?? ServiceSet.Empty });
        var builder = new WorldBuilder(seed) { Services = services ?? ServiceSet.Empty };
        module.Register(builder);
        return (builder.Build(), module);
    }

    static (string Kind, int X, int Y)[] Pack(TacticalModule module, PersistentId token)
    {
        var items = module.Inventories!;
        var pack = module.Board!.Entity(token);
        return [.. items.Contents(pack).Select(i => (items.KindOf(i)!, items.Where(i)!.Value.X, items.Where(i)!.Value.Y))];
    }

    [Fact]
    public void Every_token_carries_its_side_s_kit_where_the_rules_find_room_and_what_does_not_fit_is_refused()
    {
        var (world, module) = Game();
        var board = module.Board!;
        var first = board.Put(1, 1, side: 0, initiative: 2);
        var second = board.Put(1, 14, side: 1, initiative: 1);
        Assert.Equal([("tactical:sword", 0, 0), ("tactical:rope", 1, 0), ("tactical:bread", 3, 0)], Pack(module, first));
        Assert.Equal([("tactical:shield", 0, 0), ("tactical:bread", 2, 0)], Pack(module, second));
        var items = module.Inventories!;
        var pack = board.Entity(first);
        Assert.Equal(5, TacticalModule.PackRules.Load(items, pack));

        var stone = world.Create();
        items.MakeItem(stone, "tactical:stone");
        Assert.Equal(ItemRefusal.Occupied, items.Put(stone, pack, 0, 0, 2));             // under the sword
        Assert.Equal(ItemRefusal.Outside, items.Put(stone, pack, 0, 6, 0));
        Assert.Equal(ItemRefusal.None, items.Put(stone, pack, 0, 5, 3));                 // 9 of 10
        var another = world.Create();
        items.MakeItem(another, "tactical:stone");
        Assert.Equal(ItemRefusal.Rules, items.Put(another, pack, 0, 4, 3));              // 13 would be too much
        Assert.Equal(ItemRefusal.Full, items.Put(another, pack));                        // so nowhere takes it
        Assert.Equal(ItemRefusal.None, items.Put(another, board.Entity(second)));        // 5 + 4 in the other
        Assert.Equal(("tactical:stone", 3, 0), Pack(module, second)[2]);
        Assert.Equal(ItemRefusal.NotAnItem, items.Put(board.Entity(second), pack));       // a token is no item
    }

    [Fact]
    public void The_board_s_screen_shows_the_first_pack_as_a_grid_or_a_list_and_a_drag_moves_an_item()
    {
        var said = new List<string>();
        var game = ModuleLoader.Load(new ModuleLoadOptions
        {
            ModuleFolders = [Path.Combine(AppContext.BaseDirectory, "Modules")],
            Game = new GameList("tactical-test", "the tactical test game", ["tactical"]),
            Say = said.Add,
            MoreServices = ScreenService.Offer(said.Add),
        });
        var module = Assert.IsType<TacticalModule>(Assert.Single(game.Code));
        var builder = new WorldBuilder(7) { Services = game.Services };
        game.Register(builder);
        var world = builder.Build();
        var token = module.Board!.Put(2, 2, side: 0, initiative: 1);
        module.Board.Put(9, 9, side: 1, initiative: 0);
        world.Step();
        var screens = (ScreenService)game.Services.Find<IScreens>()!;
        var top = Assert.IsType<Screen>(screens.Input);
        string Seen() => string.Concat(Assert.Single(screens.Draw(new UiMetrics(2560, 1440))).Texts()).Replace(" ", "", StringComparison.Ordinal);

        var grid = Assert.IsType<GridPiece>(top.Find("packGrid"));
        var seen = Seen();                                                            // drawn, so laid out and bound
        Assert.True(grid.Shown);
        Assert.False(top.Find("packList")!.Shown);
        Assert.Equal(3, top.Data.Count("pack"));
        foreach (var words in new[] { "The pack", "5 of 10", "Sword", "Rope", "Bread", "As a list" })
            Assert.Contains(words.Replace(" ", "", StringComparison.Ordinal), seen);

        // The rope dragged by its first cell to the third row: the move the module makes.
        void At(int x, int y)
        {
            float u = top.Metrics.Pixel;
            top.PointerMove((grid.Rect.X + (x + 0.5f) * grid.Cell) * u, (grid.Rect.Y + (y + 0.5f) * grid.Cell) * u);
        }
        At(1, 0);
        top.PointerDown();
        At(3, 2);
        top.PointerUp();
        screens.Dispatch();
        Assert.Equal(new ScreenAction(module.BoardScreen!.Id, "move", "1 3 2"), module.Asked[^1]);
        // The drag is the player's order, applied on the next tick (so a game replays it, and a network game's player asks it of the host).
        Assert.Equal([new Order(0, TacticalModule.MoveOrder, TacticalModule.MoveWords(token, 1, 3, 2))], module.Orders!.Waiting);
        Assert.Equal(("tactical:rope", 1, 0), Pack(module, token)[1]);
        world.Step();
        Assert.Equal(("tactical:rope", 3, 2), Pack(module, token)[1]);
        Assert.Equal(3f, top.Data.Items("pack")[1].Number("x"));

        // As a list: the items in their order with their cells; and back.
        var b = top.Find("asList")!.Rect;
        top.PointerMove((b.X + b.Width / 2f) * top.Metrics.Pixel, (b.Y + b.Height / 2f) * top.Metrics.Pixel);
        top.PointerDown();
        top.PointerUp();
        screens.Dispatch();
        Assert.True(module.AsList);
        world.Step();
        seen = Seen();
        Assert.False(top.Find("packGrid")!.Shown);
        Assert.True(top.Find("packList")!.Shown);
        foreach (var words in new[] { "Sword", "column 1, row 1", "Rope", "column 4, row 3", "As a grid" })
            Assert.Contains(words.Replace(" ", "", StringComparison.Ordinal), seen);
        Assert.Equal(ItemRefusal.Occupied, module.MoveItem(2, 0, 0));                    // the bread onto the sword
        Assert.Equal(ItemRefusal.None, module.MoveItem(2, 5, 3));
        Assert.Empty(screens.Problems);
    }

    [Fact]
    public void A_game_saved_with_its_packs_loads_into_another_with_them_as_they_were()
    {
        var root = Directory.CreateTempSubdirectory("vitomir-tactical-packs-").FullName;
        try
        {
            var (world, module, saves) = TacticalModuleTests.Saved();
            var board = module.Board!;
            var first = board.Put(3, 3, side: 0, initiative: 1);
            var second = board.Put(8, 8, side: 1, initiative: 2);
            var items = module.Inventories!;
            items.Put(items.Contents(board.Entity(first))[2], board.Entity(first), 0, 5, 3);
            world.Step();
            var path = Path.Combine(root, "packs.vsave");
            saves.Write(path);
            ulong atSave = world.Digest();

            var (world2, module2, saves2) = TacticalModuleTests.Saved(seed: 99);
            Assert.Empty(saves2.Read(path));
            Assert.Equal(atSave, world2.Digest());
            Assert.Equal(Pack(module, first), Pack(module2, first));
            Assert.Equal(Pack(module, second), Pack(module2, second));
            Assert.Equal(("tactical:bread", 5, 3), Pack(module2, first)[2]);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
