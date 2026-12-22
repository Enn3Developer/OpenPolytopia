namespace OpenPolytopia;

using Common;
using Shouldly;

public class CityDataTest {
  [Fact]
  public void TestPropertiesStarsAndLevelUp() {
    var c = new CityData();
    (c.Owner, c.Level, c.MaxPopulation, c.Population, c.Troops, c.Parks, c.Wall, c.Forge, c.Capital, c.Connected)
      .ShouldBe((0, 0, 1, 0, 0, 0, false, false, false, false));

    c = new CityData {
      Owner = 2, Level = 2, Population = 2, Troops = 2, Parks = 2,
      Wall = true, Forge = true, Capital = true, Connected = true
    };
    (c.Owner, c.Level, c.MaxPopulation, c.Population, c.Troops, c.Parks, c.Wall, c.Forge, c.Capital, c.Connected)
      .ShouldBe((2, 2, 3, 2, 2, 2, true, true, true, true));

    var s = new CityData();
    s.Stars.ShouldBe(0);
    s.Level = 2;
    s.Stars.ShouldBe(2);
    s.Capital = true;
    s.Stars.ShouldBe(3);
    s.Forge = true;
    s.Stars.ShouldBe(4);
    s.Parks = 3;
    s.Stars.ShouldBe(7);

    var lv = new CityData();
    lv.LevelUp().ShouldBeFalse();
    lv.Level = 1;
    lv.Population = 3;
    (lv.LevelUp(), lv.Level, lv.Population).ShouldBe((true, 2, 1));
  }

  [Fact]
  public void TestPendingRewardLevelIsolationAndClamping() {
    var c = new CityData {
      Owner = 3, Level = 5, Population = 4, Troops = 6, Parks = 7,
      Wall = true, Forge = true, Capital = true, Connected = true
    };
    c.PendingRewardLevel.ShouldBe(0);

    for (var level = 0; level <= 5; level++) {
      c.PendingRewardLevel = level;
      (c.PendingRewardLevel, c.Owner, c.Level, c.Population, c.Troops, c.Parks, c.Wall, c.Forge, c.Capital, c.Connected)
        .ShouldBe((level, 3, 5, 4, 6, 7, true, true, true, true));
    }

    c.PendingRewardLevel = 99;
    c.PendingRewardLevel.ShouldBe(7);
    c.PendingRewardLevel = -5;
    c.PendingRewardLevel.ShouldBe(0);
    (c.Owner, c.Level, c.Population, c.Troops, c.Parks, c.Wall, c.Forge, c.Capital, c.Connected)
      .ShouldBe((3, 5, 4, 6, 7, true, true, true, true));
  }
}
