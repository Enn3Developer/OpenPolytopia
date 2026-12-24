namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Shouldly;

public class CityDataTest {
  [Fact]
  public void TestPropertiesAndStars() {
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

  }

  [Fact]
  public void TestACityCanOwePeople() {
    var city = new CityData { Owner = 9, Level = 4, Troops = 3, Parks = 1, Capital = true };
    foreach (var people in Enumerable.Range(-9, 14)) {
      city.Population = people;
      // Everybody who is missing costs a star, and nobody who is there earns one.
      (city.Population, city.Stars, city.Owner, city.Level, city.Troops, city.Parks).ShouldBe((people, Math.Max(0, 6 + Math.Min(0, people)), 9, 4, 3, 1));
      var copy = new CityData();
      copy.FromULong(city.ToULong());
      copy.Population.ShouldBe(people);
    }
    // There is an end to it, and it isn't somebody else's city.
    city.Population = -100;
    (city.Population, city.Stars, city.Owner, city.Level).ShouldBe((-27, 0, 9, 4));
    city = new CityData { Level = 31, Population = 31 };
    (city.Level, city.Population).ShouldBe((31, 31));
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
