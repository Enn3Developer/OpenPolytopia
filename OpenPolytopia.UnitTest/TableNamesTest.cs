namespace OpenPolytopia;

using System.Reflection;
using Server;
using Shouldly;

public class TableNamesTest {
  [Fact]
  public void TestNamesFitOnTheSignAndNobodyGetsTheSameOne() {
    HashSet<string> taken = [];
    for (var i = 0; i < 1500; i++) {
      var name = TableNames.Draw(taken.Contains);
      name.Length.ShouldBeInRange(4, TableNames.MAX_LENGTH, name);
      name.ShouldBe(name.Trim());
      name.All(char.IsAscii).ShouldBeTrue(name);
      taken.Add(name).ShouldBeTrue(name);
    }
  }

  [Fact]
  public void TestATableIsNeverWithoutAName() => TableNames.Draw(_ => true).ShouldNotBeNullOrWhiteSpace();

  [Fact]
  public void TestNothingInTheHatIsThereForNothing() {
    var hats = typeof(TableNames).GetFields(BindingFlags.NonPublic | BindingFlags.Static).Where(field => field.FieldType == typeof(string[])).ToList();
    hats.Count.ShouldBe(8);
    foreach (var hat in hats) {
      var names = (string[])hat.GetValue(null)!;
      names.ShouldBeUnique(hat.Name);
      names.ShouldAllBe(name => name.Length <= TableNames.MAX_LENGTH, $"One that doesn't fit would never come out of {hat.Name}");
    }
  }
}
