namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What the sheets in the air keep the light from.</summary>
internal sealed partial class LeafShadows : Control {
  private readonly List<Leaf> _leaves;

  public LeafShadows() : this([]) { }

  public LeafShadows(List<Leaf> leaves) {
    _leaves = leaves;
    MouseFilter = MouseFilterEnum.Ignore;
  }

  public override void _Draw() {
    const int ROWS = 6, POINTS = 10;
    Span<(float Left, float Right, float High)> rows = stackalloc (float, float, float)[ROWS + 1];
    foreach (var leaf in _leaves) {
      if (!leaf.IsPrinted) continue;
      for (var row = 0; row <= ROWS; row++) {
        var (left, right, high) = (0f, 0f, 0f);
        for (var i = 1; i <= POINTS; i++) {
          var at = leaf.At(BookPage.WIDTH / OpenBook.LeafSize.X * i / POINTS, (float)row / ROWS) * OpenBook.LeafSize.X;
          // The lamp is on the left: the higher the paper, the farther to the right its shadow falls.
          (left, right, high) = (Mathf.Min(left, at.X), Mathf.Max(right, at.X + (at.Y * 0.34f)), Mathf.Max(high, at.Y));
        }
        rows[row] = (left, right, high);
      }
      for (var row = 0; row < ROWS; row++) {
        var (a, b) = (rows[row], rows[row + 1]);
        var (top, bottom) = (OpenBook.Spine.Y + (BookPage.HEIGHT * row / ROWS), OpenBook.Spine.Y + (BookPage.HEIGHT * (row + 1) / ROWS));
        Cast(top, bottom, (a.Right, b.Right), (6f + (a.High * 0.30f), 6f + (b.High * 0.30f)), 0.27f);
        Cast(top, bottom, (a.Left, b.Left), (-7f - (a.High * 0.22f), -7f - (b.High * 0.22f)), 0.20f);
      }
    }
  }

  /// <summary>Dark from the spine to where the paper ends, and then lighter and lighter.</summary>
  private void Cast(float top, float bottom, (float Top, float Bottom) edge, (float Top, float Bottom) fade, float dark) {
    Vector2 On(float x, float y) => new(OpenBook.Spine.X + Mathf.Clamp(x, -BookPage.WIDTH, BookPage.WIDTH), y);
    var (deep, soft, none) = (new Color(0.24f, 0.15f, 0.08f, dark), new Color(0.24f, 0.15f, 0.08f, dark * 0.36f), new Color(0.24f, 0.15f, 0.08f, 0f));
    Quad(On(0f, top), On(edge.Top, top), On(edge.Bottom, bottom), On(0f, bottom), deep, deep);
    var (middleTop, middleBottom) = (edge.Top + (fade.Top * 0.45f), edge.Bottom + (fade.Bottom * 0.45f));
    Quad(On(edge.Top, top), On(middleTop, top), On(middleBottom, bottom), On(edge.Bottom, bottom), deep, soft);
    Quad(On(middleTop, top), On(edge.Top + fade.Top, top), On(edge.Bottom + fade.Bottom, bottom), On(middleBottom, bottom), soft, none);
  }

  private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color near, Color far) {
    // Two corners in the same place make no shape at all.
    if (Mathf.Abs(b.X - a.X) + Mathf.Abs(c.X - d.X) < 0.5f) return;
    RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), [0, 1, 2, 0, 2, 3], [a, b, c, d], [near, far, far, near]);
  }
}
