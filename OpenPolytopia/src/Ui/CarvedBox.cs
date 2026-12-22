namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// The shape every piece of the interface is cut from: corners taken off with a knife, no two alike, a lit edge on
/// top and the thickness of the wood below. All its measures can be changed in the theme.
/// </summary>
[Tool, GlobalClass]
public partial class CarvedBox : StyleBox {
  private static readonly float[] _knife = [1.16f, 0.80f, 1.06f, 0.90f];
  private static readonly float[] _grain = [0.16f, 0.34f, 0.57f, 0.80f];

  private readonly List<(StyleBoxFlat Shape, Vector4 Inset)> _layers = [];
  private Color _face = Colors.White;
  private Color _light = Colors.White;
  private Color _side = Colors.Gray;
  private Color _line = Colors.Transparent;
  private Color _grainColor = Colors.Transparent;
  private Color _shadow = Colors.Transparent;
  private Color _caps = Colors.Transparent;
  private float _cut = 12f;
  private float _bevel = 2f;
  private float _depth = 4f;
  private float _lineInset = 6f;
  private float _shadowSize = 10f;
  private bool _sunk;

  [Export] public Color Face { get => _face; set => Change(ref _face, value); }
  /// <summary>Edge that catches the light.</summary>
  [Export] public Color Light { get => _light; set => Change(ref _light, value); }
  /// <summary>Thickness seen below the face.</summary>
  [Export] public Color Side { get => _side; set => Change(ref _side, value); }
  /// <summary>Thin frame printed on the face; transparent for none.</summary>
  [Export] public Color Line { get => _line; set => Change(ref _line, value); }
  [Export] public Color Grain { get => _grainColor; set => Change(ref _grainColor, value); }
  [Export] public Color Shadow { get => _shadow; set => Change(ref _shadow, value); }
  /// <summary>Metal plates that hold the corners together, like the ones of the tray; transparent for none.</summary>
  [Export] public Color Caps { get => _caps; set => Change(ref _caps, value); }
  /// <summary>How much of the corners is cut off.</summary>
  [Export] public float Cut { get => _cut; set => Change(ref _cut, value); }
  [Export] public float Bevel { get => _bevel; set => Change(ref _bevel, value); }
  [Export] public float Depth { get => _depth; set => Change(ref _depth, value); }
  [Export] public float LineInset { get => _lineInset; set => Change(ref _lineInset, value); }
  [Export] public float ShadowSize { get => _shadowSize; set => Change(ref _shadowSize, value); }
  /// <summary>Pushed down on the table, as buttons are while they are held.</summary>
  [Export] public bool Sunk { get => _sunk; set => Change(ref _sunk, value); }

  /// <summary>A block painted in one color, with edge and side to match.</summary>
  public static CarvedBox Painted(Color color, float cut = 9f, float depth = 3f, float bevel = 1.5f) =>
    new() { Face = color, Light = color.Lightened(0.32f), Side = color.Darkened(0.48f), Cut = cut, Depth = depth, Bevel = bevel };

  private void Change<T>(ref T field, T value) {
    if (EqualityComparer<T>.Default.Equals(field, value)) return;
    field = value;
    _layers.Clear();
    EmitChanged();
  }

  private void AddLayer(Color color, float left, float top, float right, float bottom, float border = 0f) {
    if (color.A <= 0f) return;
    var shape = new StyleBoxFlat { BgColor = color, DrawCenter = border <= 0f, BorderColor = color, CornerDetail = 1, AntiAliasingSize = 0.8f };
    if (border > 0f) shape.SetBorderWidthAll(Mathf.Max(1, Mathf.RoundToInt(border)));
    // Corners of a smaller shape are cut less, so the rim around it keeps the same width.
    var cut = Mathf.Max(0f, _cut - (Mathf.Min(left, top) * 0.586f));
    (shape.CornerRadiusTopLeft, shape.CornerRadiusTopRight) = (Mathf.RoundToInt(cut * _knife[0]), Mathf.RoundToInt(cut * _knife[1]));
    (shape.CornerRadiusBottomRight, shape.CornerRadiusBottomLeft) = (Mathf.RoundToInt(cut * _knife[2]), Mathf.RoundToInt(cut * _knife[3]));
    _layers.Add((shape, new Vector4(left, top, right, bottom)));
  }

  private void Build() {
    var top = _sunk ? _depth : 0f;
    var bottom = _sunk ? 0f : _depth;
    if (_shadow.A > 0f) {
      AddLayer(_side.A > 0f ? _side : _face, 0f, top, 0f, 0f);
      var (shape, _) = _layers[^1];
      (shape.ShadowColor, shape.ShadowSize, shape.ShadowOffset) = (_shadow, Mathf.RoundToInt(_shadowSize), new Vector2(0f, _shadowSize * 0.34f));
    }
    else if (_depth > 0f) {
      AddLayer(_side, 0f, top, 0f, 0f);
    }
    if (_bevel > 0f) AddLayer(_light, 0f, top, 0f, bottom);
    AddLayer(_face, _bevel, top + _bevel, _bevel, bottom);
    AddLayer(_line, _lineInset, top + _lineInset, _lineInset, bottom + _lineInset, 1.6f);
  }

  public override void _Draw(Rid toCanvasItem, Rect2 rect) {
    if (_layers.Count == 0) Build();
    foreach (var (shape, inset) in _layers) {
      var area = new Rect2(rect.Position + new Vector2(inset.X, inset.Y), rect.Size - new Vector2(inset.X + inset.Z, inset.Y + inset.W));
      if (area.Size.X > 0f && area.Size.Y > 0f) shape.Draw(toCanvasItem, area);
    }
    if (_grainColor.A > 0f) DrawGrain(toCanvasItem, rect);
    if (_caps.A > 0f) DrawCaps(toCanvasItem, new Rect2(rect.Position, rect.Size - new Vector2(0f, _depth)));
  }

  private void DrawCaps(Rid canvas, Rect2 face) {
    for (var i = 0; i < 4; i++) {
      var (right, down) = (i is 1 or 2, i is 2 or 3);
      var corner = face.Position + new Vector2(right ? face.Size.X : 0f, down ? face.Size.Y : 0f);
      var side = new Vector2(right ? -1f : 1f, down ? -1f : 1f);
      var cut = _cut * _knife[i];
      var (reach, width) = (cut + 17f, 9f);
      Vector2[] plate = [new(cut, 0f), new(reach, 0f), new(reach - 4f, width), new(cut + (width * 0.42f), width), new(width, cut + (width * 0.42f)), new(width, reach - 4f), new(0f, reach), new(0f, cut)];
      for (var k = 0; k < plate.Length; k++) plate[k] = corner + (plate[k] * side);
      Fill(canvas, Array.ConvertAll(plate, p => p + new Vector2(0f, 1.6f)), _caps.Darkened(0.55f));
      Fill(canvas, plate, _caps);
      var glint = _caps.Lightened(0.45f);
      RenderingServer.CanvasItemAddPolyline(canvas, new[] { plate[6], plate[7], plate[0], plate[1] }, new[] { glint }, 1.4f, true);
      RenderingServer.CanvasItemAddCircle(canvas, corner + (new Vector2((cut * 0.5f) + (width * 0.5f), (cut * 0.5f) + (width * 0.5f)) * side), 2.1f, _caps.Darkened(0.5f), true);
    }
  }

  private static void Fill(Rid canvas, Vector2[] shape, Color color) {
    Vector2[] outline = [.. shape, shape[0]];
    RenderingServer.CanvasItemAddPolygon(canvas, shape, new[] { color });
    RenderingServer.CanvasItemAddPolyline(canvas, outline, new[] { color }, 1f, true);
  }

  /// <summary>A few long strokes, quiet enough to write over them.</summary>
  private void DrawGrain(Rid canvas, Rect2 rect) {
    var (left, width, height) = (rect.Position.X + _cut, rect.Size.X - (_cut * 2f), rect.Size.Y - _depth);
    for (var i = 0; i < _grain.Length; i++) {
      var y = rect.Position.Y + (height * _grain[i]) + (_sunk ? _depth : 0f);
      var points = new Vector2[13];
      for (var k = 0; k < points.Length; k++) {
        var t = k / (points.Length - 1f);
        points[k] = new Vector2(left + (width * Mathf.Lerp(i % 2 == 0 ? 0f : 0.12f, i % 3 == 0 ? 0.86f : 1f, t)), y + (Mathf.Sin((t * 5.2f) + (i * 2.1f)) * height * 0.035f));
      }
      RenderingServer.CanvasItemAddPolyline(canvas, points, new[] { _grainColor }, 1.4f, true);
    }
  }

  public override Rect2 _GetDrawRect(Rect2 rect) => _shadow.A > 0f ? rect.Grow(_shadowSize * 1.4f) : rect;
}
