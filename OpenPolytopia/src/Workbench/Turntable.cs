namespace OpenPolytopia;

using Godot;

/// <summary>A round board on the workbench that turns below the hand, with whatever stands on it. Whoever gives it a push sees it come to rest by itself.</summary>
internal abstract partial class Turntable : TinyStage {
  /// <summary>How high the disc is.</summary>
  internal const float DISC_TOP = 0.15f;
  private const float FRICTION = 2.4f, SLOWEST = 0.02f, FASTEST = 7f;
  /// <summary>How far it turns with every pixel, how much of a push is left when somebody lets go, and up to where it was only a click.</summary>
  private const float DRAG = 0.011f, PUSH = 0.55f, CLICK = 5f;

  private Node3D? _disc;
  private float _turn, _speed, _dragged;
  private bool _dragging;

  protected Turntable(Room room, float pixels, float pitch, float aim, CursorShape cursor) : base(room, pixels, pitch, aim) {
    CustomMinimumSize = new Vector2(430f, 424f);
    (MouseFilter, MouseDefaultCursorShape) = (MouseFilterEnum.Stop, cursor);
  }

  protected bool IsLaid => _disc != null;

  protected override void Furnish() {
    _disc = Bring("table/turntable", Colors.White);
    SetUp();
    Wake();
  }

  /// <summary>Puts everything on the disc.</summary>
  protected abstract void SetUp();
  /// <summary>Goes on for a while. Returns whether there is still something moving on the disc.</summary>
  protected abstract bool MoveOnIt(float delta);
  /// <summary>Puts everything where it is now, on a table that has been turned that far.</summary>
  protected abstract void PoseOn(Transform3D table);
  /// <summary>Somebody has touched it without turning it.</summary>
  protected virtual void Tap() { }

  /// <summary>Gives it a push, so that in the end it's back where it was built to be seen from.</summary>
  protected void Welcome(float speed) => (_turn, _speed) = (-speed / FRICTION, speed);
  /// <summary>Lies still, as it was built.</summary>
  protected void Straighten() => (_turn, _speed) = (0f, 0f);

  public override void _GuiInput(InputEvent @event) {
    switch (@event) {
      case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
        _dragging = button.Pressed;
        if (button.Pressed) (_speed, _dragged) = (0f, 0f);
        else if (_dragged < CLICK) Tap();
        AcceptEvent();
        break;
      case InputEventMouseMotion motion when _dragging:
        _dragged += motion.Relative.Length();
        _turn += motion.Relative.X * DRAG;
        _speed = Mathf.Clamp(motion.Velocity.X * DRAG * PUSH, -FASTEST, FASTEST);
        Wake();
        break;
    }
  }

  protected override bool Move(float delta) {
    if (!_dragging) {
      _turn += _speed * delta;
      _speed *= Mathf.Exp(-FRICTION * delta);
      if (Mathf.Abs(_speed) < SLOWEST) _speed = 0f;
    }
    return MoveOnIt(delta) | _dragging | _speed != 0f;
  }

  protected override void Pose() {
    if (_disc == null) return;
    _disc.Transform = new Transform3D(new Basis(Vector3.Up, _turn), Vector3.Zero);
    PoseOn(_disc.Transform);
  }
}
