namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>What every unit does that the others don't.</summary>
public class UnitSkillsTest {
  private static readonly Vector2I _here = P(3, 4);
  private static readonly Vector2I _there = P(4, 4);

  private static Game NewMatch(TribeType first, TribeType second = TribeType.Imperius) {
    var pieces = BuildPieces();
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(first, 1), new Player(second, 2)]);
    game.Start();
    ExploreAll(game);
    return game;
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  private static void Put(Game game, Vector2I position, uint player, TroopType type, uint? hp = null) {
    game.Troops.SpawnTroop(position, player, 0, type);
    if (hp is { } value) game.Troops.ModifyTroop(position, (ref TroopData t) => t.Hp = value);
  }

  private static void SetKind(Game game, TileKind kind, params Vector2I[] positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = kind);
  }

  [Theory]
  [InlineData(TroopType.Rider)]
  [InlineData(TroopType.Amphibian)]
  [InlineData(TroopType.Hexapod)]
  public void TestEscapeWorksEvenAfterHavingMoved(TroopType type) {
    var game = NewMatch(TribeType.Imperius);
    Put(game, P(2, 4), 1, type);
    // Frozen, so that nobody dies here.
    Put(game, _there, 2, TroopType.Giant);
    game.SetTroopStatus(_there, TroopStatusFlags.Frozen);
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    game.MoveTroop(1, _here, P(2, 4)).ShouldBe(GameActionResult.TroopAlreadyMoved);
    game.Attack(1, _here, _there).Result.ShouldBe(GameActionResult.Ok);

    // The attack is over, but there is time to get away. Once.
    game.Attack(1, _here, _there).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
    game.ReachableTiles(1, _here).ShouldContain(P(2, 4));
    game.MoveTroop(1, _here, P(2, 4)).ShouldBe(GameActionResult.Ok);
    game.MoveTroop(1, P(2, 4), P(2, 3)).ShouldBe(GameActionResult.TroopAlreadyMoved);
  }

  [Fact]
  public void TestPersistKeepsAttackingButStaysOnTheSpot() {
    var game = NewMatch(TribeType.Imperius);
    Put(game, _here, 1, TroopType.Knight);
    Put(game, _there, 2, TroopType.Warrior, hp: 1);
    Put(game, P(5, 4), 2, TroopType.Warrior, hp: 1);
    game.Attack(1, _here, _there).DefenderKilled.ShouldBeTrue();
    game.ReachableTiles(1, _there).ShouldBeEmpty();
    game.Attack(1, _there, P(5, 4)).DefenderKilled.ShouldBeTrue();
    Put(game, P(5, 5), 2, TroopType.Swordsman);
    game.Attack(1, P(5, 4), P(5, 5)).DefenderKilled.ShouldBeFalse();
    game.Attack(1, P(5, 4), P(5, 5)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);
  }

  [Fact]
  public void TestStiffUnitsTakeItAndArchersKeepTheirDistance() {
    var game = NewMatch(TribeType.Imperius);
    Put(game, _here, 1, TroopType.Warrior);
    Put(game, _there, 2, TroopType.MindBender);
    game.Attack(1, _here, _there).AttackerHp.ShouldBe(10u);

    Put(game, P(3, 6), 1, TroopType.Archer);
    Put(game, P(4, 6), 2, TroopType.Warrior, hp: 1);
    var shot = game.Attack(1, P(3, 6), P(4, 6));
    (shot.DefenderKilled, shot.AttackerPosition).ShouldBe((true, P(3, 6)));
  }

  [Fact]
  public void TestPhychiStrikesTwiceFromTheAir() {
    var game = NewMatch(TribeType.Cymanti);
    SetKind(game, TileKind.Mountain, P(2, 4));
    Put(game, P(1, 4), 1, TroopType.Phychi);
    Put(game, P(5, 4), 2, TroopType.Warrior);
    // Mountains mean nothing to who flies.
    game.MoveTroop(1, P(1, 4), _here).ShouldBe(GameActionResult.Ok);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(5, 4)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();
    var second = game.Attack(1, _here, P(5, 4));
    (second.Result, second.AttackerHp).ShouldBe((GameActionResult.Ok, 5u));
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.TroopAlreadyAttacked);

    NextRound(game);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestPoisonSpreadsAndSomethingGrowsOutOfIt() {
    var game = NewMatch(TribeType.Cymanti);
    SetKind(game, TileKind.Water, P(6, 4));
    Put(game, _here, 1, TroopType.Exida);
    Put(game, P(5, 4), 2, TroopType.Warrior);
    Put(game, P(5, 5), 2, TroopType.Defender);
    Put(game, P(6, 4), 2, TroopType.Raft);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    // The neighbors get sick, but nothing worse.
    foreach (var (position, hp) in new[] { (P(5, 5), 15u), (P(6, 4), 10u) }) {
      game.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();
      game.Troops[position].Hp.ShouldBe(hp);
    }

    foreach (var (victim, remains) in new[] { (P(5, 5), TileOverlay.Spores), (P(6, 4), TileOverlay.Algae) }) {
      game.Troops.ModifyTroop(victim, (ref TroopData t) => t.Hp = 1);
      game.Troops.ModifyTroop(_here, (ref TroopData t) => t.Attacked = false);
      game.Attack(1, _here, victim).DefenderKilled.ShouldBeTrue();
      game.GetOverlay(victim).ShouldBe(remains);
    }
  }

  [Fact]
  public void TestDragonsGrowUpWithTheirWounds() {
    var game = NewMatch(TribeType.Elyrion);
    Put(game, _here, 1, TroopType.DragonEgg, hp: 4);
    game.Troops.ModifyTroop(_here, (ref TroopData t) => t.Moved = true);
    for (var round = 0; round < 3; round++) {
      game.Troops[_here].Type.ShouldBe(TroopType.DragonEgg);
      NextRound(game);
      game.Troops.ModifyTroop(_here, (ref TroopData t) => t.Moved = true);
    }
    // Six wounds on the egg, six on the dragon that comes out of it.
    (game.Troops[_here].Type, game.Troops[_here].Hp).ShouldBe((TroopType.BabyDragon, 9u));

    // Whoever knows how to tame dragons doesn't wait as long.
    game[1]!.TechTree.Research(TechIds.DRAGON_TAMING).ShouldBeTrue();
    game.Troops.ModifyTroop(_here, (ref TroopData t) => t.Hp = 15);
    NextRound(game);
    game.Troops[_here].Type.ShouldBe(TroopType.BabyDragon);
    NextRound(game);
    (game.Troops[_here].Type, game.Troops[_here].Hp).ShouldBe((TroopType.FireDragon, 20u));

    SetKind(game, TileKind.Ocean, _there);
    Put(game, P(5, 4), 2, TroopType.Swordsman);
    Put(game, P(5, 5), 2, TroopType.Warrior);
    var breath = game.Attack(1, _here, P(5, 4));
    (breath.Result, breath.AttackerHp).ShouldBe((GameActionResult.Ok, 20u));
    game.Troops[P(5, 5)].Hp.ShouldBeLessThan(10u);
    game.EndTurn(1);
    game.EndTurn(2);
    game.ReachableTiles(1, _here).ShouldContain(_there);
  }

  [Fact]
  public void TestEnchantedAnimalsMakeRoomForThemselves() {
    var game = NewMatch(TribeType.Elyrion);
    var forest = P(2, 1);
    SetKind(game, TileKind.Forest, forest);
    game.Grid.ModifyTile(forest, (ref Tile t) => t.Modifier = (int)ForestTileModifier.Animal);
    Put(game, forest, 1, TroopType.Archer);
    game[1]!.Stars = 3;
    game.PerformTileAction(1, forest, TileActionKind.EnchantAnimal).ShouldBe(GameActionResult.Ok);
    (game.Troops[forest].Type, game.Troops[forest].Player, game.Troops[forest].City, game[1]!.Stars)
      .ShouldBe((TroopType.Polytaur, 1u, 0u, 0));
    game.Grid[forest].Modifier.ShouldBe(0);
    game.Troops.Troops().Count(e => e.Troop.Type == TroopType.Archer).ShouldBe(1);

    var other = NewMatch(TribeType.Bardur);
    SetKind(other, TileKind.Forest, forest);
    other.Grid.ModifyTile(forest, (ref Tile t) => t.Modifier = (int)ForestTileModifier.Animal);
    other.PerformTileAction(1, forest, TileActionKind.EnchantAnimal).ShouldBe(GameActionResult.TechLocked);
  }

  [Fact]
  public void TestMothsLeaveEggsThatGrowIntoMoths() {
    var game = NewMatch(TribeType.Cymanti);
    var target = CapitalPos(game, 2);
    Put(game, target + P(-1, 0), 1, TroopType.Moth);
    game.Attack(1, target + P(-1, 0), target).AttackerKilled.ShouldBeTrue();
    var egg = game.Grid.IndexToGridPosition(
      game.Troops.Troops().Single(e => e.Troop.Type == TroopType.InsectEgg).Index);
    game.ReachableTiles(1, egg).ShouldBeEmpty();

    foreach (var (rounds, form) in new[] { (2, TroopType.Larva), (3, TroopType.Moth) }) {
      for (var i = 0; i < rounds; i++) {
        // Nobody is going to step on it.
        game.Troops.DeleteTroop(target);
        NextRound(game);
      }
      game.Troops[egg].Type.ShouldBe(form);
    }
  }

  [Fact]
  public void TestTentaclesStingWhoeverComesClose() {
    var game = NewMatch(TribeType.Aquarion);
    SetKind(game, TileKind.Water, _here, P(2, 4));
    Put(game, P(2, 4), 1, TroopType.Jelly);
    Put(game, P(4, 5), 2, TroopType.Warrior);
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    var stung = game.Troops[P(4, 5)].Hp;
    stung.ShouldBeLessThan(10u);

    game.EndTurn(1);
    Put(game, P(5, 3), 2, TroopType.Warrior, hp: 1);
    game.MoveTroop(2, P(5, 3), P(4, 3)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(4, 3)].IsValid().ShouldBeFalse();
    game.GetTroopNote(_here).Kills.ShouldBe(1u);

    // Not when it is frozen stiff.
    game.SetTroopStatus(_here, TroopStatusFlags.Frozen);
    Put(game, P(5, 3), 2, TroopType.Warrior);
    game.MoveTroop(2, P(5, 3), _there).ShouldBe(GameActionResult.Ok);
    game.Troops[_there].Hp.ShouldBe(10u);
  }

  [Fact]
  public void TestSeaCreaturesOfAquarion() {
    var game = NewMatch(TribeType.Aquarion);
    SetKind(game, TileKind.Water, _here);
    Put(game, _here, 1, TroopType.Puffer);
    Put(game, P(5, 4), 2, TroopType.Warrior);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.GetOverlay(P(5, 4)).ShouldBe(TileOverlay.Flooded);

    // A shark bites without being bitten back, and takes villages by the shore.
    SetKind(game, TileKind.Water, P(2, 5), P(2, 6));
    var village = game.Cities.RegisterCity(P(1, 6));
    SetKind(game, TileKind.Village, P(1, 6));
    Put(game, P(2, 5), 1, TroopType.Shark);
    Put(game, P(3, 6), 2, TroopType.Warrior);
    game.MoveTroop(1, P(2, 5), P(2, 6)).ShouldBe(GameActionResult.Ok);
    game.Attack(1, P(2, 6), P(3, 6)).AttackerHp.ShouldBe(10u);
    NextRound(game);
    game.MoveTroop(1, P(2, 6), P(1, 6)).ShouldBe(GameActionResult.Ok);
    NextRound(game);
    game.Capture(1, P(1, 6)).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[village].Owner.ShouldBe(1);
  }

  [Fact]
  public void TestLivingIslandsStompAndLeaveAlgae() {
    var game = NewMatch(TribeType.Cymanti);
    SetKind(game, TileKind.Water, P(2, 4), _here);
    Put(game, P(2, 4), 1, TroopType.LivingIsland);
    Put(game, _there, 2, TroopType.Warrior);
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    (game.GetOverlay(P(2, 4)), game.GetOverlay(_here)).ShouldBe((TileOverlay.Algae, TileOverlay.Algae));
    game.Troops[_there].Hp.ShouldBeLessThan(10u);
    game[1]!.LastAttackTurn.ShouldBe(1u);
  }

  [Fact]
  public void TestGaamiFreezesEverythingAround() {
    var game = NewMatch(TribeType.Polaris);
    SetKind(game, TileKind.Water, _here);
    Put(game, P(3, 5), 1, TroopType.Gaami);
    Put(game, P(4, 5), 2, TroopType.Warrior);
    game.PerformTileAction(1, P(3, 5), TileActionKind.FreezeArea).ShouldBe(GameActionResult.Ok);
    game.GetOverlay(_here).ShouldBe(TileOverlay.Ice);
    game.GetTroopStatus(P(4, 5)).HasFlag(TroopStatusFlags.Frozen).ShouldBeTrue();
    game.Grid[P(2, 5)].Biome.ShouldBe(TribeType.Polaris);
    game.MoveTroop(1, P(3, 5), P(3, 6)).ShouldBe(GameActionResult.TroopAlreadyMoved);
    game.PerformTileAction(1, CapitalPos(game, 1), TileActionKind.FreezeArea)
      .ShouldBe(GameActionResult.InvalidParameters);
  }

  [Fact]
  public void TestHiddenUnitsAreFoundTheHardWay() {
    var game = NewMatch(TribeType.Imperius);
    Put(game, P(2, 4), 1, TroopType.Rider);
    Put(game, _there, 2, TroopType.Cloak);
    game.IsTroopHiddenFrom(1, _there).ShouldBeTrue();
    game.ReachableTiles(1, P(2, 4)).ShouldContain(_there);
    game.MoveTroop(1, P(2, 4), _there).ShouldBe(GameActionResult.HiddenEnemy);
    // Bumping into it costs nothing.
    game.MoveTroop(1, P(2, 4), _here).ShouldBe(GameActionResult.Ok);
    game.IsTroopHiddenFrom(1, _there).ShouldBeFalse();
  }

  [Fact]
  public void TestNobodyHitsWhatTheyCannotSee() {
    var game = NewMatch(TribeType.Imperius);
    var archer = P(2, 4);
    Put(game, archer, 1, TroopType.Archer);
    Put(game, _there, 2, TroopType.Cloak);
    // The same answer as for an empty tile.
    game.Attack(1, archer, _there).Result.ShouldBe(GameActionResult.NoTarget);

    game.Troops.DeleteTroop(_there);
    Put(game, _there, 2, TroopType.Warrior);
    var index = game.Grid.GridPositionToIndex(_there);
    game[1]!.ExploredTiles.Remove(index);
    game.Attack(1, archer, _there).Result.ShouldBe(GameActionResult.NoTarget);
    game[1]!.ExploredTiles.Add(index);
    game.Attack(1, archer, _there).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestFastUnitsStopWhereTheFogBegins() {
    var game = NewMatch(TribeType.Imperius);
    // On roads a rider could get as far as four tiles, well beyond what it sees.
    var road = Enumerable.Range(2, 5).Select(x => P(x, 4)).ToArray();
    SetKind(game, TileKind.Field, road);
    foreach (var position in road) game.Grid.ModifyTile(position, (ref Tile t) => t.Roads = true);
    Put(game, road[0], 1, TroopType.Rider);
    game.ReachableTiles(1, road[0]).ShouldContain(road[3]);

    foreach (var y in Enumerable.Range(0, (int)game.Grid.Size)) {
      for (var x = 4; x < game.Grid.Size; x++) game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(P(x, y)));
    }
    game.ReachableTiles(1, road[0]).ShouldAllBe(p => p.X < 4);
    game.MoveTroop(1, road[0], road[3]).ShouldBe(GameActionResult.Unreachable);
    game.MoveTroop(1, road[0], road[2]).ShouldBe(GameActionResult.Unreachable);
    game.MoveTroop(1, road[0], road[1]).ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestTribesTrainTheirOwnUnits() {
    var troops = NewMatch(TribeType.Imperius).Troops;
    string UnitsOf(TribeType tribe) => string.Join(' ', Enum.GetValues<TroopType>()
      .Where(t => troops[t].Cost > 0 && troops.BelongsTo(tribe, t)).OrderBy(t => t.ToString()));

    UnitsOf(TribeType.Imperius).ShouldBe("Archer Catapult Cloak Defender Knight MindBender Rider Swordsman Warrior");
    UnitsOf(TribeType.Elyrion).ShouldBe(UnitsOf(TribeType.Imperius));
    UnitsOf(TribeType.Polaris).ShouldBe(
      "BattleSled Catapult Cloak Defender IceArcher IceFortress Knight MindBender Mooni Rider Swordsman Warrior");
    UnitsOf(TribeType.Aquarion).ShouldBe(
      "Amphibian Jelly Mermaid MermaidArcher MermaidDefender Puffer Scuba Shark Siren Swordsmaid Tridention");
    UnitsOf(TribeType.Cymanti).ShouldBe(
      "Boomchi Doomux Exida Hexapod Kiton LivingIsland Mantis Moth Phychi Raychi Shaman Warrior");

    foreach (var (tribe, super) in new[] {
               (TribeType.Imperius, TroopType.Giant), (TribeType.Elyrion, TroopType.DragonEgg),
               (TribeType.Polaris, TroopType.Gaami), (TribeType.Aquarion, TroopType.Crab),
               (TribeType.Cymanti, TroopType.Centipede)
             })
      troops.VariantFor(tribe, TroopType.Giant).ShouldBe(super);
  }

  [Fact]
  public void TestSwimmersNeedWaterOutsideTheGates() {
    var game = NewMatch(TribeType.Aquarion);
    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    game[1]!.Stars = 20;
    game.TrainTroop(1, capital, TroopType.Shark).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research(TechIds.SAILING);
    game.TrainTroop(1, capital, TroopType.Shark).ShouldBe(GameActionResult.WrongTile);
    game.TrainTroop(1, capital, TroopType.Warrior).ShouldBe(GameActionResult.InvalidTroopType);
    SetKind(game, TileKind.Water, P(2, 1));
    game.TrainTroop(1, capital, TroopType.Shark).ShouldBe(GameActionResult.Ok);
    NextRound(game);
    game.MoveTroop(1, capital, P(2, 1)).ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestEveryUnitHasSomethingToFightOrLiveFor() {
    var troops = NewMatch(TribeType.Imperius).Troops;
    foreach (var type in Enum.GetValues<TroopType>()) {
      troops.IsRegistered(type).ShouldBeTrue($"{type} has no data");
      var troop = troops[type];
      troop.MaxHp.ShouldBeGreaterThan(0u);
      if (troop.GrowsInto != null) troop.GrowthTurns.ShouldBeGreaterThan(0u, $"{type} would grow at once");
      if (troop.Attack == 0f && troop.Range > 0) {
        var isUseful = new[] { Skill.Convert, Skill.Infiltrate, Skill.AutoFreeze, Skill.Grow }
          .Any(skill => troop.Skills.HasSkill(skill));
        isUseful.ShouldBeTrue($"{type} can't do anything");
      }
    }
  }
}
