namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

public class GameEconomyTest {
  private static void SetMod(Game g, Vector2I pos, FieldTileModifier mod) =>
    g.Grid.ModifyTile(pos, (ref Tile t) => t.Modifier = (int)mod);

  [Fact]
  public void TestResearchRulesAndCosts() {
    var game = NewStartedGame();
    game.ResearchTech(1, "archery").ShouldBe(GameActionResult.TechLocked);
    var (starsBefore, scoreBefore) = (game.Players[0].Stars, game.Players[0].Score.ScoreValue);
    game.ResearchTech(1, "farming").ShouldBe(GameActionResult.Ok);
    (game.Players[0].Stars, game.Players[0].Score.ScoreValue)
      .ShouldBe((starsBefore - 6, scoreBefore + ScoreType.DiscoveredNewTech.ToInt()));

    int CostForCities(bool extraCity) {
      var g = NewStartedGame();
      if (extraCity) {
        g.Cities.ModifyCity(g.Cities.RegisterCity(P(4, 4)), (ref CityData c) => c.Owner = 1);
      }
      g.Players[0].Stars = 100;
      var before = g.Players[0].Stars;
      g.ResearchTech(1, "farming").ShouldBe(GameActionResult.Ok);
      return before - g.Players[0].Stars;
    }
    CostForCities(true).ShouldBeGreaterThan(CostForCities(false));
  }

  [Fact]
  public void TestBuildValidationHarvestAndRoads() {
    var game = NewStartedGame();
    game.Build(1, P(0, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.MissingResource);
    game.Build(1, P(0, 0), BuildingType.Windmill).Result.ShouldBe(GameActionResult.TechLocked);
    SetMod(game, P(4, 4), FieldTileModifier.Fruit);
    game.Build(1, P(4, 4), BuildingType.Fruit).Result.ShouldBe(GameActionResult.TileNotOwned);

    SetMod(game, P(0, 0), FieldTileModifier.Fruit);
    var harvest = game.Build(1, P(0, 0), BuildingType.Fruit);
    (harvest.Result, harvest.Population, game.Grid[P(0, 0)].Modifier).ShouldBe((GameActionResult.Ok, 1u, 0));

    game[1]!.TechTree.Research("roads");
    game.Build(1, P(4, 4), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    game.Grid[P(4, 4)].Roads.ShouldBeTrue();
    game.Build(1, CapitalPos(game, 2) + P(1, 0), BuildingType.Road).Result.ShouldBe(GameActionResult.TileNotOwned);
    game.Build(1, CapitalPos(game, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.WrongTile);
  }

  [Fact]
  public void TestWindmillAdjacencyUniquenessAndLevelUp() {
    var game = NewStartedGame();
    game.Players[0].Stars = 100;
    var capitalId = game.CityIdsOf(1).First();
    game.Cities.ModifyCity(capitalId, (ref CityData c) => c.Level = 10);
    SetMod(game, P(0, 0), FieldTileModifier.Crop);
    SetMod(game, P(2, 0), FieldTileModifier.Crop);
    game[1]!.TechTree.Research("farming");
    game[1]!.TechTree.Research("construction");

    game.Build(1, P(0, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    var windmill = game.Build(1, P(1, 0), BuildingType.Windmill);
    (windmill.Result, windmill.Population, game.Cities[capitalId].Population).ShouldBe((GameActionResult.Ok, 1u, 3));
    game.Build(1, P(2, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[capitalId].Population.ShouldBe(6);
    game.Build(1, P(0, 1), BuildingType.Windmill).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);

    var lg = NewStartedGame();
    var lCapId = lg.CityIdsOf(1).First();
    var scoreBefore = lg.Players[0].Score.ScoreValue;
    SetMod(lg, P(0, 0), FieldTileModifier.Fruit);
    lg.Build(1, P(0, 0), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    SetMod(lg, P(2, 0), FieldTileModifier.Crop);
    lg[1]!.TechTree.Research("farming");
    var lvl = lg.Build(1, P(2, 0), BuildingType.Farm);
    (lvl.Result, lvl.LevelsGained, lg.Cities[lCapId].Level, lg.Cities[lCapId].Population).ShouldBe((GameActionResult.Ok, 1u, 2, 1));
    lg.Players[0].Score.ScoreValue.ShouldBe(scoreBefore + ScoreType.CityLevelUp(1).ToInt());
  }

  [Fact]
  public void TestCaptureVillageAndElimination() {
    var game = NewStartedGame();
    var villagePos = P(4, 4);
    var villageId = game.Cities.RegisterCity(villagePos);
    game.Grid.ModifyTile(villagePos, (ref Tile t) => t.Kind = TileKind.Village);
    var otherOwned = villagePos + P(-1, -1);
    game.Grid.ModifyTile(otherOwned, (ref Tile t) => t.Owner = 2);
    game.Troops.SpawnTroop(villagePos, 1, 0, TroopType.Warrior);

    game.Troops.ModifyTroop(villagePos, (ref TroopData d) => d.Moved = true);
    game.Capture(1, villagePos).Result.ShouldBe(GameActionResult.TroopAlreadyActed);
    game.Troops.ModifyTroop(villagePos, (ref TroopData d) => d.Moved = false);

    var r = game.Capture(1, villagePos);
    (r.Result, r.CityId, r.PreviousOwner, r.ClaimedTiles).ShouldBe((GameActionResult.Ok, villageId, 0, 7u));
    (game.Cities[villageId].Owner, game.Cities[villageId].Level, game.Grid[villagePos].Modifier).ShouldBe((1, 1, (int)VillageTileModifier.City));
    (game.Grid[otherOwned].Owner, game.Grid[otherOwned].City, game.Grid[villagePos + P(1, 1)].City).ShouldBe((2, 0, (int)villageId));
    (game.Troops[villagePos].Moved, game.Troops[villagePos].Attacked).ShouldBe((true, true));

    var eg = NewStartedGame();
    var enemyCityId = eg.CityIdsOf(2).First();
    var enemyCap = CapitalPos(eg, 2);
    eg.Troops.DeleteTroop(enemyCap);
    eg.Troops.SpawnTroop(enemyCap, 1, 0, TroopType.Warrior);
    eg[2]!.Score.AddScore(ScoreType.VillageConquered);
    var scoreBefore = eg[2]!.Score.ScoreValue;

    var er = eg.Capture(1, enemyCap);
    (er.Result, er.PreviousOwner, er.EliminatedPlayer, eg.Cities[enemyCityId].Owner, eg[2]!.Alive, eg.Over, eg.Winner)
      .ShouldBe((GameActionResult.Ok, 2, 2, 1, false, true, 1));
    eg[2]!.Score.ScoreValue.ShouldBeLessThan(scoreBefore);
    eg.Troops.Troops().Any(e => e.Troop.Player == 2).ShouldBeFalse();
  }
}
