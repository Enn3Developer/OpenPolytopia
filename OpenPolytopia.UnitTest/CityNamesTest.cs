namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Shouldly;

public class CityNamesTest {
  private const uint MOST_CITIES = 255;
  private static readonly TribeType[] _tribes = Enum.GetValues<TribeType>();

  private static List<string> NamesOf(TribeType tribe, ulong match) =>
    [.. Enumerable.Range(1, (int)MOST_CITIES).Select(id => CityNames.NameFor(tribe, (uint)id, match))];

  [Fact]
  public void TestNoCityHasTheNameOfAnother() {
    foreach (var match in new ulong[] { 0, 1, 42, ulong.MaxValue }) {
      foreach (var tribe in _tribes) {
        var names = NamesOf(tribe, match);
        names.Distinct().Count().ShouldBe(names.Count, $"{tribe} in match {match}");
        names.ShouldAllBe(name => char.IsUpper(name[0]) && name.Length >= 4 && name.Length <= 14);
        NamesOf(tribe, match).ShouldBe(names);
      }
    }
  }

  [Fact]
  public void TestEveryTribeSpeaksItsOwnLanguage() {
    var languages = _tribes.ToDictionary(tribe => tribe,
      tribe => Enumerable.Range(1, 60).SelectMany(match => NamesOf(tribe, (ulong)match)).ToHashSet());
    foreach (var one in _tribes) {
      foreach (var other in _tribes.Where(tribe => tribe > one))
        languages[one].Intersect(languages[other]).ShouldBeEmpty($"{one} and {other} share a word");
    }
  }

  [Fact]
  public void TestTheNextMatchHasOtherNames() {
    foreach (var tribe in _tribes) {
      var capitals = Enumerable.Range(1, 40).Select(match => CityNames.NameFor(tribe, 1, (ulong)match)).ToList();
      capitals.Distinct().Count().ShouldBeGreaterThan(20, $"{tribe}");
    }
  }
}
