// cspell:ignore Premult
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The wooden die, thrown with a click. It leaps, tumbles, knocks on the wood it lands on, tips over its last edge and lies
/// there with another face up. It's drawn only while it moves.
/// </summary>
public partial class RollingDie : Control {
  private const string SET = "res://assets/stage/portrait.tscn";
  /// <summary>Half a side of the model.</summary>
  private const float HALF = 0.17f;
  private const float PIXELS = 70f;
  private const float PITCH = -30f, YAW = 45f, DISTANCE = 6f;
  /// <summary>Room around its place, in pixels: what it needs to leap to the right and come back.</summary>
  private const float LEFT = 30f, RIGHT = 92f, ABOVE = 88f, BELOW = 30f;

  /// <summary>The first leap: how long, how high and how far. Wood gives back less than half of the speed at every bounce.</summary>
  private const float LEAP = 0.66f, HEIGHT = 0.80f, FAR = 0.72f, NEAR = 0.34f, BOUNCE = 0.44f;
  /// <summary>The end: from which angle it falls on its last face, and how much it rocks after that.</summary>
  private const float TILT = 40f, TIPPING = 0.24f, ROCK = 6f, ROCKING = 0.17f;

  /// <summary>What is carved on each face, and where the model has it.</summary>
  private static readonly (int Pips, Vector3 Normal)[] _faces = [
    (1, Vector3.Back), (2, Vector3.Down), (3, Vector3.Right), (4, Vector3.Left), (5, Vector3.Up), (6, Vector3.Forward),
  ];
  private static readonly Basis _view = new Basis(Vector3.Up, Mathf.DegToRad(YAW)) * new Basis(Vector3.Right, Mathf.DegToRad(PITCH));
  private static readonly Vector3 _right = _view.X;

  /// <summary>Where the die is: over which point of the wood, how high above it, and how it's turned.</summary>
  private readonly record struct Pose(Vector3 Place, float Height, Quaternion Turn);
  /// <summary>A piece of the way, from 0 to 1, and how hard it knocks at the end of it.</summary>
  private readonly record struct Step(float Time, float Knock, Func<float, Pose> At);

  private readonly Button _button;
  private readonly TextureRect _shadow = new() { MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, ZIndex = 1 };
  private readonly TextureRect _picture = new() {
    MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, ZIndex = 1,
    // A viewport leaves colors multiplied by their coverage.
    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha },
  };
  private readonly SubViewport _room = new() {
    OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, MeshLodThreshold = 0f, GuiDisableInput = true,
    RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
  };
  private readonly ModelLibrary _models = new();
  private readonly Queue<Step> _steps = [];
  private Node3D? _body;
  private Pose _pose;
  private float _elapsed, _lift;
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

  public RollingDie(Action thrown, string tooltip) {
    CustomMinimumSize = new Vector2(32f, 0f);
    MouseFilter = MouseFilterEnum.Ignore;
    _pose = new Pose(Vector3.Zero, 0f, Lie().Turn);
    _button = Ui.Button("", "", () => {
      if (IsInTheAir) return;
      Throw();
      thrown();
    }, tooltip: tooltip);
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"]) _button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    _button.MouseEntered += () => Lift(3f);
    _button.MouseExited += () => Lift(0f);
    SetProcess(false);
  }

  public override void _Ready() {
    var stage = GD.Load<PackedScene>(SET).Instantiate<Node3D>();
    _room.AddChild(stage);
    _body = new Node3D();
    var die = _models["table/die"].Place(Colors.White);
    die.Position = new Vector3(0f, -HALF, 0f);
    _body.AddChild(die);
    _room.AddChild(_body);
    var camera = stage.GetNode<Camera3D>("Camera");
    camera.Size = (ABOVE + BELOW) / PIXELS;
    camera.Transform = new Transform3D(_view, new Vector3(0f, HALF, 0f) + (_right * ((RIGHT - LEFT) * 0.5f / PIXELS)) + (_view.Y * ((ABOVE - BELOW) * 0.5f / PIXELS)) + (_view.Z * DISTANCE));
    camera.Far = DISTANCE * 2f;

    var dark = new Gradient { Colors = [new Color(0f, 0f, 0f, 0.62f), new Color(0f, 0f, 0f, 0.42f), new Color(0f, 0f, 0f, 0f)], Offsets = [0f, 0.45f, 1f] };
    _shadow.Texture = new GradientTexture2D { Gradient = dark, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 64, Height = 64 };
    _picture.Texture = _room.GetTexture();
    foreach (var child in (Node[])[_room, _shadow, _picture, _button]) AddChild(child);
    _button.SetAnchorsPreset(LayoutPreset.Center);
    (_button.OffsetLeft, _button.OffsetRight, _button.OffsetTop, _button.OffsetBottom) = (-20f, 20f, -20f, 20f);
    Resized += Show;
    GetViewport().SizeChanged += Develop;
    Show(_pose);
    Develop();
  }

  public override void _ExitTree() {
    if (IsInstanceValid(GetViewport())) GetViewport().SizeChanged -= Develop;
    _models.Clear();
  }

  public override void _Notification(int what) {
    if (what == NotificationVisibilityChanged && _body != null && IsVisibleInTree()) Develop();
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
    var wobble = (axis + (_view.Z * Random.Shared.NextSingle() * 0.5f)).Normalized();
    var landing = new Quaternion(wobble, Mathf.DegToRad(165f)) * last;
    // From how it lies now it could turn either way: it takes the one that brings it back, and at least most of a turn.
    var start = _pose;
    var (spin, angle) = Between(start.Turn, landing);
    if (spin.Dot(axis) > 0f) (spin, angle) = (-spin, Mathf.Tau - angle);
    if (angle < Mathf.Pi * 1.3f) angle += Mathf.Tau;

    var (far, near, hinge) = (_right * FAR, _right * NEAR, edge * Behind(TILT));
    static float Arc(float height, float s) => 4f * height * s * (1f - s);
    _steps.Clear();
    _steps.Enqueue(new Step(LEAP, 1f, s => new Pose(start.Place.Lerp(far, s), (start.Height * (1f - s)) + Arc(HEIGHT, s), new Quaternion(spin, angle * s) * start.Turn)));
    _steps.Enqueue(new Step(LEAP * BOUNCE, 0.45f, s => new Pose(far.Lerp(near, s), Arc(HEIGHT * BOUNCE * BOUNCE, s), new Quaternion(wobble, Mathf.DegToRad(165f) * (1f - s)) * last)));
    _steps.Enqueue(new Step(LEAP * BOUNCE * BOUNCE, 0.2f, s => new Pose(near.Lerp(hinge, s), Arc(HEIGHT * Mathf.Pow(BOUNCE, 4f), s), Tilted(TILT + (60f * (1f - s))))));
    _steps.Enqueue(new Step(TIPPING, 0.5f, s => new Pose(edge * Behind(TILT * (1f - (s * s))), 0f, Tilted(TILT * (1f - (s * s))))));
    _steps.Enqueue(new Step(ROCKING, 0f, s => new Pose(edge * -Behind(Arc(ROCK, s)), 0f, Tilted(-Arc(ROCK, s)))));
    _steps.Enqueue(new Step(0f, 0f, _ => new Pose(Vector3.Zero, 0f, end)));
    (_elapsed, IsInTheAir) = (0f, true);
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    SetProcess(true);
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
    var edge = Enumerable.Range(0, 4).Select(i => new Basis(Vector3.Up, yaw + (i * Mathf.Pi / 2f)).X).MaxBy(side => side.Dot(_right));
    return (pips, turn.Normalized(), edge);
  }

  /// <summary>The shortest way from one to the other.</summary>
  private static (Vector3 Axis, float Angle) Between(Quaternion from, Quaternion to) {
    var turn = (to * from.Inverse()).Normalized();
    if (turn.W < 0f) turn = -turn;
    var angle = turn.GetAngle();
    return angle < 0.01f ? (-_view.Z, 0f) : (turn.GetAxis().Normalized(), angle);
  }

  public override void _Process(double delta) => Advance((float)Math.Min(delta, 0.05));

  internal void Advance(float delta) {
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
    else {
      SetProcess(false);
      _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
    Show(_pose);
  }

  // What can be seen of it -----------------------------------------------------------------------------------------------------

  /// <summary>Whatever way it's turned, its lowest corner is where the height says.</summary>
  private void Show(Pose pose) {
    if (_body == null) return;
    var turned = new Basis(pose.Turn);
    var below = HALF * (Mathf.Abs(turned.X.Y) + Mathf.Abs(turned.Y.Y) + Mathf.Abs(turned.Z.Y));
    _body.Transform = new Transform3D(turned, pose.Place + (Vector3.Up * (below + pose.Height)));

    var middle = Size * 0.5f;
    _picture.Position = middle - new Vector2(LEFT, ABOVE + _lift);
    _picture.Size = new Vector2(LEFT + RIGHT, ABOVE + BELOW);
    // The higher it is, the larger and the lighter its shadow.
    var onWood = new Vector2(pose.Place.Dot(_view.X), (HALF * _view.Y.Y) - pose.Place.Dot(_view.Y)) * PIXELS;
    var spread = new Vector2(1f, 0.5f) * PIXELS * HALF * 3.1f * (1f + (pose.Height * 0.7f));
    (_shadow.Position, _shadow.Size) = (middle + onWood - (spread * 0.5f), spread);
    _shadow.Modulate = new Color(1f, 1f, 1f, 1f / (1f + (pose.Height * 4f)));
  }
  private void Show() => Show(_pose);

  /// <summary>Makes the picture again, as sharp as the screen can show it.</summary>
  private void Develop() {
    if (!IsVisibleInTree()) return;
    var sharp = Mathf.Clamp(GetViewportTransform().Scale.X, 1f, 4f);
    _room.Size = new Vector2I(Mathf.CeilToInt((LEFT + RIGHT) * sharp), Mathf.CeilToInt((ABOVE + BELOW) * sharp));
    if (!IsRolling) _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
  }

  /// <summary>It comes up a little under the mouse, ready to be taken.</summary>
  private void Lift(float to) {
    _hover?.Kill();
    _hover = CreateTween();
    _hover.TweenMethod(Callable.From<float>(lift => { _lift = lift; Show(_pose); }), _lift, to, 0.12);
  }
}
