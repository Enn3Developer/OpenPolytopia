namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;

/// <summary>What the rulebook says, and whether it fits its pages.</summary>
public class RulebookTest(Node testScene) : TestClass(testScene) {
  private static Almanac Book => Almanac.Shared;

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

  private static string TextIn(Node node) => string.Join(" / ", node.FindChildren("*", "Label", true, false).Cast<Label>().Select(label => label.Text));

  [Test]
  public async Task TestEveryPageHasRoomForWhatIsOnIt() {
    // Not the tribe with the shortest names, and one with units of its own.
    foreach (var tribe in (TribeType[])[TribeType.Quetzali, TribeType.Cymanti]) {
      var printer = new Printer(Book, (tribe, Colors.Red), _ => { });
      var host = new Control();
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
}
