namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Shouldly;
using static OpenPolytopia.GameTestFixture;

public class GamePersistenceTest {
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
    var restoredNotStarted = Reopen(notStarted);
    (restoredNotStarted.Started, restoredNotStarted.Turn, restoredNotStarted.CurrentPlayer).ShouldBe((false, 0u, 0));
    ShouldMatch(restoredNotStarted.ToSnapshot(), notStarted.ToSnapshot());

    var game = PlayedGame();
    var snapshot = game.ToSnapshot();
    var restored = Reopen(game);
    restored.Grid.Size.ShouldBe(game.Grid.Size);
    for (var i = 0u; i < game.Grid.Size * game.Grid.Size; i++) {
      restored.Grid[i].Raw.ShouldBe(game.Grid[i].Raw, $"tile {i} differs");
      restored.Troops[i].Raw.ShouldBe(game.Troops[i].Raw, $"troop {i} differs");
    }
    restored.Players.Count.ShouldBe(game.Players.Count);
    foreach (var (a, e) in restored.Players.Zip(game.Players)) {
      (a.Id, a.Tribe, a.Stars, a.Alive, a.Score, restored[e.Id])
        .ShouldBe((e.Id, e.Tribe, e.Stars, e.Alive, e.Score, a));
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
    var restored = Reopen(game);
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
    GiveParks(game, 2, 1);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var snapshot = game.ToSnapshot();
    game.Players[0].Stars = 999;
    game.Grid.ModifyTile(P(4, 4), (ref Tile t) => t.Kind = TileKind.Mountain);
    game.Troops.SpawnTroop(P(4, 4), 1, 1, TroopType.Warrior);
    game.Cities.RegisterCity(P(3, 3));

    var r = Field.Reopen(snapshot);
    (r.Settings.MaxTurns, r.Turn, r.CurrentPlayer, r.Started, r.Over, r.Winner, r.Players[1].Score)
      .ShouldBe((12u, game.Turn, 2, true, false, 0, game.Players[1].Score));
    (r.Players[0].Stars != 999, r.Grid[P(4, 4)].Kind, r.Troops[P(4, 4)].IsValid(), r.Cities.Cities.Count)
      .ShouldBe((true, TileKind.Field, false, 3));
    var fin = NewStartedGame(3);
    fin.Resign(2).Result.ShouldBe(GameActionResult.Ok);
    fin.Resign(3).Result.ShouldBe(GameActionResult.Ok);
    (fin.Over, fin.Winner).ShouldBe((true, 1));
    var rf = Reopen(fin);
    (rf.Over, rf.Winner, rf.Players[0].Alive, rf.Players[1].Alive, rf.Players[2].Alive, rf.EndTurn(1).Result)
      .ShouldBe((true, 1, true, false, false, GameActionResult.GameOver));
    ShouldMatch(rf.ToSnapshot(), fin.ToSnapshot());
  }

  [Fact]
  public void TestRestoredGameContinuesGameplayCombatAndTurnLimitIdentically() {
    var original = PlayedGame();
    var restored = Reopen(original);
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
    var cRest = Reopen(cOrig);
    var origAtk = cOrig.Attack(1, P(3, 3), P(4, 3));
    origAtk.Result.ShouldBe(GameActionResult.Ok);
    cRest.Attack(1, P(3, 3), P(4, 3)).ShouldBe(origAtk);
    ShouldMatch(cRest.ToSnapshot(), cOrig.ToSnapshot());

    var lim = NewStartedGame(2, new GameSettings { MaxTurns = 2 });
    lim.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    lim.EndTurn(2).Turn.ShouldBe(2u);
    var rLim = Reopen(lim);
    rLim.Settings.MaxTurns.ShouldBe(2u);
    rLim.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (rLim.EndTurn(2).GameOver, rLim.Over, rLim.Turn).ShouldBe((true, true, 2u));
  }

  [Fact]
  public void TestRestoreRejectsInvalidSnapshots() {
    var s = NewStartedGame().ToSnapshot();
    var data = Field.Data;
    Should.Throw<ArgumentException>(() => Game.Restore(s, Field.NoTroops(SIZE + 1), data.Tribes, data.Buildings, data.TechTreeDefinition));
    GameSnapshot[] invalid = [
      Clone(s, version: GameSnapshot.CURRENT_VERSION + 1), Clone(s, version: 0), Clone(s, tiles: [.. s.Tiles.Skip(1)]),
      Clone(s, troops: [.. s.Troops.Skip(1)]), Clone(s, cityIndexes: [SIZE * SIZE]),
      Clone(s, players: [.. s.Players.Select(p => Clone(p, researched: ["not_a_tech"]))]),
      Clone(s, players: [s.Players[0]]), Clone(s, players: [s.Players[0], s.Players[0]]),
      Clone(s, players: [Clone(s.Players[0], id: 17), s.Players[1]]), Clone(s, currentPlayer: 9)
    ];
    foreach (var candidate in invalid) Should.Throw<ArgumentException>(() => Field.Reopen(candidate));
  }

  [Fact]
  public void TestRoundtripPreservesFogOfWarFirstContactCarriedTypesAndLegacyNulls() {
    var game = NewStartedGame(explored: false);
    foreach (var index in new[] { 27u, 28u }) game.Players[0].ExploredTiles.Add(index);
    Teach(game, 1, TechIds.FISHING);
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
    var restored = Field.Reopen(snapshot);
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
    Field.Reopen(firstVersion).CarriedTypeAt(port).ShouldBe(TroopType.Archer);
    Field.Reopen(firstVersion).GetBuiltTurn(port).ShouldBe(snapshot.Turn);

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
    var legacyRestored = Field.Reopen(legacySnapshot);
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

    var restored = Field.Reopen(snapshot);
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
    var game = Reopen(NewStartedGame());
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
    game = Reopen(game);
    game.Troops.DeleteTroop(position);
    game.Troops.SpawnTroop(position, 2, 0, TroopType.Warrior);
    game.Capture(2, position).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[capital].Capital.ShouldBeTrue();
  }

  [Fact]
  public void TestWhatLiesOnTheLandSurvivesARestart() {
    var game = Field.WithCapitals().Start([
      new Player(TribeType.Polaris, 1, BotDifficulty: 4),
      new Player(TribeType.Cymanti, 2, BotDifficulty: 3),
    ]);
    ExploreAll(game);
    var p1CapId = game.CityIdsOf(1).Single();
    var p2CapId = game.CityIdsOf(2).Single();
    game[1]!.TechTree.Research(TechIds.TRADE).ShouldBeTrue();
    game[1]!.Stars = 50;

    game.Grid.ModifyTile(P(2, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 1;
      t.City = (int)p1CapId;
    });
    game.Build(1, P(2, 2), BuildingType.IceBank).Result.ShouldBe(GameActionResult.Ok);

    game.Grid.ModifyTile(P(2, 1), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Owner = 1;
      t.City = (int)p1CapId;
    });
    game.SetOverlay(P(2, 1), TileOverlay.Ice);
    game.Build(1, P(2, 1), BuildingType.Outpost).Result.ShouldBe(GameActionResult.Ok);

    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game[2]!.TechTree.Unlocks(TechIds.FARMING).ShouldBeTrue();
    game[2]!.Stars = 50;
    game.Grid.ModifyTile(P(5, 2), (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Owner = 2;
      t.City = (int)p2CapId;
    });
    game.SetOverlay(P(5, 2), TileOverlay.Spores);
    game.Build(2, P(5, 2), BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);

    game.SetOverlay(P(3, 5), TileOverlay.Flooded);
    game.SetOverlay(P(4, 5), TileOverlay.Algae);
    game.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.Centipede);
    game.Troops.SpawnTroop(P(4, 3), 1, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(4, 3), (ref TroopData d) => d.Hp = 1);
    game.Attack(2, P(3, 3), P(4, 3)).Result.ShouldBe(GameActionResult.Ok);
    game.SetTroopStatus(P(4, 3), TroopStatusFlags.Boosted | TroopStatusFlags.Poisoned);

    var snapshot = game.ToSnapshot();
    var iceBankIdx = game.Grid.GridPositionToIndex(P(2, 2));
    snapshot.BuiltTurns.ShouldNotBeNull()[iceBankIdx].ShouldBe(1u);
    snapshot.CentipedeChains.ShouldNotBeNull();
    snapshot.TileOverlays.ShouldNotBeNull();
    snapshot.TroopStatuses.ShouldNotBeNull();

    var restored = Field.Reopen(snapshot);
    restored[1]!.BotDifficulty.ShouldBe((byte)4);
    restored[2]!.BotDifficulty.ShouldBe((byte)3);
    restored.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.Ice);
    restored.GetOverlay(P(3, 5)).ShouldBe(TileOverlay.Flooded);
    restored.GetOverlay(P(4, 5)).ShouldBe(TileOverlay.Algae);
    restored.GetTroopStatus(P(4, 3)).ShouldBe(TroopStatusFlags.Boosted | TroopStatusFlags.Poisoned);
    restored.GetCentipedeSegments(P(4, 3)).ShouldBe([P(3, 3)]);

    // Ice banks and fungi still do their job.
    var restoredIncomeBeforeIce = restored.Income(1);
    foreach (var i in Enumerable.Range(0, 20)) restored.Grid.ModifyTile(P(i % 8, 5 + (i / 8)), (ref Tile t) => t.Biome = TribeType.Polaris);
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

    // Older matches don't have any of this.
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

    var legacyRestored = Field.Reopen(legacySnapshot);
    legacyRestored.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.None);
    legacyRestored.GetTroopStatus(P(4, 3)).ShouldBe(TroopStatusFlags.None);
    legacyRestored.GetCentipedeSegments(P(4, 3)).ShouldBeEmpty();
  }

  [Fact]
  public void TestAWorkingEmpireSurvivesARestart() {
    const uint size = 10;
    var field = new Field(size);
    var (grid, cities, troops) = (field.Grid, field.Cities, field.Troops);

    // City 1: Elyrion capital at (1,1).
    var city1Id = field.City(P(1, 1), 1, level: 2, isCapital: true, biome: TribeType.Elyrion);
    // City 2: Elyrion city at (1,4), connected before snapshot.
    var city2Id = field.City(P(1, 4), 1, biome: TribeType.Elyrion);
    // City 3: Elyrion city at (4,1), NOT yet connected before snapshot (tests capital fallback after restore).
    var city3Id = field.City(P(4, 1), 1, biome: TribeType.Elyrion);
    // City 4: Imperius capital at (8,8).
    field.City(P(8, 8), 2, isCapital: true);

    // Set up forest tiles for sanctuary and lumber hut, field tiles for sawmill and market, and water for port.
    grid.ModifyTile(P(0, 1), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(2, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(1, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(0, 0), (ref Tile t) => t.Kind = TileKind.Field);
    grid.ModifyTile(P(0, 2), (ref Tile t) => t.Kind = TileKind.Field);
    grid.ModifyTile(P(2, 2), (ref Tile t) => t.Kind = TileKind.Water);
    // Road connecting city 1 to city 2 before snapshot.
    grid.ModifyTile(P(1, 2), (ref Tile t) => t.Roads = true);
    grid.ModifyTile(P(1, 3), (ref Tile t) => t.Roads = true);

    var game = field.Start(TribeType.Elyrion, TribeType.Imperius);

    // Remove auto-spawned capital warriors and give ample stars.
    troops.DeleteTroop(new(1, 1));
    troops.DeleteTroop(new(8, 8));
    cities.ModifyCity(city1Id, (ref CityData c) => c.Troops = 0);
    game[1]!.Stars = 500;
    game[2]!.Stars = 500;

    // Research Elyrion techs and supporting buildings.
    game.ResearchTech(1, TechIds.FORESTRY).ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "riding").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "free_spirit").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, TechIds.CHIVALRY).ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "roads").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "mathematics").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "trade").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, "fishing").ShouldBe(GameActionResult.Ok);
    game.ResearchTech(1, TechIds.SAILING).ShouldBe(GameActionResult.Ok);

    // Build sanctuary, lumber hut, sawmill, market, and port in city 1.
    game.Build(1, new(0, 1), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, new(1, 0), BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, new(2, 1), BuildingType.Sawmill).Result.ShouldBe(GameActionResult.Ok);
    // A market needs a workshop next door.
    game.Build(1, new(0, 2), BuildingType.Market).Result.ShouldBe(GameActionResult.MissingResource);
    game.Build(1, new(1, 2), BuildingType.Market).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, new(2, 2), BuildingType.Port).Result.ShouldBe(GameActionResult.Ok);

    // Duplicate unique buildings must be rejected.
    game.Build(1, new(2, 0), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    game.Build(1, new(0, 0), BuildingType.Market).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);

    // Place a veteran warrior next to the port and a veteran giant ready to embark after restore.
    troops.SpawnTroop(new(1, 2), 1, 0, TroopType.Warrior);
    troops.SetVeteran(new(1, 2));
    troops.SpawnTroop(new(3, 2), 1, 0, TroopType.Giant);
    troops.SetVeteran(new(3, 2));

    // Verify city 2 is already connected while city 3 is not yet connected.
    game.Cities[city2Id].Connected.ShouldBeTrue();
    game.Cities[city3Id].Connected.ShouldBeFalse();

    // Direct Game.ToSnapshot() -> Game.Restore(...) round-trip.
    var restored = Reopen(game);

    restored[1]!.TechTree.HasResearched(TechIds.FOREST_MAGIC).ShouldBeTrue();
    restored[1]!.TechTree.HasResearched(TechIds.FORESTRY).ShouldBeTrue();
    restored[1]!.TechTree.HasResearched(TechIds.CHIVALRY).ShouldBeTrue();
    restored.Grid[P(0, 1)].Building.ShouldBe(3);
    restored.Grid[P(1, 2)].Building.ShouldBe((int)FieldTileBuilding.Market);
    restored.Cities[city2Id].Connected.ShouldBeTrue();
    restored.Cities[city3Id].Connected.ShouldBeFalse();
    restored.Troops[P(1, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(1, 2)].Hp.ShouldBe(15u);

    // Form a NEW road connection after restore to verify ResolveCapitalId fallback works without _capitalIdByPlayer.
    var city1PopBefore = restored.Cities[city1Id].Population;
    var city1LevelBefore = restored.Cities[city1Id].Level;
    var city3PopBefore = restored.Cities[city3Id].Population;
    restored.Build(1, P(2, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    restored.Build(1, P(3, 1), BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    restored.Cities[city3Id].Connected.ShouldBeTrue();
    (restored.Cities[city1Id].Population > city1PopBefore || restored.Cities[city1Id].Level > city1LevelBefore).ShouldBeTrue();
    restored.Cities[city3Id].Population.ShouldBe(city3PopBefore + 1);

    // Duplicate unique building rejection still holds after restore.
    restored.Build(1, P(2, 0), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);

    // Veteran warrior embarks onto port and disembarks onto land -> veteran flag persists and HP stays 15.
    restored.MoveTroop(1, P(1, 2), P(2, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(2, 2)].Type.ShouldBe(TroopType.Raft);
    restored.Troops[P(2, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(2, 2)].Hp.ShouldBe(15u);

    restored.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    restored.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    restored.MoveTroop(1, P(2, 2), P(1, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(1, 2)].Type.ShouldBe(TroopType.Warrior);
    restored.Troops[P(1, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(1, 2)].Hp.ShouldBe(15u);

    // Veteran giant (45 HP) embarks onto port -> transforms into Juggernaut retaining veteran flag and 45 HP,
    // and disembarks back into Giant with veteran flag and 45 HP intact.
    restored.MoveTroop(1, P(3, 2), P(2, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(2, 2)].Type.ShouldBe(TroopType.Juggernaut);
    restored.Troops[P(2, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(2, 2)].Hp.ShouldBe(45u);

    restored.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    restored.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    restored.MoveTroop(1, P(2, 2), P(3, 2)).ShouldBe(GameActionResult.Ok);
    restored.Troops[P(3, 2)].Type.ShouldBe(TroopType.Giant);
    restored.Troops[P(3, 2)].Veteran.ShouldBeTrue();
    restored.Troops[P(3, 2)].Hp.ShouldBe(45u);

    // Verify QA bug fixes: ForestTileBuilding.Sanctuary == 3, OceanTileBuilding.Temple == 2,
    // Ocean Port rejected, Ocean WaterTemple allowed, and non-Elyrion Sanctuary rejected.
    restored.Grid[P(0, 1)].GetTileBuilding<ForestTileBuilding>().ShouldBe(ForestTileBuilding.Sanctuary);
    restored.Grid.ModifyTile(P(2, 0), (ref Tile t) => { t.Kind = TileKind.Ocean; t.Building = 0; });
    restored.ResearchTech(1, TechIds.RAMMING).ShouldBe(GameActionResult.Ok);
    restored.ResearchTech(1, "aquatism").ShouldBe(GameActionResult.Ok);
    restored.Build(1, P(2, 0), BuildingType.Port).Result.ShouldBe(GameActionResult.WrongTile);
    restored.Build(1, P(2, 0), BuildingType.WaterTemple).Result.ShouldBe(GameActionResult.Ok);
    restored.Grid[P(2, 0)].GetTileBuilding<OceanTileBuilding>().ShouldBe(OceanTileBuilding.Temple);

    restored.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    restored.Grid.ModifyTile(P(7, 8), (ref Tile t) => { t.Kind = TileKind.Forest; t.Building = 0; });
    restored.ResearchTech(2, "hunting").ShouldBe(GameActionResult.Ok);
    restored.ResearchTech(2, "forestry").ShouldBe(GameActionResult.Ok);
    restored.Build(2, P(7, 8), BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.TechLocked);
    restored.Build(2, P(7, 8), BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
  }
}
