namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;

/// <summary>What the rulebook says, and whether it fits its pages.</summary>
public class RulebookTest(Node testScene) : TestClass(testScene) {
  private static Almanac Book => Almanac.Shared;

  /// <summary>There are hundreds of pictures in the book, and nobody looks at them here.</summary>
  private bool _closed;

  [SetupAll]
  public void CloseTheStudio() => (_closed, PortraitStudio.Closed) = (PortraitStudio.Closed, true);

  [CleanupAll]
  public void OpenItAgain() => PortraitStudio.Closed = _closed;

  private static IEnumerable<string> TextsOf(RuleEntry entry) {
    foreach (var text in (string[])[entry.Name, entry.Kind, entry.Story]) yield return text;
    foreach (var measure in entry.Measures) {
      yield return measure.Name;
      yield return measure.Value;
    }
    foreach (var section in entry.Sections) {
      yield return section.Title;
      foreach (var passage in section.Passages) {
        switch (passage) {
          case Words words: yield return words.Text; break;
          case Fact fact: yield return fact.Name; yield return fact.Meaning; break;
        }
      }
    }
  }

  // Entries -------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestEverythingInTheGameHasAnEntry() {
    foreach (var type in Enum.GetValues<TroopType>().Where(Book.Troops.IsRegistered)) {
      var entry = Book[Almanac.IdOf(type)].ShouldNotBeNull($"Nobody has written about {type}");
      var unit = Book.Troops[type];
      entry.Name.ShouldBe(TechCatalog.TroopDisplayName(type));
      var numbers = entry.Measures.ToDictionary(measure => measure.Name, measure => measure.Value);
      (numbers["Health"], numbers["Moves"], numbers["Range"]).ShouldBe(($"{unit.MaxHp}", $"{unit.Movement}", $"{unit.Range}"));
      numbers.GetValueOrDefault("Price").ShouldBe(unit.Cost > 0 ? $"{unit.Cost}" : unit.UpgradeCost > 0 ? $"{unit.UpgradeCost}" : null, $"{type}");
      entry.Sections.SelectMany(section => section.Passages).OfType<Fact>().Count().ShouldBe(TechCatalog.SkillsOf(unit).Count(), $"A skill of {type} is missing");
      if (unit.Tribe is { } tribe) entry.Leads.ShouldContain(Almanac.IdOf(tribe));
      if (unit.RequiredTech is { } tech) entry.Leads.ShouldContain(Almanac.IdOfTech(Book.TreeOf(unit.Tribe).Resolve(tech)), $"{type} doesn't say what to learn");
    }
    foreach (var type in Enum.GetValues<BuildingType>().Where(type => Book.Buildings[type] is not null)) {
      var entry = Book[Almanac.IdOf(type)].ShouldNotBeNull($"Nobody has written about {type}");
      if (Book.Buildings[type]!.RequiredTech is { } tech) entry.Leads.ShouldContain(Almanac.IdOfTech(Book.TreeOf(Book.Buildings[type]!.Tribe).Resolve(tech)), $"{type} doesn't say what to learn");
    }
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      Book[Almanac.IdOf(tribe)].ShouldNotBeNull($"Nobody has written about {tribe}").Leads.Count().ShouldBeGreaterThan(2);
      foreach (var tech in Enum.GetValues<BranchType>().SelectMany(branch => Book.Branch(branch, tribe))) {
        var entry = Book[Almanac.IdOfTech(tech)].ShouldNotBeNull($"Nobody has written about {tech}");
        entry.Measures[0].Value.ShouldBe($"{Book.PriceOf(tech, tribe, 1)}");
        entry.Leads.ShouldNotBeEmpty();
      }
    }
    foreach (var land in Enum.GetValues<Land>()) Book[Almanac.IdOf(land)].ShouldNotBeNull($"Nobody has written about {land}");
  }

  [Test]
  public void TestNothingIsLeftToWrite() {
    var stories = new HashSet<string>();
    foreach (var entry in Book.Entries) {
      entry.Sections.ShouldNotBeEmpty();
      foreach (var text in TextsOf(entry)) {
        text.ShouldNotBeNullOrWhiteSpace($"{entry.Id} has a hole in it");
        text.ShouldBe(text.Trim());
        text.ShouldNotContain("  ");
        text.IndexOfAny(['{', '}', '_']).ShouldBe(-1, $"{entry.Id}: {text}");
      }
      ".?!".ShouldContain(entry.Story[^1], entry.Story);
      char.IsUpper(entry.Story[0]).ShouldBeTrue(entry.Story);
      stories.Add(entry.Story).ShouldBeTrue($"{entry.Id} says the same as another one");
    }
  }

  [Test]
  public void TestEveryLinkLeadsSomewhere() {
    foreach (var entry in Book.Entries) {
      foreach (var lead in entry.Leads) {
        Book[lead].ShouldNotBeNull($"{entry.Id} sends to {lead}, which isn't there");
        lead.ShouldNotBe(entry.Id, "It sends to itself");
      }
      foreach (var cards in entry.Sections.SelectMany(section => section.Passages).OfType<Cards>()) cards.To.Select(link => link.Id).ShouldBeUnique($"{entry.Id} says something twice");
    }
    for (var place = 0; place < Spreads.Shared.Count; place++) {
      foreach (var lead in Spreads.Shared[place].Leads) Spreads.Shared.Has(lead).ShouldBeTrue(lead);
    }
  }

  [Test]
  public void TestTheBookIsBoundInOrder() {
    var spreads = Spreads.Shared;
    spreads[0].Id.ShouldBe(Spreads.CONTENTS);
    var pages = Enumerable.Range(0, spreads.Count).Select(place => spreads[place]).ToList();
    pages.Where(page => page.Entry != null).Select(page => page.Id).ShouldBe(Book.Entries.Select(entry => entry.Id));
    pages.Skip(1).Select(page => page.Chapter!.Value).ShouldBeInOrder();
    foreach (var chapter in Enum.GetValues<Chapter>()) {
      spreads.PlaceOf(Spreads.IdOf(chapter)).ShouldBe(spreads.BeginningOf(chapter));
      // Whatever is in a chapter can be picked from its first pages.
      pages.Where(page => page.Chapter == chapter && page.Entry == null).SelectMany(page => page.Leads).ShouldBeSubsetOf(Book.Entries.Select(entry => entry.Id));
      Book.In(chapter).Select(entry => entry.Id).Except(pages.Where(page => page.Chapter == chapter && page.Entry == null).SelectMany(page => page.Leads)).ShouldBeEmpty();
    }
    spreads.PlaceOf("unit/Unicorn").ShouldBe(0, "Whoever asks for something unknown gets the first pages");
  }

  [Test]
  public void TestSearchFindsWhatOneMeans() {
    string First(string text) => Book.Search(text)[0].Id;
    First("rid").ShouldBe("unit/Rider");
    First("wa").ShouldBe("land/Water");
    First("GIANT").ShouldBe("unit/Giant");
    foreach (var spelling in (string[])["Xin-Xi", "xinxi", " xin xi "]) First(spelling).ShouldBe("tribe/XinXi");
    First("emperors tomb").ShouldBe("building/EmperorsTomb");
    First("mind b").ShouldBe("unit/MindBender");
    Book.Search("boat").ShouldAllBe(entry => entry.Id.StartsWith("unit/", StringComparison.Ordinal) || entry.Keywords.Contains("boat", StringComparison.Ordinal));
    Book.Search("heal").Select(entry => entry.Id).ShouldContain("unit/MindBender");
    Book.Search("ship").ShouldNotBeEmpty();
    foreach (var nothing in (string[])["", "   ", "-", "submarine"]) Book.Search(nothing).ShouldBeEmpty();
    Book.Search("a", most: 5).Count.ShouldBe(5);

    foreach (var entry in Book.Entries) {
      // Some names are taken twice, by a building and by the technology that gives it for example.
      Book.Search(entry.Name, 4).TakeWhile(found => found.Name == entry.Name).ShouldContain(entry, $"{entry.Id} can't be found by its name");
    }
  }

  [Test]
  public void TestDuelsAreTheOnesOfTheRules() {
    var duels = new Duels();
    duels.Of(TroopType.Defender).Good.ShouldContain(TroopType.Warrior);
    duels.Of(TroopType.Warrior).Bad.ShouldContain(TroopType.Defender);
    duels.Of(TroopType.Giant).Bad.ShouldBeEmpty();
    foreach (var type in Enum.GetValues<TroopType>().Where(Book.Troops.IsRegistered)) {
      var (good, bad) = duels.Of(type);
      // Whoever talks enemies over could win or lose with everybody: the page shows who is worth the risk, and who isn't.
      good.Take(Versus.MOST).Intersect(bad.Take(Versus.MOST)).ShouldBeEmpty($"{type} can't be both");
      good.Concat(bad).ShouldNotContain(type);
    }
  }

  /// <summary>Some numbers of the lessons are written by hand, because the rules keep them for themselves.</summary>
  [Test]
  public void TestLessonsKnowTheRules() {
    static string Rule(Type rules, string name) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{rules.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!.GetRawConstantValue()}");
    static void Says(string lesson, string words) => string.Join("\n", TextsOf(Book[lesson]!)).ShouldContain(words, customMessage: $"The rules have changed, and {lesson} doesn't know");
    Says(Lessons.TRAINING, $"{Rule(typeof(TileActions), "HEAL_AT_HOME")} on your land, {Rule(typeof(TileActions), "HEAL_AWAY")} anywhere else");
    Says(Lessons.FIGHTING, $"×{Rule(typeof(Combat), "TERRAIN_BONUS")}");
    Says(Lessons.FIGHTING, $"×{Rule(typeof(Combat), "WALL_BONUS")}");
    Says(Lessons.FOG, $"whoever finds them first gets {Points.StarsForMeeting(0)}✪, up to {Points.StarsForMeeting(99_999)}✪");
    Says(Lessons.PEACE, $"for {Rule(typeof(Economy), "FIRST_EMBASSY")}✪, and {Rule(typeof(Economy), "NEXT_EMBASSY")} more for every one you already have");
    Says("land/Ruin", $"{Rule(typeof(TileActions), "RUIN_STARS")} of them");
    Rule(typeof(Common.Gameplay.Game), "RUIN_POPULATION").ShouldBe("3", "The page of the ruins says three");
    Says("building/Market", $"up to {Rule(typeof(Economy), "MAX_MARKET_STARS")}✪");
    Says("building/IceBank", $"{Rule(typeof(Economy), "STARS_PER_ICE_LEVEL")}✪ every turn for every {Rule(typeof(Economy), "TILES_PER_ICE_LEVEL")} frozen tiles on the map");
    new CityData { Level = 3, Population = -2 }.Stars.ShouldBe(1, "The page about growing says one coin less for everybody who is missing");
    Says("building/Fungi", $"up to {Rule(typeof(Construction), "FUNGI_LEVELS")}, or {Construction.FUNGI_LEVELS + 1} with Recycling");
    Rule(typeof(Combat), "MAX_REBELS").ShouldBe("5", "The pages of the rebels say up to five");
    // Four stars, and as many more as the step for every city.
    foreach (var (tech, step) in ((string, uint)[])[("hunting", 1), ("archery", 2), ("spiritualism", 3)]) {
      for (var cities = 1u; cities < 6; cities++) Book.PriceOf(tech, null, cities).ShouldBe(4 + (step * cities));
    }
  }

  // Pictures --------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestEveryPictureCanBeTaken() {
    foreach (var tribe in (TribeType[])[TribeType.Bardur, TribeType.Polaris]) {
      var models = new ModelLibrary();
      var plates = new PlateMaker(Book, tribe, Colors.Blue);
      foreach (var entry in Book.Entries) {
        var scene = plates.Scene(models, entry);
        scene.GetChildCount().ShouldBeGreaterThan(0, $"There is nothing to see in the picture of {entry.Id}");
        scene.Free();
        plates.Small(entry.Id).ShouldNotBeNull();
      }
      models.Clear();
    }
  }

  // Pages -------------------------------------------------------------------------------------------------------------------

  private static string TextIn(Node node) => string.Join(" / ", node.FindChildren("*", "Label", true, false).Cast<Label>().Select(label => label.Text));

  [Test, Timeout(40_000)]
  public async Task TestEveryPageHasRoomForWhatIsOnIt() {
    var printer = new Printer(Book, (TribeType.Quetzali, Colors.Red), _ => { });
    // Out of sight, so that nothing has to be painted.
    var host = new Control { Position = new Vector2(20000f, 0f) };
    TestScene.AddChild(host);
    try {
      var pages = new List<(string Where, BookPage Page)>();
      for (var place = 0; place < Spreads.Shared.Count; place++) {
        foreach (var left in (bool[])[true, false]) {
          var page = printer.Page(Spreads.Shared[place], place, left);
          host.AddChild(page);
          pages.Add(($"{(left ? "left" : "right")} page of {Spreads.Shared[place].Id}, {place}", page));
        }
      }
      // Texts find out how many lines they take after they know how wide they are.
      for (var i = 0; i < 3; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
      var crowded = pages.Where(page => page.Page.Print is { } print && (print.GetCombinedMinimumSize().Max(print.Size) is var size) && (size.Y > BookPage.Room.Y + 0.5f || size.X > BookPage.Room.X + 0.5f))
        .Select(page => $"{page.Where}: needs {page.Page.Print!.GetCombinedMinimumSize()}, takes {page.Page.Print.Size}").ToList();
      crowded.ShouldBeEmpty($"There is room for {BookPage.Room}");

      // What can be clicked has a size of its own, whatever is written on it.
      var tight = pages.SelectMany(page => page.Page.FindChildren("*", "Button", true, false).Cast<Button>().Where(button => button.GetChild(0) is Control content
        && (content.GetCombinedMinimumSize() is var size) && (size.X > button.Size.X + 2f || size.Y > button.Size.Y + 2f)).Select(button => $"{page.Where}: {TextIn(button)}")).Distinct().ToList();
      tight.ShouldBeEmpty();
    }
    finally { host.QueueFree(); }
  }
}
