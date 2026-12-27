namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Everything that crawls, stings and explodes.</summary>
public class CymantiTest {
  [Fact]
  public void TestCymantiAlgaeFungiPoisonAndBoost() {
    var game = NewMatch(TribeType.Cymanti, TribeType.Imperius, TribeType.Cymanti);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Shaman);
    game[1]!.TechTree.HasResearched(TechIds.FARMING).ShouldBeTrue();

    // Building Algae costs 5★, sets TileOverlay.Algae, lets Cymanti cross & connect cities, stops non-Cymanti.
    var p1City2Pos = P(5, 1);
    var p1City2Id = Found(game, p1City2Pos, owner: 1, level: 1, land: 1);
    foreach (var algaePos in (Vector2I[])[P(2, 1), P(3, 1), P(4, 1)]) {
      game.Grid.ModifyTile(algaePos, (ref Tile t) => {
        t.Kind = TileKind.Water;
        t.Owner = 1;
        t.City = (int)(algaePos.X <= 2 ? p1CapId : p1City2Id);
      });
    }
    game[1]!.Stars = 20;
    Teach(game, 1, TechIds.FISHING);
    game.Build(1, P(2, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(15);
    game.GetOverlay(P(2, 1)).ShouldBe(TileOverlay.Algae);
    game.Build(1, P(3, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(4, 1), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    // Nobody lives on them, but whatever connects two cities makes both of them grow.
    game.Cities[p1City2Id].Connected.ShouldBeTrue();
    (game.Cities[p1CapId].Level, game.Cities[p1CapId].Population).ShouldBe((1, 1));

    // Cymanti Rider moves straight across Algae without stopping; Imperius Rider stops on Algae.
    foreach (var pos in (Vector2I[])[P(1, 3), P(2, 3), P(3, 3)]) {
      game.Grid.ModifyTile(pos, (ref Tile t) => t.Kind = pos.X == 2 ? TileKind.Water : TileKind.Field);
    }
    game.Board.SetOverlay(P(2, 3), TileOverlay.Algae);
    game.Troops.SpawnTroop(P(1, 3), 1, 0, TroopType.Rider);
    game.ReachableTiles(1, P(1, 3)).ShouldContain(P(3, 3));

    game.Troops.SpawnTroop(P(1, 4), 2, 0, TroopType.Rider);
    game.Grid.ModifyTile(P(2, 4), (ref Tile t) => t.Kind = TileKind.Water);
    game.Board.SetOverlay(P(2, 4), TileOverlay.Algae);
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
    game.Board.SetOverlay(fungiPos, TileOverlay.Spores);
    var starsBeforeFungi = game[1]!.Stars;
    var popBeforeFungi = PeopleOf(game);
    game.Build(1, fungiPos, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
    game[1]!.Stars.ShouldBe(starsBeforeFungi - 5);
    game.GetOverlay(fungiPos).ShouldBe(TileOverlay.None);
    PeopleOf(game).ShouldBe(popBeforeFungi + 1);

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
    var wallGame = NewMatch(TribeType.Cymanti);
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
    wallGame.Board.SetTroopStatus(p2Cap, TroopStatusFlags.Poisoned);
    var poisonedAttack = wallGame.Attack(1, P(5, 1), p2Cap);
    poisonedAttack.Result.ShouldBe(GameActionResult.Ok);
    var poisonedDamage = wallGame.Troops[TroopType.Defender].MaxHp - poisonedAttack.DefenderHp;
    poisonedDamage.ShouldBeGreaterThan(normalDamage);

    // A night's rest gets rid of the poison first, and only the next one closes the wounds.
    var healGame = NewMatch(TribeType.Cymanti);
    healGame.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);
    healGame.Troops.ModifyTroop(P(4, 4), (ref TroopData d) => d.Hp = 5);
    healGame.Board.SetTroopStatus(P(4, 4), TroopStatusFlags.Poisoned);
    NextRound(healGame);
    healGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeFalse();
    healGame.Troops[P(4, 4)].Hp.ShouldBe(5u);
    NextRound(healGame);
    healGame.Troops[P(4, 4)].Hp.ShouldBe(7u);

    // Swarm: the shaman spends its turn to give its neighbors one step more, and not a bit of strength.
    var boostGame = NewMatch(TribeType.Cymanti);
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
    boostedAtk.DefenderHp.ShouldBe(normalAtk.DefenderHp);

    // It lasts until somebody attacks the unit, no matter how many turns go by.
    NextRound(boostGame);
    boostGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Boosted).ShouldBeTrue();
    boostGame.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    boostGame.Attack(2, P(5, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    boostGame.GetTroopStatus(P(4, 4)).HasFlag(TroopStatusFlags.Boosted).ShouldBeFalse();
  }

  [Fact]
  public void TestCymantiCentipedeEatChainPromotionAndExplode() {
    var game = NewMatch(TribeType.Cymanti);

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
    game.Board.SegmentsOf(P(3, 4)).ShouldBe([P(2, 4)]);

    NextRound(game);
    game.MoveTroop(1, P(3, 4), P(4, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(3, 4)].Type.ShouldBe(TroopType.Segment);
    game.Troops[P(2, 4)].IsValid().ShouldBeFalse();
    game.Board.SegmentsOf(P(4, 4)).ShouldBe([P(3, 4)]);

    // Killing 2nd enemy grows chain to 2 segments.
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(5, 4), (ref TroopData d) => d.Hp = 1);
    var eat2 = game.Attack(1, P(4, 4), P(5, 4));
    eat2.Result.ShouldBe(GameActionResult.Ok);
    eat2.DefenderKilled.ShouldBeTrue();
    game.Board.SegmentsOf(P(5, 4)).ShouldBe([P(4, 4), P(3, 4)]);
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
    game.Board.SegmentsOf(P(4, 4)).ShouldBe([P(3, 4)]);

    // Explode on Boomchi (water) deletes self, deals 50% AoE melee damage + Poisoned, leaves Algae.
    var explodeGame = NewMatch(TribeType.Cymanti);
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
}
