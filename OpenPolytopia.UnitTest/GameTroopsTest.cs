namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

public class GameTroopsTest {
  private static (Game Game, Vector2I A, Vector2I D) SetupDuel(
    TroopType attacker, TroopType defender, int dist = 1, uint? defHp = null, TileKind? defTile = null) {
    var game = NewStartedGame();
    var (a, d) = (P(2, 2), P(2 + dist, 2));
    if (defTile is { } kind) {
      game.Grid.ModifyTile(d, (ref Tile t) => t.Kind = kind);
    }
    game.Troops.SpawnTroop(a, 1, 0, attacker);
    game.Troops.SpawnTroop(d, 2, 0, defender);
    if (defHp is { } hp) {
      game.Troops.ModifyTroop(d, (ref TroopData t) => t.Hp = hp);
    }
    return (game, a, d);
  }

  private static AttackResult Duel(TroopType atk, TroopType def, int dist = 1) {
    var (g, a, d) = SetupDuel(atk, def, dist);
    return g.Attack(1, a, d);
  }

  private static (Game Game, Vector2I Cap) SetupVacantCapital() {
    var game = NewStartedGame();
    var cap = CapitalPos(game, 1);
    game.MoveTroop(1, cap, cap + P(1, 0)).ShouldBe(GameActionResult.Ok);
    return (game, cap);
  }

  [Theory]
  [InlineData(TroopType.Rider, GameActionResult.Ok)]
  [InlineData(TroopType.Warrior, GameActionResult.TroopAlreadyAttacked)]
  public void TestMoveAfterAttackRespectsEscape(TroopType attacker, GameActionResult expected) {
    var (game, a, d) = SetupDuel(attacker, TroopType.Warrior);
    game.Attack(1, a, d).Result.ShouldBe(GameActionResult.Ok);
    game.MoveTroop(1, a, a + P(-1, 0)).ShouldBe(expected);
  }

  [Theory]
  [InlineData(TroopType.Warrior, GameActionResult.Ok)]
  [InlineData(TroopType.Defender, GameActionResult.TroopAlreadyMoved)]
  public void TestAttackAfterMoveRespectsDash(TroopType attacker, GameActionResult expected) {
    var (game, a, d) = SetupDuel(attacker, TroopType.Warrior);
    game.Troops.ModifyTroop(a, (ref TroopData t) => t.Moved = true);
    game.Attack(1, a, d).Result.ShouldBe(expected);
  }

  [Fact]
  public void TestCombatDamageRetaliationAndKillAdvance() {
    var g0 = NewStartedGame();
    g0.ReachableTiles(1, CapitalPos(g0, 2)).ShouldBeEmpty();
    var melee = Duel(TroopType.Warrior, TroopType.Warrior);
    (melee.Result, melee.DefenderHp, melee.AttackerHp).ShouldBe((GameActionResult.Ok, 5u, 5u));
    var ranged = Duel(TroopType.Archer, TroopType.Warrior, dist: 2);
    (ranged.Result, ranged.AttackerHp).ShouldBe((GameActionResult.Ok, 10u));
    var close = Duel(TroopType.Archer, TroopType.Warrior, dist: 1);
    close.Result.ShouldBe(GameActionResult.Ok);
    close.AttackerHp.ShouldBeLessThan(10u);
    var vsCat = Duel(TroopType.Warrior, TroopType.Catapult);
    (vsCat.Result, vsCat.DefenderKilled, vsCat.AttackerHp).ShouldBe((GameActionResult.Ok, false, 10u));

    var (g1, a1, d1) = SetupDuel(TroopType.Warrior, TroopType.Warrior, defHp: 1);
    var r1 = g1.Attack(1, a1, d1);
    (r1.DefenderKilled, r1.AttackerPosition, g1.Troops[a1].IsValid(), g1.Troops[d1].IsValid(), g1.Troops[d1].Moved)
      .ShouldBe((true, d1, false, true, false));
    var (g2, a2, d2) = SetupDuel(TroopType.Warrior, TroopType.Scout, defHp: 1, defTile: TileKind.Water);
    var r2 = g2.Attack(1, a2, d2);
    (r2.DefenderKilled, r2.AttackerPosition, g2.Troops[a2].Attacked, g2.Troops[d2].IsValid()).ShouldBe((true, a2, true, false));
    var (g3, a3, d3) = SetupDuel(TroopType.Archer, TroopType.Warrior, dist: 2, defHp: 1);
    var r3 = g3.Attack(1, a3, d3);
    (r3.DefenderKilled, r3.AttackerPosition, g3.Troops[a3].IsValid(), g3.Troops[d3].IsValid()).ShouldBe((true, a3, true, false));
  }

  [Fact]
  public void TestFortifyWallPersistAndKillScore() {
    var openHp = Duel(TroopType.Warrior, TroopType.Warrior).DefenderHp;

    uint AttackCapital(bool wall) {
      var g = NewStartedGame();
      if (wall) {
        g.Cities.ModifyCity(g.CityIdsOf(2).First(), (ref CityData c) => c.Wall = true);
      }
      var capPos = CapitalPos(g, 2);
      g.Troops.SpawnTroop(capPos + P(1, 0), 1, 0, TroopType.Warrior);
      return g.Attack(1, capPos + P(1, 0), capPos).DefenderHp;
    }

    var fortHp = AttackCapital(wall: false);
    fortHp.ShouldBeGreaterThan(openHp);
    AttackCapital(wall: true).ShouldBeGreaterThan(fortHp);

    var (pg, knight, first) = SetupDuel(TroopType.Knight, TroopType.Warrior, defHp: 1);
    pg.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.Warrior);
    pg.Troops.ModifyTroop(P(3, 3), (ref TroopData t) => t.Hp = 1);
    var r1 = pg.Attack(1, knight, first);
    (r1.DefenderKilled, r1.AttackerPosition).ShouldBe((true, first));
    var r2 = pg.Attack(1, r1.AttackerPosition, P(3, 3));
    (r2.Result, r2.DefenderKilled).ShouldBe((GameActionResult.Ok, true));

    var kg = NewStartedGame();
    var cityId = kg.CityIdsOf(2).First();
    var defPos = CapitalPos(kg, 2);
    kg.Troops.ModifyTroop(defPos, (ref TroopData t) => t.Hp = 1);
    kg.Cities[cityId].Troops.ShouldBe(1);
    kg.Troops.SpawnTroop(defPos + P(1, 0), 1, 0, TroopType.Warrior);
    kg[2]!.Score.AddScore(ScoreType.VillageConquered);
    var before = kg[2]!.Score.ScoreValue;
    kg.Attack(1, defPos + P(1, 0), defPos).DefenderKilled.ShouldBeTrue();
    kg.Cities[cityId].Troops.ShouldBe(0);
    kg[2]!.Score.ScoreValue.ShouldBeLessThan(before);
  }

  [Fact]
  public void TestTrainTroopRulesAndEffects() {
    var (game, cap) = SetupVacantCapital();
    var scoreBefore = game.Players[0].Score.ScoreValue;

    game.TrainTroop(1, cap, TroopType.Archer).ShouldBe(GameActionResult.TechLocked);
    game.TrainTroop(1, cap, TroopType.Warrior).ShouldBe(GameActionResult.Ok);
    (game.Troops[cap].Moved, game.Troops[cap].Attacked).ShouldBe((true, true));
    game.Players[0].Score.ScoreValue.ShouldBe(scoreBefore + ScoreType.TroopSpawned(1, 2).ToInt());

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, cap, cap + P(0, 1)).ShouldBe(GameActionResult.Ok);
    game.TrainTroop(1, cap, TroopType.Warrior).ShouldBe(GameActionResult.CityFull);

    var (brokeGame, brokeCap) = SetupVacantCapital();
    brokeGame.Players[0].Stars = 0;
    brokeGame.TrainTroop(1, brokeCap, TroopType.Warrior).ShouldBe(GameActionResult.NotEnoughStars);
  }

  /// <summary>A strip from land to land through a port, shallow water and ocean, all on row 3.</summary>
  private static (Game Game, uint City) SetupVoyage() {
    var game = NewStartedGame();
    game.Grid.ModifyTile(P(4, 3), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    game.Grid.ModifyTile(P(5, 3), (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(6, 3), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Grid.ModifyTile(P(5, 4), (ref Tile t) => t.Kind = TileKind.Water);
    return (game, game.CityIdsOf(1).First());
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestVoyageKeepsThePassengerAsItWas() {
    var (game, city) = SetupVoyage();
    var (land, port, water, ocean, shore) = (P(3, 3), P(4, 3), P(5, 3), P(6, 3), P(7, 3));
    game.Troops.SpawnTroop(land, 1, city, TroopType.Defender);
    game.Troops.SetVeteran(land);
    game.Troops.ModifyTroop(land, (ref TroopData t) => t.Hp = 18);

    // A port makes a raft out of anybody, as tough as the passenger, and that's it for this turn.
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    var raft = game.Troops[port];
    (raft.Type, raft.Player, raft.City, raft.Veteran, raft.Hp, raft.Moved, raft.Attacked)
      .ShouldBe((TroopType.Raft, 1u, city, true, 18u, true, true));
    (game.CarriedTypeAt(port), game.MaxHpAt(port)).ShouldBe((TroopType.Defender, 20u));

    NextRound(game);
    game.MoveTroop(1, port, ocean).ShouldBe(GameActionResult.Unreachable);
    game.MoveTroop(1, port, water).ShouldBe(GameActionResult.Ok);
    (game.CarriedTypeAt(port), game.CarriedTypeAt(water)).ShouldBe((null, TroopType.Defender));

    game.Players[0].TechTree.Research(TechIds.SAILING).ShouldBeTrue();
    NextRound(game);
    game.MoveTroop(1, water, ocean).ShouldBe(GameActionResult.Ok);
    NextRound(game);
    game.MoveTroop(1, ocean, shore).ShouldBe(GameActionResult.Ok);
    var landed = game.Troops[shore];
    (landed.Type, landed.Player, landed.City, landed.Veteran, landed.Hp, landed.Moved, landed.Attacked)
      .ShouldBe((TroopType.Defender, 1u, city, true, 18u, true, true));
    game.CarriedTypeAt(shore).ShouldBeNull();
  }

  [Fact]
  public void TestSpecialUnitsHaveShipsOfTheirOwnAndEnemyPortsAreClosed() {
    var (game, city) = SetupVoyage();
    foreach (var (passenger, ship) in new[] {
               (TroopType.Giant, TroopType.Juggernaut), (TroopType.Cloak, TroopType.Dinghy),
               (TroopType.Dagger, TroopType.Pirate), (TroopType.Knight, TroopType.Raft)
             }) {
      game.Troops.SpawnTroop(P(3, 3), 1, city, passenger);
      game.MoveTroop(1, P(3, 3), P(4, 3)).ShouldBe(GameActionResult.Ok);
      (game.Troops[P(4, 3)].Type, game.CarriedTypeAt(P(4, 3))).ShouldBe((ship, passenger));
      NextRound(game);
      game.MoveTroop(1, P(4, 3), P(3, 3)).ShouldBe(GameActionResult.Ok);
      game.Troops[P(3, 3)].Type.ShouldBe(passenger);
      game.Troops.DeleteTroop(P(3, 3));
    }

    game.Grid.ModifyTile(P(4, 3), (ref Tile t) => t.Owner = 2);
    game.Troops.SpawnTroop(P(3, 3), 1, city, TroopType.Warrior);
    game.MoveTroop(1, P(3, 3), P(4, 3)).ShouldBe(GameActionResult.Unreachable);
  }

  [Fact]
  public void TestRaftsBecomeWarshipsInFriendlyWaters() {
    var (game, city) = SetupVoyage();
    var port = P(4, 3);
    game.Troops.SpawnTroop(P(3, 3), 1, city, TroopType.Warrior);
    game.Troops.ModifyTroop(P(3, 3), (ref TroopData t) => t.Hp = 6);
    game.MoveTroop(1, P(3, 3), port).ShouldBe(GameActionResult.Ok);
    game[1]!.Stars = 6;
    game.PerformTileAction(1, port, TileActionKind.UpgradeScout).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research(TechIds.SAILING);
    game[1]!.TechTree.Research(TechIds.NAVIGATION);
    game.PerformTileAction(1, port, TileActionKind.UpgradeBomber).ShouldBe(GameActionResult.NotEnoughStars);

    // Even right after boarding: a refit doesn't take a turn, and doesn't heal.
    game.PerformTileAction(1, port, TileActionKind.UpgradeScout).ShouldBe(GameActionResult.Ok);
    (game.Troops[port].Type, game.Troops[port].Hp, game.CarriedTypeAt(port), game[1]!.Stars)
      .ShouldBe((TroopType.Scout, 6u, TroopType.Warrior, 1));
    game.PerformTileAction(1, port, TileActionKind.UpgradeBomber).ShouldBe(GameActionResult.InvalidTroopType);

    game.Troops.SpawnTroop(P(5, 3), 1, city, TroopType.Raft);
    game[1]!.Stars = 20;
    game.PerformTileAction(1, P(5, 3), TileActionKind.UpgradeBomber).ShouldBe(GameActionResult.TileNotOwned);
  }

  [Fact]
  public void TestFogOfWarVisionRadiusPermanentExplorationAndFirstContact() {
    const uint size = 12;
    var grid = new Grid(size);
    var (cities, troops, tribes, buildings) = (new CityManager(grid), new TroopManager(size), new TribeManager(), new BuildingManager());
    troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());
    tribes.RegisterTribes(EmbeddedResources.LoadTribes().ShouldNotBeNull());
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings().ShouldNotBeNull());
    var techTree = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree().ShouldNotBeNull());

    void RegisterCap(Vector2I pos, int owner) {
      var id = cities.RegisterCity(pos);
      grid.ModifyTile(pos, (ref Tile t) => {
        t.Kind = TileKind.Village;
        t.Modifier = (int)VillageTileModifier.City;
        t.Owner = owner;
        t.Biome = TribeType.Imperius;
      });
      cities.ModifyCity(id, (ref CityData c) => {
        c.Capital = true;
        c.Owner = owner;
        c.Level = 1;
      });
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) {
          var n = pos + P(dx, dy);
          if (n.X is >= 0 and < (int)size && n.Y is >= 0 and < (int)size) {
            grid.ModifyTile(n, (ref Tile t) => {
              if (t.Owner == 0 && t.Kind != TileKind.Village) {
                t.Owner = owner;
                t.City = (int)id;
              }
            });
          }
        }
      }
    }

    RegisterCap(P(1, 1), 1);
    RegisterCap(P(10, 10), 2);
    var game = new Game(grid, cities, troops, tribes, buildings, techTree, [new Player(TribeType.Imperius, 1), new Player(TribeType.Imperius, 2)]);
    game.Start();

    var p1 = game.Players[0];
    var p2 = game.Players[1];
    bool Explored(PlayerState p, Vector2I pos) => p.ExploredTiles.Contains(grid.GridPositionToIndex(pos));

    // Normal land unit reveals radius 1 (3x3).
    var start = P(4, 4);
    var step = P(5, 4);
    var mountain = P(5, 5);
    void See(Vector2I center) {
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) p1.ExploredTiles.Add(grid.GridPositionToIndex(center + P(dx, dy)));
      }
    }
    See(start);
    grid.ModifyTile(mountain, (ref Tile t) => t.Kind = TileKind.Mountain);
    troops.SpawnTroop(start, 1, 0, TroopType.Warrior);
    p1.TechTree.Research(TechIds.CLIMBING).ShouldBeTrue();

    game.MoveTroop(1, start, step).ShouldBe(GameActionResult.Ok);
    Explored(p1, P(6, 5)).ShouldBeTrue();
    Explored(p1, P(7, 5)).ShouldBeFalse();

    // Moving onto a mountain expands vision to radius 2 (5x5).
    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, step, mountain).ShouldBe(GameActionResult.Ok);
    Explored(p1, P(7, 7)).ShouldBeTrue();
    Explored(p1, P(8, 7)).ShouldBeFalse();

    // Exploration is permanent even after the unit leaves.
    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, mountain, start).ShouldBe(GameActionResult.Ok);
    Explored(p1, P(7, 7)).ShouldBeTrue();

    // Scout on water reveals radius 2 (5x5) and triggers symmetric First Contact once (+5 stars to discoverer only).
    var water = P(7, 7);
    var waterNext = P(8, 8);
    grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    grid.ModifyTile(waterNext, (ref Tile t) => t.Kind = TileKind.Water);
    troops.SpawnTroop(water, 1, 0, TroopType.Scout);
    See(water);

    p1.MetPlayers.ShouldBeEmpty();
    p2.MetPlayers.ShouldBeEmpty();

    game.EndTurn(1);
    game.EndTurn(2);
    var p1StarsBefore = p1.Stars;
    var p2StarsBefore = p2.Stars;
    game.MoveTroop(1, water, waterNext).ShouldBe(GameActionResult.Ok);
    Explored(p1, P(10, 10)).ShouldBeTrue();
    p1.MetPlayers.ShouldContain(2);
    p2.MetPlayers.ShouldContain(1);
    p1.Stars.ShouldBe(p1StarsBefore + 5);
    p2.Stars.ShouldBe(p2StarsBefore);

    // Discovering another tile owned by player 2 does not re-trigger First Contact bonus.
    var waterAgain = P(9, 8);
    grid.ModifyTile(waterAgain, (ref Tile t) => t.Kind = TileKind.Water);
    game.EndTurn(1);
    game.EndTurn(2);
    var p1StarsAfterContact = p1.Stars;
    game.MoveTroop(1, waterNext, waterAgain).ShouldBe(GameActionResult.Ok);
    p1.Stars.ShouldBe(p1StarsAfterContact);
  }

  [Fact]
  public void TestNavalKillAdvanceRespectsSailing() {
    var game = NewStartedGame();
    var from = P(3, 3);
    var target = P(4, 3);
    game.Grid.ModifyTile(from, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(target, (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(from, 1, 0, TroopType.Rammer);
    game.Troops.SpawnTroop(target, 2, 0, TroopType.Scout);
    game.Troops.ModifyTroop(target, (ref TroopData t) => t.Hp = 1);

    var coastal = game.Attack(1, from, target);
    (coastal.Result, coastal.DefenderKilled, coastal.AttackerPosition).ShouldBe((GameActionResult.Ok, true, from));

    game.Players[0].TechTree.Research(TechIds.SAILING).ShouldBeTrue();
    game.EndTurn(1);
    game.EndTurn(2);
    game.Troops.SpawnTroop(target, 2, 0, TroopType.Scout);
    game.Troops.ModifyTroop(target, (ref TroopData t) => t.Hp = 1);

    var sailing = game.Attack(1, from, target);
    (sailing.Result, sailing.DefenderKilled, sailing.AttackerPosition).ShouldBe((GameActionResult.Ok, true, target));
  }

  [Fact]
  public void TestForestMagicAllowsHuntingAnimals() {
    var pieces = BuildPieces();
    var elyrionTech = pieces.TechTree.Override([new TechOverride { Replaces = TechIds.HUNTING, Id = TechIds.FOREST_MAGIC }]);
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, elyrionTech, pieces.Players);
    game.Start();

    var cap = CapitalPos(game, 1);
    var animalTile = cap + P(1, 0);
    game.Grid.ModifyTile(animalTile, (ref Tile t) => {
      t.Kind = TileKind.Forest;
      t.Modifier = (int)ForestTileModifier.Animal;
    });
    game.Players[0].Stars = 10;

    game.Build(1, animalTile, BuildingType.Hunting).Result.ShouldBe(GameActionResult.TechLocked);
    game.Players[0].TechTree.Research(TechIds.FOREST_MAGIC).ShouldBeTrue();
    var built = game.Build(1, animalTile, BuildingType.Hunting);
    (built.Result, built.Population).ShouldBe((GameActionResult.Ok, 1u));
  }

  private static (Game Game, Vector2I Ruin) SetupRuin(double luck, TroopType explorer = TroopType.Warrior,
    bool explored = true) {
    var game = NewStartedGame(explored: explored);
    game.Random = new LoadedDice(luck);
    var ruin = P(3, 3);
    game.Grid.ModifyTile(ruin, (ref Tile t) => t.Ruin = true);
    game.Troops.SpawnTroop(ruin, 1, game.CityIdsOf(1).First(), explorer);
    return (game, ruin);
  }

  [Fact]
  public void TestRuinsWaitForSomebodyToExamineThem() {
    var game = NewStartedGame();
    game.Random = new LoadedDice(0);
    var ruin = P(3, 2);
    game.Grid.ModifyTile(ruin, (ref Tile t) => t.Ruin = true);
    game.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Warrior);
    var stars = game[1]!.Stars;

    // Getting there is not enough, and there is no time left to look around on the same turn.
    game.MoveTroop(1, P(2, 2), ruin).ShouldBe(GameActionResult.Ok);
    (game.Grid[ruin].Ruin, game[1]!.Stars).ShouldBe((true, stars));
    game.PerformTileAction(1, ruin, TileActionKind.ExamineRuin).ShouldBe(GameActionResult.TroopAlreadyActed);

    NextRound(game);
    stars = game[1]!.Stars;
    game.PerformTileAction(1, ruin, TileActionKind.ExamineRuin, out var detail).ShouldBe(GameActionResult.Ok);
    ((RuinReward)detail, game[1]!.Stars, game.Grid[ruin].Ruin).ShouldBe((RuinReward.Stars, stars + 10, false));
    (game.Troops[ruin].Moved, game.Troops[ruin].Attacked).ShouldBe((true, true));
    game.PerformTileAction(1, ruin, TileActionKind.ExamineRuin).ShouldBe(GameActionResult.WrongTile);
  }

  [Fact]
  public void TestRuinRewards() {
    // On a map with nothing left to explore there are four things in a ruin: stars, a technology, people, a veteran.
    var (techGame, techRuin) = SetupRuin(0.3);
    var known = techGame[1]!.TechTree.ResearchedIds().Count();
    techGame.PerformTileAction(1, techRuin, TileActionKind.ExamineRuin, out var reward).ShouldBe(GameActionResult.Ok);
    ((RuinReward)reward, techGame[1]!.TechTree.ResearchedIds().Count()).ShouldBe((RuinReward.Tech, known + 1));

    var (popGame, popRuin) = SetupRuin(0.6);
    popGame.PerformTileAction(1, popRuin, TileActionKind.ExamineRuin, out reward).ShouldBe(GameActionResult.Ok);
    var capital = popGame.Cities[popGame.CityIdsOf(1).First()];
    ((RuinReward)reward, capital.Level, capital.Population).ShouldBe((RuinReward.Population, 2, 1));

    var (vetGame, vetRuin) = SetupRuin(0.99, TroopType.Archer);
    vetGame.PerformTileAction(1, vetRuin, TileActionKind.ExamineRuin, out reward).ShouldBe(GameActionResult.Ok);
    var veteran = vetGame.Troops[vetRuin];
    ((RuinReward)reward, veteran.Type, veteran.Veteran, veteran.Hp, veteran.Player, veteran.Moved)
      .ShouldBe((RuinReward.Veteran, TroopType.Swordsman, true, 20u, 1u, true));
    // Whoever found it steps aside.
    vetGame.NeighborsOf(vetRuin).Count(p => vetGame.Troops[p].Type == TroopType.Archer && vetGame.Troops[p].IsValid())
      .ShouldBe(1);

    // With fog around, an explorer may come out too.
    var (fogGame, fogRuin) = SetupRuin(0.7, explored: false);
    var seen = fogGame[1]!.ExploredTiles.Count;
    fogGame.PerformTileAction(1, fogRuin, TileActionKind.ExamineRuin, out reward).ShouldBe(GameActionResult.Ok);
    ((RuinReward)reward).ShouldBe(RuinReward.Explorer);
    fogGame[1]!.ExploredTiles.Count.ShouldBeGreaterThan(seen + 9);
  }

  [Fact]
  public void TestSunkenRuinsHoldACrew() {
    var game = NewStartedGame();
    game.Random = new LoadedDice(0.99);
    var ruin = P(3, 4);
    foreach (var water in new[] { ruin, P(4, 4) }) game.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(ruin, (ref Tile t) => t.Ruin = true);
    game.Troops.SpawnTroop(ruin, 1, 0, TroopType.Raft);
    game.PerformTileAction(1, ruin, TileActionKind.ExamineRuin, out var reward).ShouldBe(GameActionResult.Ok);
    var ship = game.Troops[ruin];
    ((RuinReward)reward, ship.Type, ship.Veteran, ship.Hp, game.CarriedTypeAt(ruin))
      .ShouldBe((RuinReward.Veteran, TroopType.Rammer, true, 15u, TroopType.Warrior));
    game.Troops[P(4, 4)].Type.ShouldBe(TroopType.Raft);
  }

  [Fact]
  public void TestMindBenderConvert() {
    var game = NewStartedGame();
    var (p1CityId, p2CityId) = (game.CityIdsOf(1).First(), game.CityIdsOf(2).First());
    var target = CapitalPos(game, 2);
    var healerPos = target + P(-1, 0);
    game.Troops.SpawnTroop(healerPos, 1, p1CityId, TroopType.MindBender);
    var garrison = game.Cities[p1CityId].Troops;
    game.Cities[p2CityId].Troops.ShouldBe(1);

    var result = game.Attack(1, healerPos, target);
    (result.Result, result.AttackerKilled, result.DefenderKilled, result.AttackerPosition)
      .ShouldBe((GameActionResult.Ok, false, false, healerPos));
    // The convert moves in with the mind bender.
    var converted = game.Troops[target];
    (converted.Player, converted.City, converted.Moved, converted.Attacked).ShouldBe((1u, p1CityId, true, true));
    (game.Cities[p2CityId].Troops, game.Cities[p1CityId].Troops).ShouldBe((0, garrison + 1));
    game.Troops[healerPos].Attacked.ShouldBeTrue();
  }

  [Fact]
  public void TestBomberSplashDamage() {
    var game = NewStartedGame();
    var (bomber, primary, splashSurvivor, splashKilled, friendly) = (P(2, 2), P(4, 2), P(5, 2), P(4, 3), P(4, 1));
    game.Grid.ModifyTile(bomber, (ref Tile t) => t.Kind = TileKind.Water);
    game.Troops.SpawnTroop(bomber, 1, 0, TroopType.Bomber);
    game.Troops.SpawnTroop(primary, 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(splashSurvivor, 2, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(splashKilled, 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(splashKilled, (ref TroopData t) => t.Hp = 1);
    game.Troops.SpawnTroop(friendly, 1, 0, TroopType.Warrior);

    var result = game.Attack(1, bomber, primary);
    result.Result.ShouldBe(GameActionResult.Ok);
    result.DefenderHp.ShouldBe(2u);
    game.Troops[splashSurvivor].Hp.ShouldBe(6u);
    game.Troops[splashKilled].IsValid().ShouldBeFalse();
    game.Troops[friendly].Hp.ShouldBe(10u);
    (game.GetTroopNote(bomber).Kills, game[1]!.Kills).ShouldBe((1u, 1u));
  }

  [Fact]
  public void TestSurprisePreventsRetaliation() {
    var (game, a, d) = SetupDuel(TroopType.Dagger, TroopType.Warrior);
    var result = game.Attack(1, a, d);
    (result.Result, result.DefenderKilled, result.AttackerHp, game.Troops[a].Hp)
      .ShouldBe((GameActionResult.Ok, false, 10u, 10u));
  }

  [Fact]
  public void TestVeteransNeedThreeKillsAndAPromotion() {
    var (game, a, d) = SetupDuel(TroopType.Warrior, TroopType.Warrior, defHp: 1);
    game.Troops.ModifyTroop(a, (ref TroopData t) => t.Hp = 4);

    var position = a;
    for (var kills = 1u; kills <= 3; kills++) {
      game.PerformTileAction(1, position, TileActionKind.Promote).ShouldBe(GameActionResult.NotEnoughKills);
      var kill = game.Attack(1, position, d);
      (kill.Result, kill.DefenderKilled, kill.AttackerHp, kill.AttackerPosition)
        .ShouldBe((GameActionResult.Ok, true, 4u, d));
      (game.GetTroopNote(d).Kills, game.Troops[d].Veteran).ShouldBe((kills, false));
      (position, d) = (d, d + P(1, 0));
      if (kills == 3) break;
      game.Troops.SpawnTroop(d, 2, 0, TroopType.Warrior);
      game.Troops.ModifyTroop(d, (ref TroopData t) => t.Hp = 1);
      game.Troops.ModifyTroop(position, (ref TroopData t) => t.Attacked = false);
    }

    // It costs nothing, not even the turn: all the health back, and more of it.
    game.Troops[position].Attacked.ShouldBeTrue();
    game.PerformTileAction(1, position, TileActionKind.Promote).ShouldBe(GameActionResult.Ok);
    (game.Troops[position].Veteran, game.Troops[position].Hp).ShouldBe((true, 15u));
    game.PerformTileAction(1, position, TileActionKind.Promote).ShouldBe(GameActionResult.NothingToDo);
    // It has earned a name, and nobody else of this player will have the same one.
    (game.GetTroopNote(position).Name, game.GetTroopNote(position).Kills, game[1]!.Veterans).ShouldBe((1u, 3u, 1u));
  }

  [Fact]
  public void TestStrikingBackCountsAsAKillAndGiantsStayGiants() {
    var (game, a, d) = SetupDuel(TroopType.Warrior, TroopType.Giant);
    game.Troops.ModifyTroop(a, (ref TroopData t) => t.Hp = 1);
    var charge = game.Attack(1, a, d);
    (charge.Result, charge.AttackerKilled, charge.DefenderKilled).ShouldBe((GameActionResult.Ok, true, false));
    (game.GetTroopNote(d).Kills, game[2]!.Kills, game[1]!.Kills).ShouldBe((1u, 1u, 0u));

    game.ModifyTroopNote(d, (ref TroopNote note) => note.Kills = 5);
    game.EndTurn(1);
    game.PerformTileAction(2, d, TileActionKind.Promote).ShouldBe(GameActionResult.NothingToDo);
  }

  [Theory]
  [InlineData(TileKind.Forest, "archery")]
  [InlineData(TileKind.Mountain, TechIds.CLIMBING)]
  [InlineData(TileKind.Water, "aquatism")]
  [InlineData(TileKind.Ocean, "aquatism")]
  public void TestTerrainDefenseBonuses(TileKind tileKind, string techId) {
    var (noTechGame, a1, d1) = SetupDuel(TroopType.Warrior, TroopType.Swordsman, defTile: tileKind);
    var withoutTech = noTechGame.Attack(1, a1, d1);

    var (withTechGame, a2, d2) = SetupDuel(TroopType.Warrior, TroopType.Swordsman, defTile: tileKind);
    withTechGame.Players[1].TechTree.Research(techId).ShouldBeTrue();
    var withTech = withTechGame.Attack(1, a2, d2);

    withoutTech.Result.ShouldBe(GameActionResult.Ok);
    withTech.Result.ShouldBe(GameActionResult.Ok);
    withTech.DefenderHp.ShouldBeGreaterThan(withoutTech.DefenderHp);
  }

  [Fact]
  public void TestElyrionDragonTamingOverrideAllowsTrainingKnight() {
    var pieces = BuildPieces();
    var players = new Player[] { new(TribeType.Elyrion, 1), new(TribeType.Imperius, 2) };
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree, players);
    game.Start();

    var cap = CapitalPos(game, 1);
    game.MoveTroop(1, cap, cap + P(1, 0)).ShouldBe(GameActionResult.Ok);
    game.Players[0].Stars = 100;

    game.TrainTroop(1, cap, TroopType.Knight).ShouldBe(GameActionResult.TechLocked);
    game.Players[0].TechTree.Research(TechIds.DRAGON_TAMING).ShouldBeTrue();
    game.TrainTroop(1, cap, TroopType.Knight).ShouldBe(GameActionResult.Ok);
    game.Troops[cap].Type.ShouldBe(TroopType.Knight);
  }

  [Fact]
  public void TestGiantsLandWithABang() {
    var (game, city) = SetupVoyage();
    var (land, port) = (P(3, 3), P(4, 3));
    game.Troops.SpawnTroop(land, 1, city, TroopType.Giant);
    game.Troops.ModifyTroop(land, (ref TroopData t) => t.Hp = 32);
    game.Troops.SpawnTroop(P(5, 2), 2, 0, TroopType.Warrior);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    var embarked = game.Troops[port];
    (embarked.Type, embarked.Hp, embarked.Moved, embarked.Attacked)
      .ShouldBe((TroopType.Juggernaut, 32u, true, true));
    var stomped = game.Troops[P(5, 2)].Hp;
    stomped.ShouldBeLessThan(10u);

    NextRound(game);
    game.MoveTroop(1, port, P(4, 2)).ShouldBe(GameActionResult.Ok);
    (game.Troops[P(4, 2)].Type, game.Troops[P(4, 2)].Hp >= 32).ShouldBe((TroopType.Giant, true));
    game.Troops[P(5, 2)].Hp.ShouldBeLessThan(stomped + 2);
  }
}
