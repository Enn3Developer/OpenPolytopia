namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Shouldly;
using static OpenPolytopia.GameTestFixture;

public class GamePersistenceTest {
  private static (TroopManager Troops, TribeManager Tribes, BuildingManager Buildings, TechTreeDefinition TechTree) NewContent(uint gridSize) {
    var troops = new TroopManager(gridSize);
    var tribes = new TribeManager();
    var buildings = new BuildingManager();
    troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());
    tribes.RegisterTribes(EmbeddedResources.LoadTribes().ShouldNotBeNull());
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings().ShouldNotBeNull());
    return (troops, tribes, buildings, TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree().ShouldNotBeNull()));
  }

  private static Game Roundtrip(Game game) => Restore(game.ToSnapshot());

  private static Game Restore(GameSnapshot s) {
    var (troops, tribes, buildings, tech) = NewContent(s.GridSize);
    return Game.Restore(s, troops, tribes, buildings, tech);
  }

  private static void ShouldMatch(GameSnapshot a, GameSnapshot e) {
    (a.Version, a.GridSize, a.MaxTurns, a.Turn, a.CurrentPlayer, a.Started, a.Over, a.Winner, a.Players.Count)
      .ShouldBe((e.Version, e.GridSize, e.MaxTurns, e.Turn, e.CurrentPlayer, e.Started, e.Over, e.Winner, e.Players.Count));
    a.Tiles.ShouldBe(e.Tiles);
    a.Troops.ShouldBe(e.Troops);
    a.CityIndexes.ShouldBe(e.CityIndexes);
    a.TroopNotes.ShouldBe(e.TroopNotes);
    a.BuiltTurns.ShouldBe(e.BuiltTurns);
    foreach (var (ap, ep) in a.Players.Zip(e.Players)) {
      (ap.Id, ap.Tribe, ap.Stars, ap.Score, ap.Alive).ShouldBe((ep.Id, ep.Tribe, ep.Stars, ep.Score, ep.Alive));
      (ap.Kills, ap.PeacefulTurns, ap.LastAttackTurn, ap.Lighthouses, ap.MonumentsReady, ap.MonumentsBuilt)
        .ShouldBe((ep.Kills, ep.PeacefulTurns, ep.LastAttackTurn, ep.Lighthouses, ep.MonumentsReady, ep.MonumentsBuilt));
      ap.ResearchedTechs.ShouldBe(ep.ResearchedTechs);
      ap.ExploredTiles.ShouldBe(ep.ExploredTiles);
      ap.MetPlayers.ShouldBe(ep.MetPlayers);
    }
  }

  private static Game PlayedGame() {
    var game = NewStartedGame(3);
    game.Players[0].Stars = 40;
    game.ResearchTech(1, "farming").ShouldBe(GameActionResult.Ok);
    game.Grid.ModifyTile(P(0, 0), (ref Tile t) => t.Modifier = (int)FieldTileModifier.Fruit);
    game.Build(1, P(0, 0), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    game.MoveTroop(1, P(1, 1), P(2, 2)).ShouldBe(GameActionResult.Ok);
    game.TrainTroop(1, P(1, 1), TroopType.Warrior).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Players[1].Stars = 25;
    game.MoveTroop(2, P(6, 1), P(5, 2)).ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(3).Result.ShouldBe(GameActionResult.Ok);
    return game;
  }

  [Fact]
  public void TestRoundtripPreservesNotStartedStartedBoardAndPlayers() {
    var notStarted = NewGame();
    var restoredNotStarted = Roundtrip(notStarted);
    (restoredNotStarted.Started, restoredNotStarted.Turn, restoredNotStarted.CurrentPlayer).ShouldBe((false, 0u, 0));
    ShouldMatch(restoredNotStarted.ToSnapshot(), notStarted.ToSnapshot());

    var game = PlayedGame();
    var snapshot = game.ToSnapshot();
    var restored = Roundtrip(game);
    restored.Grid.Size.ShouldBe(game.Grid.Size);
    for (var i = 0u; i < game.Grid.Size * game.Grid.Size; i++) {
      restored.Grid[i].Raw.ShouldBe(game.Grid[i].Raw, $"tile {i} differs");
      restored.Troops[i].Raw.ShouldBe(game.Troops[i].Raw, $"troop {i} differs");
    }
    restored.Players.Count.ShouldBe(game.Players.Count);
    foreach (var (a, e) in restored.Players.Zip(game.Players)) {
      (a.Id, a.Tribe, a.Stars, a.Alive, a.Score.ScoreValue, restored[e.Id])
        .ShouldBe((e.Id, e.Tribe, e.Stars, e.Alive, e.Score.ScoreValue, a));
    }
    ShouldMatch(restored.ToSnapshot(), snapshot);
  }

  [Fact]
  public void TestRoundtripPreservesCityInternalsTroopsAndTech() {
    var game = NewStartedGame(4);
    var cityId = game.CityIdsOf(1).Single();
    game.Cities.ModifyCity(cityId, (ref CityData c) => {
      c.Level = 5; c.Population = 3; c.Troops = 7; c.Parks = 2; c.Wall = true; c.Forge = true; c.Connected = true;
    });
    var village = game.Cities.RegisterCity(P(3, 3));
    game.Cities.ModifyCity(village, (ref CityData c) => c.Level = 2);

    var pos = P(3, 3);
    game.Troops.SpawnTroop(pos, 1, 1, TroopType.Rider);
    game.Troops.SetVeteran(pos);
    game.Troops.ModifyTroop(pos, (ref TroopData t) => { t.Hp = 12; t.Moved = true; t.Attacked = true; });
    game.Players[0].Stars = 100;
    game.ResearchTech(1, "riding").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "roads").ShouldBe(GameActionResult.Ok);
    var restored = Roundtrip(game);
    restored.Cities.Cities.ShouldBe(game.Cities.Cities);
    restored.Cities.Cities.Count.ShouldBe(5);
    for (var id = 1u; id <= 5; id++)
      (restored.Cities.GetIndex(id), restored.Cities[id].ToULong()).ShouldBe((game.Cities.GetIndex(id), game.Cities[id].ToULong()));
    var city = restored.Cities[cityId];
    (city.Owner, city.Level, city.Population, city.Troops, city.Parks, city.Wall, city.Forge, city.Capital, city.Connected, city.Stars)
      .ShouldBe((1, 5, 3, 7, 2, true, true, true, true, game.Cities[cityId].Stars));
    (restored.Cities[village].Level, restored.Cities[village].Owner).ShouldBe((2, 0));
    var t = restored.Troops[pos];
    (t.IsValid(), t.Type, t.Player, t.City, t.Hp, t.Veteran, t.Moved, t.Attacked, restored.MaxHpOf(t))
      .ShouldBe((true, TroopType.Rider, 1u, 1u, 12u, true, true, true, game.MaxHpOf(game.Troops[pos])));
    var t0 = restored.Players[0].TechTree;
    t0.ResearchedIds().ShouldBe(game.Players[0].TechTree.ResearchedIds());
    (t0.HasResearched("riding"), t0.HasResearched("roads"), t0.HasResearched("organization"), t0.HasResearched("climbing"))
      .ShouldBe((true, true, true, false));
    restored.Players[1].TechTree.ResearchedIds().ShouldBe(game.Players[1].TechTree.ResearchedIds());
    restored.Players[1].TechTree.HasResearched("riding").ShouldBeFalse();
  }

  [Fact]
  public void TestRoundtripPreservesScoreSettingsEliminationsAndDetachedSnapshot() {
    var game = NewStartedGame(3, new GameSettings { MaxTurns = 12 });
    game.Players[1].Score.AddScore(ScoreType.MonumentsBuilt);
    game.Players[1].Score.AddScore(ScoreType.LoseCity(2));
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var snapshot = game.ToSnapshot();
    game.Players[0].Stars = 999;
    game.Grid.ModifyTile(P(4, 4), (ref Tile t) => t.Kind = TileKind.Mountain);
    game.Troops.SpawnTroop(P(4, 4), 1, 1, TroopType.Warrior);
    game.Cities.RegisterCity(P(3, 3));

    var r = Restore(snapshot);
    (r.Settings.MaxTurns, r.Turn, r.CurrentPlayer, r.Started, r.Over, r.Winner, r.Players[1].Score.ScoreValue)
      .ShouldBe((12u, game.Turn, 2, true, false, 0, game.Players[1].Score.ScoreValue));
    (r.Players[0].Stars != 999, r.Grid[P(4, 4)].Kind, r.Troops[P(4, 4)].IsValid(), r.Cities.Cities.Count)
      .ShouldBe((true, TileKind.Field, false, 3));
    var fin = NewStartedGame(3);
    fin.Resign(2).Result.ShouldBe(GameActionResult.Ok);
    fin.Resign(3).Result.ShouldBe(GameActionResult.Ok);
    (fin.Over, fin.Winner).ShouldBe((true, 1));
    var rf = Roundtrip(fin);
    (rf.Over, rf.Winner, rf.Players[0].Alive, rf.Players[1].Alive, rf.Players[2].Alive, rf.EndTurn(1).Result)
      .ShouldBe((true, 1, true, false, false, GameActionResult.GameOver));
    ShouldMatch(rf.ToSnapshot(), fin.ToSnapshot());
  }

  [Fact]
  public void TestRestoredGameContinuesGameplayCombatAndTurnLimitIdentically() {
    var original = PlayedGame();
    var restored = Roundtrip(original);
    foreach (var g in new[] { original, restored }) {
      g.CurrentPlayer.ShouldBe(1);
      g.Players[0].Stars = 30;
      g.ResearchTech(1, "construction").ShouldBe(GameActionResult.Ok);
      g.MoveTroop(1, P(2, 2), P(3, 3)).ShouldBe(GameActionResult.Ok);
      g.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
      g.MoveTroop(2, P(5, 2), P(4, 3)).ShouldBe(GameActionResult.Ok);
      g.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
      g.EndTurn(3).Result.ShouldBe(GameActionResult.Ok);
    }
    ShouldMatch(restored.ToSnapshot(), original.ToSnapshot());

    var cOrig = NewStartedGame();
    cOrig.Troops.SpawnTroop(P(3, 3), 1, 1, TroopType.Warrior);
    cOrig.Troops.SpawnTroop(P(4, 3), 2, 2, TroopType.Defender);
    var cRest = Roundtrip(cOrig);
    var origAtk = cOrig.Attack(1, P(3, 3), P(4, 3));
    origAtk.Result.ShouldBe(GameActionResult.Ok);
    cRest.Attack(1, P(3, 3), P(4, 3)).ShouldBe(origAtk);
    ShouldMatch(cRest.ToSnapshot(), cOrig.ToSnapshot());

    var lim = NewStartedGame(2, new GameSettings { MaxTurns = 2 });
    lim.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    lim.EndTurn(2).Turn.ShouldBe(2u);
    var rLim = Roundtrip(lim);
    rLim.Settings.MaxTurns.ShouldBe(2u);
    rLim.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (rLim.EndTurn(2).GameOver, rLim.Over, rLim.Turn).ShouldBe((true, true, 2u));
  }

  [Fact]
  public void TestRestoreRejectsInvalidSnapshotsAndBlobValidation() {
    var s = NewStartedGame().ToSnapshot();
    var bad = NewContent(SIZE + 1);
    Should.Throw<ArgumentException>(() => Game.Restore(s, bad.Troops, bad.Tribes, bad.Buildings, bad.TechTree));
    GameSnapshot[] invalid = [
      Clone(s, version: GameSnapshot.CURRENT_VERSION + 1), Clone(s, version: 0), Clone(s, tiles: [.. s.Tiles.Skip(1)]),
      Clone(s, troops: [.. s.Troops.Skip(1)]), Clone(s, cityIndexes: [SIZE * SIZE]),
      Clone(s, players: [.. s.Players.Select(p => Clone(p, researched: ["not_a_tech"]))]),
      Clone(s, players: [s.Players[0]]), Clone(s, players: [s.Players[0], s.Players[0]]),
      Clone(s, players: [Clone(s.Players[0], id: 17), s.Players[1]]), Clone(s, currentPlayer: 9)
    ];
    foreach (var candidate in invalid) Should.Throw<ArgumentException>(() => Restore(candidate));

    var snap = PlayedGame().ToSnapshot();
    var tiles = SnapshotEncoding.UnpackTiles(SnapshotEncoding.PackTiles(snap.Tiles));
    var troops = SnapshotEncoding.UnpackTroops(SnapshotEncoding.PackTroops(snap.Troops));
    var cities = SnapshotEncoding.UnpackCityIndexes(SnapshotEncoding.PackCityIndexes(snap.CityIndexes));
    tiles.ShouldBe(snap.Tiles);
    troops.ShouldBe(snap.Troops);
    cities.ShouldBe(snap.CityIndexes);
    ShouldMatch(Restore(Clone(snap, tiles: tiles, troops: troops, cityIndexes: cities)).ToSnapshot(), snap);

    SnapshotEncoding.PackTiles([0x0102030405060708]).ShouldBe(new byte[] { 0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01 });
    SnapshotEncoding.PackTroops([0x01020304]).ShouldBe(new byte[] { 0x04, 0x03, 0x02, 0x01 });
    (SnapshotEncoding.PackTiles([1, 2, 3]).Length, SnapshotEncoding.PackTroops([1, 2, 3]).Length).ShouldBe((24, 12));
    Should.Throw<ArgumentException>(() => SnapshotEncoding.UnpackTiles(new byte[7]));
    Should.Throw<ArgumentException>(() => SnapshotEncoding.UnpackTroops(new byte[3]));
    Should.Throw<ArgumentException>(() => SnapshotEncoding.UnpackCityIndexes(new byte[5]));
  }

  [Fact]
  public void TestRoundtripPreservesFogOfWarFirstContactCarriedTypesAndLegacyNulls() {
    var game = NewStartedGame(explored: false);
    foreach (var index in new[] { 27u, 28u }) game.Players[0].ExploredTiles.Add(index);
    var p1City = game.CityIdsOf(1).First();
    var land = P(3, 3);
    var port = P(4, 3);
    game.Grid.ModifyTile(port, (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Archer);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    game.CarriedTypeAt(port).ShouldBe(TroopType.Archer);
    game.Players[0].MetPlayers.ShouldContain(2);
    game.Players[1].MetPlayers.ShouldContain(1);

    var snapshot = game.ToSnapshot();
    var restored = Restore(snapshot);
    restored.CarriedTypeAt(port).ShouldBe(TroopType.Archer);
    restored.Players[0].ExploredTiles.ShouldBe(game.Players[0].ExploredTiles, ignoreOrder: true);
    restored.Players[1].ExploredTiles.ShouldBe(game.Players[1].ExploredTiles, ignoreOrder: true);
    restored.Players[0].MetPlayers.ShouldContain(2);
    restored.Players[1].MetPlayers.ShouldContain(1);
    ShouldMatch(restored.ToSnapshot(), snapshot);

    // Version 1 kept passengers in a list of their own.
    var portIndex = game.Grid.GridPositionToIndex(port);
    var carried = new byte[SIZE * SIZE];
    carried[portIndex] = (byte)TroopType.Archer + 1;
    var firstVersion = Clone(snapshot, version: 1, carried: carried);
    firstVersion.TroopNotes.ShouldBeNull();
    Restore(firstVersion).CarriedTypeAt(port).ShouldBe(TroopType.Archer);
    Restore(firstVersion).GetBuiltTurn(port).ShouldBe(snapshot.Turn);

    // Legacy snapshot with null CarriedTypes, ExploredTiles, and MetPlayers must restore safely.
    var legacySnapshot = new GameSnapshot {
      Version = snapshot.Version, GridSize = snapshot.GridSize, Tiles = snapshot.Tiles, Troops = snapshot.Troops,
      CityIndexes = snapshot.CityIndexes, MaxTurns = snapshot.MaxTurns, Turn = snapshot.Turn,
      CurrentPlayer = snapshot.CurrentPlayer, Started = snapshot.Started, Over = snapshot.Over, Winner = snapshot.Winner,
      CarriedTypes = null,
      Players = [.. snapshot.Players.Select(p => new PlayerSnapshot {
        Id = p.Id, Tribe = p.Tribe, Stars = p.Stars, Score = p.Score, Alive = p.Alive,
        ResearchedTechs = p.ResearchedTechs, ExploredTiles = null, MetPlayers = null
      })]
    };
    var legacyRestored = Restore(legacySnapshot);
    legacyRestored.CarriedTypeAt(port).ShouldBeNull();
    legacyRestored.Players[0].ExploredTiles.ShouldNotBeEmpty();
    legacyRestored.Players[0].MetPlayers.ShouldBeEmpty();
    legacyRestored.Players[1].MetPlayers.ShouldBeEmpty();
  }

  [Fact]
  public void TestRoundtripPreservesPendingRewardLevelAndQueuedRewards() {
    var game = NewStartedGame();
    var capId = game.CityIdsOf(1).First();
    var capPos = CapitalPos(game, 1);
    game.Players[0].Stars = 100;
    game[1]!.TechTree.Research("farming");

    // Level 1 -> 2 -> 3 -> 4 in one build by seeding population and building a farm.
    game.Cities.ModifyCity(capId, (ref CityData c) => c.Population = 1);
    game.Grid.ModifyTile(P(0, 0), (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    game.Build(1, P(0, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[capId].PendingRewardLevel.ShouldBe(2);

    // Queue additional reward levels (3 and 4) via a multi-level jump using Lv 1 -> 3 pop surge or Build.
    game.Cities.ModifyCity(capId, (ref CityData c) => c.Population = 2);
    game.Grid.ModifyTile(P(2, 0), (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    game.Build(1, P(2, 0), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);
    game.Cities.ModifyCity(capId, (ref CityData c) => c.Population = 3);
    game.Grid.ModifyTile(P(0, 1), (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    game.Build(1, P(0, 1), BuildingType.Farm).Result.ShouldBe(GameActionResult.Ok);

    var snapshot = game.ToSnapshot();
    snapshot.PendingRewards.ShouldNotBeNull();
    snapshot.PendingRewards[capId].ShouldBe([3, 4]);

    var restored = Restore(snapshot);
    restored.Cities[capId].PendingRewardLevel.ShouldBe(2);

    restored.ChooseCityReward(1, capPos, 0, out var first).ShouldBe(GameActionResult.Ok);
    (first, restored.Cities[capId].Forge, restored.Cities[capId].PendingRewardLevel).ShouldBe((2, true, 3));

    restored.ChooseCityReward(1, capPos, 0, out var second).ShouldBe(GameActionResult.Ok);
    (second, restored.Cities[capId].Wall, restored.Cities[capId].PendingRewardLevel).ShouldBe((3, true, 4));

    restored.ChooseCityReward(1, capPos, 0, out var third).ShouldBe(GameActionResult.Ok);
    (third, restored.Cities[capId].PendingRewardLevel).ShouldBe((4, 0));
    restored.Grid[P(3, 3)].Owner.ShouldBe(1);
    restored.ToSnapshot().PendingRewards.ShouldBeNull();
  }

  private static GameSnapshot Clone(GameSnapshot s, int? version = null, ulong[]? tiles = null, uint[]? troops = null,
    uint[]? cityIndexes = null, IReadOnlyList<PlayerSnapshot>? players = null, int? currentPlayer = null,
    byte[]? carried = null) => new() {
      Version = version ?? s.Version, GridSize = s.GridSize, Tiles = tiles ?? s.Tiles, Troops = troops ?? s.Troops,
      CityIndexes = cityIndexes ?? s.CityIndexes, Players = players ?? s.Players, MaxTurns = s.MaxTurns,
      Turn = s.Turn, CurrentPlayer = currentPlayer ?? s.CurrentPlayer, Started = s.Started, Over = s.Over, Winner = s.Winner,
      CarriedTypes = carried ?? s.CarriedTypes, TroopNotes = carried == null ? s.TroopNotes : null,
      BuiltTurns = carried == null ? s.BuiltTurns : null
    };

  private static PlayerSnapshot Clone(PlayerSnapshot p, int? id = null, IReadOnlyList<string>? researched = null) => new() {
    Id = id ?? p.Id, Tribe = p.Tribe, Stars = p.Stars, Score = p.Score, Alive = p.Alive, ResearchedTechs = researched ?? p.ResearchedTechs,
    ExploredTiles = p.ExploredTiles, MetPlayers = p.MetPlayers, Kills = p.Kills, PeacefulTurns = p.PeacefulTurns,
    LastAttackTurn = p.LastAttackTurn, Lighthouses = p.Lighthouses, MonumentsReady = p.MonumentsReady,
    MonumentsBuilt = p.MonumentsBuilt
  };

  [Fact]
  public void TestACapitalTakenBackAfterARestartIsStillACapital() {
    var game = Roundtrip(NewStartedGame());
    var capital = game.CityIdsOf(2).First();
    var position = CapitalPos(game, 2);
    // Player 2 needs somewhere left to live.
    var refuge = game.Cities.RegisterCity(P(6, 7));
    game.Cities.ModifyCity(refuge, (ref CityData c) => {
      c.Owner = 2;
      c.Level = 1;
    });
    game.Troops.DeleteTroop(position);
    game.Troops.SpawnTroop(position, 1, 0, TroopType.Warrior);
    game.Capture(1, position).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(1);

    // Another restart, while the capital is in the wrong hands.
    game = Roundtrip(game);
    game.Troops.DeleteTroop(position);
    game.Troops.SpawnTroop(position, 2, 0, TroopType.Warrior);
    game.Capture(2, position).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[capital].Capital.ShouldBeTrue();
  }
}
