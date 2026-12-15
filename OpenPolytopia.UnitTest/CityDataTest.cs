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
}
