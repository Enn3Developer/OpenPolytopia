// cspell:words requierd dahs archry minning
namespace OpenPolytopia;

using System;
using System.IO;
using Common;
using Common.Gameplay;
using Shouldly;

/// <summary>The four files that the game is made of, and what happens when somebody makes a mistake in one of them.</summary>
public class GameDataTest {
  private static readonly string[] _files = [
    EmbeddedResources.TroopsData, EmbeddedResources.BuildingsData, EmbeddedResources.TribesData, EmbeddedResources.TechTreeData
  ];

  /// <summary>
  /// Opens the game after somebody has changed a few words in its files, the first time that they are in there. They have ' in the place of
  /// ".
  /// </summary>
  private static GameData Open(params ReadOnlySpan<(string Word, string Other)> changes) {
    string[] files = [.. _files];
    foreach (var change in changes) {
      var (word, other) = (change.Word.Replace('\'', '"'), change.Other.Replace('\'', '"'));
      var file = Array.FindIndex(files, text => text.Contains(word));
      file.ShouldNotBe(-1, $"{word} isn't in any of the files");
      var at = files[file].IndexOf(word, StringComparison.Ordinal);
      files[file] = $"{files[file][..at]}{other}{files[file][(at + word.Length)..]}";
    }
    return GameData.Of(EmbeddedResources.ParseTroops(files[0]), EmbeddedResources.ParseBuildings(files[1]),
      EmbeddedResources.ParseTribes(files[2]), EmbeddedResources.ParseTechTree(files[3]));
  }

  [Fact]
  public void TestEverythingIsThereForEverybody() {
    var data = GameData.Current;
    data.ShouldBeSameAs(GameData.Current, "Nobody changes it, so once is enough");
    foreach (var type in Enum.GetValues<TroopType>()) data.Troops.Contains(type).ShouldBeTrue($"{type}");
    foreach (var type in Enum.GetValues<TribeType>()) data.Tribes[type].ShouldNotBeNull($"{type}");
    foreach (var type in Enum.GetValues<BuildingType>())
      (data.Buildings[type] == null).ShouldBe(type == BuildingType.Lighthouse, $"{type}: nobody can build a lighthouse");
    data.Tribes.Types.Count.ShouldBe(Enum.GetValues<TribeType>().Length);
    data.Troops.Contains((TroopType)200).ShouldBeFalse();
    data.Troops.Contains((TroopType)(-1)).ShouldBeFalse();
    Should.NotThrow(() => Open());
  }

  /// <summary>Whoever invents something else to do on a tile has to say who does it: the player to their land, or a unit where it stands.</summary>
  [Fact]
  public void TestEverythingThatOneCanDoIsInOneTable() {
    foreach (var action in TileActions.All)
      (UnitAction.Of(action) == null).ShouldBe(LandAction.Of(action) != null, $"{action} has to be in one of the two tables, and only in one");
  }

  [Fact]
  public void TestWhoHasWhat() {
    var troops = GameData.Current.Troops;
    troops.VariantFor(TribeType.Polaris, TroopType.Giant).ShouldBe(TroopType.Gaami);
    troops.VariantFor(TribeType.Polaris, TroopType.Knight).ShouldBe(TroopType.Knight);
    troops.BelongsTo(TribeType.Polaris, TroopType.Gaami).ShouldBeTrue();
    troops.BelongsTo(TribeType.Polaris, TroopType.Giant).ShouldBeFalse("They have one of their own");
    troops.BelongsTo(TribeType.Bardur, TroopType.Gaami).ShouldBeFalse("It's somebody else's");
    troops.BelongsTo(TribeType.Bardur, TroopType.Giant).ShouldBeTrue();
  }

  /// <summary>
  /// Without this a typo is as good as a line that somebody has left out, and everybody can train archers from the first turn.
  /// </summary>
  [Theory]
  [InlineData("'required_tech': 'archery'", "'requierd_tech': 'archery'", "troops.json", "requierd_tech")]
  [InlineData("'dash'", "'dahs'", "troops.json", "skills[0]")]
  [InlineData("'tribe_type': 'bardur'", "'tribe_type': null", "tribes.json", "tribe_type")]
  [InlineData("'starting_stars': 5", "'starting_stars': 'five'", "tribes.json", "starting_stars")]
  public void TestAFileSaysWhichWordItDoesNotKnow(string word, string typo, string file, string place) {
    var complaint = Should.Throw<InvalidDataException>(() => Open((word, typo))).Message;
    complaint.ShouldStartWith(file);
    complaint.ShouldContain(place);
  }

  [Theory]
  [InlineData("'max_hp': 10,", "'max_hp': 251,", "Warrior has 251 health, and there is room for 1 to 250")]
  [InlineData("'attack': 2,", "'attack': -2,", "Warrior is weaker than nothing")]
  [InlineData("'required_tech': 'archery'", "'required_tech': 'archry'", "Archer needs archry, and nobody can learn that")]
  [InlineData("'required_tech': 'riding'", "'required_tech': 'frostwork'", "Rider needs frostwork, and nobody can learn that")]
  [InlineData("'replaces': 'archer'", "'replaces': 'giant'", "Polaris have more than one unit in the place of Giant")]
  [InlineData("'replaces': 'archer'", "'replaces': 'crab'", "IceArcher is in the place of Crab, which not everybody has")]
  [InlineData("'boards_as': 'dinghy'", "'boards_as': 'knight'", "Cloak goes aboard a Knight, which doesn't carry anybody")]
  [InlineData("'growth_turns': 3", "'growth_turns': 0", "DragonEgg grows up, but not into anything")]
  [InlineData("'grows_into': 'babyDragon'", "'grows_into': 'moth'", "DragonEgg grows up, but not into anything")]
  [InlineData("'required_tech': 'mining'", "'required_tech': 'minning'", "Mine needs minning, and nobody can learn that")]
  [InlineData("'tech': 'ramming'", "'tech': 'sledging'", "Fishing needs sledging, and nobody can learn that")]
  [InlineData("'tile_building': 5", "'tile_building': 8", "Forge has the number 8, and they end at 7")]
  [InlineData("'tile_building': 5", "'tile_building': 3", "Forge and Market have the same number on the land of Imperius")]
  [InlineData("'wonder': 'eyeOfGod'", "'wonder': 'gateOfPower'", "EyeOfGod is another monument: GateOfPower")]
  [InlineData("'starting_unit': 'mooni'", "'starting_unit': 'archer'", "Polaris begin with Archer, which they don't have")]
  [InlineData("'starting_tech': 'smithery'", "'starting_tech': 'archery'", "Vengir can't learn what they should: archery")]
  [InlineData("'replaces': 'hunting'", "'replaces': 'swimming'", "Elyrion can't learn what they should: node swimming")]
  [InlineData("'starting_stars': 5", "'starting_stars': -5", "Imperius begin with less than nothing")]
  [InlineData("'fruit_rate': 2.0", "'fruit_rate': -2.0", "Imperius have less than nothing of something on their land")]
  public void TestMistakesAreFound(string word, string other, string mistake) =>
    Should.Throw<InvalidDataException>(() => Open((word, other))).Message.ShouldContain(mistake);

  [Fact]
  public void TestAllTheMistakesAreFoundAtOnce() {
    var complaints = Should.Throw<InvalidDataException>(() => Open(("'required_tech': 'archery'", "'required_tech': 'archry'"),
      ("'tile_building': 5", "'tile_building': 8"), ("'starting_stars': 5", "'starting_stars': -5"))).Message;
    complaints.Split('\n').Length.ShouldBe(3, complaints);
  }

  [Fact]
  public void TestSomethingThatIsMissingOrThereTwice() {
    Should.Throw<ArgumentException>(() => Open(("'type': 'archer'", "'type': 'warrior'")))
      .Message.ShouldContain("Warrior is in there more than once");
    var troops = EmbeddedResources.LoadTroops();
    troops.Troops.RemoveAll(entry => entry.Type == TroopType.Knight);
    Should.Throw<InvalidDataException>(() => GameData.Of(troops, EmbeddedResources.LoadBuildings(), EmbeddedResources.LoadTribes(),
      EmbeddedResources.LoadTechTree())).Message.ShouldContain("Knight is missing");
  }
}
