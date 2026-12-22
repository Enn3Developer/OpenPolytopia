namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Portrait on a wooden disc in the color of a player. The disc is cut with a knife too, and the head sticks out of it.</summary>
public partial class Medallion : Control {
  private const int SIDES = 12;
  private const float THICKNESS = 0.045f;
  private const float RIM = 0.055f;

  /// <summary>Hand-cut: no two sides are exactly the same.</summary>
  private static readonly float[] _knife = [1f, 0.975f, 1f, 0.985f, 0.97f, 1f, 0.98f, 1f, 0.97f, 0.99f, 1f, 0.975f];

  private Texture2D? _portrait;
  private Color _disc = UiTheme.PaperShade;

  /// <summary>Size of the portrait compared to the disc; above 1 it sticks out of the top.</summary>
  public float Pop { get; set; } = 1.10f;

  public Texture2D? Portrait {
    get => _portrait;
    set {
      if (_portrait == value) return;
      if (_portrait != null) _portrait.Changed -= QueueRedraw;
      _portrait = value;
      if (_portrait != null) _portrait.Changed += QueueRedraw;
      QueueRedraw();
    }
  }

  public Color Disc {
    get => _disc;
    set {
      if (_disc == value) return;
      _disc = value;
      QueueRedraw();
    }
  }

  public Medallion() {
    MouseFilter = MouseFilterEnum.Ignore;
    SizeFlagsVertical = SizeFlags.ShrinkCenter;
    TextureFilter = TextureFilterEnum.LinearWithMipmaps;
  }

  public Medallion(float diameter, Color disc, Texture2D? portrait = null) : this() {
    CustomMinimumSize = new Vector2(diameter, diameter);
    Disc = disc;
    Portrait = portrait;
  }

  public override void _EnterTree() {
    if (_portrait == null) return;
    _portrait.Changed -= QueueRedraw;
    _portrait.Changed += QueueRedraw;
    QueueRedraw();
  }

  public override void _ExitTree() {
    if (_portrait != null) _portrait.Changed -= QueueRedraw;
  }

  public override void _Draw() {
    var radius = Mathf.Min(Size.X, Size.Y) * 0.5f;
    var center = Size * 0.5f;
    Cut(center + new Vector2(0f, radius * THICKNESS * 2f), radius, _disc.Darkened(0.50f));
    Cut(center, radius, _disc.Lightened(0.34f));
    var face = radius * (1f - RIM);
    Cut(center + new Vector2(0f, radius * RIM * 0.6f), face, _disc);
    if (_portrait == null) return;

    // The picture is as wide as the disc: below the middle the rim cuts it, above it is free.
    var side = radius * 2f * Pop;
    var bottom = center.Y + (radius * (1f - (RIM * 0.4f)));
    var frame = new Rect2(center.X - (side * 0.5f), bottom - side, side, side);
    var points = new List<Vector2> { frame.Position, new(frame.End.X, frame.Position.Y), new(frame.End.X, center.Y) };
    for (var i = 0; i <= SIDES / 2; i++) points.Add(Corner(center + new Vector2(0f, radius * RIM * 0.6f), face, i));
    points.Add(new Vector2(frame.Position.X, center.Y));
    var uvs = new Vector2[points.Count];
    for (var i = 0; i < uvs.Length; i++) uvs[i] = (points[i] - frame.Position) / frame.Size;
    DrawPolygon(points.ToArray(), new[] { Colors.White }, uvs, _portrait);
  }

  private static Vector2 Corner(Vector2 center, float radius, int i) =>
    center + (Vector2.Right.Rotated(Mathf.Tau * i / SIDES) * radius * (i % (SIDES / 2) == 0 ? 1f : _knife[i % SIDES]));

  private void Cut(Vector2 center, float radius, Color color) {
    var points = new Vector2[SIDES + 1];
    for (var i = 0; i <= SIDES; i++) points[i] = Corner(center, radius, i % SIDES);
    DrawColoredPolygon(points.AsSpan(0, SIDES).ToArray(), color, null, null);
    DrawPolyline(points, color, 1.2f, antialiased: true);
  }
}
