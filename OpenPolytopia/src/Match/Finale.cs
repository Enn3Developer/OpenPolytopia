namespace OpenPolytopia;

using System;
using Godot;

/// <summary>The end of a match can be seen on the board before the results cover it, for as long as nobody has seen enough of it.</summary>
internal sealed partial class Finale : Node {
  /// <summary>Seconds in which nobody means the end with a click: the last order was one, too.</summary>
  private const double LEAST = 0.8;

  internal Timer? Curtain { get; private set; }

  /// <summary>Raised when it's time for the results.</summary>
  public event Action? Ended;

  public bool IsGoingOn => Curtain != null;

  public void Begin(double seconds) {
    Curtain?.QueueFree();
    AddChild(Curtain = new Timer { OneShot = true, Autostart = true, WaitTime = seconds });
    Curtain.Timeout += End;
  }

  /// <summary>Somebody has pressed something.</summary>
  public void Skip() {
    if (Curtain != null && Curtain.TimeLeft < Curtain.WaitTime - LEAST) End();
  }

  private void End() {
    Curtain?.QueueFree();
    Curtain = null;
    Ended?.Invoke();
  }
}
