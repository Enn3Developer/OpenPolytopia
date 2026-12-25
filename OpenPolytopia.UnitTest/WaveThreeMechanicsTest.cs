namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

public class WaveThreeMechanicsTest {
  private static void NextRound(Game game) {
    game.EndTurn(1);
    game.EndTurn(2);
  }

  private static Game NewTeamGame(GameSettings? settings = null) {
    var p = BuildPieces(4);
    IReadOnlyList<Player> players = [
      new(TribeType.Imperius, 1, TeamId: 1),
      new(TribeType.Imperius, 2, TeamId: 1),
      new(TribeType.Imperius, 3, TeamId: 2),
      new(TribeType.Imperius, 4, TeamId: 2),
    ];
    var game = new Game(p.Grid, p.Cities, p.Troops, p.Tribes, p.Buildings, p.TechTree, players, settings);
    game.Start();
    return game;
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
    return cityId;
  }

  [Fact]
  public void TestEveryEmbassyMakesTheNextOneDearer() {
    var game = NewStartedGame(4);
    foreach (var id in new[] { 1, 2 }) {
      game[id]!.TechTree.Research("diplomacy").ShouldBeTrue();
      foreach (var other in new[] { 1, 2, 3, 4 }.Where(other => other != id)) game[id]!.MetPlayers.Add(other);
    }
    game[1]!.Stars = 4 + 6 + 7;
    foreach (var (other, left) in new[] { (2, 6 + 7), (3, 7) }) {
      game.PerformDiplomacyAction(1, other, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
      game[1]!.Stars.ShouldBe(left);
    }
    game.PerformDiplomacyAction(1, 4, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.NotEnoughStars);
    game[1]!.Stars++;
    game.PerformDiplomacyAction(1, 4, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(0);
    // Everybody pays for their own: the ones that others have don't count.
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game[2]!.Stars = 4;
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    game[2]!.Stars.ShouldBe(0);
  }

  [Fact]
  public void TestDiplomacyEmbassyIncomeAndCapitalReveal() {
    var game = NewStartedGame(2, explored: false);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.TechLocked);

    game[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.DiplomacyBlocked);

    game[1]!.MetPlayers.Add(2);
    game[2]!.MetPlayers.Add(1);
    game[1]!.Stars = 3;
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.NotEnoughStars);

    var p2Cap = CapitalPos(game, 2);
    game[1]!.ExploredTiles.ShouldNotContain(game.Grid.GridPositionToIndex(p2Cap));

    var baseIncome1 = game.Income(1);
    var baseIncome2 = game.Income(2);
    game[1]!.Stars = 10;

    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(6);
    game.HasEmbassy(1, 2).ShouldBeTrue();
    game.HasEmbassy(2, 1).ShouldBeFalse();
    game.EmbassiesOf(1).ShouldBe([2u]);
    game.EmbassiesOf(2).ShouldBeEmpty();

    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var pos = p2Cap + P(dx, dy);
        game[1]!.ExploredTiles.ShouldContain(game.Grid.GridPositionToIndex(pos));
      }
    }

    game.DiplomacyIncome(1).ShouldBe(2);
    game.DiplomacyIncome(2).ShouldBe(2);
    game.Income(1).ShouldBe(baseIncome1 + 2);
    game.Income(2).ShouldBe(baseIncome2 + 2);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.DiplomacyBlocked);

    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);

    game.DiplomacyIncome(1).ShouldBe(6);
    game.DiplomacyIncome(2).ShouldBe(6);
    game.Income(1).ShouldBe(baseIncome1 + 6);
    game.Income(2).ShouldBe(baseIncome2 + 6);

    var p1StarsBefore = game[1]!.Stars;
    var p2StarsBefore = game[2]!.Stars;
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(p1StarsBefore + baseIncome1 + 6);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game[2]!.Stars.ShouldBe(p2StarsBefore + baseIncome2 + 6);
  }

  [Fact]
  public void TestDiplomacyPeaceLifecycleExpirationAndDecline() {
    var game = NewStartedGame(2);
    game[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    game[1]!.MetPlayers.Add(2);
    game[2]!.MetPlayers.Add(1);

    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.PeacePending);
    game.PendingPeaceFromOf(2).ShouldBe([1u]);
    game.PendingPeaceFromOf(1).ShouldBeEmpty();

    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.DeclinePeace).ShouldBe(GameActionResult.Ok);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.Neutral);
    game.PendingPeaceFromOf(2).ShouldBeEmpty();

    // Advance to turn 2, re-offer peace, and verify it expires after two full rounds (turn 4).
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.Turn.ShouldBe(2u);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.PeacePending);

    NextRound(game);
    game.Turn.ShouldBe(3u);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.PeacePending);

    NextRound(game);
    game.Turn.ShouldBe(4u);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.Neutral);
    game.PendingPeaceFromOf(2).ShouldBeEmpty();

    // Accept peace and confirm attack, capture, and allied transit rules.
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);

    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.Peace);
    game.PeaceAlliesOf(1).ShouldBe([2u]);
    game.PeaceAlliesOf(2).ShouldBe([1u]);
    game.AreAllies(1, 2).ShouldBeTrue();
    game.AreAllies(2, 1).ShouldBeTrue();

    RegisterOwnedCity(game, P(4, 6), ownerId: 1, level: 1);
    RegisterOwnedCity(game, P(6, 5), ownerId: 2, level: 1);
    game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(4, 6), 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(6, 5), 1, 0, TroopType.Warrior);

    game.Attack(2, P(4, 4), P(3, 4)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);
    game.Capture(2, P(4, 6)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);

    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.Attack(1, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);
    game.Capture(1, P(6, 5)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);

    foreach (var roadPos in new[] { P(0, 3), P(1, 3), P(2, 3) }) {
      game.Grid.ModifyTile(roadPos, (ref Tile t) => {
        t.Kind = TileKind.Field;
        t.Roads = true;
        t.Owner = 2;
      });
    }
    game.Grid.ModifyTile(P(0, 4), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 2;
    });

    game.Troops.SpawnTroop(P(0, 3), 1, 0, TroopType.Warrior);
    var reachable = game.ReachableTiles(1, P(0, 3));
    reachable.ShouldContain(P(2, 3));
    // However good a friend is, a landlubber stays ashore.
    reachable.ShouldNotContain(P(0, 4));
    Teach(game, 1, TechIds.FISHING);
    game.ReachableTiles(1, P(0, 3)).ShouldContain(P(0, 4));
    game.MoveTroop(1, P(0, 3), P(0, 4)).ShouldBe(GameActionResult.Ok);
    game.CarriedTypeAt(P(0, 4)).ShouldBe(TroopType.Warrior);
  }

  [Fact]
  public void TestDiplomacyBreakPeaceAntiBackstabEvictionAndCooldown() {
    var game = NewStartedGame(2);
    game[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    game[2]!.TechTree.Research("diplomacy").ShouldBeTrue();
    game[1]!.MetPlayers.Add(2);
    game[2]!.MetPlayers.Add(1);
    game[1]!.Stars = 20;
    game[2]!.Stars = 20;

    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);

    game.Turn.ShouldBe(2u);
    game.HasEmbassy(1, 2).ShouldBeTrue();
    game.HasEmbassy(2, 1).ShouldBeTrue();

    // Force deterministic eviction from P(5, 1) (owned by 2) to P(4, 1) (neutral).
    game.Grid.ModifyTile(P(4, 0), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Grid.ModifyTile(P(4, 2), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(P(5, 1), 1, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(5, 1), (ref TroopData t) => {
      t.Moved = false;
      t.Attacked = true;
    });

    RegisterOwnedCity(game, P(6, 5), ownerId: 2, level: 1);
    game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);

    game.PerformDiplomacyAction(1, 2, DiplomacyAction.BreakPeace).ShouldBe(GameActionResult.Ok);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.War);
    game.HasEmbassy(1, 2).ShouldBeFalse();
    game.HasEmbassy(2, 1).ShouldBeFalse();
    game.IsAttackLocked(1, 2).ShouldBeTrue();
    game.AttackLockedTargetsOf(1).ShouldBe([2u]);

    game.Troops[P(5, 1)].IsValid().ShouldBeFalse();
    var evicted = game.Troops[P(4, 1)];
    evicted.IsValid().ShouldBeTrue();
    (evicted.Player, evicted.Moved, evicted.Attacked).ShouldBe((1u, false, true));
    game.Grid[P(4, 1)].Owner.ShouldNotBe(2);

    // Spawn after BreakPeace so this unit tests the Capture attack-lock instead of being evicted first.
    game.Troops.SpawnTroop(P(6, 5), 1, 0, TroopType.Warrior);
    game.Attack(1, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);
    game.Capture(1, P(6, 5)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.DiplomacyBlocked);

    // Next turn clears anti-backstab lock, while peace cooldown remains active until turn 4.
    NextRound(game);
    game.Turn.ShouldBe(3u);
    game.IsAttackLocked(1, 2).ShouldBeFalse();
    game.AttackLockedTargetsOf(1).ShouldBeEmpty();
    game.Attack(1, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.DiplomacyBlocked);

    NextRound(game);
    game.Turn.ShouldBe(4u);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.PeacePending);

    // Trapped unit with no valid eviction tile anywhere on the board is killed on break peace.
    var trappedGame = NewStartedGame(2);
    trappedGame[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    trappedGame[1]!.MetPlayers.Add(2);
    trappedGame[2]!.MetPlayers.Add(1);
    trappedGame.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    trappedGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    trappedGame.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    trappedGame.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);

    for (var y = 0; y < (int)SIZE; y++) {
      for (var x = 0; x < (int)SIZE; x++) {
        var pos = P(x, y);
        if (trappedGame.Grid[pos].Owner != 2 && !trappedGame.Troops[pos].IsValid())
          trappedGame.Grid.ModifyTile(pos, (ref Tile t) => t.Kind = TileKind.Ocean);
      }
    }
    trappedGame.Troops.SpawnTroop(P(6, 2), 1, 0, TroopType.Warrior);
    trappedGame.PerformDiplomacyAction(1, 2, DiplomacyAction.BreakPeace).ShouldBe(GameActionResult.Ok);
    trappedGame.Troops[P(6, 2)].IsValid().ShouldBeFalse();

    // Hostile attack while neutral destroys embassies and transitions to war.
    var hostileGame = NewStartedGame(2);
    hostileGame[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    hostileGame[2]!.TechTree.Research("diplomacy").ShouldBeTrue();
    hostileGame[1]!.MetPlayers.Add(2);
    hostileGame[2]!.MetPlayers.Add(1);
    hostileGame[1]!.Stars = 10;
    hostileGame[2]!.Stars = 10;
    hostileGame.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    hostileGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    hostileGame.PerformDiplomacyAction(2, 1, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    hostileGame.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);

    hostileGame.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Warrior);
    hostileGame.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);
    hostileGame.Attack(1, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    hostileGame.GetDiplomacyState(1, 2).ShouldBe(DiplomacyState.War);
    hostileGame.HasEmbassy(1, 2).ShouldBeFalse();
    hostileGame.HasEmbassy(2, 1).ShouldBeFalse();
  }

  [Fact]
  public void TestCloakAndDinghyInfiltrationAndEmbarkRoundtrip() {
    var game = NewStartedGame(2);
    Teach(game, 1, TechIds.FISHING);
    game.Grid.ModifyTile(P(3, 3), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    game.Troops.SpawnTroop(P(2, 3), 1, 0, TroopType.Cloak);

    game.MoveTroop(1, P(2, 3), P(3, 3)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(3, 3)].Type.ShouldBe(TroopType.Dinghy);
    game.CarriedTypeAt(P(3, 3)).ShouldBe(TroopType.Cloak);

    NextRound(game);
    game.MoveTroop(1, P(3, 3), P(4, 3)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(4, 3)].Type.ShouldBe(TroopType.Cloak);
    game.CarriedTypeAt(P(4, 3)).ShouldBeNull();

    // Cloak infiltrates a level 3 enemy capital: takes what it earns in a turn, hurts whoever holds it, and spawns 3
    // Daggers clockwise from North.
    var p2Cap = CapitalPos(game, 2);
    var p2CapId = game.CityIdsOf(2).Single();
    game.Cities.ModifyCity(p2CapId, (ref CityData c) => c.Level = 3);
    game[2]!.Stars = 10;
    var p1StarsBefore = game[1]!.Stars;
    game.Troops.SpawnTroop(P(5, 1), 1, 0, TroopType.Cloak);

    var cloakAttack = game.Attack(1, P(5, 1), p2Cap);
    cloakAttack.Result.ShouldBe(GameActionResult.Ok);
    cloakAttack.AttackerKilled.ShouldBeTrue();
    game.Troops[P(5, 1)].IsValid().ShouldBeFalse();
    game[2]!.Stars.ShouldBe(6);
    game[1]!.Stars.ShouldBe(p1StarsBefore + 4);
    (game.Troops[p2Cap].Hp, cloakAttack.DefenderHp).ShouldBe((6u, 6u));
    // Slipping into a city doesn't disturb the peace.
    game[1]!.LastAttackTurn.ShouldBe(0u);

    foreach (var pos in new[] { P(6, 0), P(7, 0), P(7, 1) }) {
      var rebel = game.Troops[pos];
      (rebel.IsValid(), rebel.Type, rebel.Player, rebel.City, rebel.Moved, rebel.Attacked)
        .ShouldBe((true, TroopType.Dagger, 1u, 0u, true, false));
    }
    foreach (var pos in new[] { P(7, 2), P(6, 2), P(5, 2), P(5, 0) })
      game.Troops[pos].IsValid().ShouldBeFalse();

    // Dinghy infiltrates coastal level 4 enemy city: steals capped 2 stars, spawns Pirates then Daggers.
    var navalGame = NewStartedGame(2);
    var navCap = CapitalPos(navalGame, 2);
    var navCapId = navalGame.CityIdsOf(2).Single();
    navalGame.Cities.ModifyCity(navCapId, (ref CityData c) => c.Level = 4);
    navalGame[1]!.MetPlayers.Add(2);
    navalGame[2]!.MetPlayers.Add(1);
    navalGame[2]!.Stars = 2;
    var navP1StarsBefore = navalGame[1]!.Stars;

    navalGame.Grid.ModifyTile(P(6, 0), (ref Tile t) => t.Kind = TileKind.Water);
    navalGame.Grid.ModifyTile(P(7, 1), (ref Tile t) => t.Kind = TileKind.Water);
    navalGame.Grid.ModifyTile(P(5, 1), (ref Tile t) => t.Kind = TileKind.Ocean);
    navalGame.Troops.SpawnTroop(P(5, 1), 1, 0, TroopType.Dinghy);

    var dinghyAttack = navalGame.Attack(1, P(5, 1), navCap);
    dinghyAttack.Result.ShouldBe(GameActionResult.Ok);
    dinghyAttack.AttackerKilled.ShouldBeTrue();
    navalGame.Troops[P(5, 1)].IsValid().ShouldBeFalse();
    navalGame[2]!.Stars.ShouldBe(0);
    navalGame[1]!.Stars.ShouldBe(navP1StarsBefore + 2);

    foreach (var waterPos in new[] { P(6, 0), P(7, 1) }) {
      var pirate = navalGame.Troops[waterPos];
      (pirate.IsValid(), pirate.Type, pirate.Player, pirate.City, pirate.Moved, pirate.Attacked)
        .ShouldBe((true, TroopType.Pirate, 1u, 0u, true, false));
    }
    foreach (var landPos in new[] { P(7, 0), P(7, 2) }) {
      var dagger = navalGame.Troops[landPos];
      (dagger.IsValid(), dagger.Type, dagger.Player, dagger.City, dagger.Moved, dagger.Attacked)
        .ShouldBe((true, TroopType.Dagger, 1u, 0u, true, false));
    }

    // Infiltration target and diplomacy rejections.
    var checkGame = NewStartedGame(2);
    checkGame[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    checkGame[1]!.MetPlayers.Add(2);
    checkGame[2]!.MetPlayers.Add(1);
    checkGame.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Cloak);
    checkGame.Troops.SpawnTroop(P(2, 1), 1, 0, TroopType.Cloak);

    checkGame.Attack(1, P(3, 3), P(3, 4)).Result.ShouldBe(GameActionResult.NoTarget);
    checkGame.Attack(1, P(2, 1), CapitalPos(checkGame, 1)).Result.ShouldBe(GameActionResult.NotEnemy);

    RegisterOwnedCity(checkGame, P(3, 4), ownerId: 0, level: 0);
    checkGame.Attack(1, P(3, 3), P(3, 4)).Result.ShouldBe(GameActionResult.NotEnemy);

    RegisterOwnedCity(checkGame, P(4, 3), ownerId: 2, level: 2);
    checkGame.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    checkGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    checkGame.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    checkGame.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    checkGame.Attack(1, P(3, 3), P(4, 3)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);

    checkGame.PerformDiplomacyAction(1, 2, DiplomacyAction.BreakPeace).ShouldBe(GameActionResult.Ok);
    checkGame.Attack(1, P(3, 3), P(4, 3)).Result.ShouldBe(GameActionResult.DiplomacyBlocked);
  }

  [Fact]
  public void TestCreepMovementAndHideDefenseAndDetection() {
    var grid = new Grid(SIZE);
    for (var y = 0; y < (int)SIZE; y++) {
      for (var x = 0; x < (int)SIZE; x++)
        grid[P(x, y)] = new Tile(TileKind.Ocean);
    }

    // Forest + enemy ZOC corridor on row 1.
    grid[P(1, 1)] = new Tile(TileKind.Field);
    grid[P(2, 1)] = new Tile(TileKind.Forest);
    grid[P(3, 1)] = new Tile(TileKind.Field);
    grid[P(2, 2)] = new Tile(TileKind.Field);

    // Mountain corridor on row 5.
    grid[P(1, 5)] = new Tile(TileKind.Field);
    grid[P(2, 5)] = new Tile(TileKind.Mountain);
    grid[P(3, 5)] = new Tile(TileKind.Field);

    HashSet<Vector2I> ReachWith(Vector2I from, bool withEnemy, params Skill[] skills) {
      var troops = new TroopManager(SIZE);
      troops.RegisterTroop(TroopType.Warrior, new Troop {
        MaxHp = 10, Attack = 2, Defense = 2, Movement = 2, Range = 1, Skills = skills,
      });
      troops.SpawnTroop(from, 1, 0, TroopType.Warrior);
      // Without somebody in the way there would be a way around the trees.
      grid[P(2, 2)] = new Tile(withEnemy ? TileKind.Field : TileKind.Ocean);
      if (withEnemy) troops.SpawnTroop(P(2, 2), 2, 0, TroopType.Warrior);
      return new TroopMovement(troops, grid).ReachableTiles(from, new() { CanClimb = true });
    }

    // Trees stop everybody but the ones that creep, enemies nearby stop everybody but the ones that sneak.
    ReachWith(P(1, 1), withEnemy: false).ShouldNotContain(P(3, 1));
    ReachWith(P(1, 1), withEnemy: false, Skill.Creep).ShouldContain(P(3, 1));
    ReachWith(P(1, 1), withEnemy: true, Skill.Creep).ShouldNotContain(P(3, 1));
    ReachWith(P(1, 1), withEnemy: true, Skill.Creep, Skill.Sneak).ShouldContain(P(3, 1));
    ReachWith(P(1, 1), withEnemy: true, Skill.Creep, Skill.Hide).ShouldContain(P(3, 1));
    // Mountains stop everybody, except for who flies.
    ReachWith(P(1, 5), withEnemy: false).ShouldNotContain(P(3, 5));
    ReachWith(P(1, 5), withEnemy: false, Skill.Creep, Skill.Sneak).ShouldNotContain(P(3, 5));
    ReachWith(P(1, 5), withEnemy: false, Skill.Fly).ShouldContain(P(3, 5));

    // A cloak is made of cloth: it takes more damage than a mind bender does.
    var combatGame = NewStartedGame(2);
    combatGame.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Defender);
    combatGame.Troops.SpawnTroop(P(4, 3), 2, 0, TroopType.Cloak);
    combatGame.Troops.SpawnTroop(P(3, 5), 1, 0, TroopType.Defender);
    combatGame.Troops.SpawnTroop(P(4, 5), 2, 0, TroopType.MindBender);

    var vsHide = combatGame.Attack(1, P(3, 3), P(4, 3));
    var vsNormal = combatGame.Attack(1, P(3, 5), P(4, 5));
    vsHide.Result.ShouldBe(GameActionResult.Ok);
    vsNormal.Result.ShouldBe(GameActionResult.Ok);
    var hideDamage = combatGame.Troops[TroopType.Cloak].MaxHp - vsHide.DefenderHp;
    var normalDamage = combatGame.Troops[TroopType.MindBender].MaxHp - vsNormal.DefenderHp;
    hideDamage.ShouldBeGreaterThan(normalDamage);

    // Visibility and detection for Skill.Hide in a 2v2 team game.
    var detectGame = NewTeamGame();
    detectGame.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Cloak);
    detectGame.IsTroopHiddenFrom(3, P(4, 4)).ShouldBeTrue();
    detectGame.IsTroopHiddenFrom(4, P(4, 4)).ShouldBeTrue();
    detectGame.IsTroopHiddenFrom(1, P(4, 4)).ShouldBeFalse();
    detectGame.IsTroopHiddenFrom(2, P(4, 4)).ShouldBeFalse();
    detectGame.IsTroopHiddenFrom(3, CapitalPos(detectGame, 1)).ShouldBeFalse();

    detectGame.Troops.SpawnTroop(P(4, 2), 3, 0, TroopType.Warrior);
    detectGame.IsTroopHiddenFrom(3, P(4, 4)).ShouldBeTrue();

    detectGame.Troops.SpawnTroop(P(4, 3), 3, 0, TroopType.Warrior);
    detectGame.IsTroopHiddenFrom(3, P(4, 4)).ShouldBeFalse();
    detectGame.IsTroopHiddenFrom(4, P(4, 4)).ShouldBeFalse();

    detectGame.Troops.DeleteTroop(P(4, 3));
    detectGame.Troops.SpawnTroop(P(2, 4), 3, 0, TroopType.MindBender);
    detectGame.IsTroopHiddenFrom(3, P(4, 4)).ShouldBeFalse();
    detectGame.IsTroopHiddenFrom(4, P(4, 4)).ShouldBeFalse();
  }

  [Fact]
  public void TestTeamMatchesSharedFogHealingMovementAndVictory() {
    var game = NewTeamGame();
    game.AreTeammates(1, 2).ShouldBeTrue();
    game.AreTeammates(3, 4).ShouldBeTrue();
    game.AreTeammates(1, 3).ShouldBeFalse();
    game.AreTeammates(1, 1).ShouldBeFalse();
    game.AreAllies(1, 2).ShouldBeTrue();
    game.AreAllies(1, 3).ShouldBeFalse();

    game[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    game[1]!.Stars = 20;
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.DiplomacyBlocked);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.DiplomacyBlocked);

    var visible1 = game.GetVisibleTiles(1);
    var expectedUnion = new HashSet<uint>(game[1]!.ExploredTiles);
    expectedUnion.UnionWith(game[2]!.ExploredTiles);
    visible1.SetEquals(expectedUnion).ShouldBeTrue();
    visible1.ShouldContain(game.Grid.GridPositionToIndex(CapitalPos(game, 2)));
    visible1.ShouldNotContain(game.Grid.GridPositionToIndex(CapitalPos(game, 3)));
    visible1.ShouldNotContain(game.Grid.GridPositionToIndex(CapitalPos(game, 4)));

    // Shared allied roads and ports.
    ExploreAll(game);
    foreach (var roadPos in new[] { P(0, 3), P(1, 3), P(2, 3) }) {
      game.Grid.ModifyTile(roadPos, (ref Tile t) => {
        t.Kind = TileKind.Field;
        t.Roads = true;
        t.Owner = 2;
      });
    }
    game.Grid.ModifyTile(P(0, 4), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 2;
    });
    game.Troops.SpawnTroop(P(0, 3), 1, 0, TroopType.Warrior);
    Teach(game, 1, TechIds.FISHING);
    var roadReachable = game.ReachableTiles(1, P(0, 3));
    roadReachable.ShouldContain(P(2, 3));
    roadReachable.ShouldContain(P(0, 4));

    // Teammates ignore each other's ZOC inside a closed corridor.
    foreach (var block in new[] { P(3, 2), P(4, 2), P(5, 2), P(3, 4), P(5, 4) })
      game.Grid.ModifyTile(block, (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Rider);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);
    game.ReachableTiles(1, P(3, 3)).ShouldContain(P(5, 3));

    // An idle mind bender looks after teammates too.
    game.Troops.SpawnTroop(P(0, 0), 1, 0, TroopType.MindBender);
    game.Troops.SpawnTroop(P(0, 1), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(0, 1), (ref TroopData t) => {
      t.Hp = 3;
      t.Moved = true;
    });
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[P(0, 1)].Hp.ShouldBe(7u);
    // On the land of a teammate a unit rests as well as it does at home.
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[P(0, 1)].Hp.ShouldBe(10u);

    // Team Might victory ends as soon as Team 2 is eliminated.
    var might = NewTeamGame();
    might.Resign(3).GameOver.ShouldBeFalse();
    var endMight = might.Resign(4);
    (endMight.GameOver, might.Over).ShouldBe((true, true));
    (might.Winner is 1 or 2).ShouldBeTrue();

    // Team Glory victory scales target by team size (1000 * 2 = 2000).
    var glory = NewTeamGame(new GameSettings { Mode = GameMode.Glory, GloryScoreTarget = 1000 });
    GiveParks(glory, 1, 1);
    glory.EndTurn(1).GameOver.ShouldBeFalse();
    glory.EndTurn(2).GameOver.ShouldBeFalse();
    GiveParks(glory, 2, 5);
    var endGlory = glory.EndTurn(3);
    (endGlory.GameOver, glory.Over, glory.Winner).ShouldBe((true, true, 2));

    // Team Perfection victory sums alive teammates' scores (2 + 2 parks > 3).
    var perf = NewTeamGame(new GameSettings { Mode = GameMode.Perfection, MaxTurns = 1 });
    foreach (var (player, parks) in ((int, int)[])[(1, 2), (2, 2), (3, 3)]) GiveParks(perf, player, parks);
    perf.EndTurn(1).GameOver.ShouldBeFalse();
    perf.EndTurn(2).GameOver.ShouldBeFalse();
    perf.EndTurn(3).GameOver.ShouldBeFalse();
    var endPerf = perf.EndTurn(4);
    (endPerf.GameOver, perf.Over, perf.Winner).ShouldBe((true, true, 1));
  }

  [Fact]
  public void TestNoFogSettingAndDiplomacyTeamPersistenceRoundtrip() {
    var pieces = BuildPieces(4);
    IReadOnlyList<Player> players = [
      new(TribeType.Imperius, 1, TeamId: 1),
      new(TribeType.Imperius, 2, TeamId: 1),
      new(TribeType.Imperius, 3, TeamId: 2),
      new(TribeType.Imperius, 4, TeamId: 2),
    ];
    var settings = new GameSettings {
      Mode = GameMode.Glory,
      MapType = MapType.Archipelago,
      GloryScoreTarget = 1234,
      MapSeed = 98765,
      TribeDraftMode = 2,
      FogEnabled = false,
      AllowSpectators = false,
      SpectatorDelay = true,
    };

    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      players, settings);
    var startStars = game.Players.Select(p => p.Stars).ToArray();
    game.Start();

    var totalTiles = (int)(SIZE * SIZE);
    foreach (var player in game.Players)
      player.ExploredTiles.Count.ShouldBe(totalTiles);

    game[1]!.MetPlayers.ShouldBe([3, 4], ignoreOrder: true);
    game[2]!.MetPlayers.ShouldBe([3, 4], ignoreOrder: true);
    game[3]!.MetPlayers.ShouldBe([1, 2], ignoreOrder: true);
    game[4]!.MetPlayers.ShouldBe([1, 2], ignoreOrder: true);
    game[1]!.Stars.ShouldBe(startStars[0]);
    game[2]!.Stars.ShouldBe(startStars[1]);
    game[3]!.Stars.ShouldBe(startStars[2]);
    game[4]!.Stars.ShouldBe(startStars[3]);

    // Populate diplomacy states, peace offers, war broken turns, embassies, and attack locks.
    game[1]!.TechTree.Research("diplomacy").ShouldBeTrue();
    game[1]!.Stars = 30;
    game.PerformDiplomacyAction(1, 3, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(1, 3, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(1, 4, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(3).Result.ShouldBe(GameActionResult.Ok);
    game.PerformDiplomacyAction(4, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(4).Result.ShouldBe(GameActionResult.Ok);

    game.Turn.ShouldBe(2u);
    game.PerformDiplomacyAction(1, 4, DiplomacyAction.BreakPeace).ShouldBe(GameActionResult.Ok);

    var snapshot = game.ToSnapshot();
    var restored = RestoreFromSnapshot(snapshot);
    var rs = restored.Settings;
    (rs.Mode, rs.MapType, rs.GloryScoreTarget, rs.MapSeed, rs.TribeDraftMode, rs.FogEnabled, rs.AllowSpectators,
      rs.SpectatorDelay).ShouldBe((GameMode.Glory, MapType.Archipelago, 1234, 98765, (byte)2, false, false, true));

    restored.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2, (byte)2]);
    restored.GetDiplomacyState(1, 3).ShouldBe(DiplomacyState.PeacePending);
    restored.PendingPeaceFromOf(3).ShouldBe([1u]);
    restored.HasEmbassy(1, 3).ShouldBeTrue();
    restored.GetDiplomacyState(1, 4).ShouldBe(DiplomacyState.War);
    restored.IsAttackLocked(1, 4).ShouldBeTrue();
    restored.AttackLockedTargetsOf(1).ShouldBe([4u]);
    restored.PerformDiplomacyAction(1, 4, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.DiplomacyBlocked);

    var restoredSnapshot = restored.ToSnapshot();
    restoredSnapshot.DiplomacyPairs.ShouldNotBeNull();
    var pair13 = restoredSnapshot.DiplomacyPairs.Single(d => d.PlayerA == 1 && d.PlayerB == 3);
    (pair13.State, pair13.PeaceOffererId, pair13.PeaceOfferedTurn).ShouldBe((DiplomacyState.PeacePending, 1, 1u));
    var pair14 = restoredSnapshot.DiplomacyPairs.Single(d => d.PlayerA == 1 && d.PlayerB == 4);
    (pair14.State, pair14.WarBrokenTurn).ShouldBe((DiplomacyState.War, 2u));

    // Legacy snapshot with null Wave 3 fields restores cleanly with secure defaults.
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
      FogEnabled = null,
      AllowSpectators = null,
      SpectatorDelay = false,
      DiplomacyPairs = null,
      Embassies = null,
      AttackLocks = null,
    };

    var legacyRestored = RestoreFromSnapshot(legacySnapshot);
    legacyRestored.Settings.FogEnabled.ShouldBeTrue();
    legacyRestored.Settings.AllowSpectators.ShouldBeTrue();
    legacyRestored.GetDiplomacyState(1, 3).ShouldBe(DiplomacyState.Neutral);
    legacyRestored.EmbassiesOf(1).ShouldBeEmpty();
    legacyRestored.AttackLockedTargetsOf(1).ShouldBeEmpty();
  }
}
