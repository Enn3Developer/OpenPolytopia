namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

public class WaveFourMechanicsTest {
  private static readonly Vector2I[] _twoPlayerCapitals = [new(1, 1), new(6, 1)];
  private static readonly Vector2I[] _threePlayerCapitals = [new(1, 1), new(6, 1), new(1, 6)];

  private static Game NewCustomGame(IReadOnlyList<Player> players, uint size = SIZE,
    IReadOnlyList<Vector2I>? capitalPositions = null, GameSettings? settings = null) {
    var grid = new Grid(size);
    var cities = new CityManager(grid);
    var troops = new TroopManager(size);
    var tribes = new TribeManager();
    var buildings = new BuildingManager();
    troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());
    tribes.RegisterTribes(EmbeddedResources.LoadTribes().ShouldNotBeNull());
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings().ShouldNotBeNull());
    var techTree = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree().ShouldNotBeNull());

    var caps = capitalPositions ?? (players.Count == 2 ? _twoPlayerCapitals : _threePlayerCapitals);
    for (var i = 0; i < players.Count; i++) {
      RegisterCapital(grid, cities, size, caps[i], players[i].Id, players[i].Tribe);
    }

    var game = new Game(grid, cities, troops, tribes, buildings, techTree, players, settings);
    game.Start();
    ExploreAll(game);
    return game;
  }

  private static uint RegisterCapital(Grid grid, CityManager cities, uint size, Vector2I pos, int ownerId,
    TribeType biome) {
    var cityId = cities.RegisterCity(pos);
    grid.ModifyTile(pos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = ownerId;
      t.Biome = biome;
    });
    cities.ModifyCity(cityId, (ref CityData c) => {
      c.Capital = true;
      c.Owner = ownerId;
      c.Level = 1;
    });
    ClaimInitialTerritory(grid, size, pos, cityId, ownerId);
    return cityId;
  }

  private static uint RegisterOwnedCity(Game game, Vector2I pos, int ownerId, int level) {
    var cityId = game.Cities.RegisterCity(pos);
    game.Grid.ModifyTile(pos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = ownerId;
      t.City = (int)cityId;
    });
    game.Cities.ModifyCity(cityId, (ref CityData c) => {
      c.Owner = ownerId;
      c.Level = level;
    });
    ClaimInitialTerritory(game.Grid, game.Grid.Size, pos, cityId, ownerId);
    return cityId;
  }

  private static void ClaimInitialTerritory(Grid grid, uint size, Vector2I pos, uint cityId, int ownerId) {
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var n = new Vector2I(pos.X + dx, pos.Y + dy);
        if (n.X < 0 || n.X >= (int)size || n.Y < 0 || n.Y >= (int)size) continue;
        grid.ModifyTile(n, (ref Tile t) => {
          if (t.Owner == 0 && t.Kind != TileKind.Village) {
            t.Owner = ownerId;
            t.City = (int)cityId;
          }
        });
      }
    }
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  private static Game RestoreFromSnapshot(GameSnapshot snapshot) {
    var troops = new TroopManager(snapshot.GridSize);
    var tribes = new TribeManager();
    var buildings = new BuildingManager();
    troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());
    tribes.RegisterTribes(EmbeddedResources.LoadTribes().ShouldNotBeNull());
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings().ShouldNotBeNull());
    var techTree = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree().ShouldNotBeNull());
    return Game.Restore(snapshot, troops, tribes, buildings, techTree);
  }

  [Fact]
  public void TestPolarisStartingUnitAutoFreezeIceSkateAndBreakIce() {
    var game = NewCustomGame([
      new(TribeType.Polaris, 1),
      new(TribeType.Imperius, 2),
    ]);

    var p1Cap = CapitalPos(game, 1);
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Mooni);
    game[1]!.TechTree.HasResearched("frostwork").ShouldBeTrue();

    // Moving Mooni triggers AutoFreeze on adjacent Water/Ocean and enemies, leaving Field tiles unchanged.
    game.Grid.ModifyTile(P(2, 3), (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(3, 2), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Grid.ModifyTile(P(4, 3), (ref Tile t) => t.Kind = TileKind.Field);
    game.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Mooni);
    game.Troops.SpawnTroop(P(3, 4), 2, 0, TroopType.Warrior);
    var enemyCity = RegisterOwnedCity(game, P(3, 5), ownerId: 1, level: 1);
    enemyCity.ShouldBeGreaterThan(0u);
    game.Troops.SpawnTroop(P(3, 5), 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Warrior);

    game.MoveTroop(1, P(2, 2), P(3, 3)).ShouldBe(GameActionResult.Ok);
    game.GetOverlay(P(2, 3)).ShouldBe(TileOverlay.Ice);
    game.GetOverlay(P(3, 2)).ShouldBe(TileOverlay.Ice);
    game.GetOverlay(P(4, 3)).ShouldBe(TileOverlay.None);
    game.GetTroopStatus(P(3, 4)).HasFlag(TroopStatusFlags.Frozen).ShouldBeTrue();

    // Frozen enemy cannot retaliate when attacked by adjacent non-frozen Polaris unit.
    var p1AttackerBefore = game.Troops[P(4, 4)].Hp;
    var attackFrozen = game.Attack(1, P(4, 4), P(3, 4));
    attackFrozen.Result.ShouldBe(GameActionResult.Ok);
    attackFrozen.DefenderKilled.ShouldBeFalse();
    attackFrozen.AttackerHp.ShouldBe(p1AttackerBefore);
    game.Troops[P(4, 4)].Hp.ShouldBe(p1AttackerBefore);

    // Move Mooni next to the enemy on the city tile too so Capture is blocked by Frozen.
    game.SetTroopStatus(P(3, 5), TroopStatusFlags.Frozen);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.MoveTroop(2, P(3, 4), P(2, 4)).ShouldBe(GameActionResult.TroopAlreadyMoved);
    game.Attack(2, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
    game.Capture(2, P(3, 5)).Result.ShouldBe(GameActionResult.TroopAlreadyActed);

    // Frozen clears at end of the victim's turn.
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(3, 4)).HasFlag(TroopStatusFlags.Frozen).ShouldBeFalse();
    game.GetTroopStatus(P(3, 5)).HasFlag(TroopStatusFlags.Frozen).ShouldBeFalse();

    // BattleSled (Skate) moves 4 tiles across Ice, but gets no further than one tile on land.
    var skateGame = NewCustomGame([
      new(TribeType.Polaris, 1),
      new(TribeType.Imperius, 2),
    ]);
    for (var x = 1; x <= 5; x++) {
      skateGame.Grid.ModifyTile(P(x, 4), (ref Tile t) => t.Kind = TileKind.Water);
      skateGame.SetOverlay(P(x, 4), TileOverlay.Ice);
      skateGame.Grid.ModifyTile(P(x, 6), (ref Tile t) => t.Kind = TileKind.Field);
    }
    skateGame.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.BattleSled);
    var iceReach = skateGame.ReachableTiles(1, P(1, 4));
    iceReach.ShouldContain(P(5, 4));

    skateGame.Troops.SpawnTroop(P(1, 6), 1, 0, TroopType.BattleSled);
    var landReach = skateGame.ReachableTiles(1, P(1, 6));
    landReach.ShouldContain(P(2, 6));
    landReach.ShouldNotContain(P(3, 6));
    // On land it has no strength left to attack either.
    skateGame.Troops.SpawnTroop(P(3, 7), 2, 0, TroopType.Warrior);
    skateGame.MoveTroop(1, P(1, 6), P(2, 6)).ShouldBe(GameActionResult.Ok);
    skateGame.Attack(1, P(2, 6), P(3, 7)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
    skateGame.Troops.DeleteTroop(P(3, 7));

    // Normal land units can walk onto Ice, while pure naval ships (Scout) cannot enter Ice.
    skateGame.Grid.ModifyTile(P(2, 5), (ref Tile t) => t.Kind = TileKind.Water);
    skateGame.Troops.SpawnTroop(P(2, 5), 2, 0, TroopType.Scout);
    skateGame.ReachableTiles(2, P(2, 5)).ShouldNotContain(P(2, 4));

    skateGame.Troops.SpawnTroop(P(3, 5), 2, 0, TroopType.Warrior);
    skateGame.ReachableTiles(2, P(3, 5)).ShouldContain(P(3, 4));

    // BreakIce clears Ice and removes Outpost for non-Polaris adjacent unit; rejected for Polaris.
    skateGame[1]!.Stars = 20;
    skateGame.Grid.ModifyTile(P(2, 2), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Owner = 1;
      t.City = (int)skateGame.CityIdsOf(1).First();
    });
    skateGame.SetOverlay(P(2, 2), TileOverlay.Ice);
    skateGame.Build(1, P(2, 2), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);
    skateGame.Grid[P(2, 2)].Building.ShouldBe((int)WaterTileBuilding.Outpost);

    skateGame.Troops.SpawnTroop(P(2, 3), 1, 0, TroopType.Warrior);
    skateGame.PerformTileAction(1, P(2, 2), TileActionKind.BreakIce).ShouldBe(GameActionResult.InvalidParameters);

    skateGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    skateGame.Troops.SpawnTroop(P(3, 2), 2, 0, TroopType.Warrior);
    skateGame.PerformTileAction(2, P(2, 2), TileActionKind.BreakIce).ShouldBe(GameActionResult.Ok);
    skateGame.GetOverlay(P(2, 2)).ShouldBe(TileOverlay.None);
    skateGame.Grid[P(2, 2)].Building.ShouldBe(0);
  }

  [Fact]
  public void TestPolarisIceArcherFreezeIceBankOutpostAndGaamiSuperUnit() {
    var game = NewCustomGame([
      new(TribeType.Polaris, 1),
      new(TribeType.Imperius, 2),
    ]);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game[1]!.TechTree.Research("archery").ShouldBeTrue();
    game[2]!.TechTree.Research("archery").ShouldBeTrue();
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
    var p2CityId = RegisterOwnedCity(game, p2CityPos, ownerId: 1, level: 1);
    foreach (var icePos in (Vector2I[])[P(2, 1), P(3, 1), P(4, 1), P(5, 1), P(5, 2), P(5, 3), P(5, 4)]) {
      game.Grid.ModifyTile(icePos, (ref Tile t) => {
        t.Kind = TileKind.Water;
        t.Owner = t.City == 0 ? 0 : 1;
      });
      game.SetOverlay(icePos, TileOverlay.Ice);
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

    // IceBank (20★) is empire-unique and grants +2★/5 Ice tiles, capped at +30★.
    var largeGame = NewCustomGame([
      new(TribeType.Polaris, 1),
      new(TribeType.Imperius, 2),
    ], size: 12, capitalPositions: [P(1, 1), P(10, 10)]);
    var largeCapId = largeGame.CityIdsOf(1).Single();
    var secondCityId = RegisterOwnedCity(largeGame, P(5, 1), ownerId: 1, level: 1);
    largeGame[1]!.TechTree.Research("ice_bank").ShouldBeTrue();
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
      largeGame.SetOverlay(P(x, 6), TileOverlay.Ice);
    }

    var baseIncome = largeGame.Income(1);
    largeGame.Build(1, P(2, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);
    largeGame[1]!.Stars.ShouldBe(30);
    largeGame.Build(1, P(6, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    largeGame.Income(1).ShouldBe(baseIncome + 4);

    // Increase total Ice tiles to 90 -> capped at +30★.
    var icePlaced = 10;
    for (var y = 0; y < 12 && icePlaced < 90; y++) {
      for (var x = 0; x < 12 && icePlaced < 90; x++) {
        if (largeGame.GetOverlay(P(x, y)) == TileOverlay.Ice) continue;
        largeGame.SetOverlay(P(x, y), TileOverlay.Ice);
        icePlaced++;
      }
    }
    icePlaced.ShouldBe(90);
    largeGame.Income(1).ShouldBe(baseIncome + 30);

    // Level 5 Super Unit reward spawns Gaami and immediately triggers AutoFreeze.
    var superGame = NewCustomGame([
      new(TribeType.Polaris, 1),
      new(TribeType.Imperius, 2),
    ]);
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

  [Fact]
  public void TestAquarionAmphibiousFloodedCrabAndTridention() {
    var game = NewCustomGame([
      new(TribeType.Aquarion, 1),
      new(TribeType.Imperius, 2),
    ]);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Mermaid);
    game[1]!.TechTree.ResearchedIds().ShouldBeEmpty();
    game[1]!.TechTree.Research("waterways").ShouldBeTrue();

    // Adjacent land tiles around Aquarion capital start Flooded.
    game.GetOverlay(P(0, 0)).ShouldBe(TileOverlay.Flooded);
    game.GetOverlay(P(1, 0)).ShouldBe(TileOverlay.Flooded);
    game.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.Flooded);

    // Amphibian enters Water freely without embarking at a Port, and enters Ocean only after Sailing.
    game.Grid.ModifyTile(P(2, 4), (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(3, 4), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.Amphibian);

    var beforeSailing = game.ReachableTiles(1, P(1, 4));
    beforeSailing.ShouldContain(P(2, 4));
    beforeSailing.ShouldNotContain(P(3, 4));

    game.MoveTroop(1, P(1, 4), P(2, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(2, 4)].Type.ShouldBe(TroopType.Amphibian);
    game.CarriedTypeAt(P(2, 4)).ShouldBeNull();

    game.Troops.ModifyTroop(P(2, 4), (ref TroopData t) => t.Moved = false);
    game[1]!.TechTree.Research(TechIds.SAILING).ShouldBeTrue();
    game.ReachableTiles(1, P(2, 4)).ShouldContain(P(3, 4));

    // Flooded gives Aquarion units road-like movement boost.
    for (var x = 1; x <= 4; x++) {
      game.Grid.ModifyTile(P(x, 6), (ref Tile t) => t.Kind = TileKind.Field);
      game.SetOverlay(P(x, 6), TileOverlay.Flooded);
      game.Grid.ModifyTile(P(x, 7), (ref Tile t) => t.Kind = TileKind.Field);
    }
    game.Troops.SpawnTroop(P(1, 6), 1, 0, TroopType.Warrior);
    game.ReachableTiles(1, P(1, 6)).ShouldContain(P(3, 6));
    game.Troops.SpawnTroop(P(1, 7), 1, 0, TroopType.Warrior);
    game.ReachableTiles(1, P(1, 7)).ShouldNotContain(P(3, 7));

    // Flooded gives 1.5x DEF once Aquatism is researched.
    var combatNoAquatism = NewCustomGame([
      new(TribeType.Aquarion, 1),
      new(TribeType.Imperius, 2),
    ]);
    combatNoAquatism.SetOverlay(P(3, 3), TileOverlay.Flooded);
    combatNoAquatism.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Defender);
    combatNoAquatism.Troops.SpawnTroop(P(4, 3), 2, 0, TroopType.Swordsman);
    combatNoAquatism.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var resultWithout = combatNoAquatism.Attack(2, P(4, 3), P(3, 3));
    resultWithout.Result.ShouldBe(GameActionResult.Ok);
    var damageWithout = combatNoAquatism.Troops[TroopType.Defender].MaxHp - resultWithout.DefenderHp;

    var combatWithAquatism = NewCustomGame([
      new(TribeType.Aquarion, 1),
      new(TribeType.Imperius, 2),
    ]);
    combatWithAquatism[1]!.TechTree.Research("aquatism").ShouldBeTrue();
    combatWithAquatism.SetOverlay(P(3, 3), TileOverlay.Flooded);
    combatWithAquatism.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Defender);
    combatWithAquatism.Troops.SpawnTroop(P(4, 3), 2, 0, TroopType.Swordsman);
    combatWithAquatism.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var resultWith = combatWithAquatism.Attack(2, P(4, 3), P(3, 3));
    resultWith.Result.ShouldBe(GameActionResult.Ok);
    var damageWith = combatWithAquatism.Troops[TroopType.Defender].MaxHp - resultWith.DefenderHp;

    damageWith.ShouldBeLessThan(damageWithout);

    // Level 5 Super Unit spawns Crab; moving Crab sets Flooded on land under it.
    game.Cities.ModifyCity(p1CapId, (ref CityData c) => {
      c.Level = 5;
      c.PendingRewardLevel = 5;
    });
    game.ChooseCityReward(1, p1Cap, 0u).ShouldBe(GameActionResult.Ok);
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Crab);

    game.Grid.ModifyTile(P(4, 5), (ref Tile t) => t.Kind = TileKind.Field);
    game.SetOverlay(P(4, 5), TileOverlay.None);
    game.Troops.SpawnTroop(P(3, 5), 1, 0, TroopType.Crab);
    game.MoveTroop(1, P(3, 5), P(4, 5)).ShouldBe(GameActionResult.Ok);
    game.GetOverlay(P(4, 5)).ShouldBe(TileOverlay.Flooded);

    // Tridention trains with tridentions tech, attacks at range 2, and has Persist & Amphibious.
    var tridentCityPos = P(5, 5);
    RegisterOwnedCity(game, tridentCityPos, ownerId: 1, level: 2);
    game[1]!.Stars = 20;
    game.TrainTroop(1, tridentCityPos, TroopType.Tridention).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("tridentions").ShouldBeTrue();
    game.TrainTroop(1, tridentCityPos, TroopType.Tridention).ShouldBe(GameActionResult.Ok);
    game.Troops[tridentCityPos].Type.ShouldBe(TroopType.Tridention);

    var tridentDef = game.Troops[TroopType.Tridention];
    tridentDef.Range.ShouldBe(2u);
    tridentDef.Skills.ShouldContain(Skill.Persist);
    tridentDef.Skills.ShouldContain(Skill.Amphibious);

    game.Troops.SpawnTroop(P(5, 3), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(5, 3), (ref TroopData d) => d.Hp = 1);
    game.Troops.SpawnTroop(P(7, 5), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(tridentCityPos, (ref TroopData d) => {
      d.Moved = false;
      d.Attacked = false;
    });

    var firstShot = game.Attack(1, tridentCityPos, P(5, 3));
    firstShot.Result.ShouldBe(GameActionResult.Ok);
    firstShot.DefenderKilled.ShouldBeTrue();
    game.Troops[tridentCityPos].Attacked.ShouldBeFalse();

    var secondShot = game.Attack(1, tridentCityPos, P(7, 5));
    secondShot.Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestCymantiAlgaeFungiPoisonAndBoost() {
    var game = NewCustomGame([
      new(TribeType.Cymanti, 1),
      new(TribeType.Imperius, 2),
      new(TribeType.Cymanti, 3),
    ]);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Shaman);
    game[1]!.TechTree.HasResearched("fungi").ShouldBeTrue();

    // Building Algae costs 5★, sets TileOverlay.Algae, lets Cymanti cross & connect cities, stops non-Cymanti.
    var p1City2Pos = P(5, 1);
    var p1City2Id = RegisterOwnedCity(game, p1City2Pos, ownerId: 1, level: 1);
    foreach (var algaePos in (Vector2I[])[P(2, 1), P(3, 1), P(4, 1)]) {
      game.Grid.ModifyTile(algaePos, (ref Tile t) => {
        t.Kind = TileKind.Water;
        t.Owner = 1;
        t.City = (int)(algaePos.X <= 2 ? p1CapId : p1City2Id);
      });
    }
    game[1]!.Stars = 20;
    game[1]!.TechTree.Research(TechIds.FISHING);
    game.Build(1, P(2, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(15);
    game.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.Algae);
    game.Build(1, P(3, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(4, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[p1City2Id].Connected.ShouldBeTrue();
    game.Cities[p1CapId].Level.ShouldBe(2);

    // Cymanti Rider moves straight across Algae without stopping; Imperius Rider stops on Algae.
    foreach (var pos in (Vector2I[])[P(1, 3), P(2, 3), P(3, 3)]) {
      game.Grid.ModifyTile(pos, (ref Tile t) => t.Kind = pos.X == 2 ? TileKind.Water : TileKind.Field);
    }
    game.SetOverlay(P(2, 3), TileOverlay.Algae);
    game.Troops.SpawnTroop(P(1, 3), 1, 0, TroopType.Rider);
    game.ReachableTiles(1, P(1, 3)).ShouldContain(P(3, 3));

    game.Troops.SpawnTroop(P(1, 4), 2, 0, TroopType.Rider);
    game.Grid.ModifyTile(P(2, 4), (ref Tile t) => t.Kind = TileKind.Water);
    game.SetOverlay(P(2, 4), TileOverlay.Algae);
    game.Grid.ModifyTile(P(3, 4), (ref Tile t) => t.Kind = TileKind.Field);
    var enemyReach = game.ReachableTiles(2, P(1, 4));
    enemyReach.ShouldContain(P(2, 4));
    enemyReach.ShouldNotContain(P(3, 4));

    // Building Fungi on Spores costs 5★, grants population, clears Spores.
    var fungiPos = P(0, 2);
    game.Grid.ModifyTile(fungiPos, (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 1;
      t.City = (int)p1CapId;
    });
    game.SetOverlay(fungiPos, TileOverlay.Spores);
    var starsBeforeFungi = game[1]!.Stars;
    var popBeforeFungi = game.Cities[p1CapId].Level + game.Cities[p1CapId].Population;
    game.Build(1, fungiPos, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(starsBeforeFungi - 5);
    game.GetOverlay(fungiPos).ShouldBe(TileOverlay.None);
    (game.Cities[p1CapId].Level + game.Cities[p1CapId].Population).ShouldBeGreaterThan(popBeforeFungi);

    // Non-Cymanti enemy stepping on Fungi becomes Poisoned; another Cymanti player is immune.
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Troops.SpawnTroop(P(0, 3), 2, 0, TroopType.Warrior);
    game.MoveTroop(2, P(0, 3), fungiPos).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(fungiPos).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();

    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.Troops.DeleteTroop(fungiPos);
    game.Troops.SpawnTroop(P(0, 3), 3, 0, TroopType.Warrior);
    game.MoveTroop(3, P(0, 3), fungiPos).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(fungiPos).HasFlag(TroopStatusFlags.Poisoned).ShouldBeFalse();
    game.EndTurn(3).Result.ShouldBe(GameActionResult.Ok);

    // Poison halves whatever defense bonus there is, walls included.
    var wallGame = NewCustomGame([
      new(TribeType.Cymanti, 1),
      new(TribeType.Imperius, 2),
    ]);
    var p2Cap = CapitalPos(wallGame, 2);
    var p2CapId = wallGame.CityIdsOf(2).Single();
    wallGame.Cities.ModifyCity(p2CapId, (ref CityData c) => c.Wall = true);
    wallGame.Troops.DeleteTroop(p2Cap);
    wallGame.Troops.SpawnTroop(p2Cap, 2, p2CapId, TroopType.Defender);
    wallGame.Troops.SpawnTroop(P(5, 1), 1, 0, TroopType.Swordsman);
    var normalAttack = wallGame.Attack(1, P(5, 1), p2Cap);
    normalAttack.Result.ShouldBe(GameActionResult.Ok);
    var normalDamage = wallGame.Troops[TroopType.Defender].MaxHp - normalAttack.DefenderHp;

    wallGame.Troops.ModifyTroop(p2Cap, (ref TroopData d) => d.Hp = wallGame.Troops[TroopType.Defender].MaxHp);
    wallGame.Troops.ModifyTroop(P(5, 1), (ref TroopData d) => {
      d.Hp = wallGame.Troops[TroopType.Swordsman].MaxHp;
      d.Moved = false;
      d.Attacked = false;
    });
    wallGame.SetTroopStatus(p2Cap, TroopStatusFlags.Poisoned);
    var poisonedAttack = wallGame.Attack(1, P(5, 1), p2Cap);
    poisonedAttack.Result.ShouldBe(GameActionResult.Ok);
    var poisonedDamage = wallGame.Troops[TroopType.Defender].MaxHp - poisonedAttack.DefenderHp;
    poisonedDamage.ShouldBeGreaterThan(normalDamage);

    // A night's rest gets rid of the poison first, and only the next one closes the wounds.
    var healGame = NewCustomGame([
      new(TribeType.Cymanti, 1),
      new(TribeType.Imperius, 2),
    ]);
    healGame.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);
    healGame.Troops.ModifyTroop(P(4, 4), (ref TroopData d) => d.Hp = 5);
    healGame.SetTroopStatus(P(4, 4), TroopStatusFlags.Poisoned);
    NextRound(healGame);
    healGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeFalse();
    healGame.Troops[P(4, 4)].Hp.ShouldBe(5u);
    NextRound(healGame);
    healGame.Troops[P(4, 4)].Hp.ShouldBe(7u);

    // Swarm: the shaman spends its turn to give its neighbors +1 movement and +0.5 attack.
    var boostGame = NewCustomGame([
      new(TribeType.Cymanti, 1),
      new(TribeType.Imperius, 2),
    ]);
    boostGame.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Shaman);
    boostGame.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Warrior);
    boostGame.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Defender);
    boostGame.Troops.SpawnTroop(P(4, 6), 1, 0, TroopType.Warrior);
    boostGame.Troops.SpawnTroop(P(5, 6), 2, 0, TroopType.Defender);
    NextRound(boostGame);
    boostGame.GetTroopStatus(P(4, 4)).ShouldBe(TroopStatusFlags.None);
    boostGame.PerformTileAction(1, P(3, 4), TileActionKind.Swarm).ShouldBe(GameActionResult.Ok);
    boostGame.PerformTileAction(1, P(3, 4), TileActionKind.Swarm).ShouldBe(GameActionResult.NothingToDo);
    boostGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Boosted).ShouldBeTrue();
    boostGame.GetTroopStatus(P(4, 6)).HasFlag(TroopStatusFlags.Boosted).ShouldBeFalse();
    boostGame.ReachableTiles(1, P(4, 4)).ShouldContain(P(4, 2));
    boostGame.ReachableTiles(1, P(4, 6)).ShouldNotContain(P(2, 6));

    var boostedAtk = boostGame.Attack(1, P(4, 4), P(5, 4));
    var normalAtk = boostGame.Attack(1, P(4, 6), P(5, 6));
    (boostedAtk.Result, normalAtk.Result).ShouldBe((GameActionResult.Ok, GameActionResult.Ok));
    (boostGame.Troops[TroopType.Defender].MaxHp - boostedAtk.DefenderHp)
      .ShouldBeGreaterThan(boostGame.Troops[TroopType.Defender].MaxHp - normalAtk.DefenderHp);

    // It lasts until somebody attacks the unit, no matter how many turns go by.
    NextRound(boostGame);
    boostGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Boosted).ShouldBeTrue();
    boostGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    boostGame.Attack(2, P(5, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    boostGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Boosted).ShouldBeFalse();
  }

  [Fact]
  public void TestCymantiCentipedeEatChainPromotionAndExplode() {
    var game = NewCustomGame([
      new(TribeType.Cymanti, 1),
      new(TribeType.Imperius, 2),
    ]);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game.Cities.ModifyCity(p1CapId, (ref CityData c) => {
      c.Level = 5;
      c.PendingRewardLevel = 5;
    });
    game.ChooseCityReward(1, p1Cap, 0u).ShouldBe(GameActionResult.Ok);
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Centipede);

    // Centipede kills 1st enemy -> spawns Segment behind it; moving pulls Segment along.
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Centipede);
    game.Troops.SpawnTroop(P(3, 4), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(3, 4), (ref TroopData d) => d.Hp = 1);

    var eat1 = game.Attack(1, P(2, 4), P(3, 4));
    eat1.Result.ShouldBe(GameActionResult.Ok);
    eat1.DefenderKilled.ShouldBeTrue();
    eat1.AttackerPosition.ShouldBe(P(3, 4));
    game.Troops[P(2, 4)].Type.ShouldBe(TroopType.Segment);
    game.GetCentipedeSegments(P(3, 4)).ShouldBe([P(2, 4)]);

    NextRound(game);
    game.MoveTroop(1, P(3, 4), P(4, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(3, 4)].Type.ShouldBe(TroopType.Segment);
    game.Troops[P(2, 4)].IsValid().ShouldBeFalse();
    game.GetCentipedeSegments(P(4, 4)).ShouldBe([P(3, 4)]);

    // Killing 2nd enemy grows chain to 2 segments.
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(5, 4), (ref TroopData d) => d.Hp = 1);
    var eat2 = game.Attack(1, P(4, 4), P(5, 4));
    eat2.Result.ShouldBe(GameActionResult.Ok);
    eat2.DefenderKilled.ShouldBeTrue();
    game.GetCentipedeSegments(P(5, 4)).ShouldBe([P(4, 4), P(3, 4)]);
    game.Troops[P(4, 4)].Type.ShouldBe(TroopType.Segment);
    game.Troops[P(3, 4)].Type.ShouldBe(TroopType.Segment);

    // When Head dies, 1st Segment promotes to Centipede (20 HP) and keeps remaining tail Segment.
    game.Troops.SpawnTroop(P(5, 5), 2, 0, TroopType.Giant);
    game.Troops.ModifyTroop(P(5, 4), (ref TroopData d) => d.Hp = 1);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var killHead = game.Attack(2, P(5, 5), P(5, 4));
    killHead.Result.ShouldBe(GameActionResult.Ok);
    killHead.DefenderKilled.ShouldBeTrue();

    var promoted = game.Troops[P(4, 4)];
    promoted.IsValid().ShouldBeTrue();
    promoted.Type.ShouldBe(TroopType.Centipede);
    promoted.Hp.ShouldBe(20u);
    game.GetCentipedeSegments(P(4, 4)).ShouldBe([P(3, 4)]);

    // Explode on Boomchi (water) deletes self, deals 50% AoE melee damage + Poisoned, leaves Algae.
    var explodeGame = NewCustomGame([
      new(TribeType.Cymanti, 1),
      new(TribeType.Imperius, 2),
    ]);
    explodeGame.Grid.ModifyTile(P(3, 4), (ref Tile t) => t.Kind = TileKind.Water);
    explodeGame.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Boomchi);
    explodeGame.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Defender);
    var boomchiDef = explodeGame.Troops[TroopType.Boomchi];
    var defenderDef = explodeGame.Troops[TroopType.Defender];
    var expectedExplodeDmg = DamageCalculator.ComputeSplashDamage(boomchiDef.Attack, boomchiDef.MaxHp, boomchiDef.MaxHp,
      defenderDef.Defense, defenderDef.MaxHp, defenderDef.MaxHp);
    explodeGame.Attack(1, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.CannotAttack);

    explodeGame.PerformTileAction(1, P(3, 4), TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    explodeGame.Troops[P(3, 4)].IsValid().ShouldBeFalse();
    explodeGame.GetOverlay(P(3, 4)).ShouldBe(TileOverlay.Algae);
    explodeGame.Troops[P(4, 4)].Hp.ShouldBe(defenderDef.MaxHp - expectedExplodeDmg);
    explodeGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();

    // Explode on Doomux and Segment on land leaves Spores.
    explodeGame.Grid.ModifyTile(P(2, 6), (ref Tile t) => t.Kind = TileKind.Field);
    explodeGame.Troops.SpawnTroop(P(2, 6), 1, 0, TroopType.Doomux);
    explodeGame.PerformTileAction(1, P(2, 6), TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    explodeGame.Troops[P(2, 6)].IsValid().ShouldBeFalse();
    explodeGame.GetOverlay(P(2, 6)).ShouldBe(TileOverlay.Spores);

    explodeGame.Grid.ModifyTile(P(5, 6), (ref Tile t) => t.Kind = TileKind.Field);
    explodeGame.Troops.SpawnTroop(P(5, 6), 1, 0, TroopType.Segment);
    explodeGame.PerformTileAction(1, P(5, 6), TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    explodeGame.Troops[P(5, 6)].IsValid().ShouldBeFalse();
    explodeGame.GetOverlay(P(5, 6)).ShouldBe(TileOverlay.Spores);
  }

  [Fact]
  public void TestCrazyBotCapitalIncomeAndWaveFourSnapshotPersistence() {
    var game = NewCustomGame([
      new(TribeType.Imperius, 1, BotDifficulty: 0),
      new(TribeType.Imperius, 2, BotDifficulty: 3),
      new(TribeType.Imperius, 3, BotDifficulty: 4),
    ]);

    var cap1Income = game.Income(1);
    var cap2Income = game.Income(2);
    var cap3Income = game.Income(3);
    cap2Income.ShouldBe(cap1Income);
    cap3Income.ShouldBe(cap1Income + 2);

    // Capturing the Crazy bot's capital removes the +2★ bonus (while bot stays alive via a second city).
    RegisterOwnedCity(game, P(5, 6), ownerId: 3, level: 1);
    var botCap = CapitalPos(game, 3);
    var botCapStarsBefore = game.Cities[game.CityIdsOf(3).First(id => game.Cities[id].Capital)].Stars;
    var incomeWithCap = game.Income(3);
    game.Troops.DeleteTroop(botCap);
    game.Troops.SpawnTroop(botCap, 1, 0, TroopType.Warrior);
    // An enemy on the city already cuts it off.
    game.Income(3).ShouldBe(incomeWithCap - botCapStarsBefore);
    game.Capture(1, botCap).Result.ShouldBe(GameActionResult.Ok);
    game.Income(3).ShouldBe(incomeWithCap - botCapStarsBefore - 2);
    game[3]!.Alive.ShouldBeTrue();

    // Populate Wave 4 state for full snapshot round-trip persistence.
    var persistGame = NewCustomGame([
      new(TribeType.Polaris, 1, BotDifficulty: 4),
      new(TribeType.Cymanti, 2, BotDifficulty: 3),
    ]);
    var p1CapId = persistGame.CityIdsOf(1).Single();
    var p2CapId = persistGame.CityIdsOf(2).Single();
    persistGame[1]!.TechTree.Research("ice_bank").ShouldBeTrue();
    persistGame[1]!.Stars = 50;

    persistGame.Grid.ModifyTile(P(2, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 1;
      t.City = (int)p1CapId;
    });
    persistGame.Build(1, P(2, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);

    persistGame.Grid.ModifyTile(P(2, 1), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Owner = 1;
      t.City = (int)p1CapId;
    });
    persistGame.SetOverlay(P(2, 1), TileOverlay.Ice);
    persistGame.Build(1, P(2, 1), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);

    persistGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    persistGame[2]!.TechTree.Research("fungi").ShouldBeTrue();
    persistGame[2]!.Stars = 50;
    persistGame.Grid.ModifyTile(P(5, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 2;
      t.City = (int)p2CapId;
    });
    persistGame.SetOverlay(P(5, 2), TileOverlay.Spores);
    persistGame.Build(2, P(5, 2), BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);

    persistGame.SetOverlay(P(3, 5), TileOverlay.Flooded);
    persistGame.SetOverlay(P(4, 5), TileOverlay.Algae);
    persistGame.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.Centipede);
    persistGame.Troops.SpawnTroop(P(4, 3), 1, 0, TroopType.Warrior);
    persistGame.Troops.ModifyTroop(P(4, 3), (ref TroopData d) => d.Hp = 1);
    persistGame.Attack(2, P(3, 3), P(4, 3)).Result.ShouldBe(GameActionResult.Ok);
    persistGame.SetTroopStatus(P(4, 3), TroopStatusFlags.Boosted | TroopStatusFlags.Poisoned);

    var snapshot = persistGame.ToSnapshot();
    var iceBankIdx = persistGame.Grid.GridPositionToIndex(P(2, 2));
    snapshot.BuiltTurns.ShouldNotBeNull()[iceBankIdx].ShouldBe(1u);
    snapshot.CentipedeChains.ShouldNotBeNull();
    snapshot.TileOverlays.ShouldNotBeNull();
    snapshot.TroopStatuses.ShouldNotBeNull();

    var restored = RestoreFromSnapshot(snapshot);
    restored[1]!.BotDifficulty.ShouldBe((byte)4);
    restored[2]!.BotDifficulty.ShouldBe((byte)3);
    restored.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.Ice);
    restored.GetOverlay(P(3, 5)).ShouldBe(TileOverlay.Flooded);
    restored.GetOverlay(P(4, 5)).ShouldBe(TileOverlay.Algae);
    restored.GetTroopStatus(P(4, 3)).ShouldBe(TroopStatusFlags.Boosted | TroopStatusFlags.Poisoned);
    restored.GetCentipedeSegments(P(4, 3)).ShouldBe([P(3, 3)]);

    // Ice banks and fungi still do their job.
    var restoredIncomeBeforeIce = restored.Income(1);
    for (var x = 0; x < 5; x++) restored.SetOverlay(P(x, 7), TileOverlay.Ice);
    restored.Income(1).ShouldBe(restoredIncomeBeforeIce + 2);
    restored.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    restored.Grid.ModifyTile(P(1, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 1;
      t.City = (int)p1CapId;
    });
    restored.Build(1, P(1, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    restored.Troops.SpawnTroop(P(5, 3), 1, 0, TroopType.Warrior);
    restored.MoveTroop(1, P(5, 3), P(5, 2)).ShouldBe(GameActionResult.Ok);
    restored.GetTroopStatus(P(5, 2)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();

    // Verify legacy snapshot with null Wave 4 fields restores cleanly with defaults.
    var legacySnapshot = new GameSnapshot {
      Version = snapshot.Version,
      GridSize = snapshot.GridSize,
      Tiles = snapshot.Tiles,
      Troops = snapshot.Troops,
      CityIndexes = snapshot.CityIndexes,
      Players = snapshot.Players,
      MaxTurns = snapshot.MaxTurns,
      Turn = snapshot.Turn,
      CurrentPlayer = snapshot.CurrentPlayer,
      Started = snapshot.Started,
      Over = snapshot.Over,
      Winner = snapshot.Winner,
      CarriedTypes = snapshot.CarriedTypes,
      PendingRewards = snapshot.PendingRewards,
      Mode = snapshot.Mode,
      MapType = snapshot.MapType,
      GloryScoreTarget = snapshot.GloryScoreTarget,
      MapSeed = snapshot.MapSeed,
      TribeDraftMode = snapshot.TribeDraftMode,
      FogEnabled = snapshot.FogEnabled,
      AllowSpectators = snapshot.AllowSpectators,
      SpectatorDelay = snapshot.SpectatorDelay,
      DiplomacyPairs = snapshot.DiplomacyPairs,
      Embassies = snapshot.Embassies,
      AttackLocks = snapshot.AttackLocks,
      TileOverlays = null,
      TroopStatuses = null,
      CentipedeChains = null,
    };

    var legacyRestored = RestoreFromSnapshot(legacySnapshot);
    legacyRestored.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.None);
    legacyRestored.GetTroopStatus(P(4, 3)).ShouldBe(TroopStatusFlags.None);
    legacyRestored.GetCentipedeSegments(P(4, 3)).ShouldBeEmpty();
  }
}
