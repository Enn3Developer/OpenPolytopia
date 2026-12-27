namespace OpenPolytopia;

using Godot;

/// <summary>
/// A new version of the game has arrived: somebody puts a parcel on the table, with the version on its tag. It's heavier than it
/// looks, and everything around it feels it.
/// </summary>
internal sealed partial class Parcel : TableThing {
  /// <summary>Where the tag hangs, how it lies on the front, and how wide what is written on it can be.</summary>
  private static readonly Transform3D _hook = new(new Basis(Vector3.Back, Mathf.DegToRad(6f)) * new Basis(Vector3.Right, Mathf.DegToRad(-6f)), new Vector3(-0.38f, 0.93f, 0.885f));
  private const float WRITTEN = 1.02f, LETTERS = 0.0042f;
  private const int FONT_SIZE = 96;
  /// <summary>From how far it comes, over the shoulder of whoever sits at the table, and from how high they let go of it.</summary>
  private const float REACH = 6.8f, HEIGHT = 2.6f, DROP = 0.55f;
  /// <summary>How long somebody carries it, and how much its front edge is higher when it comes down.</summary>
  private const float CARRYING = 0.95f, LEAN = 11f;
  /// <summary>How long the tag goes on swinging.</summary>
  private const float SWING = 2.2f;

  private readonly Track _track = null!, _tag = null!;
  private readonly Node3D _label = null!;
  private readonly Label3D _version = null!;

  /// <summary>It has just touched the table. Comes with how hard it was.</summary>
  public event System.Action<float>? Landed;

  public Parcel() { }

  public Parcel(ModelLibrary models) {
    Add(models["table/delivery"]);
    var body = Body;
    _label = Add(models["table/delivery_tag"]);
    _label.Transform = _hook;
    Body = body;
    _version = new Label3D {
      Font = GD.Load<Font>("res://assets/ui/fonts/title.tres"), FontSize = FONT_SIZE, OutlineSize = 0, Modulate = UiTheme.InkDeep, Position = new Vector3(0f, -0.405f, 0.024f),
      DoubleSided = false, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };
    _label.AddChild(_version);
    (_track, _tag) = (AddTrack(), AddTrack());
  }

  /// <summary>How it looks in a picture: nobody has written on the tag yet.</summary>
  public static Node3D Pose(ModelLibrary models) {
    var (parcel, tag) = (models["table/delivery"].Place(Colors.White), models["table/delivery_tag"].Place(Colors.White));
    tag.Transform = _hook;
    parcel.AddChild(tag);
    parcel.RotationDegrees = new Vector3(0f, 27f, 0f);
    return parcel;
  }

  /// <summary>Writes the version on the tag.</summary>
  public void Address(string version) {
    _version.Text = version;
    var wide = _version.Font.GetStringSize(version, fontSize: FONT_SIZE).X * LETTERS;
    _version.PixelSize = wide > WRITTEN ? LETTERS * WRITTEN / wide : LETTERS;
  }

  /// <summary>
  /// Somebody leans over the table with it, and lets go a little too early: it falls on its far edge, then on all of it, and the tag
  /// takes its time.
  /// </summary>
  public void Deliver() {
    foreach (var track in (Track[])[_track, _tag]) track.Stop();
    var (near, edge) = (Near, new Vector3(0f, 0f, -Body.Size.Z * 0.5f));
    Transform3D Leaning(float degrees) => Turned(Transform3D.Identity, edge, Vector3.Right, Mathf.DegToRad(degrees));
    var leaning = Leaning(-LEAN);
    void Carry(float t) {
      // Arms are slow with something heavy: at the beginning, and more so at the end.
      var (way, down) = (Mathf.SmoothStep(-0.35f, 1f, t), Mathf.SmoothStep(0f, 1f, t));
      var turn = new Basis(Vector3.Up, Mathf.DegToRad(-22f * (1f - way)));
      Whole.Transform = new Transform3D(turn * leaning.Basis, leaning.Origin + (near * REACH * (1f - way)) + new Vector3(0f, Mathf.Lerp(HEIGHT, DROP, down), 0f));
    }
    Carry(0f);
    _track.Then(CARRYING, Carry);
    // From here on it falls like everything else.
    _track.Then(TimeOf(DROP) * 0.5f, t => Whole.Transform = new Transform3D(leaning.Basis, leaning.Origin + new Vector3(0f, DROP * (1f - (t * t)), 0f)));
    _track.Then(() => Hit(0.7f));
    _track.Then(0.21f, t => Whole.Transform = Leaning(-LEAN * (1f - (t * t))));
    _track.Then(() => Hit(1f));
    // What is left of it goes into the other edge, once.
    _track.Then(0.26f, t => Whole.Transform = Turned(Transform3D.Identity, -edge, Vector3.Right, Mathf.DegToRad(1.7f * Arc(t))), 0.2f);
    _track.Then(() => Whole.Transform = Transform3D.Identity);
    _tag.Then(CARRYING + (TimeOf(DROP) * 0.5f), t => Swing(24f * Mathf.Sin(t * 5f) * (1f - (0.4f * t)), 9f * t));
    Settle(24f * Mathf.Sin(5f) * 0.6f, 9f);
    Wake();
  }

  private void Hit(float strength) {
    SoundManager.Instance?.PlayBook(strength);
    if (strength >= 1f) SoundManager.Instance?.PlayRustle(0.5f);
    Landed?.Invoke(strength);
  }

  /// <summary>The tag hangs from its string: to the sides as far as it likes, and only away from the paper, never into it.</summary>
  private void Swing(float side, float away) => _label.Transform = _hook * new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(side)) * new Basis(Vector3.Right, Mathf.DegToRad(-Mathf.Abs(away))), Vector3.Zero);

  /// <param name="side">Where it is when it begins to calm down.</param>
  /// <param name="away">How far from the paper it's then.</param>
  private void Settle(float side, float away) => _tag.Then(SWING, t => {
    var (time, left) = (t * SWING, Mathf.Exp(-1.9f * t * SWING) * (1f - Mathf.SmoothStep(0.8f, 1f, t)));
    Swing(side * left * Mathf.Cos(7.6f * time), away * left * Mathf.Cos(10f * time));
  });

  /// <summary>Whoever touches it wants to know what is in it, and shakes it a little.</summary>
  public override void Touch() {
    if (IsMoving) return;
    SoundManager.Instance?.PlayRustle(0.5f);
    Rock(_track, Whole, Body.Size.X * 0.5f, 2.6f);
    _tag.Then(0.12f, t => Swing(8f * Mathf.Sin(t * Mathf.Pi * 0.5f), 0f));
    Settle(8f, 0f);
  }

  /// <summary>Where it is on the screen, with its bow and its tag.</summary>
  public Rect2 OnScreen(Camera3D camera) {
    var rect = new Rect2();
    for (var i = 0; i < 8; i++) {
      var corner = camera.UnprojectPosition(GlobalTransform * Body.GetEndpoint(i));
      rect = i == 0 ? new Rect2(corner, Vector2.Zero) : rect.Expand(corner);
    }
    return rect;
  }
}
