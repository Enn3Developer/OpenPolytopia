namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Shouldly;

public class VeteranNamesTest {
  private static readonly TribeType[] _tribes = Enum.GetValues<TribeType>();

  private static List<string> NamesOf(TribeType tribe, uint player, ulong match) =>
    [.. Enumerable.Range(1, (int)VeteranNames.COUNT).Select(number => VeteranNames.NameFor(tribe, (uint)number, player, match))];

  [Fact]
  public void TestNoVeteranHasTheNameOfAComrade() {
    foreach (var tribe in _tribes) {
      foreach (var match in (ulong[])[0, 1, 42, ulong.MaxValue]) {
        var names = NamesOf(tribe, 1, match);
        names.ShouldBeUnique($"{tribe} in match {match}");
        names.ShouldAllBe(name => char.IsUpper(name[0]) && name.Length >= 3 && name.Length <= 12);
        NamesOf(tribe, 1, match).ShouldBe(names);
        NamesOf(tribe, 2, match).ShouldNotBe(names, "The other player has heroes of their own");
      }
    }
  }

  [Fact]
  public void TestPeopleAreNotCitiesAndTribesDoNotShareThem() {
    var people = _tribes.ToDictionary(tribe => tribe, tribe => Enumerable.Range(1, 60).SelectMany(match => NamesOf(tribe, 1, (ulong)match)).ToHashSet());
    foreach (var one in _tribes) {
      var cities = Enumerable.Range(1, 250).Select(id => CityNames.NameFor(one, (uint)id, 5)).ToHashSet();
      people[one].Intersect(cities).ShouldBeEmpty($"{one} would mix up people and places");
      foreach (var other in _tribes.Where(tribe => tribe > one)) people[one].Intersect(people[other]).ShouldBeEmpty($"{one} and {other} share a name");
    }
  }

  [Fact]
  public void TestANameFitsNextToEverythingElse() {
    var note = new TroopNote { Kills = 15, Growth = 15, Tail = 31, Dragged = true, StruckOnce = true, Facing = new(1, 1), Carried = TroopType.Warrior };
    var before = note;
    note.Name = 31;
    (note.Name, note.Kills, note.Growth, note.Tail, note.Dragged, note.Facing, note.Carried).ShouldBe((31u, before.Kills, before.Growth, before.Tail, true, before.Facing, before.Carried));
    note.Name = 0;
    note.Raw.ShouldBe(before.Raw);
  }
}
