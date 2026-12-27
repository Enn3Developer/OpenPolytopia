namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Whoever adds something to the game has to say what it's called: nothing goes on the table without a name.</summary>
public class WordsTest(Node testScene) : TestClass(testScene) {
  private static List<T> Without<T>(Func<T, string> words) where T : struct, Enum => [.. Enum.GetValues<T>().Where(thing => string.IsNullOrWhiteSpace(words(thing)))];

  [Test]
  public void TestEverythingInTheBoxHasWords() {
    Without<TribeType>(TribeWords.NameOf).ShouldBeEmpty();
    Without<TribeType>(TribeWords.StoryOf).ShouldBeEmpty();
    Without<TroopType>(UnitWords.StoryOf).ShouldBeEmpty();
    // Nobody builds a lighthouse: the rulebook has a page of its own about them.
    Without<BuildingType>(BuildingWords.StoryOf).ShouldBe([BuildingType.Lighthouse]);
    Without<Wonder>(BuildingWords.TaskOf).ShouldBe([Wonder.None]);
    var (data, branches) = (GameData.Current, Enum.GetValues<BranchType>());
    var techs = data.Tribes.Types.Select(tribe => data.TechTree.ForTribe(data.Tribes[tribe])).SelectMany(tree => branches.SelectMany(branch => tree[branch])).Distinct().ToList();
    (techs.Count, techs.Where(tech => TechWords.StoryOf(tech).Length == 0).ToList()).ShouldSatisfyAllConditions(all => all.Item1.ShouldBeGreaterThan(40), all => all.Item2.ShouldBeEmpty());
  }

  [Test]
  public void TestEveryNoHasAReason() {
    foreach (var result in Enum.GetValues<GameActionResult>()) ActionWords.WhyNot(result).ShouldNotContain(result.ToString(), Case.Sensitive, "The name of a constant is no reason");
    foreach (var result in Enum.GetValues<LobbyActionResult>().Where(result => result is not (LobbyActionResult.Ok or LobbyActionResult.NotRegistered or LobbyActionResult.AlreadyJoinedLobby or LobbyActionResult.InvalidParameters or LobbyActionResult.NotInLobby)))
      TableWords.Refusal(result).ShouldNotStartWith("The server answered");
  }

  [Test]
  public void TestEverythingThatOneCanChooseHasAName() {
    foreach (var mode in Enum.GetValues<GameMode>()) (TableWords.ModeName((uint)mode).Any(char.IsDigit), TableWords.AimOf((uint)mode).Length > 0).ShouldBe((false, true), mode.ToString());
    foreach (var map in Enum.GetValues<MapType>()) TableWords.MapName((uint)map).Any(char.IsDigit).ShouldBeFalse(map.ToString());
    foreach (var size in TableWords.SIZES) size.Label.ShouldContain($"{size.Size}×{size.Size}");
    foreach (var temper in Enum.GetValues<HouseRules>().Where(rule => rule != HouseRules.None && House.ALL.HasFlag(rule))) HouseCards.Of(temper).Count().ShouldBe(1, temper.ToString());
  }

  [Test]
  public void TestSmallWords() {
    Phrases.List([]).ShouldBe("");
    Phrases.List(["Clara", "Dario", "Bea"]).ShouldBe("Clara, Dario and Bea");
    ((uint[])[1, 2, 3, 4, 11, 12, 13, 21, 22, 103, 111]).Select(Phrases.Ordinal).ShouldBe(["1st", "2nd", "3rd", "4th", "11th", "12th", "13th", "21st", "22nd", "103rd", "111th"]);
    (Phrases.Count(1, "minute"), Phrases.Count(0, "coin"), Phrases.Count(5, "turn")).ShouldBe(("1 minute", "0 coins", "5 turns"));
    (Phrases.Spaced("MindBender"), TechWords.NameOf("free_spirit"), BuildingWords.NameOf(BuildingType.AltarOfPeace)).ShouldBe(("Mind Bender", "Free Spirit", "Altar of Peace"));
  }
}
