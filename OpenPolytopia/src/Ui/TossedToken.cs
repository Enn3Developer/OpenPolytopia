namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// A token that somebody throws on their coaster: it flips in the air, bounces, and rattles around its rim like a coin until
/// it lies there with its face up.
/// </summary>
public partial class TossedToken : TinyStage {
  private const float COASTER = 0.053f, RIM = 0.20f, HALF = 0.034f;
  /// <summary>The throw, from over the left edge; then a bounce, and the rattle.</summary>
  private const float FLIGHT = 0.52f, HEIGHT = 0.95f, HOP = 0.24f, HOP_HEIGHT = 0.17f, RATTLE = 0.72f;
  private const float FROM = -0.78f, SHORT = -0.12f, LEAN = 26f;

  private readonly string _model;
  private readonly Color _color;
  private readonly Basis _flat;
  private Node3D? _token;
  private float _time;
  private int _knocks;

  public TossedToken() : this("tokens/heart", Colors.White) { }

  public TossedToken(string model, Color color) : base(new Room(112f, 50f, 104f, 34f), 104f, -50f, 0f) {
    (_model, _color) = (model, color);
    CustomMinimumSize = new Vector2(92f, 66f);
    // On its back, with its feet towards who is looking.
    _flat = new Basis(Vector3.Up, Mathf.DegToRad(45f)) * new Basis(Vector3.Right, Mathf.DegToRad(-90f));
  }

  protected override void Furnish() {
    Bring("table/coaster", _color);
    _token = Bring(_model, _color);
    Wake();
  }

  protected override bool Move(float delta) {
    _time += delta;
    // It knocks when it lands, and then again and again, closer and closer, while it rattles.
    while (_knocks < _beats.Length && _time >= _beats[_knocks].When) SoundManager.Instance?.PlayKnock(_beats[_knocks++].Strength);
    return _time < FLIGHT + HOP + RATTLE;
  }

  private static readonly (float When, float Strength)[] _beats = [
    (FLIGHT, 0.7f), (FLIGHT + HOP, 0.4f), (FLIGHT + HOP + (RATTLE * 0.36f), 0.24f), (FLIGHT + HOP + (RATTLE * 0.58f), 0.18f),
    (FLIGHT + HOP + (RATTLE * 0.73f), 0.13f), (FLIGHT + HOP + (RATTLE * 0.84f), 0.1f), (FLIGHT + HOP + (RATTLE * 0.92f), 0.07f),
  ];

  protected override void Pose() {
    if (_token == null) return;
    var towards = new Vector3(View.Z.X, 0f, View.Z.Z).Normalized();
    float place, height, lean, size;
    Vector3 hinge;
    if (_time < FLIGHT) {
      // Two and a bit turns, away from whoever has thrown it.
      var s = _time / FLIGHT;
      (place, height) = (Mathf.Lerp(FROM, SHORT, s), 4f * HEIGHT * s * (1f - s) + (0.25f * (1f - s)));
      (hinge, lean, size) = (towards, -(((1f - s) * 720f) + (LEAN * 1.6f)), Mathf.Lerp(0.45f, 1f, Mathf.Min(1f, s * 2.4f)));
    }
    else if (_time < FLIGHT + HOP) {
      var s = (_time - FLIGHT) / HOP;
      (place, height) = (Mathf.Lerp(SHORT, 0f, s), 4f * HOP_HEIGHT * s * (1f - s));
      (hinge, lean, size) = (towards, Mathf.Lerp(-LEAN * 1.6f, LEAN, s), 1f);
    }
    else {
      // The flatter it gets, the faster the point where it touches runs around.
      var s = Mathf.Min(1f, (_time - FLIGHT - HOP) / RATTLE);
      (place, height) = (0f, 0f);
      hinge = towards.Rotated(Vector3.Up, Mathf.Tau * ((1.1f * s) + (2.6f * s * s * s)));
      (lean, size) = (LEAN * Mathf.Pow(1f - s, 1.25f), 1f);
    }
    var tilt = Mathf.DegToRad(lean);
    var lowest = (RIM * Mathf.Abs(Mathf.Sin(tilt))) + (HALF * Mathf.Abs(Mathf.Cos(tilt)));
    var turned = new Basis(hinge, tilt) * _flat;
    var middle = (View.X * place) + (Vector3.Up * (COASTER + lowest + height));
    // The models stand on their back: their middle is half of their thickness in front of it.
    _token.Transform = new Transform3D(turned * Basis.FromScale(new Vector3(size, size, size)), middle - (turned.Z * HALF * size));
  }
}
