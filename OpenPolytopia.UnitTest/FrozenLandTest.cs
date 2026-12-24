namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>What Polaris do to a world that was warm before they came.</summary>
public class FrozenLandTest {
  private static readonly Vector2I _here = P(2, 4);

  private static void SetKind(Game game, TileKind kind, params Vector2I[] positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = kind);
  }

  private static void Freeze(Game game, params Vector2I[] positions) {
    SetKind(game, TileKind.Water, positions);
    foreach (var position in positions) game.SetOverlay(position, TileOverlay.Ice);
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestTheWaterAroundTheirCapitalIsFrozen() {
    var pieces = BuildPieces();
    foreach (var water in new[] { P(2, 1), P(2, 2), P(3, 1), P(7, 1) }) pieces.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Polaris, 1), new Player(TribeType.Kickoo, 2)]);
    game.Start();
    new[] { P(2, 1), P(2, 2), P(3, 1), P(7, 1), P(1, 2) }.Select(game.GetOverlay)
      .ShouldBe([TileOverlay.Ice, TileOverlay.Ice, TileOverlay.None, TileOverlay.None, TileOverlay.None]);
  }

  [Fact]
  public void TestTheirTreeIsMadeOfIce() {
    var game = NewDuel(TribeType.Polaris);
    var tree = game[1]!.TechTree;
    tree.ResearchedIds().ShouldBe(["frostwork"]);
    foreach (var (original, own) in new[] {
      (TechIds.SAILING, "sledding"), (TechIds.RAMMING, "ice_fishing"), (TechIds.NAVIGATION, "polar_warfare"), (TechIds.AQUATISM, "polarism")
    }) {
      tree.Definition.Resolve(original).ShouldBe(own);
      tree.Definition.OriginalOf(own).ShouldBe(original);
    }

    // They learn to fish later than the others, through a hole in the ice.
    var hole = P(2, 1);
    game.Grid.ModifyTile(hole, (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Water, (int)WaterTileModifier.Fish));
    game.SetOverlay(hole, TileOverlay.Ice);
    game.Build(1, hole, BuildingType.Fishing).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.RAMMING);
    game.Build(1, hole, BuildingType.Fishing).Result.ShouldBe(GameActionResult.Ok);

    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    Teach(game, 1, TechIds.SAILING);
    game.TrainTroop(1, capital, TroopType.IceFortress).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.NAVIGATION);
    game.TrainTroop(1, capital, TroopType.IceFortress).ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestPolarismLetsEverybodyGlide() {
    var game = NewDuel(TribeType.Polaris);
    Freeze(game, [.. Enumerable.Range(3, 5).Select(x => P(x, 4))]);
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Warrior);
    game.ReachableTiles(1, _here).ShouldNotContain(P(4, 4));
    Teach(game, 1, TechIds.AQUATISM);
    // One step more, however long the lake is, and none on land.
    var reach = game.ReachableTiles(1, _here);
    reach.ShouldContain(P(4, 4));
    reach.ShouldNotContain(P(5, 4));
    reach.ShouldNotContain(P(0, 4));

    // It's no use to those who fly, nor to anybody else.
    game.Troops.SpawnTroop(P(2, 5), 2, 0, TroopType.Warrior);
    LearnEverything(game, 2);
    game.EndTurn(1);
    game.ReachableTiles(2, P(2, 5)).ShouldNotContain(P(4, 4));
  }

  [Fact]
  public void TestASledIsAtHomeOnIce() {
    var game = NewDuel(TribeType.Polaris);
    Freeze(game, [.. Enumerable.Range(1, 6).Select(x => P(x, 4))]);
    game.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.BattleSled);
    foreach (var knowsPolarism in new[] { false, true }) {
      if (knowsPolarism) Teach(game, 1, TechIds.AQUATISM);
      var reach = game.ReachableTiles(1, P(1, 4));
      (reach.Contains(P(4, 4)), reach.Contains(P(5, 4))).ShouldBe((true, false));
    }
  }

  [Fact]
  public void TestTheBankCountsEverythingThatIsFrozen() {
    var game = NewDuel(TribeType.Polaris);
    var vault = P(2, 2);
    game.Build(1, vault, BuildingType.IceBank).Result.ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.RIDING, TechIds.ROADS, TechIds.TRADE);
    // It can stand on the ice as well.
    Freeze(game, vault);
    game.Build(1, vault, BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, vault).ShouldBe(BuildingType.IceBank);
    int Frozen() => Enumerable.Range(0, 64).Count(i => Construction.IsFrozen(game, game.Grid.IndexToGridPosition((uint)i)));
    int Interest() => Economy.Breakdown(game, 1).IceBank;

    var before = Frozen();
    before.ShouldBeLessThan(20);
    Interest().ShouldBe(0);
    // Land counts as much as water, and it doesn't matter whose it is.
    foreach (var i in Enumerable.Range(24, 20 - before)) game.Grid.ModifyTile((uint)i, (ref Tile t) => t.Biome = TribeType.Polaris);
    (Frozen(), Interest()).ShouldBe((20, 2));
    foreach (var i in Enumerable.Range(0, 64)) game.Grid.ModifyTile((uint)i, (ref Tile t) => t.Biome = TribeType.Polaris);
    Interest().ShouldBe(6);
    Construction.Check(game, 1, P(1, 2), BuildingType.IceBank).ShouldBe(GameActionResult.BuildingAlreadyInCity);

    // If the ice goes, so does the bank.
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.Warrior);
    game.PerformTileAction(2, vault, TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    (game.Grid[vault].Building, Interest()).ShouldBe((0, 0));
  }

  [Fact]
  public void TestATempleOfIce() {
    var game = NewDuel(TribeType.Polaris);
    var lake = P(2, 1);
    SetKind(game, TileKind.Water, lake);
    game.Buildings[BuildingType.WaterTemple]!.IsFor(TribeType.Polaris).ShouldBeFalse();
    Teach(game, 1, TechIds.AQUATISM);
    game.Build(1, lake, BuildingType.IceTemple).Result.ShouldBe(GameActionResult.WrongTile);
    game.SetOverlay(lake, TileOverlay.Ice);
    var people = PeopleOf(game);
    game.Build(1, lake, BuildingType.IceTemple).Result.ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, lake), Construction.IsTemple(game, lake), PeopleOf(game), Construction.TempleLevel(game, lake))
      .ShouldBe((BuildingType.IceTemple, true, people + 1, 1u));
    foreach (var _ in Enumerable.Range(0, 2)) NextRound(game);
    Construction.TempleLevel(game, lake).ShouldBe(2u);
    // Another one on the next lake is fine.
    Freeze(game, P(2, 2));
    Construction.Check(game, 1, P(2, 2), BuildingType.IceTemple).ShouldBe(GameActionResult.Ok);

    var points = game[1]!.Score;
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(3, 1), 2, 0, TroopType.Warrior);
    game.PerformTileAction(2, lake, TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, lake), PeopleOf(game), game[1]!.Score).ShouldBe((null, people, points - 200 - Points.PERSON));
  }

  [Fact]
  public void TestNobodySawsOffTheIceBelowSomebody() {
    var game = NewDuel(TribeType.Polaris);
    Freeze(game, P(3, 4), P(4, 4), P(3, 5));
    game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Warrior);
    game.EndTurn(1);
    game.Troops.SpawnTroop(P(4, 5), 2, 0, TroopType.Rider);
    game.PerformTileAction(2, P(3, 4), TileActionKind.BreakIce).ShouldBe(GameActionResult.TileOccupied);
    // Whoever is quick has time for it after a few steps.
    game.MoveTroop(2, P(4, 5), P(4, 6)).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(2, P(3, 5), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    game.GetOverlay(P(3, 5)).ShouldBe(TileOverlay.None);
    game.PerformTileAction(2, P(3, 5), TileActionKind.BreakIce).ShouldBe(GameActionResult.WrongTile);

    game.Troops.SpawnTroop(P(5, 6), 2, 0, TroopType.Giant);
    game.MoveTroop(2, P(5, 6), P(5, 5)).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(2, P(4, 4), TileActionKind.BreakIce).ShouldBe(GameActionResult.TroopAlreadyActed);
  }

  [Fact]
  public void TestTheColdStopsAtTheBorderAndLeavesWithThem() {
    var game = NewDuel(TribeType.Polaris, TribeType.Bardur);
    game.Troops.SpawnTroop(P(4, 2), 1, 0, TroopType.Gaami);
    game.PerformTileAction(1, P(4, 2), TileActionKind.FreezeArea).ShouldBe(GameActionResult.Ok);
    (game.Grid[P(3, 2)].Biome, game.Grid[P(5, 2)].Biome).ShouldBe((TribeType.Polaris, TribeType.Imperius));

    // Whoever takes a city of theirs gets the land back, and only the land.
    var capital = CapitalPos(game, 1);
    foreach (var at in game.NeighborsOf(capital)) game.Grid.ModifyTile(at, (ref Tile t) => t.Biome = TribeType.Polaris);
    Freeze(game, P(2, 1));
    game.EndTurn(1);
    game.Troops.DeleteTroop(capital);
    game.Troops.SpawnTroop(capital, 2, 0, TroopType.Warrior);
    game.Capture(2, capital).Result.ShouldBe(GameActionResult.Ok);
    game.NeighborsOf(capital).Select(at => game.Grid[at].Biome).ShouldAllBe(biome => biome == TribeType.Bardur);
    (game.GetOverlay(P(2, 1)), game.Grid[P(3, 2)].Biome).ShouldBe((TileOverlay.Ice, TribeType.Polaris));
  }

  [Fact]
  public async Task TestOnlyTheirCapitalIsFrozenInTheBeginning() {
    foreach (var (tribes, isAlone) in new[] { ((TribeType[])[TribeType.Polaris, TribeType.Oumaji, TribeType.Bardur], false), ([TribeType.Polaris, TribeType.Polaris], true) }) {
      for (var seed = 1; seed <= 4; seed++) {
        var pieces = BuildPieces();
        var grid = new Grid(16);
        var cities = new CityManager(grid);
        IPlayer[] players = [.. tribes.Select((tribe, i) => new Player(tribe, i + 1))];
        await new TerrainGeneration(grid, cities, pieces.Tribes, players, seed) { MapType = MapType.Lakes }.GenerateMapAsync();
        var capitals = cities.Cities.Where(i => grid[i].GetCustomData<CityData>() is { Capital: true } city && tribes[city.Owner - 1] == TribeType.Polaris)
          .Select(grid.IndexToGridPosition).ToList();
        for (var i = 0u; i < 256; i++) {
          var isTheirs = capitals.Exists(capital => MatchExtensions.Distance(capital, grid.IndexToGridPosition(i)) <= 1);
          if (isTheirs) grid[i].Biome.ShouldBe(TribeType.Polaris);
          else if (isAlone) grid[i].Biome.ShouldBe(TribeType.Imperius);
          else grid[i].Biome.ShouldNotBe(TribeType.Polaris);
        }
      }
    }
  }
}
