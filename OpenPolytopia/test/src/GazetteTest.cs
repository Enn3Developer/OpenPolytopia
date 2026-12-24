namespace OpenPolytopia;

using System.Linq;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>The newspaper comes once, and nobody has to look for how to throw it away.</summary>
public class GazetteTest(Node testScene) : TestClass(testScene) {
  [Test]
  public void TestAnIssueIsDeliveredOnce() {
    var settings = Settings.Instance!;
    var read = settings.LastIssue;
    var gazette = new Gazette();
    TestScene.AddChild(gazette);
    try {
      settings.LastIssue = Gazette.ISSUE - 1;
      gazette.Deliver();
      (gazette.Shown, settings.LastIssue).ShouldBe((true, Gazette.ISSUE));
      gazette._Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
      gazette.Shown.ShouldBeFalse();
      gazette.Deliver();
      gazette.Shown.ShouldBeFalse("It has been read");
      gazette.Open();
      gazette.Shown.ShouldBeTrue("Who wants to read it again can");
    }
    finally {
      settings.LastIssue = read;
      gazette.QueueFree();
    }
  }

  [Test]
  public void TestWindowsAreAboveTheThingsThatMove() {
    var window = Ui.Stage(new Control());
    var die = new RollingDie();
    TestScene.AddChild(window);
    TestScene.AddChild(die);
    try { window.ZIndex.ShouldBeGreaterThan(die.GetChildren().OfType<CanvasItem>().Max(part => part.ZIndex)); }
    finally {
      window.QueueFree();
      die.QueueFree();
    }
  }
}
