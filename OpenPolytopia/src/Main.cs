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
#if DEBUG
    Environment = TestEnvironment.From(OS.GetCmdlineArgs());
    if (Environment.ShouldRunTests) {
      CallDeferred(nameof(RunTests));
      return;
    }
#endif
    CallDeferred(nameof(RunScene));
  }

#if DEBUG
  private void RunTests() => _ = GoTest.RunTests(Assembly.GetExecutingAssembly(), this, Environment);
#endif

  private void RunScene() => GetTree().ChangeSceneToFile("res://src/Game.tscn");
}
