// cspell:ignore Slerp
namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// The wooden calendar with two cubes. On a new day the cubes jump out of their place, turn over in the air and land on
/// another face; when the digits need it, one of them jumps over the other.
/// </summary>
public partial class DayCalendar : TinyStage {
  private const float FLOOR = 0.10f, HALF = 0.25f, APART = 0.27f;
  /// <summary>How much of its side is shown.</summary>
  private const float ASIDE = 24f;
  private const float BOUNCE = 0.17f, BOUNCE_HEIGHT = 0.06f, WAIT = 0.55f;

  /// <summary>When a cube leaves, for how long it's in the air, and how high it gets.</summary>
  private readonly record struct Jump(float Start, float Time, float Height) {
    public float End => Start + Time;
  }
  private static readonly Jump[] _inTurn = [new(0f, 0.56f, 0.62f), new(0.20f, 0.56f, 0.62f)];
  /// <summary>To change places they cross half way, one well above the other.</summary>
  private static readonly Jump[] _across = [new(0f, 0.70f, 1.25f), new(0.14f, 0.42f, 0.26f)];

  /// <summary>What is on the faces of each cube: in front, on the right, behind, on the left, above and below.</summary>
  private static readonly string[] _digits = ["012345", "012678"];
  private static readonly Quaternion[] _turns = [
    Quaternion.Identity, new(Vector3.Up, -Mathf.Pi / 2f), new(Vector3.Up, Mathf.Pi), new(Vector3.Up, Mathf.Pi / 2f), new(Vector3.Right, Mathf.Pi / 2f), new(Vector3.Right, -Mathf.Pi / 2f),
  ];
  private static readonly Quaternion _upsideDown = new(Vector3.Back, Mathf.Pi);

  /// <summary>Where a cube stands, and what it shows.</summary>
  private readonly record struct Stand(float Side, Quaternion Turn);

  private readonly Basis _aside = new(Vector3.Up, Mathf.DegToRad(45f - ASIDE));
  private readonly Node3D?[] _cubes = new Node3D?[2];
  private readonly Stand[] _from = new Stand[2], _to = new Stand[2];
  private Node3D? _stand;
  private float _time = float.MaxValue;
  private readonly bool[] _landed = [true, true];

  /// <summary>The day of the month that is on show.</summary>
  public int Day { get; private set; }

  public DayCalendar() : this(1) { }

  public DayCalendar(int day) : base(new Room(62f, 62f, 128f, 46f), 76f, -24f, 0.42f) {
    CustomMinimumSize = new Vector2(112f, 88f);
    Set(day);
  }

  /// <summary>Puts a day there as if it had always been.</summary>
  public void Set(int day) {
    Day = day;
    for (var cube = 0; cube < 2; cube++) _from[cube] = _to[cube] = Place(day, cube);
    (_time, _landed[0], _landed[1]) = (float.MaxValue, true, true);
    Arrange();
  }

  /// <summary>Turns the cubes over until they show another day.</summary>
  public void Turn(int day) {
    if (day == Day) return;
    Day = day;
    for (var cube = 0; cube < 2; cube++) (_from[cube], _to[cube]) = (_to[cube], Place(day, cube));
    (_time, _landed[0], _landed[1]) = (-WAIT, false, false);
    Wake();
  }

  /// <summary>Only one of the cubes has a 3, a 4 and a 5: when the day ends with one of those, that one goes to the right.</summary>
  private static Stand Place(int day, int cube) {
    var (tens, units) = (day / 10, day % 10);
    var swapped = units is >= 3 and <= 5;
    var right = (cube == 1) != swapped;
    var digit = right ? units : tens;
    var turn = digit == 9 ? _upsideDown * _turns[_digits[cube].IndexOf('6')] : _turns[_digits[cube].IndexOf((char)('0' + digit))];
    return new Stand(right ? APART : -APART, turn);
  }

  /// <summary>A picture of it on a certain day.</summary>
  public static Texture2D Picture(int day) => PortraitStudio.Scene($"calendar/{day}", models => {
    var calendar = new Node3D { RotationDegrees = new Vector3(0f, 45f - ASIDE, 0f) };
    calendar.AddChild(models["table/calendar"].Place(Colors.White));
    for (var cube = 0; cube < 2; cube++) {
      var (side, turn) = Place(day, cube);
      var piece = models[cube == 0 ? "table/day_cube_a" : "table/day_cube_b"].Place(Colors.White);
      piece.Transform = new Transform3D(new Basis(turn), new Vector3(side, FLOOR + HALF, 0f));
      calendar.AddChild(piece);
    }
    return calendar;
  }, -20f);

  /// <summary>What can be read on it, from the left to the right.</summary>
  internal string Read() {
    var text = "";
    foreach (var cube in _to[0].Side < _to[1].Side ? (int[])[0, 1] : [1, 0]) {
      var turn = _to[cube].Turn;
      for (var face = 0; face < 6; face++) {
        if (turn.IsEqualApprox(_turns[face])) text += _digits[cube][face];
        else if (_digits[cube][face] == '6' && turn.IsEqualApprox(_upsideDown * _turns[face])) text += '9';
      }
    }
    return text;
  }

  protected override void Furnish() {
    _stand = Bring("table/calendar", Colors.White);
    for (var cube = 0; cube < 2; cube++) _cubes[cube] = Bring(cube == 0 ? "table/day_cube_a" : "table/day_cube_b", Colors.White);
  }

  private Jump[] Jumps => _from[0].Side != _to[0].Side ? _across : _inTurn;

  protected override bool Move(float delta) {
    _time += delta;
    for (var cube = 0; cube < 2; cube++) {
      if (_landed[cube] || _time < Jumps[cube].End) continue;
      _landed[cube] = true;
      SoundManager.Instance?.PlayKnock(Mathf.Clamp(Jumps[cube].Height, 0.3f, 0.8f));
    }
    return _time < Mathf.Max(Jumps[0].End, Jumps[1].End) + BOUNCE;
  }

  protected override void Pose() {
    if (_stand == null) return;
    _stand.Transform = new Transform3D(_aside, Vector3.Zero);
    for (var cube = 0; cube < 2; cube++) {
      var (from, to, jump) = (_from[cube], _to[cube], Jumps[cube]);
      var s = Mathf.Clamp((_time - jump.Start) / jump.Time, 0f, 1f);
      var after = (_time - jump.End) / BOUNCE;
      var (height, lean) = (4f * jump.Height * s * (1f - s), 0f);
      if (after is > 0f and < 1f) (height, lean) = (4f * BOUNCE_HEIGHT * after * (1f - after), 5f * Mathf.Sin(after * Mathf.Pi) * (cube == 0 ? 1f : -1f));
      // It starts to turn when it's out of its place, and is straight again before it lands.
      var turn = new Basis(Vector3.Back, Mathf.DegToRad(lean)) * new Basis(from.Turn.Slerp(to.Turn, Mathf.SmoothStep(0.12f, 0.88f, s)));
      var place = new Vector3(Mathf.Lerp(from.Side, to.Side, Mathf.SmoothStep(0.1f, 0.9f, s)), FLOOR + HALF + height, 0f);
      _cubes[cube]!.Transform = new Transform3D(_aside * turn, _aside * place);
    }
  }
}
