namespace OpenPolytopia;

using System;
using Godot;

/// <summary>Where a camera is, and where it's going. It never jumps on its own: whoever sends it somewhere sees it get there.</summary>
internal sealed class CameraRig {
  /// <summary>How much of the table is on screen from top to bottom: at least, usually, and at most when somebody turns the wheel on a small board.</summary>
  public const float CLOSEST = 4.0f, USUAL = 9.5f, FAR = 18f;
  /// <summary>From farther away than this the pieces are too small to be looked at.</summary>
  public const float FARTHEST = 26f;
  /// <summary>How far over the edge of the board it can look, in tiles, and how far away it can go, compared with the size of the board.</summary>
  private const float OVER_THE_EDGE = 1.35f, FROM_AFAR = 1.15f;
  private const float CLOSE_ENOUGH = 0.0005f;

  private float _reach, _farthest = FAR;
  private Vector3 _goal;
  private float _goalSize = USUAL;

  /// <summary>What it looks at now, and how much of the table it sees.</summary>
  public Vector3 Place { get; private set; }
  public float Size { get; private set; } = USUAL;

  /// <summary>What it's going to look at, always somewhere over the board.</summary>
  public Vector3 Goal {
    get => _goal;
    set => _goal = OverTheBoard(value);
  }
  public float GoalSize {
    get => _goalSize;
    set => _goalSize = Mathf.Clamp(value, CLOSEST, _farthest);
  }

  /// <summary>How far it still has to go, whichever way is longer.</summary>
  public float Left => Mathf.Max(Place.DistanceTo(Goal), Mathf.Abs(Size - GoalSize));

  private Vector3 OverTheBoard(Vector3 place) => new(Mathf.Clamp(place.X, -OVER_THE_EDGE, _reach), 0f, Mathf.Clamp(place.Z, -OVER_THE_EDGE, _reach));

  /// <summary>Another board lies below it.</summary>
  public void Fit(uint worldSize) {
    _reach = worldSize == 0 ? -OVER_THE_EDGE : worldSize - 1 + OVER_THE_EDGE;
    _farthest = Mathf.Max(FAR, worldSize * FROM_AFAR);
    (Goal, GoalSize) = (Goal, GoalSize);
    (Place, Size) = (OverTheBoard(Place), Mathf.Clamp(Size, CLOSEST, _farthest));
  }

  /// <summary>Lets it go farther away than anybody could with the wheel.</summary>
  public void Allow(float size) => _farthest = Mathf.Max(_farthest, size);

  /// <summary>It's there already.</summary>
  public void Arrive() => (Place, Size) = (Goal, GoalSize);
  public void StartFrom(Vector3 place, float size) => (Place, Size) = (OverTheBoard(place), size);

  /// <summary>Goes on for some time, slower and slower the closer it gets.</summary>
  /// <param name="seconds">How long.</param>
  /// <param name="speed">How fast it moves over the board, and how fast it comes closer.</param>
  /// <param name="zoom">The same for how much it sees.</param>
  /// <returns>Whether it has moved at all.</returns>
  public bool GoOn(float seconds, float speed, float zoom) {
    var before = (Place, Size);
    Size = Mathf.Abs(Size - GoalSize) > CLOSE_ENOUGH ? Mathf.Lerp(Size, GoalSize, 1f - Mathf.Exp(-zoom * seconds)) : GoalSize;
    Place = Place.DistanceTo(Goal) > CLOSE_ENOUGH ? Place.Lerp(Goal, 1f - Mathf.Exp(-speed * seconds)) : Goal;
    return before != (Place, Size);
  }
}

/// <summary>A blow that makes the table tremble: strong at the beginning, and gone in a moment.</summary>
internal sealed class CameraShake {
  private float _strength, _duration, _left, _phase;

  public bool IsGoingOn => _left > 0f;

  /// <summary>Another blow doesn't make the one before it any weaker.</summary>
  public void Add(float strength, float duration) {
    if (strength <= 0f || duration <= 0f) return;
    (_strength, _duration, _left) = (Mathf.Max(_strength, strength), Mathf.Max(_duration, duration), Mathf.Max(_left, duration));
  }

  /// <returns>How far the picture is to the right and up of where it should be.</returns>
  public Vector2 GoOn(float seconds) {
    (_left, _phase) = (_left - seconds, _phase + seconds);
    if (_left <= 0f) {
      (_strength, _duration, _left, _phase) = (0f, 0f, 0f, 0f);
      return Vector2.Zero;
    }
    var part = Mathf.Clamp(_left / _duration, 0f, 1f);
    return new Vector2(Mathf.Sin(_phase * 53f), Mathf.Cos(_phase * 67f) * 0.85f) * _strength * part * part;
  }
}
