namespace OpenPolytopia;

using Common;
using Shouldly;

public class ScoreTest {
  private static int Apply(params ScoreType[] scores) {
    var s = new Score();
    foreach (var score in scores) {
      s.AddScore(score);
    }
    return s.ScoreValue;
  }

  [Fact]
  public void TestScoreOperations() {
    var (s1, s2) = (new Score(), new Score());
    (s1.ScoreValue, s2.ScoreValue).ShouldBe((0, 0));
    s1.AddScore(ScoreType.ClaimedTile);
    s1.ScoreValue.ShouldBe(20);

    Apply(ScoreType.LoseCity(8)).ShouldBe(0);
    Apply(ScoreType.VillageConquered).ShouldBe(100);
    Apply(ScoreType.VillageConquered, ScoreType.CityLevelUp(3)).ShouldBe(250);
    Apply(ScoreType.VillageConquered, ScoreType.CityLevelUp(3), ScoreType.LoseCity(3)).ShouldBe(0);
    Apply(ScoreType.TroopSpawned(3, 2)).ShouldBe(45);
    Apply(ScoreType.TroopSpawned(2, 2)).ShouldBe(30);
    Apply(ScoreType.TroopSpawned(2, 2), ScoreType.LoseTroop(2)).ShouldBe(15);
    Apply(ScoreType.MonumentsBuilt, ScoreType.ParkBuilt, ScoreType.TemplesBuilt).ShouldBe(750);
    Apply(ScoreType.MonumentsBuilt, ScoreType.ParkBuilt, ScoreType.TemplesBuilt,
      ScoreType.MonumentsDestroyed, ScoreType.ParkDestroyed, ScoreType.TempleLost(1)).ShouldBe(0);
    Apply(ScoreType.TemplesBuilt, ScoreType.TempleGrown, ScoreType.TempleGrown).ShouldBe(200);
    Apply(ScoreType.TemplesBuilt, ScoreType.TempleGrown, ScoreType.TempleGrown, ScoreType.TempleLost(3)).ShouldBe(0);
    (Apply(ScoreType.NewTech(0)), Apply(ScoreType.NewTech(1)), Apply(ScoreType.NewTech(2))).ShouldBe((100, 200, 300));
  }
}
