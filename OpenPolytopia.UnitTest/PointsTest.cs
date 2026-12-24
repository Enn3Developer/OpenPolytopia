namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Server;
using Shouldly;
using static GameTestFixture;

/// <summary>What everything is worth, and that nobody keeps the points of what they have lost.</summary>
public class PointsTest {
  private static readonly GameData _data = GameData.LoadEmbedded();

  /// <summary>
  /// Players of the original guess the tribe of the others from the score that they begin with. The one of Luxidoor in that table
  /// is older than their second level, so it's worked out: a level less than it used to be.
  /// </summary>
  [Theory]
  [InlineData(TribeType.Aquarion, 415)]
  [InlineData(TribeType.Luxidoor, 465)]
  [InlineData(TribeType.XinXi, 515)]
  [InlineData(TribeType.Imperius, 515)]
  [InlineData(TribeType.Bardur, 515)]
  [InlineData(TribeType.Kickoo, 515)]
  [InlineData(TribeType.Elyrion, 515)]
  [InlineData(TribeType.Oumaji, 520)]
  [InlineData(TribeType.Polaris, 530)]
  [InlineData(TribeType.Zebasi, 615)]
  [InlineData(TribeType.Yadakk, 615)]
  [InlineData(TribeType.Quetzali, 620)]
  [InlineData(TribeType.Hoodrick, 620)]
  [InlineData(TribeType.Cymanti, 630)]
  [InlineData(TribeType.Vengir, 730)]
  [InlineData(TribeType.AiMo, 730)]
  public async Task TestEveryTribeBeginsWithThePointsOfTheOriginal(TribeType tribe, int points) {
    var other = tribe == TribeType.Imperius ? TribeType.Bardur : TribeType.Imperius;
    var lobby = new LobbyData {
      Id = 1, MaxPlayers = 2, WorldSize = 16,
      Players = [new LobbyPlayerData { PlayerId = 1, Name = "Clara", Tribe = (uint)tribe }, new LobbyPlayerData { PlayerId = 2, Name = "Dario", Tribe = (uint)other }],
    };
    for (var seed = 1; seed <= 5; seed++) {
      var game = (await new GameManager().CreateGameAsync(lobby, _data, seed)).Game;
      // The lighthouse in the corner can't be seen from the capital, and that's five points less.
      var seen = game[1]!.ExploredTiles.Count;
      seen.ShouldBeInRange(24, 25);
      game[1]!.Score.ShouldBe(points - ((25 - seen) * Points.SEEN_TILE), $"seed {seed}");
    }
  }

  [Fact]
  public void TestWhoeverTakesACityTakesItsPoints() {
    var game = NewStartedGame(3);
    var (mine, theirs) = (game[1]!, game[2]!);
    var (id, place) = (game.CityIdsOf(2).First(), CapitalPos(game, 2));
    game.Cities.ModifyCity(id, (ref CityData city) => (city.Level, city.Population, city.Parks) = (6, 3, 2));
    // A temple that has been there for a while, and a monument.
    theirs.Stars = 100;
    theirs.TechTree.Research(TechIds.FREE_SPIRIT);
    game.EndTurn(1);
    game.Build(2, place + P(1, 0), BuildingType.Temple).Result.ShouldBe(GameActionResult.Ok);
    game.Grid.ModifyTile(place + P(0, 1), (ref Tile tile) => tile.Wonder = Wonder.EmperorsTomb);
    game.EndTurn(2);
    game.EndTurn(3);
    for (var round = 0; round < 2; round++) NextRound(game, 3);
    Construction.TempleLevel(game, place + P(1, 0)).ShouldBe(2u);
    var city = game.Cities[id];
    var worth = 100 + (5 * 50) + (city.Population * 5) + (2 * 250) + (9 * 20) + 200 + 400;

    game.Troops.DeleteTroop(place);
    game.Troops.SpawnTroop(place, 1, 0, TroopType.Warrior);
    game.CountPoints();
    var (before, after) = (mine.Score, theirs.Score);
    after.ShouldBeGreaterThan(worth);
    game.Capture(1, place).Result.ShouldBe(GameActionResult.Ok);
    (mine.Score - before, after - theirs.Score).ShouldBe((worth, worth));
    theirs.Alive.ShouldBeFalse();
  }

  [Fact]
  public void TestUnitsAreWorthWhatTheyCostEvenOnAShip() {
    var game = NewStartedGame();
    var player = game[1]!;
    var points = player.Score;
    game.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Knight);
    game.CountPoints();
    (player.Score - points).ShouldBe(8 * 5);
    // Nobody has ever paid for a giant, but everybody would.
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Giant);
    game.CountPoints();
    (player.Score - points).ShouldBe((8 + 10) * 5);
    foreach (var type in (TroopType[])[TroopType.Gaami, TroopType.Crab, TroopType.Centipede, TroopType.DragonEgg, TroopType.BabyDragon, TroopType.FireDragon])
      Points.StarsOf(game.Troops, type).ShouldBe(10, $"{type}");

    // A defender goes aboard: it's still a defender.
    player.TechTree.Research(TechIds.FISHING);
    game.Grid.ModifyTile(P(0, 4), (ref Tile tile) => (tile.Kind, tile.Building, tile.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 1));
    game.Troops.SpawnTroop(P(0, 5), 1, 0, TroopType.Defender);
    game.CountPoints();
    points = player.Score;
    game.MoveTroop(1, P(0, 5), P(0, 4)).ShouldBe(GameActionResult.Ok);
    (game.Troops[P(0, 4)].Type, player.Score).ShouldBe((TroopType.Raft, points));
  }

  [Fact]
  public void TestWhoIsDoingWellIsWorthMeeting() {
    foreach (var (score, stars) in ((int, int)[])[(0, 3), (515, 3), (1000, 3), (1001, 5), (2500, 7), (4001, 11), (20_000, 11)])
      Points.StarsForMeeting(score).ShouldBe(stars, $"{score} points");
  }

  private static void NextRound(Game game, int players) {
    for (var player = 1; player <= players; player++) game.EndTurn(player).Result.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>An embassy shows the land around a capital, and a broken peace sends units home: both change what somebody has.</summary>
  [Fact]
  public void TestDiplomacyCountsRightAway() {
    var game = NewStartedGame(explored: false);
    var me = game[1]!;
    me.Stars = 50;
    LearnEverything(game, 1);
    me.MetPlayers.Add(2);
    game.CountPoints();
    var before = me.Score;
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.Ok);
    var told = me.Score;
    told.ShouldBeGreaterThan(before, "They have never seen that capital");
    game.CountPoints();
    told.ShouldBe(me.Score);
  }
}
