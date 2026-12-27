namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Whoever sneaks around: through forests, past enemies, and into their cities.</summary>
public class CloakTest {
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
    game.GetTroopNote(P(3, 3)).Carried.ShouldBe(TroopType.Cloak);

    NextRound(game);
    game.MoveTroop(1, P(3, 3), P(4, 3)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(4, 3)].Type.ShouldBe(TroopType.Cloak);
    game.GetTroopNote(P(4, 3)).Carried.ShouldBeNull();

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
    checkGame[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
    checkGame[1]!.MetPlayers.Add(2);
    checkGame[2]!.MetPlayers.Add(1);
    checkGame.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Cloak);
    checkGame.Troops.SpawnTroop(P(2, 1), 1, 0, TroopType.Cloak);

    checkGame.Attack(1, P(3, 3), P(3, 4)).Result.ShouldBe(GameActionResult.NoTarget);
    checkGame.Attack(1, P(2, 1), CapitalPos(checkGame, 1)).Result.ShouldBe(GameActionResult.NotEnemy);

    Found(checkGame, P(3, 4));
    checkGame.Attack(1, P(3, 3), P(3, 4)).Result.ShouldBe(GameActionResult.NotEnemy);

    Found(checkGame, P(4, 3), owner: 2, level: 2);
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
      var somebody = new Troop { MaxHp = 10, Attack = 2, Defense = 2, Movement = 2, Range = 1, Skills = skills };
      var troops = new TroopManager(SIZE, new TroopCatalog(new() { Troops = [new() { Type = TroopType.Warrior, Troop = somebody }] }));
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
}
