namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The wooden die, thrown with a click. It leaps, tumbles, knocks on the wood it lands on, tips over its last edge and lies
/// there with another face up.
/// </summary>
public partial class RollingDie : TinyStage {
  /// <summary>Half a side of the model.</summary>
  private const float HALF = 0.17f;
  private const float YAW = 45f;

  /// <summary>The first leap: how long, how high and how far. Wood gives back less than half of the speed at every bounce.</summary>
  private const float LEAP = 0.66f, HEIGHT = 0.80f, FAR = 0.72f, NEAR = 0.34f, BOUNCE = 0.44f;
  /// <summary>The end: from which angle it falls on its last face, and how much it rocks after that.</summary>
  private const float TILT = 40f, TIPPING = 0.24f, ROCK = 6f, ROCKING = 0.17f;

  /// <summary>What is carved on each face, and where the model has it.</summary>
  private static readonly (int Pips, Vector3 Normal)[] _faces = [
    (1, Vector3.Back), (2, Vector3.Down), (3, Vector3.Right), (4, Vector3.Left), (5, Vector3.Up), (6, Vector3.Forward),
  ];

  /// <summary>Where the die is: over which point of the wood, how high above it, and how it's turned.</summary>
  private readonly record struct Spot(Vector3 Place, float Height, Quaternion Turn);
  /// <summary>A piece of the way, from 0 to 1, and how hard it knocks at the end of it.</summary>
  private readonly record struct Step(float Time, float Knock, Func<float, Spot> At);

  private readonly Button _button;
  private readonly TextureRect _shadow = new() { MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, ZIndex = 1 };
  private readonly Queue<Step> _steps = [];
  private Node3D? _body;
  private Spot _pose;
  private float _elapsed;
  private Tween? _hover;

  /// <summary>It touches the wood for the first time.</summary>
  public event Action? Landed;

  /// <summary>How many pips are up, or will be when it stops.</summary>
  public int Pips { get; private set; }
  public bool IsRolling => _steps.Count > 0;
  /// <summary>From the click until it touches the wood.</summary>
  public bool IsInTheAir { get; private set; }
  /// <summary>Where the model is right now, around its own middle.</summary>
  internal Transform3D Body => _body!.Transform;

  public RollingDie() : this(() => { }, "") { }

  public RollingDie(Action thrown, string tooltip) : base(new Room(30f, 92f, 88f, 30f), 70f, -30f, HALF) {
    CustomMinimumSize = new Vector2(32f, 0f);
    _pose = new Spot(Vector3.Zero, 0f, Lie().Turn);
    _button = Ui.Button("", "", () => {
      if (IsInTheAir) return;
      Throw();
      thrown();
    }, tooltip: tooltip);
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"]) _button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    _button.MouseEntered += () => Raise(3f);
    _button.MouseExited += () => Raise(0f);
  }

  protected override void Furnish() {
    _body = Bring("table/die", Colors.White);
    // It turns around its own middle.
    foreach (var part in _body.GetChildren()) ((Node3D)part).Position += new Vector3(0f, -HALF, 0f);
    var dark = new Gradient { Colors = [new Color(0f, 0f, 0f, 0.62f), new Color(0f, 0f, 0f, 0.42f), new Color(0f, 0f, 0f, 0f)], Offsets = [0f, 0.45f, 1f] };
    _shadow.Texture = new GradientTexture2D { Gradient = dark, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 64, Height = 64 };
    AddChild(_shadow);
    AddChild(_button);
    _button.SetAnchorsPreset(LayoutPreset.Center);
    (_button.OffsetLeft, _button.OffsetRight, _button.OffsetTop, _button.OffsetBottom) = (-20f, 20f, -20f, 20f);
  }

  // The throw -----------------------------------------------------------------------------------------------------------------

  /// <summary>The whole way is known from the start: it's worked out backwards, from the face that will be up.</summary>
  public void Throw() {
    var (pips, end, edge) = Lie();
    Pips = pips;
    // It comes back from the right, so it falls towards the left over the edge that ends up behind it.
    var axis = Vector3.Up.Cross(edge);
    Quaternion Tilted(float degrees) => new Quaternion(axis, Mathf.DegToRad(degrees)) * end;
    static float Behind(float degrees) => HALF * (1f - Mathf.Cos(Mathf.DegToRad(degrees)) + Mathf.Sin(Mathf.DegToRad(degrees)));

    var last = Tilted(TILT + 60f);
    var wobble = (axis + (View.Z * Random.Shared.NextSingle() * 0.5f)).Normalized();
    var landing = new Quaternion(wobble, Mathf.DegToRad(165f)) * last;
    // From how it lies now it could turn either way: it takes the one that brings it back, and at least most of a turn.
    var start = _pose;
    var (spin, angle) = Between(start.Turn, landing);
    if (spin.Dot(axis) > 0f) (spin, angle) = (-spin, Mathf.Tau - angle);
    if (angle < Mathf.Pi * 1.3f) angle += Mathf.Tau;

    var (far, near, hinge) = (View.X * FAR, View.X * NEAR, edge * Behind(TILT));
    static float Arc(float height, float s) => 4f * height * s * (1f - s);
    _steps.Clear();
    _steps.Enqueue(new Step(LEAP, 1f, s => new Spot(start.Place.Lerp(far, s), (start.Height * (1f - s)) + Arc(HEIGHT, s), new Quaternion(spin, angle * s) * start.Turn)));
    _steps.Enqueue(new Step(LEAP * BOUNCE, 0.45f, s => new Spot(far.Lerp(near, s), Arc(HEIGHT * BOUNCE * BOUNCE, s), new Quaternion(wobble, Mathf.DegToRad(165f) * (1f - s)) * last)));
    _steps.Enqueue(new Step(LEAP * BOUNCE * BOUNCE, 0.2f, s => new Spot(near.Lerp(hinge, s), Arc(HEIGHT * Mathf.Pow(BOUNCE, 4f), s), Tilted(TILT + (60f * (1f - s))))));
    _steps.Enqueue(new Step(TIPPING, 0.5f, s => new Spot(edge * Behind(TILT * (1f - (s * s))), 0f, Tilted(TILT * (1f - (s * s))))));
    _steps.Enqueue(new Step(ROCKING, 0f, s => new Spot(edge * -Behind(Arc(ROCK, s)), 0f, Tilted(-Arc(ROCK, s)))));
    _steps.Enqueue(new Step(0f, 0f, _ => new Spot(Vector3.Zero, 0f, end)));
    (_elapsed, IsInTheAir) = (0f, true);
    Wake();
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
    var yaw = Mathf.DegToRad(YAW + 20f + (Random.Shared.NextSingle() * 50f));
    var turn = new Quaternion(Vector3.Up, yaw + (Random.Shared.Next(4) * Mathf.Pi / 2f)) * up;
    var edge = Enumerable.Range(0, 4).Select(i => new Basis(Vector3.Up, yaw + (i * Mathf.Pi / 2f)).X).MaxBy(side => side.Dot(View.X));
    return (pips, turn.Normalized(), edge);
  }

  /// <summary>The shortest way from one to the other.</summary>
  private (Vector3 Axis, float Angle) Between(Quaternion from, Quaternion to) {
    var turn = (to * from.Inverse()).Normalized();
    if (turn.W < 0f) turn = -turn;
    var angle = turn.GetAngle();
    return angle < 0.01f ? (-View.Z, 0f) : (turn.GetAxis().Normalized(), angle);
  }

  protected override bool Move(float delta) {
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
    return IsRolling;
  }

  // What can be seen of it -----------------------------------------------------------------------------------------------------

  /// <summary>Whatever way it's turned, its lowest corner is where the height says.</summary>
  protected override void Pose() {
    var turned = new Basis(_pose.Turn);
    var below = HALF * (Mathf.Abs(turned.X.Y) + Mathf.Abs(turned.Y.Y) + Mathf.Abs(turned.Z.Y));
    _body!.Transform = new Transform3D(turned, _pose.Place + (Vector3.Up * (below + _pose.Height)));

    // The higher it is, the larger and the lighter its shadow.
    var spread = new Vector2(1f, 0.5f) * Pixels(HALF * 3.1f) * (1f + (_pose.Height * 0.7f));
    (_shadow.Position, _shadow.Size) = ((Size * 0.5f) + OnScreen(_pose.Place) - (spread * 0.5f), spread);
    _shadow.Modulate = new Color(1f, 1f, 1f, 1f / (1f + (_pose.Height * 4f)));
  }

  /// <summary>It comes up a little under the mouse, ready to be taken.</summary>
  private void Raise(float to) {
    _hover?.Kill();
    _hover = CreateTween();
    _hover.TweenMethod(Callable.From<float>(lift => {
      Lift = lift;
      Arrange();
    }), Lift, to, 0.12);
  }
}
