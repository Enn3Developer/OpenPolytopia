namespace OpenPolytopia;

using System.Linq;
using System.Threading.Tasks;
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

  [Test, Timeout(40_000)]
  public async Task TestItLandsInTheMiddle() {
    var gazette = new Gazette { Size = new Vector2(1280f, 720f) };
    TestScene.AddChild(gazette);
    try {
      gazette.Open();
      for (var i = 0; i < 4; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
      var sheet = gazette.FindChildren("*", "PanelContainer", true, false).Cast<PanelContainer>().First();
      // However crooked it lies.
      sheet.RotationDegrees = 9f;
      (sheet.GetTransform() * (sheet.Size * 0.5f)).DistanceTo(new Vector2(640f, 360f)).ShouldBeLessThan(2f, $"{sheet.Position} {sheet.Size} {sheet.PivotOffset}");
    }
    finally { gazette.QueueFree(); }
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
