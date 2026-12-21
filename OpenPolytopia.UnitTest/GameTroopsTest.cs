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

  [Fact]
  public void TestEmbarkNavigationAndDisembark() {
    var game = NewStartedGame();
    var p1City = game.CityIdsOf(1).First();
    var land = P(3, 3);
    var port = P(4, 3);
    var water = P(5, 3);
    var ocean = P(6, 3);
    var shore = P(7, 3);

    game.Grid.ModifyTile(port, (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    game.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(ocean, (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Grid.ModifyTile(shore, (ref Tile t) => t.Kind = TileKind.Field);

    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Warrior);
    game.Troops.SetVeteran(land);
    game.Troops.ModifyTroop(land, (ref TroopData t) => t.Hp = 12);

    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    var embarked = game.Troops[port];
    (embarked.Type, embarked.Player, embarked.City, embarked.Veteran, embarked.Hp, embarked.Moved, embarked.Attacked)
      .ShouldBe((TroopType.Scout, 1u, p1City, true, 12u, true, true));

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, ocean).ShouldBe(GameActionResult.Unreachable);
    game.MoveTroop(1, port, water).ShouldBe(GameActionResult.Ok);

    game.Players[0].TechTree.Research(TroopMovement.NAVIGATION).ShouldBeTrue();
    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, water, ocean).ShouldBe(GameActionResult.Ok);

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, ocean, shore).ShouldBe(GameActionResult.Ok);
    var disembarked = game.Troops[shore];
    (disembarked.Type, disembarked.Player, disembarked.City, disembarked.Veteran, disembarked.Hp, disembarked.Moved, disembarked.Attacked)
      .ShouldBe((TroopType.Warrior, 1u, p1City, true, 12u, true, true));

    var enemyPort = P(2, 4);
    game.Grid.ModifyTile(enemyPort, (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 2;
    });
    game.Troops.SpawnTroop(P(2, 3), 1, p1City, TroopType.Warrior);
    game.MoveTroop(1, P(2, 3), enemyPort).ShouldBe(GameActionResult.Unreachable);

    game.Players[0].TechTree.Research(TroopMovement.RAMMING).ShouldBeTrue();
    game.Players[0].TechTree.Research(TroopMovement.SMITHERY).ShouldBeTrue();
    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Warrior);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    game.Troops[port].Type.ShouldBe(TroopType.Rammer);
    game.CarriedTypeAt(port).ShouldBe(TroopType.Warrior);

    var landFromRammer = P(4, 4);
    game.Grid.ModifyTile(landFromRammer, (ref Tile t) => t.Kind = TileKind.Field);
    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, landFromRammer).ShouldBe(GameActionResult.Ok);
    game.Troops[landFromRammer].Type.ShouldBe(TroopType.Warrior);
    game.CarriedTypeAt(landFromRammer).ShouldBeNull();

    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Swordsman);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    game.Troops[port].Type.ShouldBe(TroopType.Rammer);
    game.CarriedTypeAt(port).ShouldBe(TroopType.Swordsman);

    var landFromSwordsman = P(4, 2);
    game.Grid.ModifyTile(landFromSwordsman, (ref Tile t) => t.Kind = TileKind.Field);
    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, landFromSwordsman).ShouldBe(GameActionResult.Ok);
    game.Troops[landFromSwordsman].Type.ShouldBe(TroopType.Swordsman);
    game.CarriedTypeAt(landFromSwordsman).ShouldBeNull();

    game.Troops.SpawnTroop(water, 1, p1City, TroopType.Juggernaut);
    game.Grid.ModifyTile(P(5, 4), (ref Tile t) => t.Kind = TileKind.Field);
    game.MoveTroop(1, water, P(5, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(5, 4)].Type.ShouldBe(TroopType.Giant);
  }

  [Fact]
  public void TestNavalCarriedTypePreservesUnitAcrossMoveKillAndDisembark() {
    var game = NewStartedGame();
    var p1City = game.CityIdsOf(1).First();
    var land = P(3, 3);
    var port = P(4, 3);
    var water1 = P(5, 3);
    var water2 = P(5, 4);
    var shore = P(6, 4);
    var knightShore = P(4, 2);

    game.Grid.ModifyTile(port, (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    game.Grid.ModifyTile(water1, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(water2, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(shore, (ref Tile t) => t.Kind = TileKind.Field);
    game.Grid.ModifyTile(knightShore, (ref Tile t) => t.Kind = TileKind.Field);

    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Archer);
    game.Troops.SetVeteran(land);
    game.Troops.ModifyTroop(land, (ref TroopData t) => t.Hp = 12);

    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    game.Troops[port].Type.ShouldBe(TroopType.Scout);
    game.CarriedTypeAt(port).ShouldBe(TroopType.Archer);

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, water1).ShouldBe(GameActionResult.Ok);
    game.CarriedTypeAt(port).ShouldBeNull();
    game.CarriedTypeAt(water1).ShouldBe(TroopType.Archer);

    game.EndTurn(1);
    game.EndTurn(2);
    game.Troops.SpawnTroop(water2, 2, 0, TroopType.Scout);
    game.Troops.ModifyTroop(water2, (ref TroopData t) => t.Hp = 1);
    var kill = game.Attack(1, water1, water2);
    (kill.Result, kill.DefenderKilled, kill.AttackerPosition).ShouldBe((GameActionResult.Ok, true, water2));
    game.CarriedTypeAt(water1).ShouldBeNull();
    game.CarriedTypeAt(water2).ShouldBe(TroopType.Archer);

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, water2, shore).ShouldBe(GameActionResult.Ok);
    var disembarked = game.Troops[shore];
    (disembarked.Type, disembarked.Player, disembarked.City, disembarked.Veteran, disembarked.Hp)
      .ShouldBe((TroopType.Archer, 1u, p1City, true, 12u));
    game.CarriedTypeAt(shore).ShouldBeNull();

    game.Players[0].TechTree.Research(TroopMovement.RAMMING).ShouldBeTrue();
    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Knight);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    game.Troops[port].Type.ShouldBe(TroopType.Rammer);
    game.CarriedTypeAt(port).ShouldBe(TroopType.Knight);

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, knightShore).ShouldBe(GameActionResult.Ok);
    game.Troops[knightShore].Type.ShouldBe(TroopType.Knight);
    game.CarriedTypeAt(knightShore).ShouldBeNull();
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
  public void TestNavalKillAdvanceRespectsNavigation() {
    var game = NewStartedGame();
    var from = P(3, 3);
    var target = P(4, 3);
    game.Grid.ModifyTile(from, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(target, (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(from, 1, 0, TroopType.Rammer);
    game.Troops.SpawnTroop(target, 2, 0, TroopType.Scout);
    game.Troops.ModifyTroop(target, (ref TroopData t) => t.Hp = 1);

    var noNav = game.Attack(1, from, target);
    (noNav.Result, noNav.DefenderKilled, noNav.AttackerPosition).ShouldBe((GameActionResult.Ok, true, from));

    game.Players[0].TechTree.Research(TroopMovement.NAVIGATION).ShouldBeTrue();
    game.EndTurn(1);
    game.EndTurn(2);
    game.Troops.SpawnTroop(target, 2, 0, TroopType.Scout);
    game.Troops.ModifyTroop(target, (ref TroopData t) => t.Hp = 1);

    var withNav = game.Attack(1, from, target);
    (withNav.Result, withNav.DefenderKilled, withNav.AttackerPosition).ShouldBe((GameActionResult.Ok, true, target));
  }

  [Fact]
  public void TestForestMagicAllowsHuntingAnimals() {
    var pieces = BuildPieces();
    var elyrionTech = pieces.TechTree.Override([new TechOverride { Replaces = TroopMovement.HUNTING, Id = TroopMovement.FOREST_MAGIC }]);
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
    game.Players[0].TechTree.Research(TroopMovement.FOREST_MAGIC).ShouldBeTrue();
    var built = game.Build(1, animalTile, BuildingType.Hunting);
    (built.Result, built.Population).ShouldBe((GameActionResult.Ok, 1u));
  }

  [Fact]
  public void TestRuinsExplorationRewards() {
    // roll == 0: (1 + 3*7 + 2*13) % 3 = 48 % 3 = 0 -> +10 Stars
    var starsGame = NewStartedGame();
    var starsRuin = P(3, 2);
    starsGame.Grid.ModifyTile(starsRuin, (ref Tile t) => t.Ruin = true);
    starsGame.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Warrior);
    var starsBefore = starsGame.Players[0].Stars;
    var starsScoreBefore = starsGame.Players[0].Score.ScoreValue;
    var starsExploredBefore = starsGame.Players[0].ExploredTiles.Count;
    starsGame.MoveTroop(1, P(2, 2), starsRuin).ShouldBe(GameActionResult.Ok);
    var starsNewlyExplored = starsGame.Players[0].ExploredTiles.Count - starsExploredBefore;
    starsGame.Grid[starsRuin].Ruin.ShouldBeFalse();
    starsGame.Players[0].Stars.ShouldBe(starsBefore + 10);
    starsGame.Players[0].Score.ScoreValue.ShouldBe(
      starsScoreBefore + (starsNewlyExplored * ScoreType.DiscoveredTile.ToInt()) + ScoreType.ClaimedTile.ToInt());

    // roll == 1: (1 + 4*7 + 2*13) % 3 = 55 % 3 = 1 -> cheapest researchable tech
    var techGame = NewStartedGame();
    var techRuin = P(4, 2);
    techGame.Grid.ModifyTile(techRuin, (ref Tile t) => t.Ruin = true);
    techGame.Troops.SpawnTroop(P(3, 2), 1, 0, TroopType.Warrior);
    var researchedBefore = techGame.Players[0].TechTree.ResearchedIds().Count();
    var techScoreBefore = techGame.Players[0].Score.ScoreValue;
    var techExploredBefore = techGame.Players[0].ExploredTiles.Count;
    var techStarsBefore = techGame.Players[0].Stars;
    techGame.MoveTroop(1, P(3, 2), techRuin).ShouldBe(GameActionResult.Ok);
    var techNewlyExplored = techGame.Players[0].ExploredTiles.Count - techExploredBefore;
    var techContactBonus = techGame.Players[0].MetPlayers.Contains(2) ? 5 : 0;
    techGame.Grid[techRuin].Ruin.ShouldBeFalse();
    techGame.Players[0].Stars.ShouldBe(techStarsBefore + techContactBonus);
    techGame.Players[0].TechTree.ResearchedIds().Count().ShouldBe(researchedBefore + 1);
    techGame.Players[0].TechTree.HasResearched(TechIds.CLIMBING).ShouldBeTrue();
    techGame.Players[0].Score.ScoreValue.ShouldBe(
      techScoreBefore + (techNewlyExplored * ScoreType.DiscoveredTile.ToInt()) +
      ScoreType.DiscoveredNewTech.ToInt() + ScoreType.ClaimedTile.ToInt());

    // roll == 2: (1 + 2*7 + 2*13) % 3 = 41 % 3 = 2 -> +3 Pop to nearest owned city
    var popGame = NewStartedGame();
    var popRuin = P(2, 2);
    var nearCityId = popGame.CityIdsOf(1).First();
    var farCityId = popGame.Cities.RegisterCity(P(6, 6));
    popGame.Grid.ModifyTile(P(6, 6), (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Owner = 1;
    });
    popGame.Cities.ModifyCity(farCityId, (ref CityData c) => {
      c.Owner = 1;
      c.Level = 1;
    });
    popGame.Grid.ModifyTile(popRuin, (ref Tile t) => t.Ruin = true);
    popGame.Troops.SpawnTroop(P(2, 3), 1, 0, TroopType.Warrior);
    popGame.MoveTroop(1, P(2, 3), popRuin).ShouldBe(GameActionResult.Ok);
    popGame.Grid[popRuin].Ruin.ShouldBeFalse();
    (popGame.Cities[nearCityId].Level, popGame.Cities[nearCityId].Population).ShouldBe((2, 1));
    (popGame.Cities[farCityId].Level, popGame.Cities[farCityId].Population).ShouldBe((1, 0));

    // Exploring a ruin by advancing after a kill
    var killGame = NewStartedGame();
    killGame.Grid.ModifyTile(starsRuin, (ref Tile t) => t.Ruin = true);
    killGame.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Warrior);
    killGame.Troops.SpawnTroop(starsRuin, 2, 0, TroopType.Warrior);
    killGame.Troops.ModifyTroop(starsRuin, (ref TroopData t) => t.Hp = 1);
    var killStarsBefore = killGame.Players[0].Stars;
    var killResult = killGame.Attack(1, P(2, 2), starsRuin);
    (killResult.DefenderKilled, killResult.AttackerPosition).ShouldBe((true, starsRuin));
    killGame.Grid[starsRuin].Ruin.ShouldBeFalse();
    killGame.Players[0].Stars.ShouldBe(killStarsBefore + 10);
  }

  [Fact]
  public void TestMindBenderConvert() {
    var game = NewStartedGame();
    var p2CityId = game.CityIdsOf(2).First();
    var target = CapitalPos(game, 2);
    var healerPos = target + P(-1, 0);
    game.Troops.SpawnTroop(healerPos, 1, 0, TroopType.MindBender);
    game.Cities[p2CityId].Troops.ShouldBe(1);

    var result = game.Attack(1, healerPos, target);
    (result.Result, result.AttackerKilled, result.DefenderKilled, result.AttackerPosition)
      .ShouldBe((GameActionResult.Ok, false, false, healerPos));
    var converted = game.Troops[target];
    (converted.Player, converted.City, converted.Moved, converted.Attacked).ShouldBe((1u, 0u, true, true));
    game.Cities[p2CityId].Troops.ShouldBe(0);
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
    (game.Troops[bomber].Veteran, game.Troops[bomber].Hp).ShouldBe((true, 15u));
  }

  [Fact]
  public void TestSurprisePreventsRetaliation() {
    var (game, a, d) = SetupDuel(TroopType.Dagger, TroopType.Warrior);
    var result = game.Attack(1, a, d);
    (result.Result, result.DefenderKilled, result.AttackerHp, game.Troops[a].Hp)
      .ShouldBe((GameActionResult.Ok, false, 10u, 10u));
  }

  [Fact]
  public void TestVeteranPromotionAndDoesNotHealAgain() {
    var (game, a, d) = SetupDuel(TroopType.Warrior, TroopType.Warrior, defHp: 1);
    game.Troops.ModifyTroop(a, (ref TroopData t) => t.Hp = 4);

    var firstKill = game.Attack(1, a, d);
    (firstKill.Result, firstKill.DefenderKilled, firstKill.AttackerHp, firstKill.AttackerPosition)
      .ShouldBe((GameActionResult.Ok, true, 15u, d));
    (game.Troops[d].Veteran, game.Troops[d].Hp).ShouldBe((true, 15u));

    var nextTarget = d + P(1, 0);
    game.Troops.SpawnTroop(nextTarget, 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(nextTarget, (ref TroopData t) => t.Hp = 1);
    game.Troops.ModifyTroop(d, (ref TroopData t) => {
      t.Hp = 6;
      t.Attacked = false;
    });

    var secondKill = game.Attack(1, d, nextTarget);
    (secondKill.Result, secondKill.DefenderKilled, secondKill.AttackerHp, game.Troops[nextTarget].Hp)
      .ShouldBe((GameActionResult.Ok, true, 6u, 6u));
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
    game.Players[0].TechTree.Research(TroopMovement.DRAGON_TAMING).ShouldBeTrue();
    game.TrainTroop(1, cap, TroopType.Knight).ShouldBe(GameActionResult.Ok);
    game.Troops[cap].Type.ShouldBe(TroopType.Knight);
  }

  [Fact]
  public void TestGiantEmbarksAsJuggernautAndDisembarksAsGiant() {
    var game = NewStartedGame();
    var p1City = game.CityIdsOf(1).First();
    var land = P(3, 3);
    var port = P(4, 3);
    var shore = P(5, 3);

    game.Grid.ModifyTile(land, (ref Tile t) => t.Kind = TileKind.Field);
    game.Grid.ModifyTile(port, (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    game.Grid.ModifyTile(shore, (ref Tile t) => t.Kind = TileKind.Field);

    game.Players[0].TechTree.Research(TroopMovement.RAMMING).ShouldBeTrue();
    game.Players[0].TechTree.Research(TroopMovement.SMITHERY).ShouldBeTrue();

    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Giant);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    var embarked = game.Troops[port];
    (embarked.Type, embarked.Hp, embarked.Moved, embarked.Attacked)
      .ShouldBe((TroopType.Juggernaut, 40u, true, true));

    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, shore).ShouldBe(GameActionResult.Ok);
    var disembarked = game.Troops[shore];
    (disembarked.Type, disembarked.Hp, disembarked.Moved, disembarked.Attacked)
      .ShouldBe((TroopType.Giant, 40u, true, true));

    game.Troops.SpawnTroop(land, 1, p1City, TroopType.Giant);
    game.Troops.ModifyTroop(land, (ref TroopData t) => t.Hp = 32);
    game.MoveTroop(1, land, port).ShouldBe(GameActionResult.Ok);
    var damagedEmbarked = game.Troops[port];
    (damagedEmbarked.Type, damagedEmbarked.Hp, damagedEmbarked.Moved, damagedEmbarked.Attacked)
      .ShouldBe((TroopType.Juggernaut, 32u, true, true));
  }
}
