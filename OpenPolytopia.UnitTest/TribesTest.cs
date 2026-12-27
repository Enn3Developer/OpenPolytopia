namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Server;
using Shouldly;
using Xunit;
using static GameTestFixture;

/// <summary>Every tribe begins as in the original game, see https://wiki.polytopia.com/wiki/tribes.</summary>
public class TribesTest {

  [Theory]
  [InlineData(TribeType.XinXi, "climbing", TroopType.Warrior, 7)]
  [InlineData(TribeType.Imperius, "organization", TroopType.Warrior, 5)]
  [InlineData(TribeType.Bardur, "hunting", TroopType.Warrior, 5)]
  [InlineData(TribeType.Oumaji, "riding", TroopType.Rider, 6)]
  [InlineData(TribeType.Kickoo, "fishing", TroopType.Warrior, 5)]
  [InlineData(TribeType.Hoodrick, "archery", TroopType.Archer, 7)]
  [InlineData(TribeType.Luxidoor, null, TroopType.Warrior, 2)]
  [InlineData(TribeType.Vengir, "smithery", TroopType.Swordsman, 5)]
  [InlineData(TribeType.Zebasi, "farming", TroopType.Warrior, 5)]
  [InlineData(TribeType.AiMo, "philosophy", TroopType.MindBender, 5)]
  [InlineData(TribeType.Quetzali, "strategy", TroopType.Defender, 7)]
  [InlineData(TribeType.Yadakk, "roads", TroopType.Warrior, 7)]
  [InlineData(TribeType.Aquarion, null, TroopType.Mermaid, 5)]
  [InlineData(TribeType.Elyrion, "forest_magic", TroopType.Warrior, 5)]
  [InlineData(TribeType.Polaris, "frostwork", TroopType.Mooni, 5)]
  [InlineData(TribeType.Cymanti, "farming", TroopType.Shaman, 5)]
  public void TestWhatEverybodyBeginsWith(TribeType type, string? tech, TroopType unit, int stars) {
    var tribe = Field.Data.Tribes[type].ShouldNotBeNull();
    (tribe.StartingUnit, tribe.StartingStars).ShouldBe((unit, stars));
    var known = Field.Data.TechTreeDefinition.CreateTechTree(tribe).ResearchedIds().ToList();
    known.ShouldBe(tech == null ? [] : [tech]);
  }

  [Fact]
  public async Task TestLuxidoorBeginWithABiggerCapitalAndNothingElse() {
    var lobby = new LobbyData {
      Id = 1, MaxPlayers = 2, WorldSize = 11, Players = [new LobbyPlayerData { PlayerId = 1, Name = "Clara", Tribe = (uint)TribeType.Luxidoor }, new LobbyPlayerData { PlayerId = 2, Name = "Dario", Tribe = (uint)TribeType.Imperius }]
    };
    for (var seed = 1; seed <= 6; seed++) {
      var game = (await new GameManager().CreateGameAsync(lobby, Field.Data, seed)).Game;
      var (hers, his) = (CapitalOf(game, 1), CapitalOf(game, 2));
      (hers.Level, hers.Population, hers.PendingRewardLevel, hers.Forge, his.Level).ShouldBe((2, 0, 0, false, 1), "The gift of the second level is gone already");
      (game.Income(1), game.Income(2)).ShouldBe((3, 2));
      (game[1]!.Stars, game[2]!.Stars).ShouldBe((2, 5));
      // There is something to do with the first technology, whichever it is.
      var around = game.NeighborsOf(GameTestFixture.CapitalPos(game, 1)).Select(at => game.Grid[at]).ToList();
      new[] {
        around.Count(tile => tile.Kind == TileKind.Field && tile.Modifier == (int)FieldTileModifier.Fruit),
        around.Count(tile => tile.Kind == TileKind.Forest && tile.Modifier == (int)ForestTileModifier.Animal),
        around.Count(tile => tile.Kind == TileKind.Water && tile.Modifier == (int)WaterTileModifier.Fish),
      }.Sum().ShouldBeGreaterThanOrEqualTo(2, $"seed {seed}");
      game[1]!.TechTree.ResearchedIds().ShouldBeEmpty();
    }
  }

  private static CityData CapitalOf(Game game, int player) => game.Grid[GameTestFixture.CapitalPos(game, player)].GetCustomData<CityData>();

  [Fact]
  public void TestDiplomatsKnowWhereEverybodyLives() {
    var game = NewStartedGame(3, explored: false);
    var (mine, theirs) = (game[1]!, CapitalPos(game, 2));
    bool Knows(Vector2I at) => mine.ExploredTiles.Contains(game.Grid.GridPositionToIndex(at));
    mine.MetPlayers.Add(2);
    game.EndTurn(1);
    Knows(theirs).ShouldBeFalse();
    foreach (var tech in new[] { TechIds.CLIMBING, TechIds.HUNTING, TechIds.STRATEGY, TechIds.DIPLOMACY }) mine.TechTree.Research(tech);
    game.EndTurn(2);
    Knows(theirs).ShouldBeTrue();
    // Nothing around it, and nobody they have never heard of.
    game.NeighborsOf(theirs).Count(Knows).ShouldBe(0);
    Knows(CapitalPos(game, 3)).ShouldBeFalse();
    mine.MetPlayers.Add(3);
    game.EndTurn(3);
    Knows(CapitalPos(game, 3)).ShouldBeTrue();
  }

  [Fact]
  public void TestDiplomatsAlsoHearOfTheLighthouse() {
    var (field, corner) = (new Field(), P(7, 0));
    field.City(P(1, 1), 1, isCapital: true);
    field.City(P(6, 1), 2);
    field.City(corner, 2, isCapital: true);
    var game = field.Start(TribeType.Imperius, TribeType.Bardur);
    var (mine, people) = (game[1]!, PeopleOf(game));
    mine.MetPlayers.Add(2);
    Teach(game, 1, TechIds.STRATEGY, TechIds.DIPLOMACY);
    game.EndTurn(1);
    (mine.ExploredTiles.Contains(game.Grid.GridPositionToIndex(corner)), System.Numerics.BitOperations.PopCount(mine.Lighthouses), PeopleOf(game)).ShouldBe((true, 1, people + 1));
  }

  [Fact]
  public void TestElyrionBuildSanctuariesWhereverTheyLike() {
    var game = NewDuel(TribeType.Elyrion);
    game[1]!.TechTree.ResearchedIds().ShouldBe(["forest_magic"]);
    var spot = P(2, 1);
    game.Grid.ModifyTile(P(2, 2), (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Forest, (int)ForestTileModifier.Animal));
    Construction.Check(game, 1, spot, BuildingType.Sanctuary).ShouldBe(GameActionResult.TechLocked);
    Teach(game, 1, TechIds.FORESTRY);
    foreach (var kind in new[] { TileKind.Field, TileKind.Forest, TileKind.Mountain, TileKind.Water }) {
      game.Grid.ModifyTile(spot, (ref Tile t) => t.Kind = kind);
      Construction.Check(game, 1, spot, BuildingType.Sanctuary).ShouldBe(kind == TileKind.Water ? GameActionResult.WrongTile : GameActionResult.Ok, $"{kind}");
    }
    game.Grid.ModifyTile(spot, (ref Tile t) => t.Kind = TileKind.Mountain);
    game.Build(1, spot, BuildingType.Sanctuary).Result.ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, spot), Economy.Breakdown(game, 1).Sanctuaries).ShouldBe((BuildingType.Sanctuary, 1));
    // They live with the trees: a hut between them is fine, but nobody clears or burns anything.
    Teach(game, 1, TechIds.CONSTRUCTION);
    foreach (var action in new[] { TileActionKind.ClearForest, TileActionKind.BurnForest })
      TileActions.Check(game, 1, P(2, 2), action).ShouldBe(GameActionResult.TechLocked);
    game.Buildings[BuildingType.LumberHut]!.IsFor(TribeType.Elyrion).ShouldBeTrue();
  }

  [Fact]
  public void TestForgesFitBetweenTheTrees() {
    var game = NewDuel(TribeType.Vengir);
    var spot = P(2, 1);
    game.Grid.ModifyTile(spot, (ref Tile t) => t.Kind = TileKind.Forest);
    game.Grid.ModifyTile(P(2, 2), (ref Tile t) => (t.Kind, t.Building) = (TileKind.Mountain, (int)MountainTileBuilding.Mine));
    game.Build(1, spot, BuildingType.Forge).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, spot).ShouldBe(BuildingType.Forge);
    // The archers between the trees don't mind.
    Teach(game, 1, TechIds.HUNTING, TechIds.ARCHERY);
    game.Troops.SpawnTroop(spot, 1, 0, TroopType.Warrior);
    Combat.DefenseBonus(game, spot).ShouldBe(Combat.TERRAIN_BONUS);
  }

  [Fact]
  public void TestSomeBeginWithAnotherUnit() {
    foreach (var (t1, u1, t2, u2) in new[] {
      (TribeType.Oumaji, TroopType.Rider, TribeType.Vengir, TroopType.Swordsman),
      (TribeType.Hoodrick, TroopType.Archer, TribeType.Quetzali, TroopType.Defender),
    }) {
      var field = new Field(11);
      var cap1 = P(2, 2);
      var cap2 = P(8, 8);
      field.City(cap1, 1, isCapital: true, biome: t1);
      field.City(cap2, 2, isCapital: true, biome: t2);
      var game = field.Start(t1, t2);
      game.Troops[cap1].Type.ShouldBe(u1);
      game.Troops[cap2].Type.ShouldBe(u2);
    }
  }
}
