namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Shouldly;
using static GameTestFixture;

/// <summary>The people of the sea, on land and in the water.</summary>
public class AquarionTest {
  [Fact]
  public void TestAquarionAmphibiousFloodedCrabAndTridention() {
    var game = NewMatch(TribeType.Aquarion);

    var p1Cap = CapitalPos(game, 1);
    var p1CapId = game.CityIdsOf(1).Single();
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Mermaid);
    game[1]!.TechTree.ResearchedIds().ShouldBeEmpty();
    game[1]!.TechTree.Research(TechIds.RIDING).ShouldBeTrue();

    // Amphibian enters Water freely without embarking at a Port, and enters Ocean only after Sailing.
    game.Grid.ModifyTile(P(2, 4), (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(P(3, 4), (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(P(1, 4), 1, 0, TroopType.Amphibian);

    var beforeSailing = game.ReachableTiles(1, P(1, 4));
    beforeSailing.ShouldContain(P(2, 4));
    beforeSailing.ShouldNotContain(P(3, 4));

    game.MoveTroop(1, P(1, 4), P(2, 4)).ShouldBe(GameActionResult.Ok);
    game.Troops[P(2, 4)].Type.ShouldBe(TroopType.Amphibian);
    game.GetTroopNote(P(2, 4)).Carried.ShouldBeNull();

    game.Troops.ModifyTroop(P(2, 4), (ref TroopData t) => t.Moved = false);
    Teach(game, 1, TechIds.SAILING);
    game.ReachableTiles(1, P(2, 4)).ShouldContain(P(3, 4));

    // Flooded gives 1.5x DEF once Aquatism is researched.
    var combatNoAquatism = NewMatch(TribeType.Aquarion);
    combatNoAquatism.Board.SetOverlay(P(3, 3), TileOverlay.Flooded);
    combatNoAquatism.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Defender);
    combatNoAquatism.Troops.SpawnTroop(P(4, 3), 2, 0, TroopType.Swordsman);
    combatNoAquatism.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var resultWithout = combatNoAquatism.Attack(2, P(4, 3), P(3, 3));
    resultWithout.Result.ShouldBe(GameActionResult.Ok);
    var damageWithout = combatNoAquatism.Troops[TroopType.Defender].MaxHp - resultWithout.DefenderHp;

    var combatWithAquatism = NewMatch(TribeType.Aquarion);
    combatWithAquatism[1]!.TechTree.Research(TechIds.AQUATISM).ShouldBeTrue();
    combatWithAquatism.Board.SetOverlay(P(3, 3), TileOverlay.Flooded);
    combatWithAquatism.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Defender);
    combatWithAquatism.Troops.SpawnTroop(P(4, 3), 2, 0, TroopType.Swordsman);
    combatWithAquatism.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var resultWith = combatWithAquatism.Attack(2, P(4, 3), P(3, 3));
    resultWith.Result.ShouldBe(GameActionResult.Ok);
    var damageWith = combatWithAquatism.Troops[TroopType.Defender].MaxHp - resultWith.DefenderHp;

    damageWith.ShouldBeLessThan(damageWithout);

    // Level 5 Super Unit spawns Crab; moving Crab sets Flooded on land under it.
    game.Cities.ModifyCity(p1CapId, (ref CityData c) => {
      c.Level = 5;
      c.PendingRewardLevel = 5;
    });
    game.ChooseCityReward(1, p1Cap, 0u).ShouldBe(GameActionResult.Ok);
    game.Troops[p1Cap].Type.ShouldBe(TroopType.Crab);

    game.Grid.ModifyTile(P(4, 5), (ref Tile t) => t.Kind = TileKind.Field);
    game.Board.SetOverlay(P(4, 5), TileOverlay.None);
    game.Troops.SpawnTroop(P(3, 5), 1, 0, TroopType.Crab);
    game.MoveTroop(1, P(3, 5), P(4, 5)).ShouldBe(GameActionResult.Ok);
    game.GetOverlay(P(4, 5)).ShouldBe(TileOverlay.Flooded);

    // Tridention trains with Spearing, attacks at range 2, and has Persist & Amphibious.
    var tridentCityPos = P(5, 5);
    Found(game, tridentCityPos, owner: 1, level: 2, land: 1);
    game[1]!.Stars = 20;
    game.TrainTroop(1, tridentCityPos, TroopType.Tridention).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("spearing").ShouldBeTrue();
    game.TrainTroop(1, tridentCityPos, TroopType.Tridention).ShouldBe(GameActionResult.Ok);
    game.Troops[tridentCityPos].Type.ShouldBe(TroopType.Tridention);

    var tridentDef = game.Troops[TroopType.Tridention];
    tridentDef.Range.ShouldBe(2u);
    tridentDef.Skills.ShouldContain(Skill.Persist);
    tridentDef.Skills.ShouldContain(Skill.Amphibious);

    game.Troops.SpawnTroop(P(5, 3), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(5, 3), (ref TroopData d) => d.Hp = 1);
    game.Troops.SpawnTroop(P(7, 5), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(tridentCityPos, (ref TroopData d) => {
      d.Moved = false;
      d.Attacked = false;
    });

    var firstShot = game.Attack(1, tridentCityPos, P(5, 3));
    firstShot.Result.ShouldBe(GameActionResult.Ok);
    firstShot.DefenderKilled.ShouldBeTrue();
    game.Troops[tridentCityPos].Attacked.ShouldBeFalse();

    var secondShot = game.Attack(1, tridentCityPos, P(7, 5));
    secondShot.Result.ShouldBe(GameActionResult.Ok);
  }
}
