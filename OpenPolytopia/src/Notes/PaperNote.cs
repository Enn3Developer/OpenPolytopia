namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// A piece of paper with a few words, held by a pin. It swings a little when it's put up, and falls when it's not needed any
/// more. Only its two buttons can be clicked: everything else goes through.
/// </summary>
internal sealed partial class PaperNote : Control {
  private const float WIDTH = 268f, PAD = 16f, HEAD = 25f, FOLD = 19f, PIN = 40f, CLOSE = 26f;
  /// <summary>How wide the corner that points is, and how far from the corners of the paper it stays.</summary>
  private const float NIB = 13f, SHOULDER = 26f;
  private const float ARRIVAL = 0.17f, FALL = 0.5f, GRAVITY = 1900f;

  private static readonly Color _paper = Color.FromHtml("#FFEFB8"), _light = Color.FromHtml("#FFFBE6"), _dark = Color.FromHtml("#D9BC6E"), _pressed = Color.FromHtml("#F2D88E"), _shadow = new(0.06f, 0.04f, 0.03f, 1f);

  private readonly Label _words;
  private readonly Control _content;
  private Vector2? _aim;
  private Vector2 _shift;
  private float _tick;
  private Tween? _tween;

  /// <summary>Where it would be if it didn't move, see <see cref="Settle"/>.</summary>
  private Vector2 _rest;
  public bool IsLeaving { get; private set; }
  public string Words => _words.Text;

  public PaperNote() : this("", () => { }, () => { }) { }

  /// <param name="words">What it says.</param>
  /// <param name="dismissed">What happens when this one isn't wanted.</param>
  /// <param name="silenced">What happens when no other one is wanted.</param>
  public PaperNote(string words, Action dismissed, Action silenced) {
    MouseFilter = MouseFilterEnum.Ignore;
    _words = Ui.Paragraph(words);
    _words.AddThemeConstantOverride("line_spacing", -1);
    var enough = Ui.Button("No more notes", "QuietButton", silenced, tooltip: "They can be put back in the settings");
    enough.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    // What lights up on yellow paper is yellow.
    foreach (var (state, color) in ((string, Color)[])[("hover", _pressed), ("pressed", _pressed.Darkened(0.12f))]) {
      var look = (CarvedBox)enough.GetThemeStylebox(state, "QuietButton").Duplicate();
      look.Face = color;
      enough.AddThemeStyleboxOverride(state, look);
    }
    _content = Ui.Column(2, _words, Ui.Margin(-6, 0, 0, 0, enough));
    AddChild(_content);
    var close = Ui.CornerButton("close", CLOSE, _pressed, dismissed, "Got it");
    AddChild(close);
    close.Position = new Vector2(WIDTH - CLOSE - 5f, 5f);
    // It isn't what one should look at first.
    var faint = new Color(1f, 1f, 1f, 0.55f);
    close.SelfModulate = faint;
    close.MouseEntered += () => close.SelfModulate = Colors.White;
    close.MouseExited += () => close.SelfModulate = faint;
    var pin = Ui.Token("pin", PIN);
    AddChild(pin);
    // The needle goes in exactly in the middle of the edge.
    (pin.Position, pin.Size) = (new Vector2((WIDTH * 0.5f) - (PIN * 0.30f), 8f - (PIN * 0.82f)), new Vector2(PIN, PIN));
    _content.MinimumSizeChanged += Cut;
    Cut();
  }

  /// <summary>Cuts the paper around its words.</summary>
  private void Cut() {
    (_content.Position, _content.Size) = (new Vector2(PAD, HEAD), new Vector2(WIDTH - (PAD * 2f), 0f));
    Size = new Vector2(WIDTH, HEAD + _content.GetCombinedMinimumSize().Y + 9f);
    PivotOffset = new Vector2(WIDTH * 0.5f, 6f);
    QueueRedraw();
  }

  /// <summary>Hangs it somewhere.</summary>
  /// <param name="rest">Its upper left corner.</param>
  /// <param name="aim">What it points at, in the same coordinates; null when it doesn't.</param>
  public void Settle(Vector2 rest, Vector2? aim) {
    if (IsLeaving) return;
    (_rest, _aim) = (rest.Round(), aim);
    Position = _rest + _shift;
    QueueRedraw();
  }

  private void Shift(Vector2 by) {
    _shift = by;
    Position = _rest + by;
  }

  /// <summary>Somebody puts it up: it goes against the board, and swings from the pin until it's quiet.</summary>
  public void Arrive() {
    Modulate = new Color(1f, 1f, 1f, 0f);
    (Scale, RotationDegrees) = (new Vector2(1.16f, 1.16f), -5f);
    Shift(new Vector2(0f, -20f));
    _tween = CreateTween();
    _tween.TweenProperty(this, "modulate:a", 1f, ARRIVAL * 0.6);
    _tween.Parallel().TweenProperty(this, "scale", Vector2.One, ARRIVAL).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _tween.Parallel().TweenMethod(Callable.From<Vector2>(Shift), _shift, Vector2.Zero, ARRIVAL).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _tween.TweenCallback(Callable.From(() => SoundManager.Instance?.PlayKnock(0.16f)));
    // Paper is light: the air stops it after a few swings.
    foreach (var (to, time) in ((float, float)[])[(2.6f, 0.15f), (-1.4f, 0.17f), (0.6f, 0.16f), (0f, 0.14f)])
      _tween.TweenProperty(this, "rotation_degrees", to, time).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
  }

  /// <summary>It has been useful, or not: a tick if so, and then the pin doesn't hold it any more.</summary>
  public void Leave(bool done) {
    if (IsLeaving) return;
    IsLeaving = true;
    _tween?.Kill();
    foreach (var child in FindChildren("*", "Button", true, false)) ((Button)child).MouseFilter = MouseFilterEnum.Ignore;
    (Scale, _aim) = (Vector2.One, done ? _aim : null);
    _tween = CreateTween();
    if (done) {
      _tween.TweenMethod(Callable.From<float>(tick => {
        _tick = tick;
        _content.Modulate = new Color(1f, 1f, 1f, 1f - (tick * 0.55f));
        QueueRedraw();
      }), 0f, 1f, 0.22).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
      _tween.TweenInterval(0.32);
    }
    var (start, turned, side) = (_shift, RotationDegrees, Random.Shared.Next(2) == 0 ? -1f : 1f);
    _tween.TweenMethod(Callable.From<float>(time => {
      if (_aim != null) {
        _aim = null;
        QueueRedraw();
      }
      Shift(start + new Vector2(side * 46f * time, 0.5f * GRAVITY * time * time));
      RotationDegrees = turned + (side * 62f * time);
      Modulate = new Color(1f, 1f, 1f, Mathf.Clamp((FALL - time) / (FALL * 0.45f), 0f, 1f));
    }), 0f, FALL, FALL);
    _tween.TweenCallback(Callable.From(QueueFree));
  }

  /// <summary>The paper, with the corner that points and the one that is folded.</summary>
  private Vector2[] Outline() {
    var (w, h) = (Size.X, Size.Y);
    Vector2[] plain = [new(3f, 0f), new(w - 3f, 0f), new(w, 3f), new(w, h - FOLD), new(w - FOLD, h), new(3f, h), new(0f, h - 3f), new(0f, 3f)];
    if (_aim is not { } aim) return plain;
    var at = aim - _rest;
    var near = at.Clamp(Vector2.Zero, Size);
    if (near.DistanceSquaredTo(at) < 16f) return plain;
    // It sticks out of the side that is nearer to what it points at, after the point of the outline where that side begins.
    var (across, along) = (Mathf.Abs(near.X - at.X), Mathf.Abs(near.Y - at.Y));
    var points = new System.Collections.Generic.List<Vector2>(plain);
    if (along >= across) {
      var x = Mathf.Clamp(at.X, SHOULDER, w - SHOULDER - FOLD);
      if (at.Y < 0f) points.InsertRange(1, [new(x - NIB, 0f), at, new(x + NIB, 0f)]);
      else points.InsertRange(5, [new(x + NIB, h), at, new(x - NIB, h)]);
    }
    else {
      var y = Mathf.Clamp(at.Y, SHOULDER, h - SHOULDER);
      if (at.X > 0f) points.InsertRange(3, [new(w, y - NIB), at, new(w, y + NIB)]);
      else points.InsertRange(7, [new(0f, y + NIB), at, new(0f, y - NIB)]);
    }
    return [.. points];
  }

  public override void _Draw() {
    var outline = Outline();
    for (var (i, far) = (0, 3f); i < 4; i++, far += 2.6f) DrawSetTransformAndPaint(outline, new Vector2(far * 0.35f, far), new Color(_shadow, 0.13f - (i * 0.025f)));
    DrawColoredPolygon(outline, _paper);
    DrawPolyline([.. outline, outline[0]], _dark, 1.6f, antialiased: true);
    var (w, h) = (Size.X, Size.Y);
    // The folded corner shows the other side of the paper.
    DrawColoredPolygon([new(w, h - FOLD), new(w - FOLD, h), new(w - FOLD + 1f, h - FOLD + 1f)], _light);
    DrawPolyline([new(w, h - FOLD), new(w - FOLD + 1f, h - FOLD + 1f), new(w - FOLD, h)], _dark, 1.4f, antialiased: true);
    if (_tick > 0f) DrawTick();
  }

  private void DrawSetTransformAndPaint(Vector2[] outline, Vector2 by, Color color) {
    DrawSetTransform(by);
    DrawColoredPolygon(outline, color);
    DrawSetTransform(Vector2.Zero);
  }

  private void DrawTick() {
    var middle = new Vector2(Size.X * 0.5f, Size.Y * 0.47f);
    var side = Mathf.Min(Size.Y, 120f) * 0.5f;
    Vector2[] stroke = [middle + new Vector2(-0.62f * side, 0.02f * side), middle + new Vector2(-0.16f * side, 0.46f * side), middle + new Vector2(0.72f * side, -0.56f * side)];
    var (first, second) = (Mathf.Min(1f, _tick / 0.35f), Mathf.Clamp((_tick - 0.35f) / 0.65f, 0f, 1f));
    DrawLine(stroke[0], stroke[0].Lerp(stroke[1], first), UiTheme.Success, 8f, antialiased: true);
    if (second <= 0f) return;
    DrawCircle(stroke[1], 4f, UiTheme.Success, antialiased: true);
    DrawLine(stroke[1], stroke[1].Lerp(stroke[2], second), UiTheme.Success, 8f, antialiased: true);
  }
}
