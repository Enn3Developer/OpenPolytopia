namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// Something heavy at the end of a ribbon. It only knows how it hangs: where the ribbon bends, how far the thing at its end
/// leans, and how much it's turned. Whoever has it on their stage draws it. X goes to the right and Y up, in units of the models.
/// </summary>
internal sealed class Dangle {
  /// <summary>Weaker than the real one: things this small would swing too fast to be looked at.</summary>
  private const float GRAVITY = 24f;
  private const float STEP = 1f / 240f;
  /// <summary>It rubs against its hook: that is what stops it in the end.</summary>
  private const float RUBBING = 0.16f;
  /// <summary>How little a knot of the ribbon weighs, compared to what hangs from it.</summary>
  private const float LIGHT = 0.05f;
  private const int PULLS = 24;
  /// <summary>How much a ribbon minds being bent: it makes a curve instead of a corner.</summary>
  private const float STIFF = 0.24f;
  /// <summary>A twisted ribbon wants to be straight again: how much, and how soon it gives up.</summary>
  private const float UNTWISTING = 30f, UNTWISTED = 1.9f;
  private const float STILL = 0.012f, STRAIGHT = 0.4f;

  /// <summary>The hook, the knots down to the ring, and the middle of what hangs from it.</summary>
  private readonly Vector2[] _at, _speed, _before;
  private readonly float[] _length;
  private readonly float _air;
  private float _spin, _left;

  /// <summary>How many pieces the ribbon bends in.</summary>
  public int Pieces => _at.Length - 2;
  /// <summary>How much it has turned around the ribbon, in degrees.</summary>
  public float Turn { get; private set; }
  public bool IsStill { get; private set; } = true;

  /// <param name="pieces">In how many pieces the ribbon bends.</param>
  /// <param name="ribbon">How long it is, down to the ring.</param>
  /// <param name="arm">From the ring to the middle of what hangs from it.</param>
  /// <param name="air">How much of its speed the air takes away every second.</param>
  public Dangle(int pieces, float ribbon, float arm, float air = 2f) {
    _air = air;
    (_at, _speed, _before, _length) = (new Vector2[pieces + 2], new Vector2[pieces + 2], new Vector2[pieces + 2], new float[pieces + 1]);
    Array.Fill(_length, ribbon / pieces);
    _length[^1] = arm;
    Rest();
  }

  /// <summary>Where it hangs from. It can be moved around, and what hangs from it follows.</summary>
  public Vector2 Hook {
    get => _at[0];
    set {
      if (value == _at[0]) return;
      _at[0] = value;
      IsStill = false;
    }
  }

  /// <summary>The ring at the end of the ribbon.</summary>
  public Vector2 Ring => _at[^2];
  /// <summary>Where a piece of the ribbon begins; the last one of all is where the ribbon ends.</summary>
  public Vector2 Knot(int piece) => _at[piece];
  public float LengthOf(int piece) => _length[piece];
  /// <summary>How far a piece of the ribbon is from hanging straight down, in radians. The one after the last is what hangs from it.</summary>
  public float Lean(int piece) {
    var way = _at[piece + 1] - _at[piece];
    return Mathf.Atan2(way.X, -way.Y);
  }

  /// <summary>Puts it there with everything straight down, as if nobody had ever touched it.</summary>
  public void Rest() {
    for (var i = 1; i < _at.Length; i++) _at[i] = _at[i - 1] + new Vector2(0f, -_length[i - 1]);
    Array.Clear(_speed);
    (Turn, _spin, _left, IsStill) = (0f, 0f, 0f, true);
  }

  /// <summary>Goes somewhere else all together, without feeling it.</summary>
  public void MoveTo(Vector2 hook) {
    var by = hook - _at[0];
    for (var i = 0; i < _at.Length; i++) _at[i] += by;
  }

  /// <summary>Hangs it a little to a side, to the right for positive degrees: it swings back from there.</summary>
  public void Tilt(float degrees) {
    var (sin, cos) = Mathf.SinCos(Mathf.DegToRad(degrees));
    for (var i = 1; i < _at.Length; i++) _at[i] = _at[i - 1] + (new Vector2(sin, -cos) * _length[i - 1]);
    IsStill = false;
  }

  /// <summary>Somebody touches it. The lower a point is, the more it goes.</summary>
  /// <param name="speed">To the right, in units per second.</param>
  /// <param name="twirl">How much it starts to turn, in degrees per second.</param>
  public void Push(float speed, float twirl = 0f) {
    for (var i = 1; i < _at.Length; i++) _speed[i] += new Vector2(speed * i / (_at.Length - 1), 0f);
    _spin += twirl;
    IsStill = false;
  }

  /// <summary>Goes on for a while. Returns whether it still moves.</summary>
  public bool Advance(float delta) {
    if (IsStill) return false;
    for (_left += delta; _left >= STEP; _left -= STEP) Step();
    if (Mathf.Abs(Turn) > STRAIGHT || Mathf.Abs(_spin) > STRAIGHT * 10f) return true;
    for (var i = 1; i < _at.Length; i++) {
      if (_speed[i].Length() > STILL || Mathf.Abs(_at[i].X - _at[0].X) > STILL * 0.5f) return true;
    }
    Rest();
    return false;
  }

  private void Step() {
    for (var i = 1; i < _at.Length; i++) {
      _before[i] = _at[i];
      var speed = (_speed[i] + new Vector2(0f, -GRAVITY * STEP)) * (1f - (_air * STEP));
      _at[i] += speed.MoveToward(Vector2.Zero, RUBBING * STEP) * STEP;
    }
    for (var i = 1; i < Pieces; i++) {
      var bent = ((_at[i - 1] + _at[i + 1]) * 0.5f) - _at[i];
      _at[i] += bent * STIFF;
      _at[i + 1] -= bent * (STIFF * 0.5f);
      if (i > 1) _at[i - 1] -= bent * (STIFF * 0.5f);
    }
    // A ribbon doesn't get longer: whatever has gone too far is pulled back, the light end more than the heavy one.
    for (var pull = 0; pull < PULLS; pull++) {
      for (var i = 1; i < _at.Length; i++) {
        var way = _at[i] - _at[i - 1];
        var tooFar = way * (1f - (_length[i - 1] / way.Length()));
        var (above, below) = (i == 1 ? 0f : 1f, i == _at.Length - 1 ? LIGHT : 1f);
        _at[i - 1] += tooFar * (above / (above + below));
        _at[i] -= tooFar * (below / (above + below));
      }
    }
    for (var i = 1; i < _at.Length; i++) _speed[i] = (_at[i] - _before[i]) / STEP;
    _spin += ((-UNTWISTING * Turn) - (UNTWISTED * _spin)) * STEP;
    Turn += _spin * STEP;
  }
}
