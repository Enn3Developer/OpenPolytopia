namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>The people of the ice, and what they do with it.</summary>
public class PolarisTest {
  [Fact]
  public void TestPolarisStartingUnitAutoFreezeIceSkateAndBreakIce() {
    var game = NewMatch(TribeType.Polaris);

    var p1Cap = CapitalPos(game, 1);
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Mooni);
    game[1]!.TechTree.HasResearched("frostwork").ShouldBeTrue();

    // Moving Mooni triggers AutoFreeze on whatever is around it: Water, Ocean, enemies, and land in the colors of Polaris.
    game.Grid.ModifyTile(P(2, 3), (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(3, 2), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Grid.ModifyTile(P(4, 3), (ref Tile t) => t.Kind = TileKind.Field);
    game.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Mooni);
    game.Troops.SpawnTroop(P(3, 4), 2, 0, TroopType.Warrior);
    var enemyCity = Found(game, P(3, 5), owner: 1, level: 1, land: 1);
    enemyCity.ShouldBeGreaterThan(0u);
    game.Troops.SpawnTroop(P(3, 5), 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Warrior);

    game.MoveTroop(1, P(2, 2), P(3, 3)).ShouldBe(GameActionResult.Ok);
    game.GetOverlay(P(2, 3)).ShouldBe(TileOverlay.Ice);
    game.GetOverlay(P(3, 2)).ShouldBe(TileOverlay.Ice);
    (game.GetOverlay(P(4, 3)), game.Grid[P(4, 3)].Biome).ShouldBe((TileOverlay.None, TribeType.Polaris));
    game.GetTroopStatus(P(3, 4)).HasFlag(TroopStatusFlags.Frozen).ShouldBeTrue();

    // Frozen enemy cannot retaliate when attacked by adjacent non-frozen Polaris unit.
    var p1AttackerBefore = game.Troops[P(4, 4)].Hp;
    var attackFrozen = game.Attack(1, P(4, 4), P(3, 4));
    attackFrozen.Result.ShouldBe(GameActionResult.Ok);
    attackFrozen.DefenderKilled.ShouldBeFalse();
    attackFrozen.AttackerHp.ShouldBe(p1AttackerBefore);
    game.Troops[P(4, 4)].Hp.ShouldBe(p1AttackerBefore);

    // Move Mooni next to the enemy on the city tile too so Capture is blocked by Frozen.
    game.Board.SetTroopStatus(P(3, 5), TroopStatusFlags.Frozen);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.MoveTroop(2, P(3, 4), P(2, 4)).ShouldBe(GameActionResult.TroopAlreadyMoved);
    game.Attack(2, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
    game.Capture(2, P(3, 5)).Result.ShouldBe(GameActionResult.TroopAlreadyActed);

    // Frozen clears at end of the victim's turn.
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(3, 4)).HasFlag(TroopStatusFlags.Frozen).ShouldBeFalse();
    game.GetTroopStatus(P(3, 5)).HasFlag(TroopStatusFlags.Frozen).ShouldBeFalse();

    // However much ice there is, it takes a BattleSled (Skate) one tile further, and on land it gets no further than one.
    var skateGame = NewMatch(TribeType.Polaris);
    for (var x = 1; x <= 5; x++) {
      skateGame.Grid.ModifyTile(P(x, 4), (ref Tile t) => t.Kind = TileKind.Water);
      skateGame.Board.SetOverlay(P(x, 4), TileOverlay.Ice);
      skateGame.Grid.ModifyTile(P(x, 6), (ref Tile t) => t.Kind = TileKind.Field);
    }
    skateGame.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.BattleSled);
    var iceReach = skateGame.ReachableTiles(1, P(1, 4));
    iceReach.ShouldContain(P(4, 4));
    iceReach.ShouldNotContain(P(5, 4));

    skateGame.Troops.SpawnTroop(P(1, 6), 1, 0, TroopType.BattleSled);
    var landReach = skateGame.ReachableTiles(1, P(1, 6));
    landReach.ShouldContain(P(2, 6));
    landReach.ShouldNotContain(P(3, 6));
    // On land it has no strength left to attack either.
    skateGame.Troops.SpawnTroop(P(3, 7), 2, 0, TroopType.Warrior);
    skateGame.MoveTroop(1, P(1, 6), P(2, 6)).ShouldBe(GameActionResult.Ok);
    skateGame.Attack(1, P(2, 6), P(3, 7)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
    skateGame.Troops.DeleteTroop(P(3, 7));

    // Normal land units can walk onto Ice, and those on board of a ship can get off there; the ship itself goes no further.
    skateGame.Grid.ModifyTile(P(2, 5), (ref Tile t) => t.Kind = TileKind.Water);
    skateGame.Troops.SpawnTroop(P(2, 5), 2, 0, TroopType.Scout);
    skateGame.ReachableTiles(2, P(2, 5)).ShouldContain(P(2, 4));
    skateGame.ReachableTiles(2, P(2, 5)).ShouldNotContain(P(2, 3));

    skateGame.Troops.SpawnTroop(P(3, 5), 2, 0, TroopType.Warrior);
    skateGame.ReachableTiles(2, P(3, 5)).ShouldContain(P(3, 4));

    // BreakIce clears Ice and removes Outpost for non-Polaris adjacent unit; rejected for Polaris.
    skateGame[1]!.Stars = 20;
    skateGame.Grid.ModifyTile(P(2, 2), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Owner = 1;
      t.City = (int)skateGame.CityIdsOf(1).First();
    });
    skateGame.Board.SetOverlay(P(2, 2), TileOverlay.Ice);
    skateGame.Build(1, P(2, 2), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);
    skateGame.Grid[P(2, 2)].Building.ShouldBe((int)WaterTileBuilding.Outpost);

    skateGame.Troops.SpawnTroop(P(2, 3), 1, 0, TroopType.Warrior);
    skateGame.PerformTileAction(1, P(2, 3), TileActionKind.BreakIce).ShouldBe(GameActionResult.InvalidParameters);

    skateGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    skateGame.Troops.SpawnTroop(P(3, 2), 2, 0, TroopType.Warrior);
    skateGame.PerformTileAction(2, P(3, 2), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    skateGame.GetOverlay(P(2, 2)).ShouldBe(TileOverlay.None);
    skateGame.Grid[P(2, 2)].Building.ShouldBe(0);
  }

  [Fact]
  public void TestPolarisIceArcherFreezeIceBankOutpostAndGaamiSuperUnit() {
    var game = NewMatch(TribeType.Polaris);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game[1]!.TechTree.Research(TechIds.ARCHERY).ShouldBeTrue();
    game[2]!.TechTree.Research(TechIds.ARCHERY).ShouldBeTrue();
    game[1]!.Stars = 50;
    game[2]!.Stars = 50;

    // Non-Polaris cannot train IceArcher.
    game.Troops.DeleteTroop(CapitalPos(game, 2));
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.TrainTroop(2, CapitalPos(game, 2), TroopType.IceArcher).ShouldBe(GameActionResult.InvalidTroopType);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);

    // IceArcher scratches its target and freezes it; frozen units don't strike back.
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.IceArcher);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Archer);
    var targetHpBefore = game.Troops[P(4, 4)].Hp;
    var archerHpBefore = game.Troops[P(2, 4)].Hp;

    var freezeAttack = game.Attack(1, P(2, 4), P(4, 4));
    freezeAttack.Result.ShouldBe(GameActionResult.Ok);
    freezeAttack.DefenderHp.ShouldBe(targetHpBefore - 2);
    freezeAttack.AttackerHp.ShouldBe(archerHpBefore);
    freezeAttack.DefenderKilled.ShouldBeFalse();
    freezeAttack.AttackerKilled.ShouldBeFalse();
    game.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Frozen).ShouldBeTrue();

    // Outpost (5★ on Ice, +1 Pop) connects Polaris city to capital across Ice, granting +1 Pop to both.
    var p2CityPos = P(6, 5);
    var p2CityId = Found(game, p2CityPos, owner: 1, level: 1, land: 1);
    foreach (var icePos in (Vector2I[])[P(2, 1), P(3, 1), P(4, 1), P(5, 1), P(5, 2), P(5, 3), P(5, 4)]) {
      game.Grid.ModifyTile(icePos, (ref Tile t) => {
        t.Kind = TileKind.Water;
        t.Owner = t.City == 0 ? 0 : 1;
      });
      game.Board.SetOverlay(icePos, TileOverlay.Ice);
    }
    game.Grid.ModifyTile(P(5, 4), (ref Tile t) => {
      t.Owner = 1;
      t.City = (int)p2CityId;
    });
    game.Grid.ModifyTile(P(2, 1), (ref Tile t) => {
      t.Owner = 1;
      t.City = (int)p1CapId;
    });

    game.Cities[p1CapId].Population.ShouldBe(0);
    game.Cities[p2CityId].Population.ShouldBe(0);

    var starsBeforeOutpost1 = game[1]!.Stars;
    game.Build(1, P(2, 1), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(starsBeforeOutpost1 - 5);
    game.Cities[p1CapId].Population.ShouldBe(1);

    // Building the second Outpost connects p2CityId to p1CapId across the Ice bridge (+1 Pop to both).
    game.Build(1, P(5, 4), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[p1CapId].Level.ShouldBe(2);
    game.Cities[p1CapId].Population.ShouldBe(0);
    game.Cities[p2CityId].Level.ShouldBe(2);
    game.Cities[p2CityId].Population.ShouldBe(0);

    // IceBank (20★) is empire-unique and grants +2★ for every 20 frozen tiles, wherever they are.
    var field = new Field(12);
    field.City(P(1, 1), 1, isCapital: true);
    field.City(P(10, 10), 2, isCapital: true);
    var largeGame = field.Start(TribeType.Polaris, TribeType.Imperius);
    ExploreAll(largeGame);
    var largeCapId = largeGame.CityIdsOf(1).Single();
    var secondCityId = Found(largeGame, P(5, 1), owner: 1, level: 1, land: 1);
    largeGame[1]!.TechTree.Research(TechIds.TRADE).ShouldBeTrue();
    largeGame[1]!.Stars = 50;

    largeGame.Grid.ModifyTile(P(2, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 1;
      t.City = (int)largeCapId;
    });
    largeGame.Grid.ModifyTile(P(6, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 1;
      t.City = (int)secondCityId;
    });

    for (var x = 0; x < 10; x++) {
      foreach (var y in new[] { 6, 7 }) {
        largeGame.Grid.ModifyTile(P(x, y), (ref Tile t) => t.Kind = TileKind.Water);
        largeGame.Board.SetOverlay(P(x, y), TileOverlay.Ice);
      }
    }

    var baseIncome = largeGame.Income(1);
    largeGame.Build(1, P(2, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);
    largeGame[1]!.Stars.ShouldBe(30);
    largeGame.Build(1, P(6, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    // Ten more tiles of frozen land and the city itself are not enough for the next level, and twenty are.
    var frozen = Enumerable.Range(0, 144).Count(i => Construction.IsFrozen(largeGame, largeGame.Grid.IndexToGridPosition((uint)i)));
    frozen.ShouldBeInRange(20, 39);
    largeGame.Income(1).ShouldBe(baseIncome + 2);
    for (var x = 0; x < 12; x++) {
      foreach (var y in new[] { 3, 4 }) largeGame.Grid.ModifyTile(P(x, y), (ref Tile t) => t.Biome = TribeType.Polaris);
    }
    largeGame.Income(1).ShouldBe(baseIncome + 4);

    // Level 5 Super Unit reward spawns Gaami and immediately triggers AutoFreeze.
    var superGame = NewMatch(TribeType.Polaris);
    var superCap = CapitalPos(superGame, 1);
    var superCapId = superGame.CityIdsOf(1).Single();
    superGame.Grid.ModifyTile(P(2, 1), (ref Tile t) => t.Kind = TileKind.Water);
    superGame.Troops.SpawnTroop(P(1, 2), 2, 0, TroopType.Warrior);
    superGame.Cities.ModifyCity(superCapId, (ref CityData c) => {
      c.Level = 5;
      c.PendingRewardLevel = 5;
    });

    superGame.ChooseCityReward(1, superCap, 0u).ShouldBe(GameActionResult.Ok);
    superGame.Troops[superCap].Type.ShouldBe(TroopType.Gaami);
    superGame.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.Ice);
    superGame.GetTroopStatus(P(1, 2)).HasFlag(TroopStatusFlags.Frozen).ShouldBeTrue();
  }
}
