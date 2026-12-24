namespace OpenPolytopia;

using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Godot;
using Shouldly;

/// <summary>What keeps the secrets of who plays at the same computer.</summary>
public class BoxLidTest(Node testScene) : TestClass(testScene) {
  private static InputEventKey Press(Key key) => new() { Keycode = key, Pressed = true };

  [Test, Timeout(40_000)]
  public async Task TestTheLidStaysUntilSomebodyTakesIt() {
    var lid = new BoxLid();
    TestScene.AddChild(lid);
    lid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    try {
      (lid.IsDown, lid.Visible).ShouldBe((false, false));
      var taken = 0;
      lid.Ask("Dario", TribeType.Bardur, Colors.Red, 3, () => taken++, falls: false);
      (lid.IsDown, lid.Visible).ShouldBe((true, true));
      lid._Input(Press(Key.Escape));
      (taken, lid.IsDown).ShouldBe((0, true), "Nobody gets rid of it like that");
      lid._Input(Press(Key.Enter));
      taken.ShouldBe(0, "That was for something else: it's only just there");
      await FakeServer.UntilAsync(TestScene, () => {
        if (taken == 0) lid._Input(Press(Key.Enter));
        return taken > 0;
      }, "Sooner or later somebody has to be able to take it");
      lid._Input(Press(Key.Enter));
      (taken, lid.IsDown).ShouldBe((1, true), "It waits for the match of who has taken it");
      lid.Open();
      await FakeServer.UntilAsync(TestScene, () => !lid.Visible, "It goes away");
      lid.IsDown.ShouldBeFalse();
    }
    finally { lid.QueueFree(); }
  }
}
