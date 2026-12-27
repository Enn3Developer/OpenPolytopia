namespace OpenPolytopia;

using Godot;
#if DEBUG
using System.Reflection;
using Chickensoft.GoDotTest;
#endif

public partial class Main : Node2D {
#if DEBUG
  public TestEnvironment Environment = default!;
#endif

  public override void _Ready() {
    if (Postman.IsAtWork) return;
#if DEBUG
    Environment = TestEnvironment.From(OS.GetCmdlineArgs());
    if (Environment.ShouldRunTests) {
      CallDeferred(nameof(RunTests));
      return;
    }
#endif
    if (SelfCheck.IsAsked) {
      // It stays there while the scenes come and go.
      GetTree().Root.CallDeferred(Node.MethodName.AddChild, new SelfCheck { Name = "SelfCheck" });
      return;
    }
    CallDeferred(nameof(RunScene));
  }

#if DEBUG
  private void RunTests() {
    // What is on the clipboard belongs to whoever is at this computer, and not to the tests.
    (Postcard.Copy, Postcard.CopyWords) = (_ => false, _ => { });
    _ = GoTest.RunTests(Assembly.GetExecutingAssembly(), this, Environment);
  }
#endif

  private void RunScene() => GetTree().ChangeSceneToFile("res://src/Screens/StartScreen.tscn");
}
