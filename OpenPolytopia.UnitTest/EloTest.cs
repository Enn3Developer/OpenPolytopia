namespace OpenPolytopia;

using Server;
using Shouldly;

/// <summary>What a match does to the numbers that say how good everybody is.</summary>
public class EloTest {
  private static Elo.Contestant Winner(int rating, byte team = 0, int score = 0) => new(rating, team, HasWon: true, score);
  private static Elo.Contestant Loser(int rating, byte team = 0, int score = 0) => new(rating, team, HasWon: false, score);

  [Theory]
  [InlineData(1000, 1000, 16)]
  [InlineData(1400, 1000, 3)]
  [InlineData(1000, 1400, 29)]
  public void TestWhoeverBeatsSomebodyBetterWinsMore(int winner, int loser, int change) =>
    Elo.Changes([Winner(winner), Loser(loser)]).ShouldBe([change, -change]);

  [Fact]
  public void TestEverybodyPlaysAgainstEverybody() {
    var (first, second, third) = (Winner(1000, score: 500), Loser(1000, score: 300), Loser(1000, score: 100));
    Elo.Changes([first, second, third]).ShouldBe([16, 0, -16], "The second one has beaten the third");
    Elo.Changes([first, second, second]).ShouldBe([16, -8, -8], "Nobody has beaten the other one");
  }

  [Fact]
  public void TestNobodyPlaysAgainstTheirFriends() {
    Elo.Changes([Winner(1000, team: 1, score: 900), Winner(1000, team: 1, score: 10), Loser(1000, team: 2), Loser(1000, team: 2)])
      .ShouldBe([16, 16, -16, -16], "A team wins together, whoever has done more");
    Elo.Changes([Winner(1000, team: 1), Loser(1000, team: 2), Loser(1000)]).ShouldBe([16, -8, -8]);
  }

  [Fact]
  public void TestThereIsAFloor() {
    Elo.Changes([Winner(100), Loser(100)]).ShouldBe([16, 0]);
    Elo.Changes([Winner(110), Loser(110)]).ShouldBe([16, -10]);
  }

  [Fact]
  public void TestNobodyGetsBetterAlone() => Elo.Changes([Winner(1234)]).ShouldBe([0]);
}
