namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Server;
using Shouldly;
using Xunit;

/// <summary>Every tribe begins as in the original game, see https://wiki.polytopia.com/wiki/tribes.</summary>
public class TribesTest {
  private static readonly GameData _data = GameData.LoadEmbedded();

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
  [InlineData(TribeType.Aquarion, null, TroopType.Amphibian, 5)]
  [InlineData(TribeType.Elyrion, "forest_magic", TroopType.Warrior, 5)]
  [InlineData(TribeType.Polaris, "frostwork", TroopType.Mooni, 5)]
  [InlineData(TribeType.Cymanti, "fungi", TroopType.Shaman, 5)]
  public void TestWhatEverybodyBeginsWith(TribeType type, string? tech, TroopType unit, int stars) {
    var tribe = _data.Tribes[type].ShouldNotBeNull();
    (tribe.StartingUnit, tribe.StartingStars).ShouldBe((unit, stars));
    var known = _data.TechTreeDefinition.CreateTechTree(tribe).ResearchedIds().ToList();
    // Aquarion know a thing that nobody sees in the original, and that has a name here.
    if (type == TribeType.Aquarion) known.ShouldHaveSingleItem();
    else known.ShouldBe(tech == null ? [] : [tech]);
  }

  [Fact]
  public async Task TestLuxidoorBeginWithABiggerCapitalAndNothingElse() {
    var lobby = new LobbyData {
      Id = 1, MaxPlayers = 2, WorldSize = 11, Players = [new LobbyPlayerData { PlayerId = 1, Name = "Clara", Tribe = (uint)TribeType.Luxidoor }, new LobbyPlayerData { PlayerId = 2, Name = "Dario", Tribe = (uint)TribeType.Imperius }]
    };
    for (var seed = 1; seed <= 6; seed++) {
      var game = (await new GameManager().CreateGameAsync(lobby, _data, seed)).Game;
      var (hers, his) = (CapitalOf(game, 1), CapitalOf(game, 2));
      (hers.Level, hers.Population, hers.PendingRewardLevel, hers.Forge, his.Level).ShouldBe((2, 0, 0, false, 1), "The gift of the second level is gone already");
      (game.Income(1), game.Income(2)).ShouldBe((3, 2));
      // Stars of the tribe, and the ones of the first turn.
      game[1]!.Stars.ShouldBe(2 + 3);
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
}
