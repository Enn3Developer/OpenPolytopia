namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Shouldly;

/// <summary>Who wins, and when.</summary>
public class RefereeTest {
  private static readonly GameSettings _might = new();

  /// <summary>Some players with their points and their team; whoever has less than nothing is out.</summary>
  private static PlayerState[] Players(params (int Score, byte Team)[] players) {
    var techTree = GameData.Current.TechTree.CreateTechTree();
    return [.. players.Select((player, i) => new PlayerState(i + 1, TribeType.Imperius, 0, techTree, player.Team) {
      Score = player.Score, Alive = player.Score >= 0
    })];
  }

  [Fact]
  public void TestTheBestOneWins() {
    Referee.WinnerOf(Players((10, 0), (30, 0), (20, 0))).ShouldBe(2);
    Referee.WinnerOf(Players((10, 0), (-1, 0), (10, 0))).ShouldBe(1, "Whoever began wins when nobody is better");
    Referee.WinnerOf(Players((-1, 0), (-1, 0))).ShouldBe(0);
  }

  [Fact]
  public void TestTeamsWinTogether() {
    Referee.WinnerOf(Players((40, 1), (10, 1), (30, 2), (25, 2))).ShouldBe(3, "55 points are more than 50, and the third has most of them");
    Referee.WinnerOf(Players((40, 1), (10, 1), (30, 2), (-1, 2))).ShouldBe(1, "Nobody counts who is out");
  }

  [Fact]
  public void TestItIsOverWhenNobodyIsLeftToPlayAgainst() {
    Referee.IsDecided(Players((1, 0), (1, 0)), _might).ShouldBeFalse();
    Referee.IsDecided(Players((1, 0), (-1, 0)), _might).ShouldBeTrue();
    Referee.IsDecided(Players((1, 1), (1, 2), (-1, 2)), _might).ShouldBeFalse();
    Referee.IsDecided(Players((1, 1), (1, 1), (-1, 2)), _might).ShouldBeTrue();
  }

  [Fact]
  public void TestGloryIsAboutPoints() {
    var glory = new GameSettings { Mode = GameMode.Glory, GloryScoreTarget = 100 };
    Referee.IsDecided(Players((99, 0), (50, 0)), glory).ShouldBeFalse();
    Referee.IsDecided(Players((100, 0), (50, 0)), glory).ShouldBeTrue();
    Referee.IsDecided(Players((150, 1), (40, 1), (0, 2), (0, 2)), glory).ShouldBeFalse("Two of them need twice as much");
    Referee.IsDecided(Players((160, 1), (40, 1), (0, 2), (0, 2)), glory).ShouldBeTrue();
    Referee.IsDecided(Players((100, 0), (50, 0)), _might).ShouldBeFalse();
  }
}
