namespace OpenPolytopia;

using System.Linq;
using Common;
using Godot;
using Shouldly;

public class CityNamesTest {
  private static readonly TribeType[] _allTribes = [
    TribeType.Imperius,
    TribeType.Bardur,
    TribeType.Oumaji,
    TribeType.Kickoo,
    TribeType.Vengir,
    TribeType.Elyrion,
    TribeType.XinXi,
    TribeType.Zebasi,
    TribeType.Hoodrick,
    TribeType.AiMo,
    TribeType.Quetzali,
    TribeType.Yadakk,
  ];

  [Fact]
  public void TestNameForIsDeterministic() {
    var pos = new Vector2I(5, 9);
    foreach (var tribe in _allTribes.Append((TribeType)999)) {
      var first = CityNames.NameFor(tribe, 3, pos);
      var second = CityNames.NameFor(tribe, 3, pos);
      second.ShouldBe(first);
    }
  }

  [Fact]
  public void TestNamesAreNonEmptyAndCapitalizedForAllTribesAndFallback() {
    foreach (var tribe in _allTribes.Append((TribeType)999)) {
      for (var cityId = 0u; cityId < 24; cityId++) {
        var name = CityNames.NameFor(tribe, cityId, new Vector2I((int)cityId, (int)(cityId * 2)));
        name.ShouldNotBeNullOrWhiteSpace();
        char.IsUpper(name[0]).ShouldBeTrue($"expected capitalized city name for {tribe}, got '{name}'");
      }
    }
  }

  [Fact]
  public void TestDistinctNamesAcrossTribesAndCityIds() {
    var position = new Vector2I(4, 7);
    var perTribeFirstNames = _allTribes.Select(t => CityNames.NameFor(t, 1, position)).ToList();
    perTribeFirstNames.Distinct().Count().ShouldBe(_allTribes.Length);

    foreach (var tribe in _allTribes.Append((TribeType)999)) {
      var names = Enumerable.Range(0, 16)
        .Select(id => CityNames.NameFor(tribe, (uint)id, position))
        .ToList();
      names.Distinct().Count().ShouldBe(16, $"expected 16 distinct names for {tribe}");
    }
  }

  [Fact]
  public void TestNegativeAndExtremeCoordinatesAreSafe() {
    Vector2I[] positions = [
      new(-1, -1),
      new(-1000, 42),
      new(42, -1000),
      new(int.MinValue, int.MinValue),
      new(int.MaxValue, int.MinValue),
      new(int.MinValue, int.MaxValue),
    ];

    foreach (var tribe in _allTribes.Append((TribeType)999)) {
      foreach (var pos in positions) {
        var name = CityNames.NameFor(tribe, 7, pos);
        name.ShouldNotBeNullOrWhiteSpace();
        char.IsUpper(name[0]).ShouldBeTrue();
      }
    }
  }
}
