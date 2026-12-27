// cspell:ignore Premult
namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// A few real models moving on top of the interface, under the same light as the pictures of the pieces. It's drawn only
/// while something moves, and as sharp as the screen can show it.
/// </summary>
public abstract partial class TinyStage : Control {
  private const string SET = "res://assets/stage/portrait.tscn";
  private const float YAW = 45f, DISTANCE = 6f;
  /// <summary>The first pictures come out without shadows: it takes a moment before everything is ready to draw them.</summary>
  private const double WARMING = 0.3;

  /// <summary>Room around the middle of the control, in pixels: what has to be seen of the way.</summary>
  protected readonly record struct Room(float Left, float Right, float Above, float Below);

  private readonly SubViewport _set = new() {
    OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, MeshLodThreshold = 0f, GuiDisableInput = true,
    RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
  };
  private readonly TextureRect _picture = new() {
    MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, ZIndex = 1,
    // A viewport leaves colors multiplied by their coverage.
    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha },
  };
  private readonly ModelLibrary _models = new();
  private readonly float _pixels, _aim;
  private Room _room;
  private Camera3D _camera = null!;
  private bool _ready, _warm;

  /// <summary>Where one looks from: X goes to the right of the screen, Y up, Z towards who is looking.</summary>
  protected Basis View { get; }
  /// <summary>It comes from above, which is right for what lies on a table. Things on a wall can turn it towards them.</summary>
  protected DirectionalLight3D Lamp { get; private set; } = null!;
  /// <summary>How much higher than usual the picture is.</summary>
  protected float Lift { get; set; }

  /// <param name="room">What has to be seen.</param>
  /// <param name="pixels">How large one unit of the models is.</param>
  /// <param name="pitch">From how high one looks, in degrees.</param>
  /// <param name="aim">Height that is in the middle of the control.</param>
  protected TinyStage(Room room, float pixels, float pitch, float aim) {
    (_room, _pixels, _aim) = (room, pixels, aim);
    View = new Basis(Vector3.Up, Mathf.DegToRad(YAW)) * new Basis(Vector3.Right, Mathf.DegToRad(pitch));
    MouseFilter = MouseFilterEnum.Ignore;
    SetProcess(false);
  }

  /// <summary>Puts the models on the stage. They stay there as long as the stage does.</summary>
  protected abstract void Furnish();
  /// <summary>Puts everything where it is now.</summary>
  protected abstract void Pose();
  /// <summary>Goes on for a while. Returns whether there is still something moving.</summary>
  protected abstract bool Move(float delta);

  /// <summary>A place on the stage, for who looks at it: how far to the right, and how far to the front.</summary>
  internal static Vector3 Spot(float right, float front) => new Vector3(right + front, 0f, front - right) * 0.7071f;

  internal PieceModel Model(string name) => _models[name];

  internal Node3D Bring(string model, Color color) {
    var piece = _models[model].Place(color);
    _set.AddChild(piece);
    return piece;
  }

  /// <summary>Puts something on the stage that has been put together from several models.</summary>
  internal Node3D Bring(Func<ModelLibrary, Node3D> build) {
    var piece = build(_models);
    _set.AddChild(piece);
    return piece;
  }

  /// <summary>Pixels from the middle of the control to a point of the stage.</summary>
  protected Vector2 OnScreen(Vector3 point) => new Vector2(point.Dot(View.X), -(point - (Vector3.Up * _aim)).Dot(View.Y)) * _pixels;
  protected float Pixels(float units) => units * _pixels;

  /// <summary>The line that goes through a point of the control, away from who is looking.</summary>
  protected (Vector3 Eye, Vector3 Way) Under(Vector2 point) {
    var from = (point - (Size * 0.5f)) / _pixels;
    return ((Vector3.Up * _aim) + (View.X * from.X) - (View.Y * from.Y) + (View.Z * DISTANCE), -View.Z);
  }

  public override void _Ready() {
    var stage = GD.Load<PackedScene>(SET).Instantiate<Node3D>();
    _set.AddChild(stage);
    Lamp = stage.GetNode<DirectionalLight3D>("Lamp");
    _camera = stage.GetNode<Camera3D>("Camera");
    _camera.Far = DISTANCE * 2f;
    Frame();
    _picture.Texture = _set.GetTexture();
    AddChild(_set);
    Furnish();
    AddChild(_picture);
    _ready = true;
    Resized += Arrange;
    GetViewport().SizeChanged += Develop;
    Arrange();
    Develop();
    _set.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    GetTree().CreateTimer(WARMING).Timeout += () => {
      if (!IsInstanceValid(this)) return;
      _warm = true;
      TakePicture();
    };
  }

  /// <summary>One is enough, as long as nothing moves.</summary>
  private void TakePicture() {
    if (_warm && !IsProcessing()) _set.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
  }

  /// <summary>Puts the camera where it sees what has to be seen, and no more.</summary>
  private void Frame() {
    var (across, up) = ((_room.Right - _room.Left) * 0.5f / _pixels, (_room.Above - _room.Below) * 0.5f / _pixels);
    _camera.Size = (_room.Above + _room.Below) / _pixels;
    _camera.Transform = new Transform3D(View, (Vector3.Up * _aim) + (View.X * across) + (View.Y * up) + (View.Z * DISTANCE));
  }

  /// <summary>There is more to see than before, or less.</summary>
  protected void Reframe(Room room) {
    if (room == _room) return;
    _room = room;
    if (!_ready) return;
    Frame();
    Develop();
    Arrange();
  }

  public override void _ExitTree() {
    if (IsInstanceValid(GetViewport())) GetViewport().SizeChanged -= Develop;
    _models.Clear();
  }

  public override void _Notification(int what) {
    if (what == NotificationVisibilityChanged && _ready && IsVisibleInTree()) Develop();
  }

  public override void _Process(double delta) => Advance((float)Math.Min(delta, 0.05));

  internal void Advance(float delta) {
    if (!Move(delta)) {
      SetProcess(false);
      TakePicture();
    }
    Arrange();
  }

  /// <summary>Something is different, but nothing moves: one more picture is enough.</summary>
  protected void Redraw() {
    if (!_ready) return;
    Arrange();
    TakePicture();
  }

  /// <summary>Something starts to move.</summary>
  protected void Wake() {
    _set.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    SetProcess(true);
  }

  protected void Arrange() {
    if (!_ready) return;
    _picture.Position = (Size * 0.5f) - new Vector2(_room.Left, _room.Above + Lift);
    _picture.Size = new Vector2(_room.Left + _room.Right, _room.Above + _room.Below);
    Pose();
  }

  /// <summary>Makes the picture again, as sharp as the screen can show it.</summary>
  private void Develop() {
    if (!IsVisibleInTree()) return;
    var sharp = Mathf.Clamp(GetViewportTransform().Scale.X, 1f, 4f);
    _set.Size = new Vector2I(Mathf.CeilToInt((_room.Left + _room.Right) * sharp), Mathf.CeilToInt((_room.Above + _room.Below) * sharp));
    TakePicture();
  }
}
