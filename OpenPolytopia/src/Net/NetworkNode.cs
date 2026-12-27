namespace OpenPolytopia;

using Godot;

/// <summary>
/// The ears of a scene: as long as it's in the tree, whatever the server says is told. When a scene goes away in the middle of it, the rest waits
/// for the ears of the next one.
/// </summary>
[GlobalClass]
public partial class NetworkNode : Node {
  private static NetworkNode? _listening;
  private Session _session = Session.Current;

  /// <summary>Whether somebody has to be on the line as long as it's there.</summary>
  [Export] public bool AutoConnect { get; set; } = true;

  // Whatever has come counts from this frame on, for everybody else.
  public NetworkNode() => ProcessPriority = -1000;

  public override void _EnterTree() {
    base._EnterTree();
    (_listening, _session) = (this, Session.Current);
    _session.Begin(AutoConnect);
  }

  public override void _ExitTree() {
    base._ExitTree();
    if (_listening == this) _listening = null;
  }

  public override void _Process(double delta) {
    if (_listening != this || !_session.Look(AutoConnect)) return;
    // A scene that goes away takes this node along. Whatever comes after that is for the next one, and has to wait for it.
    while (_listening == this && _session.TakeNext()) { }
    if (_listening == this) _session.Finish(delta);
  }
}
