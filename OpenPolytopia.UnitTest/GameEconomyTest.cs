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
    game.Players[0].Stars = 20;
    game.ResearchTech(1, "archery").ShouldBe(GameActionResult.TechLocked);
    var (starsBefore, scoreBefore) = (game.Players[0].Stars, game.Players[0].Score);
    game.ResearchTech(1, "farming").ShouldBe(GameActionResult.Ok);
    (game.Players[0].Stars, game.Players[0].Score)
      .ShouldBe((starsBefore - 6, scoreBefore + (2 * Points.TECHNOLOGY)));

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

    // Literacy takes a third off, rounded up.
    var wise = NewStartedGame();
    uint Cost(string tech) => wise[1]!.TechTree.ComputeCost(tech, 2)!.Value;
    (Cost("climbing"), Cost("farming"), Cost("mathematics")).ShouldBe((6u, 8u, 10u));
    wise[1]!.TechTree.Research(TechIds.PHILOSOPHY).ShouldBeTrue();
    (Cost("climbing"), Cost("farming"), Cost("mathematics")).ShouldBe((4u, 6u, 7u));
    wise[1]!.Stars = 100;
    wise.ResearchTech(1, "climbing").ShouldBe(GameActionResult.Ok);
    wise[1]!.Stars.ShouldBe(100 - 4);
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
    lg.Players[0].Stars = 20;
    var lCapId = lg.CityIdsOf(1).First();
    lg[1]!.TechTree.Research("farming");
    lg.CountPoints();
    var scoreBefore = lg.Players[0].Score;
    SetMod(lg, P(0, 0), FieldTileModifier.Fruit);
    lg.Build(1, P(0, 0), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    SetMod(lg, P(2, 0), FieldTileModifier.Crop);
    var lvl = lg.Build(1, P(2, 0), BuildingType.Farm);
    (lvl.Result, lvl.LevelsGained, lg.Cities[lCapId].Level, lg.Cities[lCapId].Population).ShouldBe((GameActionResult.Ok, 1u, 2, 1));
    lg.Players[0].Score.ShouldBe(scoreBefore + Points.CITY_LEVEL + Points.PERSON);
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
    var scoreBefore = eg[2]!.Score;

    var er = eg.Capture(1, enemyCap);
    (er.Result, er.PreviousOwner, er.EliminatedPlayer, eg.Cities[enemyCityId].Owner, eg[2]!.Alive, eg.Over, eg.Winner)
      .ShouldBe((GameActionResult.Ok, 2, 2, 1, false, true, 1));
    eg[2]!.Score.ShouldBeLessThan(scoreBefore);
    eg.Troops.Troops().Any(e => e.Troop.Player == 2).ShouldBeFalse();
  }

  [Fact]
  public void TestCityRoadAndPortNetworkConnections() {
    var game = NewStartedGame();
    var capId = game.CityIdsOf(1).First();
    var city2Pos = P(4, 1);
    var city2Id = game.Cities.RegisterCity(city2Pos);
    game.Grid.ModifyTile(city2Pos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = 1;
    });
    game.Cities.ModifyCity(city2Id, (ref CityData c) => {
      c.Owner = 1;
      c.Level = 1;
    });
    game.Players[0].Stars = 100;
    game[1]!.TechTree.Research("roads");

    game.Build(1, P(2, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[city2Id].Connected, game.Cities[capId].Population, game.Cities[city2Id].Population)
      .ShouldBe((false, 0, 0));

    game.Build(1, P(3, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[city2Id].Connected, game.Cities[capId].Population, game.Cities[city2Id].Population)
      .ShouldBe((true, 1, 1));

    game.Build(1, P(4, 2), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].Population, game.Cities[city2Id].Population).ShouldBe((1, 1));

    var pg = NewStartedGame();
    var pCapId = pg.CityIdsOf(1).First();
    var pCity2Pos = P(1, 5);
    var pCity2Id = pg.Cities.RegisterCity(pCity2Pos);
    pg.Grid.ModifyTile(pCity2Pos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = 1;
    });
    pg.Cities.ModifyCity(pCapId, (ref CityData c) => c.Level = 5);
    pg.Cities.ModifyCity(pCity2Id, (ref CityData c) => {
      c.Owner = 1;
      c.Level = 5;
    });
    pg.Grid.ModifyTile(P(1, 2), (ref Tile t) => t.Kind = TileKind.Water);
    pg.Grid.ModifyTile(P(1, 3), (ref Tile t) => t.Kind = TileKind.Ocean);
    pg.Grid.ModifyTile(P(1, 4), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Owner = 1;
      t.City = (int)pCity2Id;
    });
    pg.Players[0].Stars = 100;
    pg[1]!.TechTree.Research(TechIds.FISHING);
    pg[1]!.TechTree.Research(TechIds.SAILING);

    pg.Build(1, P(1, 2), BuildingType.Port).Result.ShouldBe(GameActionResult.Ok);
    (pg.Cities[pCity2Id].Connected, pg.Cities[pCapId].Population, pg.Cities[pCity2Id].Population)
      .ShouldBe((false, 1, 0));

    pg.Build(1, P(1, 4), BuildingType.Port).Result.ShouldBe(GameActionResult.Ok);
    (pg.Cities[pCity2Id].Connected, pg.Cities[pCapId].Population, pg.Cities[pCity2Id].Population)
      .ShouldBe((true, 2, 2));
  }

  [Fact]
  public void TestCityLevelUpRewards() {
    var game = NewStartedGame();
    var capId = game.CityIdsOf(1).First();
    var capPos = CapitalPos(game, 1);
    game.Players[0].Stars = 200;
    game[1]!.TechTree.Research("farming");

    var baseStars = game.Cities[capId].Stars;
    SetMod(game, P(0, 0), FieldTileModifier.Crop);
    game.Build(1, P(0, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].Level, game.Cities[capId].PendingRewardLevel, game.Cities[capId].Forge)
      .ShouldBe((2, 2, false));
    game.ChooseCityReward(1, capPos, 0).ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].PendingRewardLevel, game.Cities[capId].Forge, game.Cities[capId].Stars)
      .ShouldBe((0, true, baseStars + 2));

    SetMod(game, P(2, 0), FieldTileModifier.Crop);
    SetMod(game, P(0, 1), FieldTileModifier.Fruit);
    game.Build(1, P(2, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(0, 1), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].Level, game.Cities[capId].PendingRewardLevel, game.Cities[capId].Wall)
      .ShouldBe((3, 3, false));
    game.ChooseCityReward(1, capPos, 0).ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].PendingRewardLevel, game.Cities[capId].Wall).ShouldBe((0, true));

    SetMod(game, P(2, 1), FieldTileModifier.Crop);
    SetMod(game, P(0, 2), FieldTileModifier.Crop);
    game.Grid[P(3, 3)].Owner.ShouldBe(0);
    game.Build(1, P(2, 1), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(0, 2), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].Level, game.Cities[capId].PendingRewardLevel, game.Grid[P(3, 3)].Owner)
      .ShouldBe((4, 4, 0));
    game.ChooseCityReward(1, capPos, 0).ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].PendingRewardLevel, game.Grid[P(3, 3)].Owner, game.Grid[P(3, 3)].City)
      .ShouldBe((0, 1, (int)capId));

    SetMod(game, P(1, 2), FieldTileModifier.Crop);
    SetMod(game, P(2, 2), FieldTileModifier.Crop);
    SetMod(game, P(3, 0), FieldTileModifier.Fruit);
    game.Troops[capPos].Type.ShouldBe(TroopType.Warrior);
    game.Troops[capPos].Moved.ShouldBeFalse();
    game.Build(1, P(1, 2), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(2, 2), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(3, 0), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].Level, game.Cities[capId].PendingRewardLevel, game.Troops[capPos].Type)
      .ShouldBe((5, 5, TroopType.Warrior));
    game.ChooseCityReward(1, capPos, 0).ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].PendingRewardLevel, game.Troops[capPos].Type).ShouldBe((0, TroopType.Giant));
    var pushed = game.Troops.Troops().First(e => e.Troop.Type == TroopType.Warrior && e.Troop.Player == 1);
    pushed.Troop.Moved.ShouldBeFalse();
    var pushedPos = game.Grid.IndexToGridPosition(pushed.Index);
    (System.Math.Abs(pushedPos.X - capPos.X) <= 1 && System.Math.Abs(pushedPos.Y - capPos.Y) <= 1).ShouldBeTrue();

    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var pos = capPos + P(dx, dy);
        if (!game.Troops[pos].IsValid()) game.Troops.SpawnTroop(pos, 1, capId, TroopType.Warrior);
      }
    }
    game.Cities.ModifyCity(capId, (ref CityData c) => c.Population = 5);
    var parksBefore = game.Cities[capId].Parks;
    var starsBefore = game.Players[0].Stars;
    SetMod(game, P(3, 1), FieldTileModifier.Fruit);
    game.Build(1, P(3, 1), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[capId].Level, game.Cities[capId].PendingRewardLevel).ShouldBe((6, 5));
    game.Troops.ModifyTroop(capPos, (ref TroopData t) => t.Hp = 1);
    game.ChooseCityReward(1, capPos, 0).ShouldBe(GameActionResult.Ok);
    // With everything taken around the city, the old giant has nowhere to go when the new one comes.
    (game.Cities[capId].PendingRewardLevel, game.Cities[capId].Parks, game.Players[0].Stars)
      .ShouldBe((0, parksBefore, starsBefore - 2));
    (game.Troops[capPos].Type, game.Troops[capPos].Hp).ShouldBe((TroopType.Giant, 40u));
    game.Troops.Troops().Count(e => e.Troop.Type == TroopType.Giant).ShouldBe(1);
  }

  [Fact]
  public void TestCityRewardChoiceOneAndExplorerAndAutoResolve() {
    var game = NewStartedGame(explored: false);
    game.Random = new Random(1);
    // The lighthouses have already been found, so that they don't get in the way of the numbers.
    game[1]!.ExploredTiles.UnionWith([0, SIZE - 1, SIZE * (SIZE - 1), (SIZE * SIZE) - 1]);
    var capId = game.CityIdsOf(1).First();
    var capPos = CapitalPos(game, 1);
    var enemyCap = CapitalPos(game, 2);
    game.Players[0].Stars = 200;
    game[1]!.TechTree.Research("farming");

    // Validation errors.
    game.ChooseCityReward(1, P(0, 0), 0).ShouldBe(GameActionResult.NotACity);
    game.ChooseCityReward(1, enemyCap, 0).ShouldBe(GameActionResult.InvalidPosition, "As far as they know there is nothing there");
    game.ChooseCityReward(1, capPos, 0).ShouldBe(GameActionResult.InvalidParameters);

    // Lv 2 Choice 1 (Explorer): reveals fog, and meets somebody.
    SetMod(game, P(0, 0), FieldTileModifier.Crop);
    game.Build(1, P(0, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[capId].PendingRewardLevel.ShouldBe(2);
    game.ChooseCityReward(1, capPos, 2).ShouldBe(GameActionResult.InvalidParameters);

    var exploredBefore = game[1]!.ExploredTiles.Count;
    var scoreBefore = game[1]!.Score;
    var starsBefore = game[1]!.Stars;
    game[1]!.MetPlayers.ShouldBeEmpty();
    game.ChooseCityReward(1, capPos, 1, out var chosenLevel).ShouldBe(GameActionResult.Ok);
    (chosenLevel, game.Cities[capId].PendingRewardLevel, game.Cities[capId].Forge).ShouldBe((2, 0, false));
    var newlyExplored = game[1]!.ExploredTiles.Count - exploredBefore;
    newlyExplored.ShouldBeGreaterThan(0);
    game[1]!.MetPlayers.ShouldContain(2);
    game[1]!.Stars.ShouldBe(starsBefore + 3);
    game[1]!.Score.ShouldBe(scoreBefore + (newlyExplored * Points.SEEN_TILE));

    // Explorer respects climbing tech gate when surrounded by mountains.
    var mg = NewStartedGame(explored: false);
    mg[1]!.ExploredTiles.Add(0);
    var mCapId = mg.CityIdsOf(1).First();
    var mCapPos = CapitalPos(mg, 1);
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        mg.Grid.ModifyTile(mCapPos + P(dx, dy), (ref Tile t) => t.Kind = TileKind.Mountain);
      }
    }
    mg.Cities.ModifyCity(mCapId, (ref CityData c) => c.PendingRewardLevel = 2);
    var mExploredBefore = mg[1]!.ExploredTiles.Count;
    mg.ChooseCityReward(1, mCapPos, 1).ShouldBe(GameActionResult.Ok);
    mg[1]!.ExploredTiles.Count.ShouldBe(mExploredBefore);

    // Lv 3 Choice 1 (Resources): +5 stars without Wall.
    game.Cities.ModifyCity(capId, (ref CityData c) => {
      c.Level = 3;
      c.Population = 0;
      c.PendingRewardLevel = 3;
    });
    starsBefore = game[1]!.Stars;
    game.ChooseCityReward(1, capPos, 1, out chosenLevel).ShouldBe(GameActionResult.Ok);
    (chosenLevel, game.Cities[capId].Wall, game[1]!.Stars).ShouldBe((3, false, starsBefore + 5));

    // Lv 4 Choice 1 (Population Growth): +3 pop triggers Lv 5 and queues PendingRewardLevel = 5.
    game.Cities.ModifyCity(capId, (ref CityData c) => {
      c.Level = 4;
      c.Population = 2;
      c.PendingRewardLevel = 4;
    });
    game.ChooseCityReward(1, capPos, 1, out chosenLevel).ShouldBe(GameActionResult.Ok);
    (chosenLevel, game.Cities[capId].Level, game.Cities[capId].Population, game.Cities[capId].PendingRewardLevel)
      .ShouldBe((4, 5, 0, 5));

    // Lv 5+ Choice 1 (Park): increments Parks (clamped at 31) and adds ParkBuilt score without spawning Giant.
    var parksBefore = game.Cities[capId].Parks;
    scoreBefore = game[1]!.Score;
    game.ChooseCityReward(1, capPos, 1, out chosenLevel).ShouldBe(GameActionResult.Ok);
    (chosenLevel, game.Cities[capId].Parks, game.Troops[capPos].Type, game[1]!.Score)
      .ShouldBe((5, parksBefore + 1, TroopType.Warrior, scoreBefore + Points.PARK));

    game.Cities.ModifyCity(capId, (ref CityData c) => {
      c.Parks = 31;
      c.PendingRewardLevel = 5;
    });
    game.ChooseCityReward(1, capPos, 1).ShouldBe(GameActionResult.Ok);
    game.Cities[capId].Parks.ShouldBe(31);

    // Auto-resolve pending Lv 2, 3, 4, 5 rewards to Choice 0 on EndTurn.
    var ag = NewStartedGame();
    var aCapId = ag.CityIdsOf(1).First();
    var aCapPos = CapitalPos(ag, 1);
    ag.Cities.ModifyCity(aCapId, (ref CityData c) => c.PendingRewardLevel = 2);
    ag.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (ag.Cities[aCapId].PendingRewardLevel, ag.Cities[aCapId].Forge).ShouldBe((0, true));

    ag.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    ag.Cities.ModifyCity(aCapId, (ref CityData c) => c.PendingRewardLevel = 3);
    ag.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (ag.Cities[aCapId].PendingRewardLevel, ag.Cities[aCapId].Wall).ShouldBe((0, true));

    ag.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    ag.Cities.ModifyCity(aCapId, (ref CityData c) => c.PendingRewardLevel = 4);
    ag.Grid[P(3, 3)].Owner.ShouldBe(0);
    ag.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (ag.Cities[aCapId].PendingRewardLevel, ag.Grid[P(3, 3)].Owner).ShouldBe((0, 1));

    ag.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    ag.Cities.ModifyCity(aCapId, (ref CityData c) => c.PendingRewardLevel = 5);
    ag.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (ag.Cities[aCapId].PendingRewardLevel, ag.Troops[aCapPos].Type).ShouldBe((0, TroopType.Giant));
  }

  [Fact]
  public void TestFourTechActions() {
    var game = NewStartedGame();
    var capPos = CapitalPos(game, 1);
    game.Players[0].Stars = 50;

    // Disband: requires free_spirit, rejects acted unit, refunds Cost / 2 stars.
    game.PerformTileAction(1, capPos, TileActionKind.Disband).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("free_spirit");
    game.Troops.ModifyTroop(capPos, (ref TroopData t) => t.Moved = true);
    game.PerformTileAction(1, capPos, TileActionKind.Disband).ShouldBe(GameActionResult.TroopAlreadyActed);
    game.Troops.ModifyTroop(capPos, (ref TroopData t) => t.Moved = false);
    var expectedRefund = (int)(game.Troops[TroopType.Warrior].Cost / 2);
    var starsBefore = game[1]!.Stars;
    game.PerformTileAction(1, capPos, TileActionKind.Disband).ShouldBe(GameActionResult.Ok);
    (game.Troops[capPos].IsValid(), game[1]!.Stars).ShouldBe((false, starsBefore + expectedRefund));

    // GrowForest: requires spiritualism, costs 5 stars, empty owned Field only.
    var fieldPos = P(0, 0);
    game.PerformTileAction(1, fieldPos, TileActionKind.GrowForest).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("spiritualism");
    game.Grid.ModifyTile(fieldPos, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Fruit);
    game.PerformTileAction(1, fieldPos, TileActionKind.GrowForest).ShouldBe(GameActionResult.WrongTile);
    game.Grid.ModifyTile(fieldPos, (ref Tile t) => { t.Modifier = 0; t.Ruin = true; });
    game.PerformTileAction(1, fieldPos, TileActionKind.GrowForest).ShouldBe(GameActionResult.WrongTile);
    game.Grid.ModifyTile(fieldPos, (ref Tile t) => { t.Ruin = false; t.Building = (int)FieldTileBuilding.Farm; });
    game.PerformTileAction(1, fieldPos, TileActionKind.GrowForest).ShouldBe(GameActionResult.WrongTile);
    game.Grid.ModifyTile(fieldPos, (ref Tile t) => t.Building = 0);
    game[1]!.Stars = 4;
    game.PerformTileAction(1, fieldPos, TileActionKind.GrowForest).ShouldBe(GameActionResult.NotEnoughStars);
    game[1]!.Stars = 10;
    game.PerformTileAction(1, fieldPos, TileActionKind.GrowForest).ShouldBe(GameActionResult.Ok);
    (game.Grid[fieldPos].Kind, game[1]!.Stars).ShouldBe((TileKind.Forest, 5));

    // BurnForest: requires construction, costs 3 stars, converts Forest+Animal to Crop Field; never for Elyrion.
    game.PerformTileAction(1, fieldPos, TileActionKind.BurnForest).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research(TechIds.CONSTRUCTION);
    game.Grid.ModifyTile(fieldPos, (ref Tile t) => t.Modifier = (int)ForestTileModifier.Animal);
    game.PerformTileAction(1, fieldPos, TileActionKind.BurnForest).ShouldBe(GameActionResult.Ok);
    (game.Grid[fieldPos].Kind, game.Grid[fieldPos].Modifier, game[1]!.Stars)
      .ShouldBe((TileKind.Field, (int)FieldTileModifier.Crop, 2));

    var elyrionPieces = BuildPieces();
    var elyrionGame = new Game(elyrionPieces.Grid, elyrionPieces.Cities, elyrionPieces.Troops,
      elyrionPieces.Tribes, elyrionPieces.Buildings, elyrionPieces.TechTree,
      [new Player(TribeType.Elyrion, 1), new Player(TribeType.Imperius, 2)]);
    elyrionGame.Start();
    elyrionGame[1]!.Stars = 20;
    elyrionGame[1]!.TechTree.Research(TechIds.CONSTRUCTION).ShouldBeTrue();
    elyrionGame.Grid.ModifyTile(P(0, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    elyrionGame.PerformTileAction(1, P(0, 0), TileActionKind.BurnForest).ShouldBe(GameActionResult.TechLocked);

    // ClearForest: requires forestry, gives a star back, leaves animals alone.
    var woods = P(1, 0);
    game.Grid.ModifyTile(woods, (ref Tile t) => {
      t.Kind = TileKind.Forest;
      t.Modifier = (int)ForestTileModifier.Animal;
    });
    game.PerformTileAction(1, woods, TileActionKind.ClearForest).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research(TechIds.FORESTRY);
    game.PerformTileAction(1, woods, TileActionKind.ClearForest).ShouldBe(GameActionResult.WrongTile);
    game.Grid.ModifyTile(woods, (ref Tile t) => t.Modifier = 0);
    game.PerformTileAction(1, woods, TileActionKind.ClearForest).ShouldBe(GameActionResult.Ok);
    (game.Grid[woods].Kind, game[1]!.Stars).ShouldBe((TileKind.Field, 3));

    // DestroyBuilding: requires chivalry, 0 stars, rejects empty / Village / Wonder.
    var buildPos = P(2, 0);
    game.Grid.ModifyTile(buildPos, (ref Tile t) => { t.Kind = TileKind.Field; t.Building = (int)FieldTileBuilding.Farm; });
    game.PerformTileAction(1, buildPos, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research(TechIds.CHIVALRY);
    game.PerformTileAction(1, P(0, 1), TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.WrongTile);
    game.PerformTileAction(1, capPos, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.WrongTile);
    game.Grid.ModifyTile(buildPos, (ref Tile t) => t.Wonder = Wonder.ParkOfFortune);
    game.PerformTileAction(1, buildPos, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.WrongTile);
    game.Grid.ModifyTile(buildPos, (ref Tile t) => t.Wonder = Wonder.None);
    game.PerformTileAction(1, buildPos, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    game.Grid[buildPos].Building.ShouldBe(0);

    // A ruin that is in the way goes the same way, with everything that was inside.
    game.Grid.ModifyTile(buildPos, (ref Tile t) => t.Ruin = true);
    Construction.Check(game, 1, buildPos, BuildingType.Windmill).ShouldBe(GameActionResult.TileOccupied);
    var purse = game[1]!.Stars;
    game.PerformTileAction(1, buildPos, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    (game.Grid[buildPos].Ruin, game[1]!.Stars).ShouldBe((false, purse));
  }

  [Fact]
  public void TestMarketsLiveOffTheWorkshopsAroundThem() {
    var game = NewStartedGame();
    game.Players[0].Stars = 100;
    foreach (var tech in new[] { TechIds.TRADE, "farming", TechIds.CONSTRUCTION }) game[1]!.TechTree.Research(tech);
    var income = game.Income(1);
    var market = P(1, 0);
    game.Build(1, market, BuildingType.Market).Result.ShouldBe(GameActionResult.MissingResource);

    SetMod(game, P(0, 1), FieldTileModifier.Crop);
    SetMod(game, P(0, 2), FieldTileModifier.Crop);
    game.Build(1, P(0, 1), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(0, 0), BuildingType.Windmill).Result.ShouldBe(GameActionResult.Ok);
    game.Cities.ModifyCity(game.CityIdsOf(1).First(), (ref CityData c) => c.Level = 1);
    game.Build(1, market, BuildingType.Market).Result.ShouldBe(GameActionResult.Ok);
    (Construction.LevelOf(game, P(0, 0)), Construction.MarketStars(game, market), game.Income(1))
      .ShouldBe((1, 1, income + 1));

    // Another market in the same city is out of the question; a besieged one earns nothing.
    game.Build(1, P(2, 0), BuildingType.Market).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    game.Troops.SpawnTroop(capital, 2, 0, TroopType.Warrior);
    game.Income(1).ShouldBe(0);
    Economy.Breakdown(game, 1).LostToSieges.ShouldBe(income + 1);
  }

  [Fact]
  public void TestSanctuariesCallAnimalsAndLiveOffThem() {
    var pieces = BuildPieces();
    var players = new Player[] { new(TribeType.Elyrion, 1), new(TribeType.Imperius, 2) };
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree, players);
    game.Start();
    var sanctuary = P(1, 2);
    foreach (var forest in new[] { sanctuary, P(0, 2), P(2, 2) })
      game.Grid.ModifyTile(forest, (ref Tile t) => t.Kind = TileKind.Forest);
    game.Grid.ModifyTile(P(0, 2), (ref Tile t) => t.Modifier = (int)ForestTileModifier.Animal);
    game.Players[0].Stars = 100;
    game[1]!.TechTree.Research(TechIds.FORESTRY).ShouldBeTrue();

    var income = game.Income(1);
    game.Build(1, sanctuary, BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.Ok);
    (game.Income(1), game.Grid[sanctuary].Building).ShouldBe((income + 1, (int)ForestTileBuilding.Sanctuary));
    game.Build(1, P(2, 2), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);

    for (var round = 0; round < 3; round++) {
      game.Grid[P(2, 2)].Modifier.ShouldBe(0);
      game.EndTurn(1);
      game.EndTurn(2);
    }
    game.Grid[P(2, 2)].Modifier.ShouldBe((int)ForestTileModifier.Animal);
    game.Income(1).ShouldBe(income + 2);

    // Nobody else knows how to build one.
    var other = NewStartedGame();
    other[1]!.TechTree.Research(TechIds.FORESTRY);
    other.Grid.ModifyTile(P(1, 2), (ref Tile t) => t.Kind = TileKind.Forest);
    other.Build(1, P(1, 2), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.TechLocked);
  }

  [Fact]
  public void TestTemplesGrowAndTakeTheirGloryWithThem() {
    var game = NewStartedGame();
    var temple = P(0, 0);
    game[1]!.Stars = 100;
    game[1]!.TechTree.Research(TechIds.FREE_SPIRIT);
    game[1]!.TechTree.Research(TechIds.CHIVALRY);
    game.CountPoints();
    var score = game[1]!.Score;
    game.Build(1, temple, BuildingType.Temple).Result.ShouldBe(GameActionResult.Ok);
    var population = game.Cities[game.CityIdsOf(1).First()].Population;
    population.ShouldBe(1);
    score += Points.PERSON;
    game[1]!.Score.ShouldBe(score + 100);

    foreach (var (rounds, level) in new[] { (1, 1u), (1, 2u), (2, 3u), (2, 4u), (2, 5u), (2, 5u) }) {
      for (var i = 0; i < rounds; i++) {
        game.EndTurn(1);
        game.EndTurn(2);
      }
      Construction.TempleLevel(game, temple).ShouldBe(level);
      game[1]!.Score.ShouldBe(score + ((int)level * 100));
    }

    game.PerformTileAction(1, temple, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    (game[1]!.Score, game.Cities[game.CityIdsOf(1).First()].Population).ShouldBe((score - Points.PERSON, 0));
  }

  [Fact]
  public void TestBridgesJoinShoresAndCities() {
    var game = NewStartedGame();
    var bridge = P(3, 1);
    game.Grid.ModifyTile(bridge, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(3, 0), (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(3, 2), (ref Tile t) => t.Kind = TileKind.Water);
    var farId = game.Cities.RegisterCity(P(4, 1));
    game.Grid.ModifyTile(P(4, 1), (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = 1;
    });
    game.Cities.ModifyCity(farId, (ref CityData c) => {
      c.Owner = 1;
      c.Level = 1;
    });
    game[1]!.Stars = 100;
    game.Build(1, bridge, BuildingType.Bridge).Result.ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("roads");
    // Water needs a bridge and land needs a road, and a bridge needs something to stand on.
    game.Build(1, bridge, BuildingType.Road).Result.ShouldBe(GameActionResult.WrongTile);
    game.Build(1, P(2, 1), BuildingType.Bridge).Result.ShouldBe(GameActionResult.WrongTile);
    game.Build(1, P(3, 0), BuildingType.Road).Result.ShouldBe(GameActionResult.WrongTile);

    game.Build(1, bridge, BuildingType.Bridge).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(95);
    game.Grid[bridge].GetCustomData<BridgeData>().Direction.ShouldBe(BridgeDirection.Horizontal);
    game.Cities[farId].Connected.ShouldBeFalse();
    game.Build(1, P(2, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[farId].Connected.ShouldBeTrue();
    game.ReachableTiles(1, CapitalPos(game, 1)).ShouldContain(bridge);
  }

  /// <summary>Whoever takes a city gets everything inside its borders, however far they have got, and sees it.</summary>
  [Fact]
  public void TestACityBringsAllOfItsLandAlong() {
    var game = NewStartedGame(3, explored: false);
    var (city, mine) = (CapitalPos(game, 2), P(4, 3));
    var land = Enumerable.Range(0, 16).Select(i => P(4 + (i % 4), i / 4)).ToList();
    game.EndTurn(1);
    game.Cities.ModifyCity(game.CityIdsOf(2).First(), (ref CityData c) => (c.Level, c.PendingRewardLevel) = (4, 4));
    game.ChooseCityReward(2, city, 0).ShouldBe(GameActionResult.Ok);
    game.Grid.ModifyTile(mine, (ref Tile t) => (t.Kind, t.Modifier, t.Building) = (TileKind.Mountain, (int)MountainTileModifier.Ore, (int)MountainTileBuilding.Mine));
    game.EndTurn(2);
    game.EndTurn(3);
    bool Sees(Vector2I at) => game[1]!.ExploredTiles.Contains(game.Grid.GridPositionToIndex(at));
    land.ShouldAllBe(at => game.Grid[at].Owner == 2);
    Sees(mine).ShouldBeFalse();

    game.Troops.DeleteTroop(city);
    game.Troops.SpawnTroop(city, 1, 0, TroopType.Warrior);
    game[1]!.Stars = 20;
    Teach(game, 1, TechIds.CLIMBING, TechIds.MINING, TechIds.SMITHERY);
    game.Capture(1, city).Result.ShouldBe(GameActionResult.Ok);
    land.Where(at => game.Grid[at].Owner == 1 && Sees(at)).ShouldBe(land);
    // What they built is of use to somebody else now.
    Construction.PopulationOf(game, P(5, 2), BuildingType.Forge).ShouldBe(2u);
    game.Build(1, P(5, 2), BuildingType.Forge).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestTakingACityMovesInAndLosingItLeavesUnitsHomeless() {
    var game = NewStartedGame();
    var (home, prize) = (game.CityIdsOf(1).First(), game.CityIdsOf(2).First());
    var prizePos = CapitalPos(game, 2);
    var stray = P(6, 6);
    game.Troops.DeleteTroop(prizePos);
    game.Troops.SpawnTroop(stray, 2, prize, TroopType.Warrior);
    game.Troops.SpawnTroop(prizePos, 1, home, TroopType.Warrior);
    game.Cities.ModifyCity(home, (ref CityData c) => c.Troops = 2);
    // Player 2 needs somewhere left to live.
    var refuge = game.Cities.RegisterCity(P(6, 7));
    game.Cities.ModifyCity(refuge, (ref CityData c) => {
      c.Owner = 2;
      c.Level = 1;
    });

    game.Capture(1, prizePos).Result.ShouldBe(GameActionResult.Ok);
    (game.Troops[prizePos].City, game.Troops[stray].City).ShouldBe((prize, 0u));
    (game.Cities[home].Troops, game.Cities[prize].Troops, game.Cities[prize].Capital).ShouldBe((1, 1, false));

    // Back in the hands of who built it, it is a capital again.
    game.EndTurn(1);
    game.Troops.DeleteTroop(prizePos);
    game.Troops.SpawnTroop(prizePos, 2, 0, TroopType.Warrior);
    game.Capture(2, prizePos).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[prize].Capital.ShouldBeTrue();
  }

  [Fact]
  public void TestBridgesDoNotReachIntoTheFog() {
    var game = NewStartedGame();
    var (water, bank) = (P(3, 1), P(4, 1));
    foreach (var position in (Vector2I[])[water, P(3, 0), P(3, 2)])
      game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = TileKind.Water);
    game[1]!.Stars = 100;
    game[1]!.TechTree.Research("roads");
    foreach (var position in (Vector2I[])[P(2, 1), water, bank])
      game[1]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(position));

    game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(bank));
    game.Build(1, water, BuildingType.Bridge).Result.ShouldBe(GameActionResult.WrongTile);
    // Land that nobody has seen gives nothing away, whatever it is.
    game.Build(1, bank, BuildingType.Road).Result.ShouldBe(GameActionResult.WrongTile);
    game[1]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(bank));
    game.Build(1, water, BuildingType.Bridge).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestOceanBuildingRulesAndTempleAlignment() {
    var game = NewStartedGame();
    game.Players[0].Stars = 100;
    game[1]!.TechTree.Research(TechIds.SAILING);
    game[1]!.TechTree.Research("fishing");
    game[1]!.TechTree.Research("aquatism");

    game.Grid.ModifyTile(P(0, 0), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Grid.ModifyTile(P(1, 0), (ref Tile t) => {
      t.Kind = TileKind.Ocean;
      t.Modifier = (int)OceanTileModifier.Fish;
    });
    game.Grid.ModifyTile(P(2, 0), (ref Tile t) => t.Kind = TileKind.Ocean);

    game.Build(1, P(0, 0), BuildingType.Port).Result.ShouldBe(GameActionResult.WrongTile);
    game.Build(1, P(1, 0), BuildingType.Fishing).Result.ShouldBe(GameActionResult.WrongTile);

    game.Build(1, P(2, 0), BuildingType.WaterTemple).Result.ShouldBe(GameActionResult.Ok);
    game.Grid[P(2, 0)].Building.ShouldBe((int)OceanTileBuilding.Temple);
    ((int)OceanTileBuilding.Temple).ShouldBe((int)WaterTileBuilding.Temple);
    ((int)OceanTileBuilding.Temple).ShouldBe(2);
  }

  [Fact]
  public void TestCapturedEnemyCapitalClearsCapitalFlag() {
    var pieces = BuildPieces();
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree, pieces.Players);
    game.Start();

    var p1CapId = pieces.CapitalIds[0];
    var p2CapId = pieces.CapitalIds[1];
    var p1CapPos = CapitalPos(game, 1);
    var p2CapPos = CapitalPos(game, 2);

    var p1ExtraPos = P(1, 6);
    var p1ExtraId = game.Cities.RegisterCity(p1ExtraPos);
    game.Grid.ModifyTile(p1ExtraPos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = 1;
    });
    game.Cities.ModifyCity(p1ExtraId, (ref CityData c) => {
      c.Owner = 1;
      c.Level = 1;
    });

    game.EndTurn(1);
    game.Troops.DeleteTroop(p1CapPos);
    game.Troops.SpawnTroop(p1CapPos, 2, 0, TroopType.Warrior);
    game.Capture(2, p1CapPos).Result.ShouldBe(GameActionResult.Ok);
    game.Over.ShouldBeFalse();
    game.Cities[p1CapId].Owner.ShouldBe(2);
    game.Cities[p1CapId].Capital.ShouldBeFalse();
    game.Cities[p2CapId].Capital.ShouldBeTrue();

    var p2NearConqueredPos = P(3, 1);
    var p2NearConqueredId = game.Cities.RegisterCity(p2NearConqueredPos);
    var p2ExtraPos = P(6, 3);
    var p2ExtraId = game.Cities.RegisterCity(p2ExtraPos);
    foreach (var (pos, id) in new[] { (p2NearConqueredPos, p2NearConqueredId), (p2ExtraPos, p2ExtraId) }) {
      game.Grid.ModifyTile(pos, (ref Tile t) => {
        t.Kind = TileKind.Village;
        t.Modifier = (int)VillageTileModifier.City;
        t.Owner = 2;
      });
      game.Cities.ModifyCity(id, (ref CityData c) => {
        c.Owner = 2;
        c.Level = 1;
      });
    }

    // Reconstruct a new Game over the same Grid/Cities (simulating save/restore with empty _capitalIdByPlayer).
    var freshTroops = new TroopManager(SIZE);
    freshTroops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());
    var restoredPlayers = new Player[] { new(TribeType.Imperius, 2), new(TribeType.Imperius, 1) };
    var restored = new Game(pieces.Grid, pieces.Cities, freshTroops, pieces.Tribes, pieces.Buildings, pieces.TechTree, restoredPlayers);
    restored.Start();

    restored[2]!.Stars = 100;
    restored[2]!.TechTree.Research("roads");
    restored.Build(2, P(2, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    restored.Cities[p2NearConqueredId].Connected.ShouldBeFalse();

    restored.Build(2, p2CapPos + P(0, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    restored.Cities[p2ExtraId].Connected.ShouldBeTrue();
    restored.Cities[p2NearConqueredId].Connected.ShouldBeFalse();
  }

  [Fact]
  public void TestElyrionSanctuaryTechOverrideAllowsSanctuaryAndLumberHut() {
    var pieces = BuildPieces();
    var players = new Player[] { new(TribeType.Elyrion, 1), new(TribeType.Imperius, 2) };
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree, players);
    game.Start();

    var cap = CapitalPos(game, 1);
    var forestA = cap + P(1, 0);
    var forestB = cap + P(0, 1);
    game.Grid.ModifyTile(forestA, (ref Tile t) => t.Kind = TileKind.Forest);
    game.Grid.ModifyTile(forestB, (ref Tile t) => t.Kind = TileKind.Forest);
    game.Players[0].Stars = 100;

    game.Build(1, forestA, BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.TechLocked);
    game.Build(1, forestB, BuildingType.LumberHut).Result.ShouldBe(GameActionResult.TechLocked);

    game.Players[0].TechTree.Research(TechIds.FORESTRY).ShouldBeTrue();
    game.Build(1, forestA, BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, forestB, BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestCityConnectionEdgeCasesAndOverflowSafety() {
    // Road must not connect through an enemy city, nor sea route through enemy water.
    var game = NewStartedGame();
    var cap1Id = game.CityIdsOf(1).First();
    var enemyMidPos = P(3, 1);
    var enemyMidId = game.Cities.RegisterCity(enemyMidPos);
    game.Grid.ModifyTile(enemyMidPos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = 2;
    });
    game.Cities.ModifyCity(enemyMidId, (ref CityData c) => {
      c.Owner = 2;
      c.Level = 1;
    });

    var farCityPos = P(5, 1);
    var farCityId = game.Cities.RegisterCity(farCityPos);
    game.Grid.ModifyTile(farCityPos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = 1;
    });
    game.Cities.ModifyCity(farCityId, (ref CityData c) => {
      c.Owner = 1;
      c.Level = 1;
    });

    game.Players[0].Stars = 100;
    game[1]!.TechTree.Research("roads");
    game.Build(1, P(2, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(4, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[farCityId].Connected.ShouldBeFalse();

    // Giant spawn must not push a land unit onto water or a water bridge.
    var wg = NewStartedGame();
    var wCapId = wg.CityIdsOf(1).First();
    var wCapPos = CapitalPos(wg, 1);
    wg.Players[0].Stars = 100;
    wg.Cities.ModifyCity(wCapId, (ref CityData c) => {
      c.Level = 4;
      c.Population = 4;
      c.Parks = 31;
    });
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        var pos = wCapPos + P(dx, dy);
        wg.Grid.ModifyTile(pos, (ref Tile t) => {
          t.Kind = TileKind.Water;
          t.Roads = pos == wCapPos + P(1, 0);
        });
      }
    }
    wg.Grid.ModifyTile(P(3, 3), (ref Tile t) => {
      t.Owner = 1;
      t.City = (int)wCapId;
      t.Modifier = (int)FieldTileModifier.Fruit;
    });
    var starsBefore = wg.Players[0].Stars;
    wg.Build(1, P(3, 3), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    wg.Cities[wCapId].PendingRewardLevel.ShouldBe(5);
    wg.ChooseCityReward(1, wCapPos, 0).ShouldBe(GameActionResult.Ok);
    (wg.Troops[wCapPos].Type, wg.Cities[wCapId].Parks, wg.Players[0].Stars)
      .ShouldBe((TroopType.Giant, 31, starsBefore - 2));
    wg.Troops[wCapPos + P(1, 0)].IsValid().ShouldBeFalse();

    // High-level city population addition near 5-bit boundary (31) must not wrap.
    var og = NewStartedGame();
    var oCapId = og.CityIdsOf(1).First();
    og.Players[0].Stars = 100;
    og[1]!.TechTree.Research("farming");
    og.Cities.ModifyCity(oCapId, (ref CityData c) => {
      c.Level = 30;
      c.Population = 30;
    });
    SetMod(og, P(0, 0), FieldTileModifier.Crop);
    var res = og.Build(1, P(0, 0), BuildingType.Farm);
    (res.Result, res.LevelsGained, og.Cities[oCapId].Level, og.Cities[oCapId].Population)
      .ShouldBe((GameActionResult.Ok, 1u, 31, 1));

    // Capturing a player's capital prevents that player from forming new connections.
    var cg = NewStartedGame();
    var p1CapPos = CapitalPos(cg, 1);
    var p1ExtraA = P(1, 5);
    var p1ExtraB = P(3, 5);
    var extraAId = cg.Cities.RegisterCity(p1ExtraA);
    var extraBId = cg.Cities.RegisterCity(p1ExtraB);
    foreach (var (pos, id) in new[] { (p1ExtraA, extraAId), (p1ExtraB, extraBId) }) {
      cg.Grid.ModifyTile(pos, (ref Tile t) => {
        t.Kind = TileKind.Village;
        t.Modifier = (int)VillageTileModifier.City;
        t.Owner = 1;
      });
      cg.Cities.ModifyCity(id, (ref CityData c) => {
        c.Owner = 1;
        c.Level = 1;
      });
    }
    cg.EndTurn(1);
    cg.Troops.DeleteTroop(p1CapPos);
    cg.Troops.SpawnTroop(p1CapPos, 2, 0, TroopType.Warrior);
    cg.Capture(2, p1CapPos).Result.ShouldBe(GameActionResult.Ok);
    cg.EndTurn(2);
    cg.Players[0].Stars = 100;
    cg[1]!.TechTree.Research("roads");
    cg.Build(1, P(2, 5), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    (cg.Cities[extraAId].Connected, cg.Cities[extraBId].Connected).ShouldBe((false, false));
  }
}
