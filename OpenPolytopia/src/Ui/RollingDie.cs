// cspell:ignore Premult
namespace OpenPolytopia;

using System;
using Godot;

/// <summary>The wooden die, thrown with a click, see <see cref="DieThrow"/>. It's drawn only while it moves.</summary>
public partial class RollingDie : Control {
  private const string SET = "res://assets/stage/portrait.tscn";
  private const float HALF = DieThrow.HALF;
  private const float PIXELS = 70f;
  private const float PITCH = -30f, YAW = 45f, DISTANCE = 6f;
  /// <summary>Room around its place, in pixels: what it needs to leap to the right and come back.</summary>
  private const float LEFT = 30f, RIGHT = 92f, ABOVE = 88f, BELOW = 30f;

  private static readonly Basis _view = new Basis(Vector3.Up, Mathf.DegToRad(YAW)) * new Basis(Vector3.Right, Mathf.DegToRad(PITCH));
  private static readonly Vector3 _right = _view.X;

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
  private readonly DieThrow _die = new(_view);
  private Node3D? _body;
  private float _lift;
  private Tween? _hover;

  /// <summary>It touches the wood for the first time.</summary>
  public event Action? Landed {
    add => _die.Landed += value;
    remove => _die.Landed -= value;
  }

  /// <summary>How many pips are up, or will be when it stops.</summary>
  public int Pips => _die.Pips;
  public bool IsRolling => _die.IsRolling;
  /// <summary>From the click until it touches the wood.</summary>
  public bool IsInTheAir => _die.IsInTheAir;
  /// <summary>Where the model is right now, around its own middle.</summary>
  internal Transform3D Body => _body!.Transform;

  public RollingDie() : this(() => { }, "") { }

  public RollingDie(Action thrown, string tooltip) {
    CustomMinimumSize = new Vector2(32f, 0f);
    MouseFilter = MouseFilterEnum.Ignore;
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
    Show();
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

  public void Throw() {
    _die.Throw();
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    SetProcess(true);
  }

  public override void _Process(double delta) => Advance((float)Math.Min(delta, 0.05));

  internal void Advance(float delta) {
    _die.Advance(delta);
    if (!IsRolling) {
      SetProcess(false);
      _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
    Show();
  }

  // What can be seen of it -----------------------------------------------------------------------------------------------------

  private void Show() {
    if (_body == null) return;
    _body.Transform = _die.Body;

    var middle = Size * 0.5f;
    _picture.Position = middle - new Vector2(LEFT, ABOVE + _lift);
    _picture.Size = new Vector2(LEFT + RIGHT, ABOVE + BELOW);
    // The higher it is, the larger and the lighter its shadow.
    var onWood = new Vector2(_die.Place.Dot(_view.X), (HALF * _view.Y.Y) - _die.Place.Dot(_view.Y)) * PIXELS;
    var spread = new Vector2(1f, 0.5f) * PIXELS * HALF * 3.1f * (1f + (_die.Height * 0.7f));
    (_shadow.Position, _shadow.Size) = (middle + onWood - (spread * 0.5f), spread);
    _shadow.Modulate = new Color(1f, 1f, 1f, 1f / (1f + (_die.Height * 4f)));
  }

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
    _hover.TweenMethod(Callable.From<float>(lift => { _lift = lift; Show(); }), _lift, to, 0.12);
  }
}
