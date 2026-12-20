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

    var landFromRammer = P(4, 4);
    game.Grid.ModifyTile(landFromRammer, (ref Tile t) => t.Kind = TileKind.Field);
    game.EndTurn(1);
    game.EndTurn(2);
    game.MoveTroop(1, port, landFromRammer).ShouldBe(GameActionResult.Ok);
    game.Troops[landFromRammer].Type.ShouldBe(TroopType.Swordsman);

    game.Troops.SpawnTroop(water, 1, p1City, TroopType.Juggernaut);
    game.Grid.ModifyTile(P(5, 4), (ref Tile t) => t.Kind = TileKind.Field);
    game.MoveTroop(1, water, P(5, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(5, 4)].Type.ShouldBe(TroopType.Giant);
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
}
