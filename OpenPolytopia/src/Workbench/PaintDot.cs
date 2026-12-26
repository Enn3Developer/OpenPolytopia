namespace OpenPolytopia;

using Godot;

/// <summary>A dab of paint, with a golden ring around the one that has been taken.</summary>
public sealed partial class PaintDot : Button {
  private readonly Color _paint;

  public PaintDot() : this(Colors.White, 27f) { }

  public PaintDot(Color paint, float size) {
    _paint = paint;
    (CustomMinimumSize, FocusMode, MouseDefaultCursorShape) = (new Vector2(size, size), FocusModeEnum.None, CursorShape.PointingHand);
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"]) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    MouseEntered += QueueRedraw;
    MouseExited += QueueRedraw;
  }

  public bool IsTaken {
    get;
    set {
      if (field == value) return;
      field = value;
      QueueRedraw();
    }
  }

  public override void _Draw() {
    var (middle, radius) = (Size * 0.5f, Size.X * 0.5f);
    if (IsTaken) DrawCircle(middle, radius, UiTheme.Brass, antialiased: true);
    else if (IsHovered() && !Disabled) DrawCircle(middle, radius, UiTheme.PaperEdge.Darkened(0.2f), antialiased: true);
    DrawCircle(middle, radius - 3f, _paint.Darkened(Disabled ? 0f : 0.22f) with { A = Disabled ? 0.3f : 1f }, antialiased: true);
    DrawCircle(middle - new Vector2(0f, 1f), radius - 4.2f, _paint with { A = Disabled ? 0.35f : 1f }, antialiased: true);
    // The light falls on it from the left.
    DrawCircle(middle - new Vector2(radius * 0.28f, radius * 0.32f), radius * 0.16f, Colors.White with { A = Disabled ? 0.1f : 0.45f }, antialiased: true);
  }
}
