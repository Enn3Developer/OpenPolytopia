namespace OpenPolytopia;

using Godot;

/// <summary>Where things hang on the screen of a match.</summary>
internal static class HudLayout {
  public const float MARGIN = 16f;
  /// <summary>The token that ends the turn.</summary>
  public const float TURN_TOKEN = 138f;

  /// <summary>Hangs something from a corner or a side of the screen; it grows towards the middle.</summary>
  public static void Pin(this Node wall, Control control, Control.LayoutPreset corner, float top = MARGIN) {
    wall.AddChild(control);
    control.SetAnchorsAndOffsetsPreset(corner);
    var (right, bottom, middle) = (control.AnchorLeft == 1f, control.AnchorTop == 1f, control.AnchorLeft == 0.5f);
    control.GrowHorizontal = middle ? Control.GrowDirection.Both : right ? Control.GrowDirection.Begin : Control.GrowDirection.End;
    control.GrowVertical = bottom ? Control.GrowDirection.Begin : Control.GrowDirection.End;
    var x = middle ? 0f : right ? -MARGIN : MARGIN;
    var y = bottom ? -MARGIN : top;
    (control.OffsetLeft, control.OffsetRight, control.OffsetTop, control.OffsetBottom) = (x, x, y, y);
  }

  /// <summary>Hangs something in the middle, below the upper edge.</summary>
  /// <param name="wall">Where.</param>
  /// <param name="panel">What.</param>
  /// <param name="top">How far below.</param>
  /// <param name="height">The room that it's in the middle of.</param>
  public static void Hang(this Node wall, Control panel, float top, float height) {
    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    center.AddChild(panel);
    wall.AddChild(center);
    center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
    (center.OffsetTop, center.OffsetBottom) = (top, top + height);
  }

  /// <summary>Puts something over everything that is there already.</summary>
  public static T Cover<T>(this Node wall, T layer) where T : Control {
    wall.AddChild(layer);
    layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    return layer;
  }
}
