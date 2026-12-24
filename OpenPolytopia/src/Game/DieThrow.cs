namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A die that is thrown: it leaps, tumbles, knocks on the wood it lands on, tips over its last edge and lies there with another
/// face up. This only knows where it is; whoever has it on their table draws it.
/// </summary>
internal sealed class DieThrow {
  /// <summary>Half a side of the model.</summary>
  public const float HALF = 0.17f;

  /// <summary>The first leap: how long, how high and how far. Wood gives back less than half of the speed at every bounce.</summary>
  private const float LEAP = 0.66f, HEIGHT = 0.80f, FAR = 0.72f, NEAR = 0.34f, BOUNCE = 0.44f;
  /// <summary>The end: from which angle it falls on its last face, and how much it rocks after that.</summary>
  private const float TILT = 40f, TIPPING = 0.24f, ROCK = 6f, ROCKING = 0.17f;

  /// <summary>What is carved on each face, and where the model has it.</summary>
  private static readonly (int Pips, Vector3 Normal)[] _faces = [
    (1, Vector3.Back), (2, Vector3.Down), (3, Vector3.Right), (4, Vector3.Left), (5, Vector3.Up), (6, Vector3.Forward),
  ];

  /// <summary>Where the die is: over which point of the wood, how high above it, and how it's turned.</summary>
  private readonly record struct Pose(Vector3 Place, float Height, Quaternion Turn);
  /// <summary>A piece of the way, from 0 to 1, and how hard it knocks at the end of it.</summary>
  private readonly record struct Step(float Time, float Knock, Func<float, Pose> At);

  private readonly Queue<Step> _steps = [];
  private readonly Vector3 _right, _towards;
  private readonly float _yaw, _strength;
  private Pose _pose;
  private float _elapsed;

  /// <summary>It touches the wood for the first time.</summary>
  public event Action? Landed;

  /// <summary>How many pips are up, or will be when it stops.</summary>
  public int Pips { get; private set; }
  public bool IsRolling => _steps.Count > 0;
  /// <summary>From the throw until it touches the wood.</summary>
  public bool IsInTheAir { get; private set; }
  /// <summary>Over which point of the wood it is, from its own place.</summary>
  public Vector3 Place => _pose.Place;
  /// <summary>How high its lowest corner is.</summary>
  public float Height => _pose.Height;

  /// <summary>Where the model is right now, around its own middle. Whatever way it's turned, its lowest corner is where the height says.</summary>
  public Transform3D Body {
    get {
      var turned = new Basis(_pose.Turn);
      var below = HALF * (Mathf.Abs(turned.X.Y) + Mathf.Abs(turned.Y.Y) + Mathf.Abs(turned.Z.Y));
      return new Transform3D(turned, _pose.Place + (Vector3.Up * (below + _pose.Height)));
    }
  }

  /// <param name="view">How the camera is turned: the die leaps to the right of the screen, and comes back from there.</param>
  /// <param name="strength">How much farther and higher than usual it goes.</param>
  public DieThrow(Basis view, float strength = 1f) {
    (_right, _towards, _strength) = (view.X, view.Z, strength);
    _yaw = Mathf.Atan2(_towards.X, _towards.Z);
    _pose = new Pose(Vector3.Zero, 0f, Lie().Turn);
  }

  /// <summary>The whole way is known from the start: it's worked out backwards, from the face that will be up.</summary>
  public void Throw() {
    var (pips, end, edge) = Lie();
    Pips = pips;
    // It comes back from the right, so it falls towards the left over the edge that ends up behind it.
    var axis = Vector3.Up.Cross(edge);
    Quaternion Tilted(float degrees) => new Quaternion(axis, Mathf.DegToRad(degrees)) * end;
    static float Behind(float degrees) => HALF * (1f - Mathf.Cos(Mathf.DegToRad(degrees)) + Mathf.Sin(Mathf.DegToRad(degrees)));

    var last = Tilted(TILT + 60f);
    var wobble = (axis + (_towards * Random.Shared.NextSingle() * 0.5f)).Normalized();
    var landing = new Quaternion(wobble, Mathf.DegToRad(165f)) * last;
    // From how it lies now it could turn either way: it takes the one that brings it back, and at least most of a turn.
    var start = _pose;
    var (spin, angle) = Between(start.Turn, landing);
    if (spin.Dot(axis) > 0f) (spin, angle) = (-spin, Mathf.Tau - angle);
    if (angle < Mathf.Pi * 1.3f) angle += Mathf.Tau;

    var (far, near, hinge, height, time) = (_right * FAR * _strength, _right * NEAR * _strength, edge * Behind(TILT), HEIGHT * _strength, LEAP * Mathf.Sqrt(_strength));
    static float Arc(float height, float s) => 4f * height * s * (1f - s);
    _steps.Clear();
    _steps.Enqueue(new Step(time, 1f, s => new Pose(start.Place.Lerp(far, s), (start.Height * (1f - s)) + Arc(height, s), new Quaternion(spin, angle * s) * start.Turn)));
    _steps.Enqueue(new Step(time * BOUNCE, 0.45f, s => new Pose(far.Lerp(near, s), Arc(height * BOUNCE * BOUNCE, s), new Quaternion(wobble, Mathf.DegToRad(165f) * (1f - s)) * last)));
    _steps.Enqueue(new Step(time * BOUNCE * BOUNCE, 0.2f, s => new Pose(near.Lerp(hinge, s), Arc(height * Mathf.Pow(BOUNCE, 4f), s), Tilted(TILT + (60f * (1f - s))))));
    _steps.Enqueue(new Step(TIPPING, 0.5f, s => new Pose(edge * Behind(TILT * (1f - (s * s))), 0f, Tilted(TILT * (1f - (s * s))))));
    _steps.Enqueue(new Step(ROCKING, 0f, s => new Pose(edge * -Behind(Arc(ROCK, s)), 0f, Tilted(-Arc(ROCK, s)))));
    _steps.Enqueue(new Step(0f, 0f, _ => new Pose(Vector3.Zero, 0f, end)));
    (_elapsed, IsInTheAir) = (0f, true);
  }

  public void Advance(float delta) {
    _elapsed += delta;
    while (_steps.TryPeek(out var done) && _elapsed >= done.Time) {
      _elapsed -= done.Time;
      _steps.Dequeue();
      _pose = done.At(1f);
      if (done.Knock > 0f) SoundManager.Instance?.PlayKnock(done.Knock);
      if (!IsInTheAir) continue;
      IsInTheAir = false;
      Landed?.Invoke();
    }
    if (_steps.TryPeek(out var step)) _pose = step.At(_elapsed / step.Time);
  }

  /// <summary>
  /// How to lie on the wood with a face up that wasn't: two more of them can be seen, and it's never perfectly straight. The
  /// edge is the one that looks to the right the most.
  /// </summary>
  private (int Pips, Quaternion Turn, Vector3 Edge) Lie() {
    var choices = _faces.Where(face => face.Pips != Pips).ToArray();
    var (pips, normal) = choices[Random.Shared.Next(choices.Length)];
    var up = Mathf.IsEqualApprox(normal.Y, -1f) ? new Quaternion(Vector3.Right, Mathf.Pi) : new Quaternion(normal, Vector3.Up);
    // Sides that look to the camera from an angle between these are both easy to see.
    var yaw = _yaw + Mathf.DegToRad(20f + (Random.Shared.NextSingle() * 50f));
    var turn = new Quaternion(Vector3.Up, yaw + (Random.Shared.Next(4) * Mathf.Pi / 2f)) * up;
    var edge = Enumerable.Range(0, 4).Select(i => new Basis(Vector3.Up, yaw + (i * Mathf.Pi / 2f)).X).MaxBy(side => side.Dot(_right));
    return (pips, turn.Normalized(), edge);
  }

  /// <summary>The shortest way from one to the other.</summary>
  private (Vector3 Axis, float Angle) Between(Quaternion from, Quaternion to) {
    var turn = (to * from.Inverse()).Normalized();
    if (turn.W < 0f) turn = -turn;
    var angle = turn.GetAngle();
    return angle < 0.01f ? (-_towards, 0f) : (turn.GetAxis().Normalized(), angle);
  }
}
