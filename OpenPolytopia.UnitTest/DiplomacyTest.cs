namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;
using static GameTestFixture;

/// <summary>Embassies, treaties, and what comes of breaking them.</summary>
public class DiplomacyTest {
  [Fact]
  public void TestEveryEmbassyMakesTheNextOneDearer() {
    var game = NewStartedGame(4);
    foreach (var id in new[] { 1, 2 }) {
      game[id]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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

    game[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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
    game[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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

    Found(game, P(4, 6), owner: 1, level: 1);
    Found(game, P(6, 5), owner: 2, level: 1);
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
    game[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
    game[2]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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

    Found(game, P(6, 5), owner: 2, level: 1);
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
    trappedGame[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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
    hostileGame[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
    hostileGame[2]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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
  public void TestTreatiesAndTeamsSurviveARestart() {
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

    var game = Field.WithCapitals(4).Seat(players, settings);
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
    game[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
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
    var restored = Field.Reopen(snapshot);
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

    // Older matches know nothing about treaties, and nobody can break one in there.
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

    var legacyRestored = Field.Reopen(legacySnapshot);
    legacyRestored.Settings.FogEnabled.ShouldBeTrue();
    legacyRestored.Settings.AllowSpectators.ShouldBeTrue();
    legacyRestored.GetDiplomacyState(1, 3).ShouldBe(DiplomacyState.Neutral);
    legacyRestored.EmbassiesOf(1).ShouldBeEmpty();
    legacyRestored.AttackLockedTargetsOf(1).ShouldBeEmpty();
  }
}
